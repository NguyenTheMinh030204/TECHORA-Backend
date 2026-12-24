using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Techora.Catalog.DTOs;
using Techora.Commerce.DTOs;
using Techora.Identity.DTOs;
using Techora.Identity.Entities;
using Techora.Ordering.DTOs;
using Techora.Shared.Contracts;

namespace Techora.Tests;

public sealed class Phase9ImeiTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private static async Task<HttpClient> CreateAuthenticatedClientAsync(
        TechoraApiFactory factory, string email, string phone, UserRole role)
    {
        await factory.SeedUserAsync(email, phone, "Techora@123", role);
        var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync(
            "/api/v1/auth/login", new LoginInitiateRequest(email, "Techora@123"));
        var body = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Data!.AccessToken);
        return client;
    }

    [Fact]
    public async Task Imei_FullLifecycle_Create_Import_PackExport_Warranty_Return_Works()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.imei@techora.vn", "0961111111", UserRole.ADMIN);
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.imei@techora.vn", "0962222222", UserRole.STAFF);
        var custClient = await CreateAuthenticatedClientAsync(factory, "cust.imei@techora.vn", "0963333333", UserRole.CUSTOMER);
        var publicClient = factory.CreateClient();

        // 1. Tạo danh mục, thương hiệu và sản phẩm bật TrackImei = true với tồn đầu kỳ 2 máy
        var cat = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/categories",
            new CategoryPayloadRequest(null, "Điện thoại IMEI", "dien-thoai-imei", null, true, null)))
            .Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;

        var brand = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/brands",
            new BrandPayloadRequest("Apple IMEI", "apple-imei", null, null, null, true, [cat.CategoryId])))
            .Content.ReadFromJsonAsync<ApiResponse<BrandItemDto>>(JsonOpts))!.Data!;

        var prod = (await (await staffClient.PostAsJsonAsync("/api/v1/admin/products",
            new CreateAdminProductRequest(
                cat.CategoryId, brand.BrandId, "iPhone 16 Pro IMEI", null, "Bảo hành 12 tháng", "ACTIVE",
                null, null,
                [new CreateProductVariantRequest("IP16P-IMEI-256", "Titan", 8, 256, null, null, 28990000m, 27990000m, 28990000m, 2, 1)],
                TrackImei: true)))
            .Content.ReadFromJsonAsync<ApiResponse<ProductDto>>(JsonOpts))!.Data!;

        Assert.True(prod.TrackImei);
        var variantId = prod.Variants[0].VariantId;

        var availResp = await (await staffClient.GetAsync($"/api/v1/admin/imeis/variant/{variantId}/available"))
            .Content.ReadFromJsonAsync<ApiResponse<List<string>>>(JsonOpts);
        Assert.Equal(2, availResp!.Data!.Count);
        Assert.All(availResp.Data!, code => Assert.Equal(15, code.Length));

        // 2. Nhập kho thêm 1 máy bằng cơ chế tự sinh IMEI Luhn
        var importResp = await staffClient.PostAsJsonAsync("/api/v1/admin/imeis/import",
            new ImportImeisRequest(variantId, 1, AutoGenerate: true, WarrantyMonths: 12, Reason: "Nhập lô bổ sung"));
        Assert.Equal(HttpStatusCode.OK, importResp.StatusCode);
        var imported = (await importResp.Content.ReadFromJsonAsync<ApiResponse<ImportImeisResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal(3, imported.QtyAfter);
        var chosenImei = imported.ImeiCodes[0];

        // 3. Khách đặt đơn 1 máy -> xác nhận -> bắt buộc phải quét IMEI khi pack-export
        var orderResp = await custClient.PostAsJsonAsync("/api/v1/orders",
            new CreateOrderRequest(
                "Khách IMEI", "0963333333", "100 Hai Bà Trưng, Q1",
                PaymentMethod: "COD", ShippingMethod: "standard", ShippingFee: 0m, BuyNow: true,
                Items: [new OrderItemRequest(variantId, 1)]));
        Assert.Equal(HttpStatusCode.Created, orderResp.StatusCode);
        var createdOrder = (await orderResp.Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts))!.Data!;

        var confirmed = (await (await staffClient.PostAsJsonAsync(
            $"/api/v1/admin/orders/{createdOrder.OrderId}/confirm",
            new ConfirmOrderRequest("GHN", "Duyệt đơn IMEI")))
            .Content.ReadFromJsonAsync<ApiResponse<ConfirmOrderResponseDto>>(JsonOpts))!.Data!;

        var packWithoutImei = await staffClient.PostAsJsonAsync(
            $"/api/v1/admin/orders/{createdOrder.OrderId}/pack-export",
            new PackExportOrderRequest("Thiếu IMEI"));
        Assert.Equal(HttpStatusCode.BadRequest, packWithoutImei.StatusCode);

        var packWithImei = await staffClient.PostAsJsonAsync(
            $"/api/v1/admin/orders/{createdOrder.OrderId}/pack-export",
            new PackExportOrderRequest("Đã quét IMEI", [new PackExportItemImeiRequest(variantId, [chosenImei])]));
        Assert.Equal(HttpStatusCode.OK, packWithImei.StatusCode);

        var detailResp = await (await custClient.GetAsync($"/api/v1/orders/{createdOrder.OrderId}"))
            .Content.ReadFromJsonAsync<ApiResponse<OrderDetailResponseDto>>(JsonOpts);
        Assert.NotNull(detailResp!.Data!.Items[0].ImeiCodes);
        Assert.Contains(chosenImei, detailResp.Data.Items[0].ImeiCodes!);

        // 4. Giao hàng thành công -> kích hoạt bảo hành & tra cứu public
        Assert.Equal(HttpStatusCode.OK, (await staffClient.PutAsJsonAsync(
            $"/api/v1/admin/shipments/{confirmed.ShipmentId}/status",
            new ShipmentStatusUpdateRequest("IN_TRANSIT", "Đang giao"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staffClient.PutAsJsonAsync(
            $"/api/v1/admin/shipments/{confirmed.ShipmentId}/status",
            new ShipmentStatusUpdateRequest("DELIVERED", "Đã giao", CodCollected: true))).StatusCode);

        var warranty = (await (await publicClient.GetAsync($"/api/v1/imeis/warranty/{chosenImei}"))
            .Content.ReadFromJsonAsync<ApiResponse<PublicWarrantyLookupDto>>(JsonOpts))!.Data!;
        Assert.Equal("SOLD", warranty.Status);
        Assert.True(warranty.IsWarrantyActive);
        Assert.NotNull(warranty.WarrantyExpiresAt);

        // 5. Đổi trả nguyên vẹn -> IMEI quay lại IN_STOCK & có đầy đủ lịch sử
        var ret = (await (await custClient.PostAsJsonAsync("/api/v1/returns",
            new CreateReturnRequest(createdOrder.OrderId, "Khách đổi sang màu khác còn nguyên seal", ["https://cdn.techora.vn/box.jpg"],
                BankInfo: new BankInfoRequest("VCB", "0123456789", "KHACH IMEI"))))
            .Content.ReadFromJsonAsync<ApiResponse<CreateReturnResponseDto>>(JsonOpts))!.Data!;

        var inspectResp = await staffClient.PutAsJsonAsync(
            $"/api/v1/admin/returns/{ret.ReturnId}/inspect",
            new InspectReturnRequest("APPROVED", "Máy nguyên seal, nhập lại kho", 27990000m));
        Assert.Equal(HttpStatusCode.OK, inspectResp.StatusCode);

        var availAfterReturn = await (await staffClient.GetAsync($"/api/v1/admin/imeis/variant/{variantId}/available"))
            .Content.ReadFromJsonAsync<ApiResponse<List<string>>>(JsonOpts);
        Assert.Contains(chosenImei, availAfterReturn!.Data!);

        var history = (await (await staffClient.GetAsync($"/api/v1/admin/imeis/{chosenImei}/history"))
            .Content.ReadFromJsonAsync<ApiResponse<List<ImeiHistoryItemDto>>>(JsonOpts))!.Data!;
        Assert.Contains(history, h => h.Action == "IMPORT");
        Assert.Contains(history, h => h.Action == "SOLD");
        Assert.Contains(history, h => h.Action == "WARRANTY_ACTIVE");
        Assert.Contains(history, h => h.Action == "RETURN_RESTOCK");

        // 6. Tạo sản phẩm mới với WarrantyPolicy 24 tháng -> IMEI tự sinh có WarrantyMonths = 24
        var create24Res = await staffClient.PostAsJsonAsync("/api/v1/admin/products", new
        {
            name = "Máy Test Bảo Hành 24 Tháng",
            slug = $"may-test-bh-24-{Guid.NewGuid():N}",
            categoryId = 1,
            brandId = 1,
            warrantyPolicy = "Bảo hành chính hãng 24 tháng",
            trackImei = true,
            variants = new[]
            {
                new
                {
                    sku = $"SKU-BH24-{Guid.NewGuid().ToString("N")[..8]}",
                    color = "Đen",
                    romGb = 256,
                    price = 15000000m,
                    initialOnHandQty = 1,
                    autoGenerateImei = true
                }
            }
        });
        Assert.Equal(HttpStatusCode.Created, create24Res.StatusCode);
        var createdProd = await create24Res.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var createdVariantId = createdProd.GetProperty("data").GetProperty("variants")[0].GetProperty("variantId").GetInt64();
        var avail24 = await (await staffClient.GetAsync($"/api/v1/admin/imeis/variant/{createdVariantId}/available"))
            .Content.ReadFromJsonAsync<ApiResponse<List<string>>>(JsonOpts);
        Assert.NotEmpty(avail24!.Data!);
        var lookup24 = (await (await publicClient.GetAsync($"/api/v1/imeis/warranty/{avail24.Data![0]}"))
            .Content.ReadFromJsonAsync<ApiResponse<PublicWarrantyLookupDto>>(JsonOpts))!.Data!;
        Assert.Equal(24, lookup24.WarrantyMonths);
    }
}
