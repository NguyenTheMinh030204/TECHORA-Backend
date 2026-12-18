using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Techora.Api.Data;
using Techora.Identity.Entities;
using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Ordering.Entities;
using Techora.Portal.Entities;
using Techora.Catalog.DTOs;
using Techora.Ordering.DTOs;
using Techora.Identity.DTOs;
using Techora.Shared.Contracts;

namespace Techora.Tests;

public sealed class QrPaymentScanFlowTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private static async Task<HttpClient> CreateClientAsync(
        TechoraApiFactory factory, string email, string phone, UserRole role)
    {
        await factory.SeedUserAsync(email, phone, "Techora@123", role);
        var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginInitiateRequest(email, "Techora@123"));
        var body = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Data!.AccessToken);
        return client;
    }

    [Fact]
    public async Task QrScanToUnlock_AndMobileConfirm_IsSigned_AndIdempotent()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateClientAsync(factory, "admin-qr@techora.vn", "0903000001", UserRole.ADMIN);
        var customerClient = await CreateClientAsync(factory, "cust-qr@techora.vn", "0903000002", UserRole.CUSTOMER);
        var phoneClient = factory.CreateClient(); // Unauthenticated mobile browser scanning QR

        var suffix = Guid.NewGuid().ToString("N")[..6];
        var catResp = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/categories",
            new CategoryPayloadRequest(null, $"QrCat-{suffix}", $"qrcat-{suffix}", null, true, null));
        var cat = (await catResp.Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;

        var brandResp = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/brands",
            new BrandPayloadRequest($"QrBrand-{suffix}", $"qrbrand-{suffix}", null, null, null, true, [cat.CategoryId]));
        var brand = (await brandResp.Content.ReadFromJsonAsync<ApiResponse<BrandItemDto>>(JsonOpts))!.Data!;

        var prodResp = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/products",
            new CreateAdminProductRequest(
                cat.CategoryId,
                brand.BrandId,
                $"Techora QR Phone {suffix}",
                "Ultra",
                "12 months",
                "ACTIVE",
                [new CreateProductImageRequest("https://cdn.techora.vn/qr.jpg", true, 0, null, null)],
                [],
                [new CreateProductVariantRequest($"SKU-QR-{suffix}", "Titan", 12, 256, "5G", null, 21_000_000m, 19_990_000m, 21_000_000m, 5, 1, null)]));
        var prod = (await prodResp.Content.ReadFromJsonAsync<ApiResponse<ProductDto>>(JsonOpts))!.Data!;

        var orderResp = await customerClient.PostAsJsonAsync(
            "/api/v1/orders",
            new CreateOrderRequest(
                RecipientName: "Tran Thi B",
                RecipientPhone: "0988777666",
                ShippingAddress: "456 Le Loi, Q1, TP.HCM",
                PaymentMethod: "BANK_TRANSFER",
                ShippingMethod: "standard",
                ShippingFee: 0m,
                Items: [new OrderItemRequest(prod.Variants[0].VariantId, 1)]));
        Assert.Equal(HttpStatusCode.Created, orderResp.StatusCode);
        var order = (await orderResp.Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts))!.Data!;

        // 1. Create intent -> signed QrToken, QrScanned = false
        var intentResp = await customerClient.PostAsJsonAsync(
            "/api/v1/payments/create-intent",
            new CreatePaymentIntentRequest(order.OrderId, "BANK_TRANSFER"));
        Assert.Equal(HttpStatusCode.OK, intentResp.StatusCode);
        var intent = (await intentResp.Content.ReadFromJsonAsync<ApiResponse<PaymentIntentResponseDto>>(JsonOpts))!.Data!;
        Assert.False(string.IsNullOrWhiteSpace(intent.QrToken));
        Assert.False(intent.QrScanned);

        // 2. Tampered QR token -> 400 BadRequest
        var badScanResp = await phoneClient.GetAsync($"/api/v1/payments/qr/{intent.QrToken}tampered");
        Assert.Equal(HttpStatusCode.BadRequest, badScanResp.StatusCode);

        // 3. Phone scans valid QR token -> QrScanned = true
        var scanResp = await phoneClient.GetAsync($"/api/v1/payments/qr/{Uri.EscapeDataString(intent.QrToken!)}");
        Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);
        var scanBody = await scanResp.Content.ReadFromJsonAsync<ApiResponse<QrPaymentSessionDto>>(JsonOpts);
        Assert.True(scanBody!.Data!.QrScanned);
        Assert.Equal(order.OrderCode, scanBody.Data.OrderCode);

        // 4. Subsequent desktop reload remembers QrScanned = true
        var intentAfterScanResp = await customerClient.PostAsJsonAsync(
            "/api/v1/payments/create-intent",
            new CreatePaymentIntentRequest(order.OrderId, "BANK_TRANSFER"));
        var intentAfterScan = (await intentAfterScanResp.Content.ReadFromJsonAsync<ApiResponse<PaymentIntentResponseDto>>(JsonOpts))!.Data!;
        Assert.True(intentAfterScan.QrScanned);

        // 5. Confirm payment on phone -> PAID + WAITING_CONFIRMATION
        var confirmResp = await phoneClient.PostAsync($"/api/v1/payments/qr/{Uri.EscapeDataString(intent.QrToken!)}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
        var confirmBody = await confirmResp.Content.ReadFromJsonAsync<ApiResponse<SimulateCallbackResponseDto>>(JsonOpts);
        Assert.Equal("PAID", confirmBody!.Data!.PaymentStatus);
        Assert.Equal("WAITING_CONFIRMATION", confirmBody.Data.OrderStatus);

        // 6. Replay confirm a 2nd time -> idempotent (still 1 Outbox event)
        var replayConfirmResp = await phoneClient.PostAsync($"/api/v1/payments/qr/{Uri.EscapeDataString(intent.QrToken!)}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, replayConfirmResp.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TechoraDbContext>();
        var outboxCount = await db.OutboxEvents.CountAsync(e => e.EventType == "PAYMENT_SUCCEEDED");
        Assert.Equal(1, outboxCount);
    }
}
