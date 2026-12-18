using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;
using Techora.Api.Middleware;
using Techora.Infrastructure.Caching;
using Techora.Infrastructure.Notifications;
using Techora.Infrastructure.Persistence;
using Techora.Infrastructure.Persistence.Entities;
using Techora.Modules.Catalog;
using Techora.Modules.Commerce;
using Techora.Modules.Ordering;
using Techora.Modules.Portal;
using Techora.Modules.Portal.Hubs;
using Techora.Modules.User;
using Techora.Modules.User.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Options;
using Techora.Shared.Security;

var builder = WebApplication.CreateBuilder(args);

// Chuẩn hóa mấy biến env kiểu boolean cũ của Spring ("0"/"1"/"yes"/"no") trước khi bind vào Options.
foreach (var key in new[]
{
    "Auth:LoginOtpRequired",
    "Auth:CookieSecure",
    "Sms:Sandbox",
    "Minio:PublicRead",
    "InventoryResilience:Enabled"
})
{
    var raw = builder.Configuration[key]?.Trim();
    if (string.IsNullOrEmpty(raw)) continue;
    builder.Configuration[key] = raw.ToLowerInvariant() switch
    {
        "1" or "yes" or "on" => "true",
        "0" or "no" or "off" => "false",
        _ => raw
    };
}

// Khi chạy local bằng `dotnet run`, tự nạp thông tin kết nối MinIO từ file .env của Docker Compose nếu có.
if (builder.Environment.IsDevelopment())
{
    var envCandidates = new[]
    {
        Path.Combine(Directory.GetCurrentDirectory(), ".env"),
        Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", ".env")),
        Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", ".env"))
    };
    var envPath = envCandidates.FirstOrDefault(File.Exists);
    if (envPath is not null)
    {
        foreach (var line in File.ReadAllLines(envPath))
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith('#')) continue;
            var sep = trimmed.IndexOf('=');
            if (sep <= 0) continue;
            var k = trimmed[..sep].Trim();
            var v = trimmed[(sep + 1)..].Trim().Trim('"');
            if (k == "MINIO_ACCESS_KEY" && !string.IsNullOrEmpty(v)) builder.Configuration["Minio:AccessKey"] = v;
            else if (k == "MINIO_SECRET_KEY" && !string.IsNullOrEmpty(v)) builder.Configuration["Minio:SecretKey"] = v;
            else if (k == "MAIL_USERNAME" && !string.IsNullOrEmpty(v)) builder.Configuration["Mail:Username"] = v;
            else if (k == "MAIL_PASSWORD" && !string.IsNullOrEmpty(v)) builder.Configuration["Mail:Password"] = v;
        }
    }
}

// Bind các cấu hình Options
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
builder.Services.Configure<MailOptions>(builder.Configuration.GetSection(MailOptions.SectionName));
builder.Services.Configure<SmsOptions>(builder.Configuration.GetSection(SmsOptions.SectionName));
builder.Services.Configure<MinioOptions>(builder.Configuration.GetSection(MinioOptions.SectionName));
builder.Services.Configure<InventoryResilienceOptions>(builder.Configuration.GetSection(InventoryResilienceOptions.SectionName));

// Kết nối MySQL qua EF Core (môi trường Testing thì bỏ qua để test tự inject DB riêng)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (!builder.Environment.IsEnvironment("Testing") && !string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddDbContext<TechoraDbContext>(opt => opt.UseMySQL(connectionString));
}

// Kết nối Redis (bật abortConnect=false để nếu Redis chưa lên thì vẫn fallback sang cache cục bộ)
var redisConn = builder.Configuration["Redis:ConnectionString"];
if (!builder.Environment.IsEnvironment("Testing") && !string.IsNullOrWhiteSpace(redisConn))
{
    builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    {
        var cfg = ConfigurationOptions.Parse(redisConn);
        cfg.AbortOnConnectFail = false;
        return ConnectionMultiplexer.Connect(cfg);
    });
}
builder.Services.AddSingleton<ICacheStore, RedisCacheStore>();

// Gửi OTP ra ngoài qua MailKit SMTP và eSMS
builder.Services.AddHttpClient("eSms", c => c.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddScoped<IOtpSender, OtpSenderService>();

// Đăng ký các module nghiệp vụ
builder.Services.AddUserModule();
builder.Services.AddCatalogModule();
builder.Services.AddCommerceModule();
builder.Services.AddOrderingModule();
builder.Services.AddPortalModule();

// Đăng ký Controller từ các module và chuẩn hóa lỗi validation về chung format ApiResponse
builder.Services.AddControllers()
    .AddApplicationPart(typeof(UserModuleExtensions).Assembly)
    .AddApplicationPart(typeof(CatalogModuleExtensions).Assembly)
    .AddApplicationPart(typeof(CommerceModuleExtensions).Assembly)
    .AddApplicationPart(typeof(OrderingModuleExtensions).Assembly)
    .AddApplicationPart(typeof(PortalModuleExtensions).Assembly)
    .AddJsonOptions(opt =>
    {
        opt.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    })
    .ConfigureApiBehaviorOptions(opt =>
    {
        opt.InvalidModelStateResponseFactory = ctx =>
        {
            var firstError = ctx.ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                ?? "Dữ liệu đầu vào không hợp lệ.";

            return new BadRequestObjectResult(ApiResponse<object>.Fail(400, firstError, "VALIDATION_ERROR"));
        };
    });

builder.Services.AddOpenApi();
builder.Services.AddSignalR();

// Cấu hình CORS khớp với origin của Frontend (bật credentials để gửi kèm HttpOnly refresh cookie)
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://127.0.0.1:5173", "http://localhost:3000"];

builder.Services.AddCors(opt =>
{
    opt.AddPolicy("TechoraCors", p =>
    {
        if (builder.Environment.IsDevelopment())
        {
            // Allow localhost and RFC 1918 private LAN IP origins (10.x, 172.16-31.x, 192.168.x) in Development for mobile QR testing.
            p.SetIsOriginAllowed(origin =>
                allowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase)
                || (Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                    && (uri.Host == "localhost"
                        || uri.Host == "127.0.0.1"
                        || uri.Host.StartsWith("192.168.", StringComparison.Ordinal)
                        || uri.Host.StartsWith("10.", StringComparison.Ordinal)
                        || (System.Net.IPAddress.TryParse(uri.Host, out var ip)
                            && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                            && ip.GetAddressBytes() is [172, >= 16 and <= 31, _, _])
                        || uri.Host.EndsWith(".trycloudflare.com", StringComparison.OrdinalIgnoreCase))));
        }
        else
        {
            p.WithOrigins(allowedOrigins);
        }

        p.AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// Cấu hình JWT Bearer, kiểm tra kỹ loại token, blacklist, trạng thái khóa tài khoản và tokenVersion
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwtOptions.SecretKey) || jwtOptions.SecretKey.Length < 32)
{
    throw new InvalidOperationException("Jwt:SecretKey must be configured and at least 32 characters.");
}

var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.MapInboundClaims = false;
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };

        opt.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                // SignalR WebSocket handshake and SSE payment streams send the JWT access_token via query string.
                var accessToken = ctx.Request.Query["access_token"];
                var path = ctx.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) &&
                    (path.StartsWithSegments("/hubs")
                     || path.Value?.Contains("/payments/orders/", StringComparison.OrdinalIgnoreCase) == true))
                {
                    ctx.Token = accessToken;
                }
                return Task.CompletedTask;
            },
            OnTokenValidated = async ctx =>
            {
                var tokenType = ctx.Principal?.FindFirst(SecurityConstants.ClaimTokenType)?.Value;
                if (!string.Equals(tokenType, SecurityConstants.TokenTypeAccess, StringComparison.Ordinal))
                {
                    ctx.Fail("Invalid token type.");
                    return;
                }

                var jti = ctx.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                var userIdRaw = ctx.Principal?.FindFirst(SecurityConstants.ClaimUserId)?.Value;
                var verRaw = ctx.Principal?.FindFirst(SecurityConstants.ClaimTokenVersion)?.Value;

                if (string.IsNullOrWhiteSpace(jti) || !long.TryParse(userIdRaw, out var userId) || !long.TryParse(verRaw, out var tokenVersion))
                {
                    ctx.Fail("Malformed token claims.");
                    return;
                }

                var jwtSvc = ctx.HttpContext.RequestServices.GetRequiredService<IJwtTokenService>();
                if (await jwtSvc.IsAccessTokenBlacklistedAsync(jti, ctx.HttpContext.RequestAborted))
                {
                    ctx.Fail("Token has been revoked.");
                    return;
                }

                var db = ctx.HttpContext.RequestServices.GetRequiredService<TechoraDbContext>();
                var userState = await db.Users
                    .AsNoTracking()
                    .Where(u => u.UserId == userId)
                    .Select(u => new { u.Status, u.TokenVersion })
                    .FirstOrDefaultAsync(ctx.HttpContext.RequestAborted);

                if (userState is null || userState.Status == UserStatus.LOCKED || userState.TokenVersion != tokenVersion)
                {
                    ctx.Fail("Session invalidated.");
                }
            },
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                var payload = ApiResponse<object>.Fail(401, "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.", "UNAUTHENTICATED");
                await ctx.Response.WriteAsync(JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            },
            OnForbidden = async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                var payload = ApiResponse<object>.Fail(403, "Bạn không có quyền truy cập tài nguyên này.", "FORBIDDEN");
                await ctx.Response.WriteAsync(JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            }
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("TechoraCors");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(ApiResponse<object>.Ok("TECHORA .NET API is healthy", new { status = "UP" })));
app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");

await DatabaseInitializer.InitializeAsync(app.Services, app.Environment);

app.Run();

public partial class Program;
