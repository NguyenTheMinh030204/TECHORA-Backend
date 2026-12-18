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
using Techora.Commerce.DTOs;
using Techora.Ordering.DTOs;
using Techora.Ordering.Workers;
using Techora.Identity.DTOs;
using Techora.Shared.Contracts;

namespace Techora.Tests;

public sealed class Phase4OrderingTests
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
        HttpClient adminClient, string sku, decimal salePrice, int onHandQty)
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var catResp = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/categories",
            new CategoryPayloadRequest(null, $"Cat4-{suffix}", $"cat4-{suffix}", null, true, null));
        var cat = (await catResp.Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;

        var brandResp = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/brands",
            new BrandPayloadRequest($"Brand4-{suffix}", $"brand4-{suffix}", null, null, null, true, [cat.CategoryId]));
        var brand = (await brandResp.Content.ReadFromJsonAsync<ApiResponse<BrandItemDto>>(JsonOpts))!.Data!;

        var prodResp = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/products",
            new CreateAdminProductRequest(
                cat.CategoryId,
                brand.BrandId,
                $"Techora Flagship {suffix}",
                "Pro Max",
                "12 months",
                "ACTIVE",
                [new CreateProductImageRequest("https://cdn.techora.vn/flagship.jpg", true, 0, null, null)],
                [],
                [new CreateProductVariantRequest(sku, "Black", 12, 256, "5G", null, salePrice + 1000000m, salePrice, salePrice + 1000000m, onHandQty, 2, null)]));

        Assert.Equal(HttpStatusCode.Created, prodResp.StatusCode);
        return (await prodResp.Content.ReadFromJsonAsync<ApiResponse<ProductDto>>(JsonOpts))!.Data!;
    }

    [Fact]
    public async Task E2E_Order_QrPayment_Fulfillment_Delivery_And_7DayReturn_Works()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.o4@techora.vn", "0971111111", UserRole.ADMIN);
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.o4@techora.vn", "0972222222", UserRole.STAFF);
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.o4@techora.vn", "0973333333", UserRole.CUSTOMER);
        var publicClient = factory.CreateClient();

        var product = await SeedProductAsync(adminClient, "SKU-E2E-01", 20000000m, onHandQty: 5);
        var variantId = product.Variants[0].VariantId;

        // Tạo voucher giảm cố định 1,000,000
        var now = DateTime.UtcNow;
        var vResp = await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/vouchers",
            new CreateVoucherRequest("E2E1M", "Giảm 1 triệu", "FIXED", 1000000m, null, 5000000m, 50,
                now.AddMinutes(-1).ToString("O"), now.AddDays(5).ToString("O"), true));
        Assert.Equal(HttpStatusCode.Created, vResp.StatusCode);

        // 1. Đặt đơn chuyển khoản (SL 1 -> 20M - 1M = 19M)
        var createReq = new CreateOrderRequest(
            "Nguyễn Văn A", "0973333333", "123 Lê Lợi, Q1, TP.HCM",
            PaymentMethod: "BANK_TRANSFER", ShippingMethod: "standard", ShippingFee: 0m,
            VoucherCode: "E2E1M", BuyNow: true, Items: [new OrderItemRequest(variantId, 1)]);
        var orderResp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/orders", createReq);
        Assert.Equal(HttpStatusCode.Created, orderResp.StatusCode);
        var created = (await orderResp.Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal("PENDING_PAYMENT", created.Status);
        Assert.Equal(19000000m, created.TotalAmount);
        Assert.NotNull(created.PaymentDeadline);

        // 2. Tạo mã thanh toán QR và giả lập thanh toán thành công
        var intentResp = await customerClient.PostAsJsonAsync(
            "/nextgen/api/v1/payments/create-intent",
            new CreatePaymentIntentRequest(created.OrderId, "BANK_TRANSFER"));
        Assert.Equal(HttpStatusCode.OK, intentResp.StatusCode);
        var intent = (await intentResp.Content.ReadFromJsonAsync<ApiResponse<PaymentIntentResponseDto>>(JsonOpts))!.Data!;
        Assert.Contains(created.OrderCode, intent.TransferContent!);
        Assert.NotNull(intent.QrContent);

        var paySuccess = await customerClient.PostAsync($"/nextgen/api/v1/payments/{intent.PaymentId}/simulate-success", null);
        Assert.Equal(HttpStatusCode.OK, paySuccess.StatusCode);
        var payData = (await paySuccess.Content.ReadFromJsonAsync<ApiResponse<SimulateCallbackResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal("PAID", payData.PaymentStatus);
        Assert.Equal("WAITING_CONFIRMATION", payData.OrderStatus);

        // 3. Nhân viên xác nhận đơn -> hệ thống tự tạo vận đơn
        var confirmResp = await staffClient.PostAsJsonAsync(
            $"/nextgen/api/v1/admin/orders/{created.OrderId}/confirm",
            new ConfirmOrderRequest("GHN", "Duyệt giao nhanh"));
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
        var confirmed = (await confirmResp.Content.ReadFromJsonAsync<ApiResponse<ConfirmOrderResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal("CONFIRMED", confirmed.Status);
        Assert.StartsWith("GHN-", confirmed.TrackingCode);

        // 4. Đóng gói & xuất kho thực tế (MB03) -> onHand giảm 5 -> 4, reserved 1 -> 0
        var packResp = await staffClient.PostAsJsonAsync(
            $"/nextgen/api/v1/admin/orders/{created.OrderId}/pack-export",
            new PackExportOrderRequest("Đóng gói chống sốc"));
        Assert.Equal(HttpStatusCode.OK, packResp.StatusCode);
        var packed = (await packResp.Content.ReadFromJsonAsync<ApiResponse<PackExportOrderResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal("PICKED_UP", packed.Status);
        Assert.Single(packed.ExportedItems);
        Assert.Equal(4, packed.ExportedItems[0].RemainingOnHand);

        // 5. Chuyển trạng thái vận đơn: IN_TRANSIT -> DELIVERED (tự đồng bộ đơn sang COMPLETED)
        var inTransit = await staffClient.PutAsJsonAsync(
            $"/nextgen/api/v1/admin/shipments/{confirmed.ShipmentId}/status",
            new ShipmentStatusUpdateRequest("IN_TRANSIT", "Đang giao"));
        Assert.Equal(HttpStatusCode.OK, inTransit.StatusCode);

        var delivered = await staffClient.PutAsJsonAsync(
            $"/nextgen/api/v1/admin/shipments/{confirmed.ShipmentId}/status",
            new ShipmentStatusUpdateRequest("DELIVERED", "Khách đã nhận", CodCollected: true));
        Assert.Equal(HttpStatusCode.OK, delivered.StatusCode);
        var deliveredData = (await delivered.Content.ReadFromJsonAsync<ApiResponse<ShipmentStatusSyncResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal("COMPLETED", deliveredData.OrderStatus);

        // Tra cứu đơn hàng public hoạt động bình thường
        var trackResp = await publicClient.GetAsync($"/nextgen/api/v1/shipments/track/{confirmed.TrackingCode}");
        Assert.Equal(HttpStatusCode.OK, trackResp.StatusCode);

        // 6. Khách gửi yêu cầu đổi trả trong 7 ngày -> nhân viên kiểm tra & duyệt (nhập lại kho MB04: 4 -> 5)
        var retResp = await customerClient.PostAsJsonAsync(
            "/nextgen/api/v1/returns",
            new CreateReturnRequest(
                created.OrderId,
                "Sản phẩm bị lỗi điểm chết màn hình ngay khi mở hộp",
                ["https://cdn.techora.vn/defect.jpg"],
                BankInfo: new BankInfoRequest("Vietcombank", "0123456789", "NGUYEN VAN A")));
        Assert.Equal(HttpStatusCode.Created, retResp.StatusCode);
        var retCreated = (await retResp.Content.ReadFromJsonAsync<ApiResponse<CreateReturnResponseDto>>(JsonOpts))!.Data!;

        var inspectResp = await staffClient.PutAsJsonAsync(
            $"/nextgen/api/v1/admin/returns/{retCreated.ReturnId}/inspect",
            new InspectReturnRequest("APPROVED", "Xác nhận lỗi NSX, đủ điều kiện đổi trả", 19000000m));
        Assert.Equal(HttpStatusCode.OK, inspectResp.StatusCode);
        var inspected = (await inspectResp.Content.ReadFromJsonAsync<ApiResponse<InspectReturnResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal("APPROVED", inspected.Status);
        Assert.Equal(1, inspected.RestockedCount);

        // Kiểm tra tồn kho đã hồi về 5 và sổ thanh toán Admin ghi nhận đúng số tiền PAID
        var invDetail = await (await staffClient.GetAsync($"/nextgen/api/v1/admin/inventories/{variantId}"))
            .Content.ReadFromJsonAsync<ApiResponse<AdminInventoryDetailResponseDto>>(JsonOpts);
        Assert.Equal(5, invDetail!.Data!.OnHandQty);

        var ledger = await (await staffClient.GetAsync("/nextgen/api/v1/admin/payments/summary"))
            .Content.ReadFromJsonAsync<ApiResponse<PaymentLedgerSummaryResponseDto>>(JsonOpts);
        Assert.Equal(19000000m, ledger!.Data!.TotalPaidAmount);
    }

    [Fact]
    public async Task ConcurrentOrders_ForLastItemInStock_OnlyOneSucceeds()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.c4@techora.vn", "0974444444", UserRole.ADMIN);
        var customer1 = await CreateAuthenticatedClientAsync(factory, "cust1.c4@techora.vn", "0975555551", UserRole.CUSTOMER);
        var customer2 = await CreateAuthenticatedClientAsync(factory, "cust2.c4@techora.vn", "0975555552", UserRole.CUSTOMER);

        // Trong kho chỉ còn đúng 1 sản phẩm!
        var product = await SeedProductAsync(adminClient, "SKU-RACE-01", 30000000m, onHandQty: 1);
        var variantId = product.Variants[0].VariantId;

        var req = new CreateOrderRequest(
            "Khách Mua Nhanh", "0975555551", "TP.HCM",
            PaymentMethod: "COD", BuyNow: true, Items: [new OrderItemRequest(variantId, 1)]);

        var t1 = customer1.PostAsJsonAsync("/nextgen/api/v1/orders", req);
        var t2 = customer2.PostAsJsonAsync("/nextgen/api/v1/orders", req);
        var responses = await Task.WhenAll(t1, t2);

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TechoraDbContext>();
        var inv = await db.Inventories.SingleAsync(i => i.VariantId == variantId);
        Assert.Equal(1, inv.OnHandQty);
        Assert.Equal(1, inv.ReservedQty);
        Assert.Equal(0, inv.AvailableQty);
    }

    [Fact]
    public async Task CancelPaidOrder_And_ResolveRefund_And_FailDelivery_Work()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.cr@techora.vn", "0976666666", UserRole.ADMIN);
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.cr@techora.vn", "0977777777", UserRole.STAFF);
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.cr@techora.vn", "0978888888", UserRole.CUSTOMER);

        var product = await SeedProductAsync(adminClient, "SKU-CAN-01", 10000000m, onHandQty: 3);
        var variantId = product.Variants[0].VariantId;

        // 1. Tạo đơn BANK_TRANSFER -> Nhân viên xác nhận thanh toán -> Khách hủy đơn -> Nhân viên xử lý hoàn tiền
        var o1Resp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/orders", new CreateOrderRequest(
            "Trần B", "0978888888", "Hà Nội", PaymentMethod: "BANK_TRANSFER", BuyNow: true,
            Items: [new OrderItemRequest(variantId, 1)]));
        var o1 = (await o1Resp.Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts))!.Data!;

        var confirmPay = await staffClient.PostAsync($"/nextgen/api/v1/admin/orders/{o1.OrderId}/confirm-payment?note=DaNhanTien", null);
        Assert.Equal(HttpStatusCode.OK, confirmPay.StatusCode);

        var cancelResp = await customerClient.PostAsJsonAsync(
            $"/nextgen/api/v1/orders/{o1.OrderCode}/cancel",
            new CancelOrderRequest("Đổi ý không mua nữa", new BankInfoRequest("MB", "111222333", "TRAN B")));
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
        var cancelled = (await cancelResp.Content.ReadFromJsonAsync<ApiResponse<CancelOrderResponseDto>>(JsonOpts))!.Data!;
        Assert.True(cancelled.StockReleased);
        Assert.Equal("REFUND_PENDING", cancelled.PaymentStatus);

        var refundResp = await staffClient.PostAsJsonAsync(
            $"/nextgen/api/v1/admin/orders/{o1.OrderId}/resolve-refund",
            new ResolveRefundRequest(Approved: true, TransactionRef: "FT-2026-999"));
        Assert.Equal(HttpStatusCode.OK, refundResp.StatusCode);
        var refunded = (await refundResp.Content.ReadFromJsonAsync<ApiResponse<OrderDetailResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal("REFUNDED", refunded.PaymentStatus);

        // 2. Đơn COD -> Xác nhận -> Đóng gói -> IN_TRANSIT -> Giao thất bại -> Kho nhận hàng hoàn (MB04)
        var o2Resp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/orders", new CreateOrderRequest(
            "Trần B", "0978888888", "Hà Nội", PaymentMethod: "COD", BuyNow: true,
            Items: [new OrderItemRequest(variantId, 1)]));
        var o2 = (await o2Resp.Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts))!.Data!;

        var c2 = (await (await staffClient.PostAsJsonAsync(
            $"/nextgen/api/v1/admin/orders/{o2.OrderId}/confirm", new ConfirmOrderRequest("GHTK")))
            .Content.ReadFromJsonAsync<ApiResponse<ConfirmOrderResponseDto>>(JsonOpts))!.Data!;

        Assert.Equal(HttpStatusCode.OK, (await staffClient.PostAsJsonAsync(
            $"/nextgen/api/v1/admin/orders/{o2.OrderId}/pack-export", new PackExportOrderRequest())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staffClient.PutAsJsonAsync(
            $"/nextgen/api/v1/admin/shipments/{c2.ShipmentId}/status", new ShipmentStatusUpdateRequest("IN_TRANSIT"))).StatusCode);

        var failDel = await staffClient.PostAsJsonAsync(
            $"/nextgen/api/v1/admin/shipments/{c2.ShipmentId}/fail-delivery",
            new ShipmentFailDeliveryRequest("Khách không nghe máy 3 lần"));
        Assert.Equal(HttpStatusCode.OK, failDel.StatusCode);

        var recRet = await staffClient.PostAsync(
            $"/nextgen/api/v1/admin/orders/{o2.OrderId}/receive-return?condition=INTACT&note=KienNguyenVen", null);
        Assert.Equal(HttpStatusCode.OK, recRet.StatusCode);
        var recData = (await recRet.Content.ReadFromJsonAsync<ApiResponse<OrderDetailResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal("CANCELLED", recData.Status);

        // Tồn kho phải hồi về đủ 3 sản phẩm
        var inv = await (await staffClient.GetAsync($"/nextgen/api/v1/admin/inventories/{variantId}"))
            .Content.ReadFromJsonAsync<ApiResponse<AdminInventoryDetailResponseDto>>(JsonOpts);
        Assert.Equal(3, inv!.Data!.OnHandQty);
        Assert.Equal(0, inv.Data.ReservedQty);
    }

    [Fact]
    public async Task BackgroundWorkers_AutoCancelExpiredOrder_And_ProcessOutbox()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.bg@techora.vn", "0979999991", UserRole.ADMIN);
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.bg@techora.vn", "0979999992", UserRole.CUSTOMER);

        var product = await SeedProductAsync(adminClient, "SKU-EXP-01", 12000000m, onHandQty: 2);
        var variantId = product.Variants[0].VariantId;

        var orderResp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/orders", new CreateOrderRequest(
            "Lê C", "0979999992", "Đà Nẵng", PaymentMethod: "BANK_TRANSFER", BuyNow: true,
            Items: [new OrderItemRequest(variantId, 2)]));
        var order = (await orderResp.Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts))!.Data!;

        // Giả lập đã quá 31 phút bằng cách chỉnh mốc hết hạn giữ hàng về quá khứ
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TechoraDbContext>();
            var res = await db.StockReservations.SingleAsync(r => r.OrderId == order.OrderId);
            res.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();

            var expProcessor = scope.ServiceProvider.GetRequiredService<IOrderExpirationProcessor>();
            var cancelledCount = await expProcessor.CancelExpiredPendingOrdersAsync();
            Assert.Equal(1, cancelledCount);

            var outboxProcessor = scope.ServiceProvider.GetRequiredService<IOutboxProcessor>();
            var processedCount = await outboxProcessor.ProcessPendingBatchAsync();
            Assert.True(processedCount >= 2); // Gồm ORDER_CREATED và ORDER_EXPIRED

            var refreshedOrder = await db.Orders.SingleAsync(o => o.OrderId == order.OrderId);
            Assert.Equal("CANCELLED", refreshedOrder.Status);
            Assert.Equal("EXPIRED", refreshedOrder.PaymentStatus);

            var inv = await db.Inventories.SingleAsync(i => i.VariantId == variantId);
            Assert.Equal(0, inv.ReservedQty);
            Assert.Equal(2, inv.AvailableQty);

            var pendingOutbox = await db.OutboxEvents.CountAsync(e => e.Status == "PENDING");
            Assert.Equal(0, pendingOutbox);
        }
    }
}
