using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Techora.Identity.Entities;
using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Ordering.Entities;
using Techora.Portal.Entities;
using Techora.Identity.DTOs;
using Techora.Shared.Contracts;

namespace Techora.Tests;

public sealed class Phase6ParityAndCutoverTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task HealthEndpoint_And_NormalizedApiV1Routes_WorkWithRefreshCookie()
    {
        using var factory = new TechoraApiFactory();
        await factory.SeedUserAsync("cutover@techora.vn", "0991111111", "Techora@123", UserRole.CUSTOMER);

        var client = factory.CreateClient();

        // 1. Kiểm tra health check
        var healthResp = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);
        var healthJson = await healthResp.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"UP\"", healthJson);

        // 2. Đăng nhập qua route chuẩn /api/v1/auth/login (không dùng prefix cũ /nextgen/api/v1)
        var loginResp = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginInitiateRequest("cutover@techora.vn", "Techora@123"));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var loginBody = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        Assert.NotNull(loginBody?.Data?.AccessToken);

        // Refresh cookie phải đặt Path=/ để cả /api/v1/auth lẫn /nextgen/api/v1/auth đều nhận được
        Assert.True(loginResp.Headers.TryGetValues("Set-Cookie", out var cookies));
        var refreshCookie = cookies.First(c => c.StartsWith("nextgen_refresh_token=", StringComparison.Ordinal));
        Assert.Contains("path=/", refreshCookie, StringComparison.OrdinalIgnoreCase);

        // 3. Kiểm tra /api/v1/auth/refresh-token hoạt động bình thường với cookie vừa nhận
        using var refreshReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh-token");
        refreshReq.Headers.Add("Cookie", refreshCookie.Split(';')[0]);
        refreshReq.Content = JsonContent.Create(new { });
        var refreshResp = await client.SendAsync(refreshReq);
        Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
    }

    [Fact]
    public async Task DualRouteParity_AllPublicAndAuthenticatedEndpoints_MatchAcrossPrefixes()
    {
        using var factory = new TechoraApiFactory();
        await factory.SeedUserAsync("admin.p6@techora.vn", "0992222222", "Techora@123", UserRole.ADMIN);

        var client = factory.CreateClient();
        var login = await (await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginInitiateRequest("admin.p6@techora.vn", "Techora@123")))
            .Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Data!.AccessToken);

        string[] paths =
        [
            "categories",
            "brands",
            "products",
            "banners",
            "faqs",
            "promotions/active",
            "vouchers/valid",
            "cart",
            "wishlists",
            "orders/my-orders",
            "returns/my-returns",
            "notifications/unread-count",
            "support-tickets",
            "admin/users",
            "admin/inventories",
            "admin/promotions",
            "admin/vouchers",
            "admin/orders",
            "admin/payments/summary",
            "admin/shipments/summary",
            "admin/returns",
            "admin/support-tickets",
            "admin/audit-logs",
            "admin/reports/revenue-analytics"
        ];

        foreach (var path in paths)
        {
            var r1 = await client.GetAsync($"/api/v1/{path}");
            var r2 = await client.GetAsync($"/nextgen/api/v1/{path}");
            Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
            Assert.Equal(r1.StatusCode, r2.StatusCode);
        }
    }

    [Fact]
    public async Task RbacMatrix_Enforces401And403_AcrossAllProtectedModules()
    {
        using var factory = new TechoraApiFactory();
        await factory.SeedUserAsync("cust.rbac@techora.vn", "0993333333", "Techora@123", UserRole.CUSTOMER);
        await factory.SeedUserAsync("staff.rbac@techora.vn", "0994444444", "Techora@123", UserRole.STAFF);

        var anonClient = factory.CreateClient();
        var custClient = factory.CreateClient();
        var staffClient = factory.CreateClient();

        var custLogin = await (await custClient.PostAsJsonAsync(
            "/api/v1/auth/login", new LoginInitiateRequest("cust.rbac@techora.vn", "Techora@123")))
            .Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        custClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", custLogin!.Data!.AccessToken);

        var staffLogin = await (await staffClient.PostAsJsonAsync(
            "/api/v1/auth/login", new LoginInitiateRequest("staff.rbac@techora.vn", "Techora@123")))
            .Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        staffClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", staffLogin!.Data!.AccessToken);

        // Chưa đăng nhập -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/v1/cart")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/v1/admin/orders")).StatusCode);

        // Customer gọi vào endpoint của Staff/Admin -> 403
        string[] staffOrAdminPaths =
        [
            "/api/v1/admin/inventories",
            "/api/v1/admin/orders",
            "/api/v1/admin/payments",
            "/api/v1/admin/shipments",
            "/api/v1/admin/returns",
            "/api/v1/admin/support-tickets",
            "/api/v1/admin/events/stream"
        ];
        foreach (var path in staffOrAdminPaths)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await custClient.GetAsync(path)).StatusCode);
        }

        // Staff gọi vào endpoint chỉ dành cho Admin -> 403
        string[] adminOnlyPaths =
        [
            "/api/v1/admin/promotions",
            "/api/v1/admin/vouchers",
            "/api/v1/admin/audit-logs",
            "/api/v1/admin/reports/revenue-analytics"
        ];
        foreach (var path in adminOnlyPaths)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync(path)).StatusCode);
        }
    }
}
