using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Techora.Identity.Entities;
using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Ordering.Entities;
using Techora.Portal.Entities;
using Techora.Catalog.DTOs;
using Techora.Ordering.DTOs;
using Techora.Portal.DTOs;
using Techora.Portal.Services;
using Techora.Identity.DTOs;
using Techora.Shared.Contracts;

namespace Techora.Tests;

public sealed class Phase5PortalTests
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

    [Fact]
    public async Task Banners_Faqs_SupportTickets_And_Notifications_Work()
    {
        using var factory = new TechoraApiFactory();
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.p5@techora.vn", "0981111111", UserRole.STAFF);
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.p5@techora.vn", "0982222222", UserRole.CUSTOMER);
        var publicClient = factory.CreateClient();

        // 1. Lấy danh sách Banner public
        var bannersResp = await publicClient.GetAsync("/nextgen/api/v1/banners");
        Assert.Equal(HttpStatusCode.OK, bannersResp.StatusCode);
        var banners = (await bannersResp.Content.ReadFromJsonAsync<ApiResponse<List<BannerItemDto>>>(JsonOpts))!.Data!;
        Assert.Equal(2, banners.Count);

        // 2. Nhân viên tạo & cập nhật FAQ -> Public đọc danh sách FAQ đã gom nhóm
        var createFaq = await staffClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/faqs",
            new FaqRequest("BẢO HÀNH", "Bảo hành bao lâu?", "12 tháng chính hãng tại TECHORA.", 1, true));
        Assert.Equal(HttpStatusCode.Created, createFaq.StatusCode);
        var faq = (await createFaq.Content.ReadFromJsonAsync<ApiResponse<FaqResponseDto>>(JsonOpts))!.Data!;

        var pubFaqs = await (await publicClient.GetAsync("/nextgen/api/v1/faqs"))
            .Content.ReadFromJsonAsync<ApiResponse<List<FaqGroupResponseDto>>>(JsonOpts);
        Assert.Single(pubFaqs!.Data!);
        Assert.Equal("BẢO HÀNH", pubFaqs.Data![0].Category);

        Assert.Equal(HttpStatusCode.OK, (await staffClient.DeleteAsync($"/nextgen/api/v1/admin/faqs/{faq.FaqId}")).StatusCode);

        // 3. Khách gửi phiếu hỗ trợ -> Nhân viên xử lý -> Khách nhận được thông báo
        var createTicket = await customerClient.PostAsJsonAsync(
            "/nextgen/api/v1/support-tickets",
            new SupportTicketCreateRequest("Hỗ trợ xuất hóa đơn VAT", "Vui lòng xuất hóa đơn công ty giúp tôi", "HIGH"));
        Assert.Equal(HttpStatusCode.Created, createTicket.StatusCode);
        var ticket = (await createTicket.Content.ReadFromJsonAsync<ApiResponse<SupportTicketResponseDto>>(JsonOpts))!.Data!;

        var resolveResp = await staffClient.PutAsJsonAsync(
            $"/nextgen/api/v1/admin/support-tickets/{ticket.TicketId}",
            new SupportTicketResolveRequest("RESOLVED", "HIGH", "Đã gửi hóa đơn VAT qua email"));
        Assert.Equal(HttpStatusCode.OK, resolveResp.StatusCode);

        // Số thông báo chưa đọc của khách phải bằng 1
        var unread = await (await customerClient.GetAsync("/nextgen/api/v1/notifications/unread-count"))
            .Content.ReadFromJsonAsync<ApiResponse<long?>>(JsonOpts);
        Assert.Equal(1, unread!.Data);

        var notifList = await (await customerClient.GetAsync("/nextgen/api/v1/notifications?page=1&size=10"))
            .Content.ReadFromJsonAsync<ApiResponse<NotificationListResponseDto>>(JsonOpts);
        Assert.Single(notifList!.Data!.Items);

        var markAll = await customerClient.PatchAsync("/nextgen/api/v1/notifications/read-all", null);
        Assert.Equal(HttpStatusCode.OK, markAll.StatusCode);
        var unreadAfter = await (await customerClient.GetAsync("/nextgen/api/v1/notifications/unread-count"))
            .Content.ReadFromJsonAsync<ApiResponse<long?>>(JsonOpts);
        Assert.Equal(0, unreadAfter!.Data);
    }

    [Fact]
    public async Task AdminReports_And_AuditLogs_EnforceAdminRole_And_ComputeMetrics()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.rp@techora.vn", "0983333333", UserRole.ADMIN);
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.rp@techora.vn", "0984444444", UserRole.STAFF);
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.rp@techora.vn", "0985555555", UserRole.CUSTOMER);

        // Staff không được phép truy cập Báo cáo và Audit Log của Admin
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/nextgen/api/v1/admin/reports/revenue-analytics")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/nextgen/api/v1/admin/audit-logs")).StatusCode);

        // Tạo sẵn 2 sản phẩm: 1 cái bán được (bán chạy), 1 cái chưa bán được cái nào nhưng tồn 10 (tồn chậm CRITICAL)
        var cat = (await (await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/categories",
            new CategoryPayloadRequest(null, "Laptop", "laptop-rp", null, true, null)))
            .Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;
        var brand = (await (await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/brands",
            new BrandPayloadRequest("Apple", "apple-rp", null, null, null, true, [cat.CategoryId])))
            .Content.ReadFromJsonAsync<ApiResponse<BrandItemDto>>(JsonOpts))!.Data!;

        var pHot = (await (await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/products",
            new CreateAdminProductRequest(cat.CategoryId, brand.BrandId, "MacBook Pro M4", null, null, "ACTIVE",
                [], [], [new CreateProductVariantRequest("MBP-M4-01", "Silver", 16, 512, null, null, 45000000m, 42000000m, 45000000m, 10, 2, null)])))
            .Content.ReadFromJsonAsync<ApiResponse<ProductDto>>(JsonOpts))!.Data!;

        var pSlow = (await (await adminClient.PostAsJsonAsync(
            "/nextgen/api/v1/admin/products",
            new CreateAdminProductRequest(cat.CategoryId, brand.BrandId, "MacBook Air Old", null, null, "ACTIVE",
                [], [], [new CreateProductVariantRequest("MBA-OLD-01", "Gray", 8, 256, null, null, 20000000m, 18000000m, 20000000m, 10, 2, null)])))
            .Content.ReadFromJsonAsync<ApiResponse<ProductDto>>(JsonOpts))!.Data!;

        // Đặt và xác nhận đơn MacBook Pro M4 (SL 2 = 84,000,000)
        var order = (await (await customerClient.PostAsJsonAsync(
            "/nextgen/api/v1/orders",
            new CreateOrderRequest("Khách VIP", "0985555555", "TP.HCM", "COD", BuyNow: true,
                Items: [new OrderItemRequest(pHot.Variants[0].VariantId, 2)])))
            .Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts))!.Data!;

        Assert.Equal(HttpStatusCode.OK, (await staffClient.PostAsJsonAsync(
            $"/nextgen/api/v1/admin/orders/{order.OrderId}/confirm", new ConfirmOrderRequest("GHN"))).StatusCode);

        // 1. Sản phẩm bán chạy
        var topResp = await (await adminClient.GetAsync("/nextgen/api/v1/admin/reports/top-selling?metric=REVENUE&scope=VARIANT&limit=10"))
            .Content.ReadFromJsonAsync<ApiResponse<List<TopSellingItemResponseDto>>>(JsonOpts);
        Assert.Single(topResp!.Data!);
        Assert.Equal("MBP-M4-01", topResp.Data![0].Sku);
        Assert.Equal(84000000m, topResp.Data![0].TotalRevenue);

        // 2. Hàng bán chậm (pSlow bán 0, tồn 10 -> CRITICAL)
        var slowResp = await (await adminClient.GetAsync("/nextgen/api/v1/admin/reports/slow-moving?severity=CRITICAL"))
            .Content.ReadFromJsonAsync<ApiResponse<SlowMovingReportResponseDto>>(JsonOpts);
        Assert.Single(slowResp!.Data!.Items);
        Assert.Equal("MBA-OLD-01", slowResp.Data.Items[0].Sku);
        Assert.Equal(180000000m, slowResp.Data.TotalSlowCapital);

        // 3. Thống kê doanh thu theo ngày (DAY)
        var revResp = await (await adminClient.GetAsync("/nextgen/api/v1/admin/reports/revenue-analytics?period=DAY"))
            .Content.ReadFromJsonAsync<ApiResponse<RevenueAnalyticsResponseDto>>(JsonOpts);
        Assert.Equal(84000000m, revResp!.Data!.TotalRevenue);
        Assert.Equal(30, revResp.Data.Timeline.Count);
        Assert.Single(revResp.Data.ByCategory);
        Assert.Single(revResp.Data.ByBrand);

        // 4. Admin truy cập được Audit Log
        var auditResp = await adminClient.GetAsync("/nextgen/api/v1/admin/audit-logs?page=1&size=20");
        Assert.Equal(HttpStatusCode.OK, auditResp.StatusCode);
    }

    [Fact]
    public async Task AdminRealtime_SseStream_DeliversConnectedAndBroadcastFrames()
    {
        using var factory = new TechoraApiFactory();
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.sse@techora.vn", "0986666666", UserRole.STAFF);
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.sse@techora.vn", "0987777777", UserRole.CUSTOMER);

        // Customer phải bị chặn 403
        var custResp = await customerClient.GetAsync("/nextgen/api/v1/admin/events/stream");
        Assert.Equal(HttpStatusCode.Forbidden, custResp.StatusCode);

        // Nhân viên kết nối vào luồng SSE
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var req = new HttpRequestMessage(HttpMethod.Get, "/nextgen/api/v1/admin/events/stream");
        using var resp = await staffClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("text/event-stream", resp.Content.Headers.ContentType?.MediaType);

        await using var stream = await resp.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        // Phát sự kiện realtime khi đang có client lắng nghe
        var broadcaster = factory.Services.GetRequiredService<IPortalSseBroadcaster>();
        broadcaster.Broadcast("ORDERS", "CREATED", "ORD-TEST-01", "Có đơn hàng mới");

        var collected = new StringBuilder();
        while (!collected.ToString().Contains("ORD-TEST-01", StringComparison.Ordinal))
        {
            var line = await reader.ReadLineAsync(cts.Token);
            if (line is null) break;
            collected.AppendLine(line);
        }

        var output = collected.ToString();
        Assert.Contains("event: connected", output);
        Assert.Contains("event: portal-update", output);
        Assert.Contains("ORD-TEST-01", output);
    }

    [Fact]
    public async Task LiveChat_Workflow_And_Authorization_Work()
    {
        using var factory = new TechoraApiFactory();
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.chat@techora.vn", "0983333331", UserRole.STAFF);
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.chat@techora.vn", "0983333334", UserRole.ADMIN);
        var cust1Client = await CreateAuthenticatedClientAsync(factory, "cust1.chat@techora.vn", "0983333332", UserRole.CUSTOMER);
        var cust2Client = await CreateAuthenticatedClientAsync(factory, "cust2.chat@techora.vn", "0983333333", UserRole.CUSTOMER);

        // 0. Admin & Staff không tự tạo hội thoại khách hàng; Admin cũng không được vào Live Chat nhân viên
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/v1/chat/my-conversation")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/v1/chat/my-conversation")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/v1/admin/chat/conversations")).StatusCode);

        // 1. Khách 1 khởi tạo hội thoại
        var convResp = await cust1Client.GetAsync("/api/v1/chat/my-conversation");
        Assert.Equal(HttpStatusCode.OK, convResp.StatusCode);
        var conv = (await convResp.Content.ReadFromJsonAsync<ApiResponse<ChatConversationDto>>(JsonOpts))!.Data!;
        Assert.Equal("OPEN", conv.Status);

        // 2. Khách 1 gửi tin nhắn đầu tiên
        var sendResp = await cust1Client.PostAsJsonAsync(
            $"/api/v1/chat/conversations/{conv.ConversationId}/messages",
            new ChatSendMessageRequest("Máy này có hỗ trợ trả góp 0% không ạ?", "TEXT", null));
        Assert.Equal(HttpStatusCode.OK, sendResp.StatusCode);

        // 3. Kiểm tra chống IDOR và phân quyền
        var idorReadResp = await cust2Client.GetAsync($"/api/v1/chat/conversations/{conv.ConversationId}/messages");
        Assert.Equal(HttpStatusCode.Forbidden, idorReadResp.StatusCode);

        var idorSendResp = await cust2Client.PostAsJsonAsync(
            $"/api/v1/chat/conversations/{conv.ConversationId}/messages",
            new ChatSendMessageRequest("Đọc trộm", "TEXT", null));
        Assert.Equal(HttpStatusCode.Forbidden, idorSendResp.StatusCode);

        var custAdminResp = await cust1Client.GetAsync("/api/v1/admin/chat/conversations");
        Assert.Equal(HttpStatusCode.Forbidden, custAdminResp.StatusCode);

        // 4. Nhân viên xem danh sách, hồ sơ khách, tiếp nhận và phản hồi
        var staffList = await (await staffClient.GetAsync("/api/v1/admin/chat/conversations?status=OPEN"))
            .Content.ReadFromJsonAsync<ApiResponse<AdminChatConversationListResponseDto>>(JsonOpts);
        Assert.Single(staffList!.Data!.Content);
        Assert.Equal(1, staffList.Data.TotalUnreadForStaff);

        var ctxResp = await staffClient.GetAsync($"/api/v1/admin/chat/conversations/{conv.ConversationId}/context");
        Assert.Equal(HttpStatusCode.OK, ctxResp.StatusCode);

        var claimResp = await staffClient.PostAsync($"/api/v1/admin/chat/conversations/{conv.ConversationId}/claim", null);
        Assert.Equal(HttpStatusCode.OK, claimResp.StatusCode);
        var claimed = (await claimResp.Content.ReadFromJsonAsync<ApiResponse<ChatConversationDto>>(JsonOpts))!.Data!;
        Assert.Equal("ASSIGNED", claimed.Status);

        var replyResp = await staffClient.PostAsJsonAsync(
            $"/api/v1/chat/conversations/{conv.ConversationId}/messages",
            new ChatSendMessageRequest("Dạ có hỗ trợ trả góp 0% qua thẻ tín dụng ạ.", "TEXT", null));
        Assert.Equal(HttpStatusCode.OK, replyResp.StatusCode);

        // 5. Nhân viên đóng phiên, khách nhắn lại sẽ tự mở lại
        var closeResp = await staffClient.PostAsync($"/api/v1/admin/chat/conversations/{conv.ConversationId}/close", null);
        Assert.Equal(HttpStatusCode.OK, closeResp.StatusCode);

        await cust1Client.PostAsync($"/api/v1/chat/conversations/{conv.ConversationId}/read", null);
        var reopenSend = await cust1Client.PostAsJsonAsync(
            $"/api/v1/chat/conversations/{conv.ConversationId}/messages",
            new ChatSendMessageRequest("Mình hỏi thêm về bảo hành nhé", "TEXT", null));
        Assert.Equal(HttpStatusCode.OK, reopenSend.StatusCode);

        var history = await (await cust1Client.GetAsync($"/api/v1/chat/conversations/{conv.ConversationId}/messages"))
            .Content.ReadFromJsonAsync<ApiResponse<ChatMessagesPageDto>>(JsonOpts);
        Assert.Equal("ASSIGNED", history!.Data!.Conversation.Status);
        Assert.True(history.Data.Messages.Count >= 5);
    }
}
