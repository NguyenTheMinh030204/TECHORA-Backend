using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Techora.Api.Data;
using Techora.Identity.Entities;
using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Ordering.Entities;
using Techora.Portal.Entities;
using Techora.Catalog.DTOs;
using Techora.Commerce.DTOs;
using Techora.Commerce.Services;
using Techora.Identity.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;

namespace Techora.Tests;

public sealed class Phase3CommerceTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private static async Task<HttpClient> CreateAuthenticatedClientAsync(
        TechoraApiFactory factory, string email, string phone, UserRole role)
    {
        await factory.SeedUserAsync(email, phone, "Techora@123", role);
        var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync(
            "/nextgen/api/v1/auth/login",
            new LoginInitiateRequest(email, "Techora@123"));
        var body = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Data!.AccessToken);
        return client;
    }

    private static async Task<ProductDto> SeedProductAsync(
        HttpClient adminClient, string sku, decimal salePrice, int onHandQty, int minThreshold = 3)
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var catResp = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/categories",
            new CategoryPayloadRequest(null, $"Cat-{suffix}", $"cat-{suffix}", null, true, null));
        var cat = (await catResp.Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;

        var brandResp = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/brands",
            new BrandPayloadRequest($"Brand-{suffix}", $"brand-{suffix}", null, null, null, true, [cat.CategoryId]));
        var brand = (await brandResp.Content.ReadFromJsonAsync<ApiResponse<BrandItemDto>>(JsonOpts))!.Data!;

        var prodResp = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/products",
            new CreateAdminProductRequest(
                cat.CategoryId,
                brand.BrandId,
                $"Techora Phone {suffix}",
                "Flagship",
                "12 months",
                "ACTIVE",
                [new CreateProductImageRequest("https://cdn.techora.vn/p.jpg", true, 0, null, null)],
                [new CreateProductSpecRequest("CPU", "Chip", "A19 Pro", 0)],
                [new CreateProductVariantRequest(sku, "Titan", 12, 256, "5G", null, salePrice + 2000000m, salePrice, salePrice + 2000000m, onHandQty, minThreshold, null)]));

        Assert.Equal(HttpStatusCode.Created, prodResp.StatusCode);
        return (await prodResp.Content.ReadFromJsonAsync<ApiResponse<ProductDto>>(JsonOpts))!.Data!;
    }

    [Fact]
    public async Task Cart_And_Wishlist_FullLifecycle_With_FlashSalePricing_Works()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.c3@techora.vn", "0961111111", UserRole.ADMIN);
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.c3@techora.vn", "0962222222", UserRole.CUSTOMER);

        var product = await SeedProductAsync(adminClient, "SKU-CART-01", 20000000m, onHandQty: 5);
        var variantId = product.Variants[0].VariantId;

        // 1. Tạo Flash Sale đang chạy cho biến thể này -> giỏ hàng phải tự ăn giá khuyến mãi
        var now = DateTime.UtcNow;
        var promoResp = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/promotions",
            new CreatePromotionRequest(
                "Flash Sale Cuối Tuần",
                "Giảm sốc",
                now.AddMinutes(-1).ToString("O"),
                now.AddHours(6).ToString("O"),
                "ACTIVE",
                [new PromotionVariantItemRequest(variantId, 18000000m)]));
        Assert.Equal(HttpStatusCode.Created, promoResp.StatusCode);

        // 2. Thêm 2 sản phẩm vào giỏ hàng
        var addResp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/cart/items", new CartItemAddRequest(variantId, 2));
        Assert.Equal(HttpStatusCode.Created, addResp.StatusCode);
        var added = (await addResp.Content.ReadFromJsonAsync<ApiResponse<CartItemAddResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal(2, added.Quantity);
        Assert.Equal(2, added.TotalCartItems);

        // 3. Thêm vượt quá tồn kho phải báo lỗi 400 INSUFFICIENT_STOCK
        var overStockResp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/cart/items", new CartItemAddRequest(variantId, 4));
        Assert.Equal(HttpStatusCode.BadRequest, overStockResp.StatusCode);

        // 4. Lấy giỏ hàng để kiểm tra giá Flash Sale (18,000,000 * 2 = 36,000,000)
        var cartResp = await customerClient.GetAsync("/nextgen/api/v1/cart");
        Assert.Equal(HttpStatusCode.OK, cartResp.StatusCode);
        var cart = (await cartResp.Content.ReadFromJsonAsync<ApiResponse<CartResponseDto>>(JsonOpts))!.Data!;
        Assert.Single(cart.Items);
        Assert.True(cart.Items[0].IsFlashSale);
        Assert.Equal(18000000m, cart.Items[0].CurrentPrice);
        Assert.Equal(36000000m, cart.Subtotal);

        // 5. Cập nhật số lượng lên 3
        var updResp = await customerClient.PutAsJsonAsync(
            $"/nextgen/api/v1/cart/items/{added.CartItemId}",
            new CartItemUpdateRequest(3));
        Assert.Equal(HttpStatusCode.OK, updResp.StatusCode);
        var updated = (await updResp.Content.ReadFromJsonAsync<ApiResponse<CartItemUpdateResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal(3, updated.Quantity);
        Assert.Equal(54000000m, updated.NewSubtotal);

        // 6. Đồng bộ giỏ hàng khách vãng lai gồm 1 biến thể hợp lệ và 1 biến thể không tồn tại
        var syncResp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/cart/sync", new
        {
            items = new object[]
            {
                new { variantId, quantity = 4 },
                new { variantId = 999999L, quantity = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, syncResp.StatusCode);
        var synced = (await syncResp.Content.ReadFromJsonAsync<ApiResponse<CartSyncResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal(1, synced.SyncedCount);
        Assert.Equal(4, synced.TotalItems);
        Assert.Single(synced.SkippedItems);

        // 7. Xóa từng món rồi dọn sạch giỏ hàng
        var delResp = await customerClient.DeleteAsync($"/nextgen/api/v1/cart/items/{added.CartItemId}");
        Assert.Equal(HttpStatusCode.OK, delResp.StatusCode);
        var clearResp = await customerClient.DeleteAsync("/nextgen/api/v1/cart/clear");
        Assert.Equal(HttpStatusCode.OK, clearResp.StatusCode);

        // 8. Bật/tắt yêu thích: thêm -> xem danh sách -> bỏ thích
        var toggleAdd = await customerClient.PostAsJsonAsync(
            "/nextgen/api/v1/wishlists/toggle",
            new WishlistToggleRequest(product.ProductId));
        Assert.Equal(HttpStatusCode.OK, toggleAdd.StatusCode);
        var toggleAddData = (await toggleAdd.Content.ReadFromJsonAsync<ApiResponse<WishlistToggleResponseDto>>(JsonOpts))!.Data!;
        Assert.True(toggleAddData.IsFavorite);

        var wlList = await (await customerClient.GetAsync("/nextgen/api/v1/wishlists?page=1&size=10"))
            .Content.ReadFromJsonAsync<ApiResponse<WishlistListResponseDto>>(JsonOpts);
        Assert.Equal(1, wlList!.Data!.Total);
        Assert.Single(wlList.Data.Items);

        var toggleRemove = await customerClient.PostAsJsonAsync(
            "/nextgen/api/v1/wishlists/toggle",
            new WishlistToggleRequest(product.ProductId));
        var toggleRemoveData = (await toggleRemove.Content.ReadFromJsonAsync<ApiResponse<WishlistToggleResponseDto>>(JsonOpts))!.Data!;
        Assert.False(toggleRemoveData.IsFavorite);
    }

    [Fact]
    public async Task AdminInventory_Adjustments_Ledger_LowStock_And_Rbac_Work()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.inv@techora.vn", "0963333333", UserRole.ADMIN);
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.inv@techora.vn", "0964444444", UserRole.STAFF);
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.inv@techora.vn", "0965555555", UserRole.CUSTOMER);

        var product = await SeedProductAsync(adminClient, "SKU-INV-01", 15000000m, onHandQty: 10, minThreshold: 5);
        var variantId = product.Variants[0].VariantId;

        // Customer không được truy cập API quản lý kho của admin
        var custResp = await customerClient.GetAsync("/nextgen/api/v1/admin/inventories");
        Assert.Equal(HttpStatusCode.Forbidden, custResp.StatusCode);

        // Staff xem danh sách tồn kho và thống kê tổng hợp
        var listResp = await staffClient.GetAsync("/nextgen/api/v1/admin/inventories?keyword=SKU-INV-01");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var listData = (await listResp.Content.ReadFromJsonAsync<ApiResponse<AdminInventoryListResponseDto>>(JsonOpts))!.Data!;
        Assert.Single(listData.Content);
        Assert.Equal("IN_STOCK", listData.Content[0].Status);
        Assert.Equal(10, listData.Summary.TotalOnHand);

        // Giữ 4 sản phẩm, sau đó kiểm tra nếu điều chỉnh tồn xuống dưới mức đang giữ (4) thì phải bị chặn
        using (var scope = factory.Services.CreateScope())
        {
            var resSvc = scope.ServiceProvider.GetRequiredService<IStockReservationService>();
            var reserved = await resSvc.ReserveStockForOrderAsync(5001, [new StockOrderItem(variantId, 4)], 30);
            Assert.True(reserved);
        }

        var invalidAdj = await staffClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/inventories/adjustments",
            new InventoryAdjustmentRequest(variantId, null, 2, "Kiểm kê sai dưới mức giữ chỗ"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidAdj.StatusCode);

        // Điều chỉnh kho hợp lệ (MB05) xuống 6 (khả dụng = 6 - 4 = 2 <= ngưỡng 5 -> LOW_STOCK)
        var adjResp = await staffClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/inventories/adjustments",
            new InventoryAdjustmentRequest(variantId, null, 6, "Kiểm kê định kỳ quý"));
        Assert.Equal(HttpStatusCode.Created, adjResp.StatusCode);
        var adj = (await adjResp.Content.ReadFromJsonAsync<ApiResponse<InventoryAdjustmentResponseDto>>(JsonOpts))!.Data!;
        Assert.StartsWith("MB05-", adj.FormCode);
        Assert.Equal(10, adj.QtyBefore);
        Assert.Equal(6, adj.QtyActual);
        Assert.Equal(-4, adj.QuantityChange);
        Assert.Equal(2, adj.AvailableQty);

        // Endpoint chi tiết phải trả kèm giao dịch kho gần nhất
        var detailResp = await staffClient.GetAsync($"/nextgen/api/v1/admin/inventories/{variantId}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        var detail = (await detailResp.Content.ReadFromJsonAsync<ApiResponse<AdminInventoryDetailResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal("LOW_STOCK", detail.Status);
        Assert.Single(detail.RecentTransactions);

        // Kiểm tra sổ cái kho và cảnh báo sắp hết hàng
        var txnsResp = await staffClient.GetAsync("/nextgen/api/v1/admin/inventories/transactions?txnType=ADJUST");
        Assert.Equal(HttpStatusCode.OK, txnsResp.StatusCode);
        var txns = (await txnsResp.Content.ReadFromJsonAsync<ApiResponse<PageResponse<InventoryTransactionItemResponseDto>>>(JsonOpts))!.Data!;
        Assert.Single(txns.Content);

        var lowResp = await staffClient.GetAsync("/nextgen/api/v1/admin/inventories/low-stock");
        Assert.Equal(HttpStatusCode.OK, lowResp.StatusCode);
        var lowData = (await lowResp.Content.ReadFromJsonAsync<ApiResponse<PageResponse<LowStockItemResponseDto>>>(JsonOpts))!.Data!;
        Assert.Single(lowData.Content);
        Assert.Equal(3, lowData.Content[0].Deficit);
    }

    [Fact]
    public async Task StockReservation_ConcurrentLastItem_AllowsOnlyOneWinner_And_SupportsRelease()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.conc@techora.vn", "0966666666", UserRole.ADMIN);

        // Trong kho chỉ còn đúng 1 sản phẩm!
        var product = await SeedProductAsync(adminClient, "SKU-LAST-01", 25000000m, onHandQty: 1);
        var variantId = product.Variants[0].VariantId;

        // 5 đơn đặt đồng thời cùng tranh mua 1 sản phẩm cuối cùng
        var tasks = Enumerable.Range(1, 5).Select(async idx =>
        {
            using var scope = factory.Services.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<IStockReservationService>();
            return await svc.ReserveStockForOrderAsync(9000 + idx, [new StockOrderItem(variantId, 1)], 30);
        }).ToArray();

        var results = await Task.WhenAll(tasks);
        Assert.Equal(1, results.Count(r => r));
        Assert.Equal(4, results.Count(r => !r));

        // Kiểm tra kho còn OnHand=1, Reserved=1, Available=0 (không bị bán vượt tồn)
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TechoraDbContext>();
            var inv = db.Inventories.Single(i => i.VariantId == variantId);
            Assert.Equal(1, inv.OnHandQty);
            Assert.Equal(1, inv.ReservedQty);
            Assert.Equal(0, inv.AvailableQty);

            var winnerOrderId = db.StockReservations.Single(r => r.Status == ReservationStatus.RESERVED).OrderId;
            var svc = scope.ServiceProvider.GetRequiredService<IStockReservationService>();

            // Gọi giữ hàng lặp lại với cùng đơn phải trả về true mà không giữ trùng
            Assert.True(await svc.ReserveStockForOrderAsync(winnerOrderId, [new StockOrderItem(variantId, 1)], 30));

            // Nhả giữ hàng xong thì AvailableQty quay lại bằng 1
            Assert.True(await svc.ReleaseStockForOrderAsync(winnerOrderId, "Khách hủy đơn"));
        }

        using (var verifyScope = factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<TechoraDbContext>();
            var inv = db.Inventories.Single(i => i.VariantId == variantId);
            Assert.Equal(0, inv.ReservedQty);
            Assert.Equal(1, inv.AvailableQty);
        }
    }

    [Fact]
    public async Task InventoryResilienceGuard_OpensCircuitAfterThreshold()
    {
        using var guard = new InventoryResilienceGuard(Options.Create(new InventoryResilienceOptions
        {
            Enabled = true,
            FailureThreshold = 2,
            OpenDurationMs = 5000,
            MaxConcurrent = 4,
            AcquireTimeoutMs = 500
        }));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            guard.ExecuteAsync<int>(_ => throw new InvalidOperationException("DB timeout"), CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            guard.ExecuteAsync<int>(_ => throw new InvalidOperationException("DB timeout"), CancellationToken.None));

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            guard.ExecuteAsync(_ => Task.FromResult(42), CancellationToken.None));
        Assert.Equal(503, ex.StatusCode);
        Assert.Equal("INVENTORY_CIRCUIT_OPEN", ex.ErrorCode);
    }

    [Fact]
    public async Task Promotions_And_Vouchers_FullLifecycle_And_Validation_Work()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.pv@techora.vn", "0967777777", UserRole.ADMIN);
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.pv@techora.vn", "0968888888", UserRole.STAFF);
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.pv@techora.vn", "0969999999", UserRole.CUSTOMER);
        var publicClient = factory.CreateClient();

        var product = await SeedProductAsync(adminClient, "SKU-PROMO-01", 10000000m, onHandQty: 20);
        var variantId = product.Variants[0].VariantId;

        // Staff không được phép truy cập phần quản lý Khuyến mãi & Voucher của Admin
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/nextgen/api/v1/admin/promotions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/nextgen/api/v1/admin/vouchers")).StatusCode);

        // 1. Tạo chương trình khuyến mãi đang chạy
        var now = DateTime.UtcNow;
        var createPromo = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/promotions",
            new CreatePromotionRequest(
                "Siêu Sale Techora",
                "Giảm giá 20%",
                now.AddMinutes(-1).ToString("O"),
                now.AddDays(1).ToString("O"),
                "ACTIVE",
                [new PromotionVariantItemRequest(variantId, 8000000m)]));
        Assert.Equal(HttpStatusCode.Created, createPromo.StatusCode);
        var promo = (await createPromo.Content.ReadFromJsonAsync<ApiResponse<CreatePromotionResponseDto>>(JsonOpts))!.Data!;

        // Tạo khuyến mãi trùng thời gian trên cùng sản phẩm phải bị từ chối (400)
        var overlapPromo = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/promotions",
            new CreatePromotionRequest(
                "Sale Trùng Lịch",
                null,
                now.ToString("O"),
                now.AddHours(12).ToString("O"),
                "ACTIVE",
                [new PromotionVariantItemRequest(variantId, 7500000m)]));
        Assert.Equal(HttpStatusCode.BadRequest, overlapPromo.StatusCode);

        // Endpoint public lấy khuyến mãi đang chạy phải trả về chiến dịch vừa tạo
        var activePromos = await (await publicClient.GetAsync("/nextgen/api/v1/promotions/active"))
            .Content.ReadFromJsonAsync<ApiResponse<List<ActivePromotionResponseDto>>>(JsonOpts);
        Assert.Single(activePromos!.Data!);
        Assert.Equal(8000000m, activePromos.Data![0].Variants[0].PromoPrice);

        // Tạm dừng -> Xóa khuyến mãi
        var pauseResp = await adminClient.PutAsJsonAsync(
            $"/nextgen/api/v1/admin/promotions/{promo.PromotionId}/status",
            new UpdatePromotionStatusRequest("PAUSED", "Tạm dừng kiểm tra"));
        Assert.Equal(HttpStatusCode.OK, pauseResp.StatusCode);
        var delPromo = await adminClient.DeleteAsync($"/nextgen/api/v1/admin/promotions/{promo.PromotionId}");
        Assert.Equal(HttpStatusCode.OK, delPromo.StatusCode);

        // 2. Tạo voucher giảm theo % có giới hạn mức giảm tối đa
        var createVoucher = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/vouchers",
            new CreateVoucherRequest(
                "TECHORA10",
                "Giảm 10% tối đa 500k",
                "PERCENT",
                10m,
                500000m,
                2000000m,
                100,
                now.AddMinutes(-1).ToString("O"),
                now.AddDays(7).ToString("O"),
                true));
        Assert.Equal(HttpStatusCode.Created, createVoucher.StatusCode);
        var voucher = (await createVoucher.Content.ReadFromJsonAsync<ApiResponse<CreateVoucherResponseDto>>(JsonOpts))!.Data!;

        // Trùng mã voucher -> 409 Conflict
        var dupVoucher = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/vouchers",
            new CreateVoucherRequest(
                "techora10",
                "Trùng mã",
                "FIXED",
                100000m,
                null,
                0m,
                10,
                now.ToString("O"),
                now.AddDays(1).ToString("O"),
                true));
        Assert.Equal(HttpStatusCode.Conflict, dupVoucher.StatusCode);

        // Danh sách voucher hợp lệ hiển thị cho khách
        var validVouchers = await (await publicClient.GetAsync("/nextgen/api/v1/vouchers/valid?minOrderValue=5000000"))
            .Content.ReadFromJsonAsync<ApiResponse<List<ValidVoucherResponseDto>>>(JsonOpts);
        Assert.Single(validVouchers!.Data!);
        Assert.Equal(100, validVouchers.Data![0].RemainingCount);

        // Khách áp voucher: 10% của 10,000,000 = 1,000,000 nhưng bị trần 500,000 -> còn 9,500,000
        var applyResp = await customerClient.PostAsJsonAsync(
            "/nextgen/api/v1/vouchers/apply",
            new ApplyVoucherRequest("TECHORA10", 10000000m));
        Assert.Equal(HttpStatusCode.OK, applyResp.StatusCode);
        var applied = (await applyResp.Content.ReadFromJsonAsync<ApiResponse<ApplyVoucherResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal(500000m, applied.DiscountAmount);
        Assert.Equal(9500000m, applied.FinalSubtotal);

        // Đơn chưa đạt giá trị tối thiểu -> 400
        var lowOrderApply = await customerClient.PostAsJsonAsync(
            "/nextgen/api/v1/vouchers/apply",
            new ApplyVoucherRequest("TECHORA10", 1000000m));
        Assert.Equal(HttpStatusCode.BadRequest, lowOrderApply.StatusCode);

        // Tắt voucher -> áp mã phải báo lỗi 400
        var toggleResp = await adminClient.PatchAsync($"/nextgen/api/v1/admin/vouchers/{voucher.VoucherId}/toggle", null);
        Assert.Equal(HttpStatusCode.OK, toggleResp.StatusCode);
        var toggled = (await toggleResp.Content.ReadFromJsonAsync<ApiResponse<ToggleVoucherResponseDto>>(JsonOpts))!.Data!;
        Assert.False(toggled.IsActive);

        var applyAfterDisable = await customerClient.PostAsJsonAsync(
            "/nextgen/api/v1/vouchers/apply",
            new ApplyVoucherRequest("TECHORA10", 10000000m));
        Assert.Equal(HttpStatusCode.BadRequest, applyAfterDisable.StatusCode);
    }
}
