using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Techora.Api.Data;
using Techora.Identity.Entities;
using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Ordering.Entities;
using Techora.Portal.Entities;
using Techora.Identity.DTOs;
using Techora.Shared.Contracts;

namespace Techora.Tests;

public sealed class TechoraApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"TechoraTestDb_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:SecretKey", "TECHORA_TEST_ONLY_SIGNING_KEY_MIN_64_CHARACTERS_FOR_INTEGRATION_TESTS!");
        builder.ConfigureAppConfiguration((_, cfg) =>
        {
            cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:Enabled"] = "false",
                ["Jwt:SecretKey"] = "TECHORA_TEST_ONLY_SIGNING_KEY_MIN_64_CHARACTERS_FOR_INTEGRATION_TESTS!",
                ["Minio:AccessKey"] = "test-minio-access",
                ["Minio:SecretKey"] = "test-minio-secret"
            });
        });
        builder.ConfigureServices(services =>
        {
            services.AddDbContext<TechoraDbContext>(opt => opt.UseInMemoryDatabase(_dbName));
        });
    }

    public async Task<UserEntity> SeedUserAsync(string email, string phone, string password, UserRole role = UserRole.CUSTOMER, UserStatus status = UserStatus.ACTIVE, string? lockReason = null)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TechoraDbContext>();
        var user = new UserEntity
        {
            FullName = $"Test {role}",
            Email = email,
            Phone = phone,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = role,
            Status = status,
            LockReason = lockReason,
            TokenVersion = 0
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }
}

public sealed class Phase1AuthAndUsersTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task HealthEndpoint_ReturnsOk()
    {
        using var factory = new TechoraApiFactory();
        var client = factory.CreateClient();

        var resp = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task Login_RefreshRotation_ReplayProtection_And_LogoutBlacklist_WorkEndToEnd()
    {
        using var factory = new TechoraApiFactory();
        await factory.SeedUserAsync("customer@techora.vn", "0901234567", "Techora@123");
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        // 1. Đăng nhập bằng tài khoản hợp lệ
        var loginResp = await client.PostAsJsonAsync("/nextgen/api/v1/auth/login-initiate",
            new LoginInitiateRequest("customer@techora.vn", "Techora@123"));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

        var loginBody = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        Assert.NotNull(loginBody?.Data?.AccessToken);
        Assert.False(loginBody!.Data!.OtpRequired);
        Assert.True(loginResp.Headers.TryGetValues("Set-Cookie", out var cookies));
        var refreshCookie = cookies!.First(c => c.StartsWith("nextgen_refresh_token=", StringComparison.Ordinal));
        var rawRefreshToken = refreshCookie.Split(';', 2)[0]["nextgen_refresh_token=".Length..];

        // 2. Gọi /auth/me kèm Bearer token
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody.Data.AccessToken);
        var meResp = await client.GetAsync("/nextgen/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);

        // 3. Xoay vòng refresh token
        var refreshResp = await client.PostAsJsonAsync("/nextgen/api/v1/auth/refresh-token", new RefreshTokenRequest(rawRefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
        var refreshBody = await refreshResp.Content.ReadFromJsonAsync<ApiResponse<RefreshTokenResponse>>(JsonOpts);
        Assert.NotNull(refreshBody?.Data?.AccessToken);

        // 4. Đăng xuất sẽ đưa access token hiện tại vào blacklist
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", refreshBody!.Data!.AccessToken);
        var logoutResp = await client.PostAsJsonAsync("/nextgen/api/v1/auth/logout", new RefreshTokenRequest(null));
        Assert.Equal(HttpStatusCode.OK, logoutResp.StatusCode);

        var meAfterLogout = await client.GetAsync("/nextgen/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfterLogout.StatusCode);

        // 5. Dùng lại refresh token đã xoay vòng phải bị chặn 401
        var replayResp = await client.PostAsJsonAsync("/nextgen/api/v1/auth/refresh-token", new RefreshTokenRequest(rawRefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, replayResp.StatusCode);
    }

    [Fact]
    public async Task AddressOwnership_PreventsIdorBetweenCustomers()
    {
        using var factory = new TechoraApiFactory();
        await factory.SeedUserAsync("alice@techora.vn", "0911111111", "Techora@123");
        await factory.SeedUserAsync("bob@techora.vn", "0922222222", "Techora@123");

        var aliceClient = factory.CreateClient();
        var aliceLogin = await (await aliceClient.PostAsJsonAsync("/nextgen/api/v1/auth/login",
            new LoginInitiateRequest("alice@techora.vn", "Techora@123"))).Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        aliceClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", aliceLogin!.Data!.AccessToken);

        var createResp = await aliceClient.PostAsJsonAsync("/nextgen/api/v1/users/addresses",
            new UserAddressRequest("Alice", "0911111111", "01", "Hà Nội", "001", "Phường Hoàn Kiếm", "12 Hàng Bài", null, true, null, null, null));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<ApiResponse<UserAddressDto>>(JsonOpts);
        var addressId = created!.Data!.AddressId;

        var bobClient = factory.CreateClient();
        var bobLogin = await (await bobClient.PostAsJsonAsync("/nextgen/api/v1/auth/login",
            new LoginInitiateRequest("bob@techora.vn", "Techora@123"))).Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        bobClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bobLogin!.Data!.AccessToken);

        // Bob không được phép xóa địa chỉ của Alice
        var bobDeleteResp = await bobClient.DeleteAsync($"/nextgen/api/v1/users/addresses/{addressId}");
        Assert.Equal(HttpStatusCode.NotFound, bobDeleteResp.StatusCode);
    }

    [Fact]
    public async Task AdminUsersRbac_BlocksCustomer_And_LockImmediatelyRevokesToken()
    {
        using var factory = new TechoraApiFactory();
        var customer = await factory.SeedUserAsync("user1@techora.vn", "0933333333", "Techora@123", UserRole.CUSTOMER);
        await factory.SeedUserAsync("admin@techora.vn", "0944444444", "Techora@123", UserRole.ADMIN);

        var custClient = factory.CreateClient();
        var custLogin = await (await custClient.PostAsJsonAsync("/nextgen/api/v1/auth/login",
            new LoginInitiateRequest("user1@techora.vn", "Techora@123"))).Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        custClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", custLogin!.Data!.AccessToken);

        // Customer gọi endpoint của admin -> 403 Forbidden
        var forbiddenResp = await custClient.GetAsync("/nextgen/api/v1/admin/users");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);

        // Admin khóa tài khoản customer -> JWT đang dùng của customer phải lỗi 401 ngay lập tức
        var adminClient = factory.CreateClient();
        var adminLogin = await (await adminClient.PostAsJsonAsync("/nextgen/api/v1/auth/login",
            new LoginInitiateRequest("admin@techora.vn", "Techora@123"))).Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminLogin!.Data!.AccessToken);

        var lockResp = await adminClient.PatchAsJsonAsync($"/nextgen/api/v1/admin/users/{customer.UserId}/status",
            new UpdateUserStatusRequest("LOCKED", "Vi phạm điều khoản"));
        Assert.Equal(HttpStatusCode.OK, lockResp.StatusCode);

        var custAfterLock = await custClient.GetAsync("/nextgen/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, custAfterLock.StatusCode);
    }
}
