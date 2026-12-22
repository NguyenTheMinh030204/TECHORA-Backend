using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Techora.Identity.Entities;
using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Ordering.Entities;
using Techora.Portal.Entities;
using Techora.Catalog.DTOs;
using Techora.Identity.DTOs;
using Techora.Ordering.DTOs;
using Techora.Shared.Contracts;

namespace Techora.Tests;

public sealed class Phase2CatalogTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private static async Task<HttpClient> CreateAuthenticatedClientAsync(TechoraApiFactory factory, string email, string phone, UserRole role)
    {
        await factory.SeedUserAsync(email, phone, "Techora@123", role);
        var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync("/nextgen/api/v1/auth/login", new LoginInitiateRequest(email, "Techora@123"));
        var body = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Data!.AccessToken);
        return client;
    }

    [Fact]
    public async Task Category_Brand_Product_And_Review_FullLifecycle_Works()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.cat@techora.vn", "0951111111", UserRole.ADMIN);
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.cat@techora.vn", "0952222222", UserRole.STAFF);
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.cat@techora.vn", "0953333333", UserRole.CUSTOMER);
        var publicClient = factory.CreateClient();

        // 1. Tạo danh mục cha và danh mục con
        var rootCatResp = await adminClient.PostAsJsonAsync("/nextgen/api/v1/admin/categories",
            new CategoryPayloadRequest(null, "Điện thoại", "dien-thoai", "Smartphone", true, null));
        Assert.Equal(HttpStatusCode.Created, rootCatResp.StatusCode);
        var rootCat = (await rootCatResp.Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;

        var childCatResp = await staffClient.PostAsJsonAsync("/nextgen/api/v1/admin/categories",
            new CategoryPayloadRequest(rootCat.CategoryId, "iPhone", "iphone", "Apple iPhone", true, null));
        Assert.Equal(HttpStatusCode.Created, childCatResp.StatusCode);
        var childCat = (await childCatResp.Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;

        // Staff không được phép xóa danh mục (chỉ ADMIN mới được -> 403)
        var staffDeleteCat = await staffClient.DeleteAsync($"/nextgen/api/v1/admin/categories/{childCat.CategoryId}");
        Assert.Equal(HttpStatusCode.Forbidden, staffDeleteCat.StatusCode);

        // 2. Tạo thương hiệu gắn với danh mục cha
        var brandResp = await adminClient.PostAsJsonAsync("/nextgen/api/v1/admin/brands",
            new BrandPayloadRequest("Apple", "apple", "https://cdn.techora.vn/apple.png", null, "Apple Inc", true, [rootCat.CategoryId]));
        Assert.Equal(HttpStatusCode.Created, brandResp.StatusCode);
        var brand = (await brandResp.Content.ReadFromJsonAsync<ApiResponse<BrandItemDto>>(JsonOpts))!.Data!;

        var filteredBrands = await (await publicClient.GetAsync($"/nextgen/api/v1/brands?categoryId={rootCat.CategoryId}"))
            .Content.ReadFromJsonAsync<ApiResponse<List<BrandItemDto>>>(JsonOpts);
        Assert.Single(filteredBrands!.Data!);

        // 3. Tạo sản phẩm kèm biến thể và thông số thuộc danh mục con
        var prodResp = await staffClient.PostAsJsonAsync("/nextgen/api/v1/admin/products", new CreateAdminProductRequest(
            childCat.CategoryId,
            brand.BrandId,
            "iPhone 16 Pro Max",
            "Flagship Titanium",
            "Bảo hành 12 tháng chính hãng TECHORA",
            "ACTIVE",
            [new CreateProductImageRequest("https://cdn.techora.vn/ip16.jpg", true, 0, null, null)],
            [new CreateProductSpecRequest("Màn hình", "Kích thước", "6.9 inch Super Retina XDR", 0)],
            [new CreateProductVariantRequest("IP16PM-256-TI", "Titan Sa Mạc", 8, 256, null, null, 34990000m, 32990000m, 34990000m, 15, 3, null)]));
        Assert.Equal(HttpStatusCode.Created, prodResp.StatusCode);
        var product = (await prodResp.Content.ReadFromJsonAsync<ApiResponse<ProductDto>>(JsonOpts))!.Data!;
        Assert.Equal(32990000m, product.MinPrice);
        Assert.Single(product.Variants);
        Assert.Equal(15, product.Variants[0].AvailableQty);

        // Tìm kiếm public theo danh mục cha phải trả về cả sản phẩm ở danh mục con
        var listResp = await (await publicClient.GetAsync($"/nextgen/api/v1/products?categoryId={rootCat.CategoryId}&search=iPhone"))
            .Content.ReadFromJsonAsync<ApiResponse<ProductListResponseDto>>(JsonOpts);
        Assert.Single(listResp!.Data!.Items);

        // 4. Khách chưa mua hàng hoặc đơn chưa giao thì bị chặn đánh giá (403); giao xong mới đánh giá được
        var unverifiedResp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/reviews",
            new CreateReviewRequest(product.ProductId, null, 5, "Chưa mua nhưng thử đánh giá", null, null));
        Assert.Equal(HttpStatusCode.Forbidden, unverifiedResp.StatusCode);

        var orderCreateResp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/orders",
            new CreateOrderRequest(
                "Khách Mua Hàng",
                "0953333333",
                "123 Nguyễn Trãi, TP.HCM",
                PaymentMethod: "COD",
                ShippingMethod: "standard",
                ShippingFee: 0m,
                BuyNow: true,
                Items: [new OrderItemRequest(product.Variants[0].VariantId, 1)]));
        Assert.Equal(HttpStatusCode.Created, orderCreateResp.StatusCode);
        var createdOrder = (await orderCreateResp.Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts))!.Data!;

        var orderDetailResp = await customerClient.GetAsync($"/nextgen/api/v1/orders/{createdOrder.OrderId}");
        Assert.Equal(HttpStatusCode.OK, orderDetailResp.StatusCode);
        var orderDetail = (await orderDetailResp.Content.ReadFromJsonAsync<ApiResponse<OrderDetailResponseDto>>(JsonOpts))!.Data!;
        var orderItemId = orderDetail.Items[0].OrderItemId;

        var pendingOrderRevResp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/reviews",
            new CreateReviewRequest(product.ProductId, orderItemId, 5, "Đơn chưa giao đã đánh giá", null, null));
        Assert.Equal(HttpStatusCode.Forbidden, pendingOrderRevResp.StatusCode);

        var confirmOrderResp = await staffClient.PostAsJsonAsync(
            $"/nextgen/api/v1/admin/orders/{createdOrder.OrderId}/confirm",
            new ConfirmOrderRequest("GHN", "Xác nhận giao"));
        Assert.Equal(HttpStatusCode.OK, confirmOrderResp.StatusCode);
        var confirmedOrder = (await confirmOrderResp.Content.ReadFromJsonAsync<ApiResponse<ConfirmOrderResponseDto>>(JsonOpts))!.Data!;

        var packOrderResp = await staffClient.PostAsJsonAsync(
            $"/nextgen/api/v1/admin/orders/{createdOrder.OrderId}/pack-export",
            new PackExportOrderRequest("Đóng gói"));
        Assert.Equal(HttpStatusCode.OK, packOrderResp.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await staffClient.PutAsJsonAsync(
            $"/nextgen/api/v1/admin/shipments/{confirmedOrder.ShipmentId}/status",
            new ShipmentStatusUpdateRequest("IN_TRANSIT", "Đang giao"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staffClient.PutAsJsonAsync(
            $"/nextgen/api/v1/admin/shipments/{confirmedOrder.ShipmentId}/status",
            new ShipmentStatusUpdateRequest("DELIVERED", "Đã giao", CodCollected: true))).StatusCode);

        var revResp = await customerClient.PostAsJsonAsync("/nextgen/api/v1/reviews",
            new CreateReviewRequest(product.ProductId, orderItemId, 5, "Máy rất đẹp, giao nhanh 2H!", null, null));
        Assert.Equal(HttpStatusCode.Created, revResp.StatusCode);
        var review = (await revResp.Content.ReadFromJsonAsync<ApiResponse<ReviewItemDto>>(JsonOpts))!.Data!;
        Assert.True(review.IsVerifiedPurchase);

        var replyResp = await staffClient.PutAsJsonAsync($"/nextgen/api/v1/admin/reviews/{review.ReviewId}/reply",
            new ReplyReviewRequest("TECHORA cảm ơn bạn đã ủng hộ!"));
        Assert.Equal(HttpStatusCode.OK, replyResp.StatusCode);

        var pubRevs = await (await publicClient.GetAsync($"/nextgen/api/v1/reviews/product/{product.ProductId}"))
            .Content.ReadFromJsonAsync<ApiResponse<ProductReviewsResponseDto>>(JsonOpts);
        Assert.Equal(1, pubRevs!.Data!.TotalReviews);
        Assert.Equal(5.0, pubRevs.Data.AverageRating);

        // Ẩn đánh giá xong thì số lượng hiển thị public phải về 0
        var hideResp = await staffClient.PatchAsJsonAsync($"/nextgen/api/v1/admin/reviews/{review.ReviewId}/visibility",
            new UpdateReviewVisibilityRequest("HIDDEN"));
        Assert.Equal(HttpStatusCode.OK, hideResp.StatusCode);

        var pubRevsAfterHide = await (await publicClient.GetAsync($"/nextgen/api/v1/reviews/product/{product.ProductId}"))
            .Content.ReadFromJsonAsync<ApiResponse<ProductReviewsResponseDto>>(JsonOpts);
        Assert.Equal(0, pubRevsAfterHide!.Data!.TotalReviews);
    }

    [Fact]
    public async Task Storage_PresignedUrls_And_Confirm_Work()
    {
        using var factory = new TechoraApiFactory();
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.st@techora.vn", "0954444444", UserRole.STAFF);

        var presignResp = await staffClient.PostAsJsonAsync("/nextgen/api/v1/storage/presigned-urls",
            new CreatePresignedUrlsRequest("PRODUCTS", 1, null, [new PresignedFileSpec("iphone.png", "image/png", 102400)]));
        Assert.Equal(HttpStatusCode.OK, presignResp.StatusCode);
        var items = (await presignResp.Content.ReadFromJsonAsync<ApiResponse<List<StoragePresignedUploadItemDto>>>(JsonOpts))!.Data!;
        Assert.Single(items);

        var confirmResp = await staffClient.PostAsJsonAsync("/nextgen/api/v1/storage/confirm",
            new ConfirmUploadRequest(items[0].UploadId, items[0].ObjectKey, true, 0));
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
        var confirmed = (await confirmResp.Content.ReadFromJsonAsync<ApiResponse<StorageFileResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal("CONFIRMED", confirmed.Status);
    }

    [Fact]
    public async Task ProductSearch_Supports_Tokens_AccentInsensitive_Sku_And_Relevance()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.search@techora.vn", "0955555551", UserRole.ADMIN);
        var publicClient = factory.CreateClient();

        var catResp = await adminClient.PostAsJsonAsync("/nextgen/api/v1/admin/categories",
            new CategoryPayloadRequest(null, "Điện thoại", "dien-thoai-search", "Smartphone", true, null));
        var cat = (await catResp.Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;

        var brandResp = await adminClient.PostAsJsonAsync("/nextgen/api/v1/admin/brands",
            new BrandPayloadRequest("Apple", "apple-search", null, null, null, true, [cat.CategoryId]));
        var brand = (await brandResp.Content.ReadFromJsonAsync<ApiResponse<BrandItemDto>>(JsonOpts))!.Data!;

        // Sản phẩm 1: khớp một phần ("Apple" + "15" qua ốp lưng)
        await adminClient.PostAsJsonAsync("/nextgen/api/v1/admin/products", new CreateAdminProductRequest(
            cat.CategoryId, brand.BrandId, "Ốp lưng MagSafe cho 15 Series", null, null, "ACTIVE",
            null, null, [new CreateProductVariantRequest("CASE-IP15-CLR", "Trong suốt", null, null, null, null, 990000m, 790000m, 990000m, 10, 2, null)]));

        // Sản phẩm 2: khớp chính xác cụm "iPhone 15"
        await adminClient.PostAsJsonAsync("/nextgen/api/v1/admin/products", new CreateAdminProductRequest(
            cat.CategoryId, brand.BrandId, "iPhone 15 Pro Max", null, null, "ACTIVE",
            null, null, [new CreateProductVariantRequest("IP15PM-256-TI", "Titan", 8, 256, null, null, 30990000m, 28990000m, 30990000m, 10, 2, null)]));

        // 1. Tìm kiếm không dấu trên danh mục tiếng Việt có dấu + tên hãng
        var accentSearch = await (await publicClient.GetAsync("/nextgen/api/v1/products?search=dien%20thoai%20apple"))
            .Content.ReadFromJsonAsync<ApiResponse<ProductListResponseDto>>(JsonOpts);
        Assert.Equal(2, accentSearch!.Data!.Total);

        // 2. Tìm theo nhiều token kết hợp hãng + đời máy ("apple 15") và kiểm tra ranking
        var multiToken = await (await publicClient.GetAsync("/nextgen/api/v1/products?search=iphone%2015&sortBy=relevance"))
            .Content.ReadFromJsonAsync<ApiResponse<ProductListResponseDto>>(JsonOpts);
        Assert.Single(multiToken!.Data!.Items);
        Assert.Equal("iPhone 15 Pro Max", multiToken.Data.Items[0].Name);

        // 3. Tìm theo mã SKU biến thể
        var skuSearch = await (await publicClient.GetAsync("/nextgen/api/v1/products?search=IP15PM-256-TI"))
            .Content.ReadFromJsonAsync<ApiResponse<ProductListResponseDto>>(JsonOpts);
        Assert.Single(skuSearch!.Data!.Items);
        Assert.Equal("iPhone 15 Pro Max", skuSearch.Data.Items[0].Name);
    }
}
