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
using Techora.Catalog.Entities;
using Techora.Identity.DTOs;
using Techora.Identity.Entities;
using Techora.Ordering.DTOs;
using Techora.Shared.Caching;
using Techora.Shared.Contracts;

namespace Techora.Tests;

public sealed class RateLimitedTechoraApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"TechoraRateLimitDb_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:SecretKey", "TECHORA_TEST_ONLY_SIGNING_KEY_MIN_64_CHARACTERS_FOR_INTEGRATION_TESTS!");
        builder.ConfigureAppConfiguration((_, cfg) =>
        {
            cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"] = "TECHORA_TEST_ONLY_SIGNING_KEY_MIN_64_CHARACTERS_FOR_INTEGRATION_TESTS!",
                ["RateLimiting:Enabled"] = "true",
                ["RateLimiting:AuthPermitLimit"] = "3",
                ["RateLimiting:AuthWindowSeconds"] = "60",
                ["RateLimiting:CheckoutPermitLimit"] = "10",
                ["RateLimiting:CheckoutWindowSeconds"] = "60",
                ["RateLimiting:PublicPermitLimit"] = "100",
                ["RateLimiting:PublicWindowSeconds"] = "60"
            });
        });
        builder.ConfigureServices(services =>
        {
            services.AddDbContext<TechoraDbContext>(opt => opt.UseInMemoryDatabase(_dbName));
        });
    }
}

public sealed class Phase7RateLimitingAndResilienceTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task AuthStrictRateLimiter_Returns429WithRetryAfter_WhenLimitExceeded()
    {
        using var factory = new RateLimitedTechoraApiFactory();
        var client = factory.CreateClient();

        HttpResponseMessage? lastResp = null;
        for (var i = 0; i < 4; i++)
        {
            lastResp = await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new LoginInitiateRequest("missing@techora.vn", "WrongPass@123"));

            if (i < 3)
            {
                Assert.NotEqual(HttpStatusCode.TooManyRequests, lastResp.StatusCode);
            }
        }

        Assert.NotNull(lastResp);
        Assert.Equal(HttpStatusCode.TooManyRequests, lastResp!.StatusCode);
        Assert.True(lastResp.Headers.Contains("Retry-After"));

        var body = await lastResp.Content.ReadFromJsonAsync<ApiResponse<object>>(JsonOpts);
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal(429, body.StatusCode);
        Assert.Equal("ERR_RATE_LIMIT_EXCEEDED", body.Error);
    }

    [Fact]
    public async Task FluentValidationFilter_ReturnsStandard400_OnUnsupportedPaymentMethod()
    {
        using var factory = new TechoraApiFactory();
        await factory.SeedUserAsync("val@techora.vn", "0911000001", "Pass@123", UserRole.CUSTOMER);
        var client = factory.CreateClient();

        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginInitiateRequest("val@techora.vn", "Pass@123"));
        var loginBody = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody!.Data!.AccessToken);

        var resp = await client.PostAsJsonAsync("/api/v1/orders", new CreateOrderRequest(
            RecipientName: "Khach Hang",
            RecipientPhone: "0911000001",
            ShippingAddress: "123 Nguyen Hue, HCM",
            PaymentMethod: "INVALID_METHOD",
            Items: [new OrderItemRequest(1, 1)]));

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var err = await resp.Content.ReadFromJsonAsync<ApiResponse<object>>(JsonOpts);
        Assert.NotNull(err);
        Assert.Equal("VALIDATION_ERROR", err!.Error);
    }

    [Fact]
    public async Task CreateOrder_IdempotencyLock_Returns409WhenInFlight_AndReturnsSameOrderAfterCommit()
    {
        using var factory = new TechoraApiFactory();
        var user = await factory.SeedUserAsync("idem@techora.vn", "0911000002", "Pass@123", UserRole.CUSTOMER);

        long variantId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TechoraDbContext>();
            var cat = new CategoryEntity { Name = "Phone", Slug = "phone-idem", IsVisible = true };
            var brand = new BrandEntity { Name = "Apple", Slug = "apple-idem", IsVisible = true };
            db.Categories.Add(cat);
            db.Brands.Add(brand);
            await db.SaveChangesAsync();

            var product = new ProductEntity
            {
                CategoryId = cat.CategoryId,
                BrandId = brand.BrandId,
                Name = "iPhone 16 Test",
                Status = "ACTIVE"
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            var variant = new ProductVariantEntity
            {
                ProductId = product.ProductId,
                Sku = "IP16-IDEM-01",
                ListPrice = 20_000_000m,
                SalePrice = 19_000_000m,
                IsActive = true
            };
            db.ProductVariants.Add(variant);
            await db.SaveChangesAsync();

            db.Inventories.Add(new InventoryEntity { VariantId = variant.VariantId, OnHandQty = 5, ReservedQty = 0 });
            await db.SaveChangesAsync();
            variantId = variant.VariantId;
        }

        var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginInitiateRequest("idem@techora.vn", "Pass@123"));
        var loginBody = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody!.Data!.AccessToken);

        const string idemKey = "checkout-idem-lock-001";
        var cache = factory.Services.GetRequiredService<ICacheStore>();
        var lockKey = $"idem:order:{user.UserId}:{idemKey}";

        // Simulate an in-flight request holding the distributed lock.
        Assert.True(await cache.TryAcquireLockAsync(lockKey, "in-flight-owner", TimeSpan.FromSeconds(30)));

        var orderReq = new CreateOrderRequest(
            RecipientName: "Nguyen Idem",
            RecipientPhone: "0911000002",
            ShippingAddress: "123 Le Loi, HCM",
            PaymentMethod: "COD",
            BuyNow: true,
            Items: [new OrderItemRequest(variantId, 1)]);

        using (var conflictReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders")
        {
            Content = JsonContent.Create(orderReq)
        })
        {
            conflictReq.Headers.Add("Idempotency-Key", idemKey);
            var conflictResp = await client.SendAsync(conflictReq);
            Assert.Equal(HttpStatusCode.Conflict, conflictResp.StatusCode);
            var conflictBody = await conflictResp.Content.ReadFromJsonAsync<ApiResponse<object>>(JsonOpts);
            Assert.Equal("ERR_IDEMPOTENCY_IN_PROGRESS", conflictBody!.Error);
        }

        // Release the lock; first real request creates the order, second returns the exact same order.
        await cache.ReleaseLockAsync(lockKey, "in-flight-owner");

        string? firstOrderCode;
        using (var req1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders") { Content = JsonContent.Create(orderReq) })
        {
            req1.Headers.Add("Idempotency-Key", idemKey);
            var resp1 = await client.SendAsync(req1);
            Assert.Equal(HttpStatusCode.Created, resp1.StatusCode);
            var body1 = await resp1.Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts);
            firstOrderCode = body1!.Data!.OrderCode;
        }

        using (var req2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders") { Content = JsonContent.Create(orderReq) })
        {
            req2.Headers.Add("Idempotency-Key", idemKey);
            var resp2 = await client.SendAsync(req2);
            Assert.Equal(HttpStatusCode.Created, resp2.StatusCode);
            var body2 = await resp2.Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts);
            Assert.Equal(firstOrderCode, body2!.Data!.OrderCode);
        }
    }
}
