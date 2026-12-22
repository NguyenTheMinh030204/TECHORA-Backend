using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Techora.Catalog.DTOs;
using Techora.Identity.DTOs;
using Techora.Identity.Entities;
using Techora.Ordering.DTOs;
using Techora.Shared.Contracts;

namespace Techora.Tests;

public sealed class Phase8SecurityAndHardeningTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private static async Task<HttpClient> CreateAuthenticatedClientAsync(
        TechoraApiFactory factory, string email, string phone, UserRole role)
    {
        await factory.SeedUserAsync(email, phone, "Techora@123", role);
        var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginInitiateRequest(email, "Techora@123"));
        loginResp.EnsureSuccessStatusCode();
        var body = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginInitiateResponse>>(JsonOpts);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Data!.AccessToken);
        return client;
    }

    [Fact]
    public async Task Storage_CustomerCannotUploadToProductsBucket_And_SvgIsRejected()
    {
        using var factory = new TechoraApiFactory();
        var customerClient = await CreateAuthenticatedClientAsync(factory, "cust.st@techora.vn", "0991111111", UserRole.CUSTOMER);
        var staffClient = await CreateAuthenticatedClientAsync(factory, "staff.st2@techora.vn", "0991111112", UserRole.STAFF);

        var forbiddenResp = await customerClient.PostAsJsonAsync("/api/v1/storage/presigned-urls",
            new CreatePresignedUrlsRequest("PRODUCTS", 1, null, [new PresignedFileSpec("test.png", "image/png", 1024)]));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);

        var svgResp = await staffClient.PostAsJsonAsync("/api/v1/storage/presigned-urls",
            new CreatePresignedUrlsRequest("PRODUCTS", 1, null, [new PresignedFileSpec("xss.svg", "image/svg+xml", 1024)]));
        Assert.Equal(HttpStatusCode.BadRequest, svgResp.StatusCode);
    }

    [Fact]
    public async Task Catalog_PublicEndpoints_HideNonVisibleCategoriesAndBrands()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.vis@techora.vn", "0992222221", UserRole.ADMIN);
        var publicClient = factory.CreateClient();

        var catResp = await adminClient.PostAsJsonAsync("/api/v1/admin/categories",
            new CategoryPayloadRequest(null, "Hidden Cat", "hidden-cat", null, false, null));
        var cat = (await catResp.Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;

        var brandResp = await adminClient.PostAsJsonAsync("/api/v1/admin/brands",
            new BrandPayloadRequest("Hidden Brand", "hidden-brand", null, null, null, false, [cat.CategoryId]));
        var brand = (await brandResp.Content.ReadFromJsonAsync<ApiResponse<BrandItemDto>>(JsonOpts))!.Data!;

        var pubCats = await (await publicClient.GetAsync("/api/v1/categories?includeHidden=true"))
            .Content.ReadFromJsonAsync<ApiResponse<List<CategoryItemDto>>>(JsonOpts);
        Assert.DoesNotContain(pubCats!.Data!, c => c.CategoryId == cat.CategoryId);
        Assert.Equal(HttpStatusCode.NotFound, (await publicClient.GetAsync($"/api/v1/categories/{cat.CategoryId}")).StatusCode);

        var pubBrands = await (await publicClient.GetAsync("/api/v1/brands?includeHidden=true"))
            .Content.ReadFromJsonAsync<ApiResponse<List<BrandItemDto>>>(JsonOpts);
        Assert.DoesNotContain(pubBrands!.Data!, b => b.BrandId == brand.BrandId);
        Assert.Equal(HttpStatusCode.NotFound, (await publicClient.GetAsync($"/api/v1/brands/{brand.BrandId}")).StatusCode);
    }

    [Fact]
    public async Task Reviews_FakeOrderItemId_IsRejectedWith403()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.rev@techora.vn", "0993333331", UserRole.ADMIN);
        var custClient = await CreateAuthenticatedClientAsync(factory, "cust.rev@techora.vn", "0993333332", UserRole.CUSTOMER);

        var cat = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/categories",
            new CategoryPayloadRequest(null, "Cat Rev", "cat-rev", null, true, null)))
            .Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;
        var brand = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/brands",
            new BrandPayloadRequest("Brand Rev", "brand-rev", null, null, null, true, [cat.CategoryId])))
            .Content.ReadFromJsonAsync<ApiResponse<BrandItemDto>>(JsonOpts))!.Data!;
        var prod = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/products",
            new CreateAdminProductRequest(cat.CategoryId, brand.BrandId, "Prod Rev", null, null, "ACTIVE", null, null,
                [new CreateProductVariantRequest("SKU-REV-1", "Black", null, null, null, null, 1000000m, 1000000m, 1000000m, 5, 1, null)])))
            .Content.ReadFromJsonAsync<ApiResponse<ProductDto>>(JsonOpts))!.Data!;

        var revResp = await custClient.PostAsJsonAsync("/api/v1/reviews",
            new CreateReviewRequest(prod.ProductId, 999999, 5, "Fake verified review", null, null));
        Assert.Equal(HttpStatusCode.Forbidden, revResp.StatusCode);
    }

    [Fact]
    public async Task Auth_ForgotPassword_DoesNotEnumerateMissingAccounts()
    {
        using var factory = new TechoraApiFactory();
        var client = factory.CreateClient();

        var resp = await client.PostAsJsonAsync("/api/v1/auth/forgot-password",
            new ForgotPasswordRequest("nobody-exists@techora.vn"));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<ForgotPasswordResponse>>(JsonOpts);
        Assert.NotNull(body?.Data);
        Assert.Equal(string.Empty, body!.Data!.ResetToken);
    }

    [Fact]
    public async Task Orders_CreateOrder_ComputesExpressShippingFeeServerSide()
    {
        using var factory = new TechoraApiFactory();
        var adminClient = await CreateAuthenticatedClientAsync(factory, "admin.ship@techora.vn", "0994444441", UserRole.ADMIN);
        var custClient = await CreateAuthenticatedClientAsync(factory, "cust.ship@techora.vn", "0994444442", UserRole.CUSTOMER);

        var cat = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/categories",
            new CategoryPayloadRequest(null, "Cat Ship", "cat-ship", null, true, null)))
            .Content.ReadFromJsonAsync<ApiResponse<CategoryItemDto>>(JsonOpts))!.Data!;
        var brand = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/brands",
            new BrandPayloadRequest("Brand Ship", "brand-ship", null, null, null, true, [cat.CategoryId])))
            .Content.ReadFromJsonAsync<ApiResponse<BrandItemDto>>(JsonOpts))!.Data!;
        var prod = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/products",
            new CreateAdminProductRequest(cat.CategoryId, brand.BrandId, "Prod Ship", null, null, "ACTIVE", null, null,
                [new CreateProductVariantRequest("SKU-SHIP-1", "Silver", null, null, null, null, 2000000m, 2000000m, 2000000m, 5, 1, null)])))
            .Content.ReadFromJsonAsync<ApiResponse<ProductDto>>(JsonOpts))!.Data!;

        var orderResp = await custClient.PostAsJsonAsync("/api/v1/orders", new CreateOrderRequest(
            RecipientName: "Nguyen Van B",
            RecipientPhone: "0994444442",
            ShippingAddress: "123 Nguyen Hue, HCM",
            PaymentMethod: "COD",
            ShippingMethod: "express",
            ShippingFee: 0m,
            Items: [new OrderItemRequest(prod.Variants[0].VariantId, 1)]));

        Assert.Equal(HttpStatusCode.Created, orderResp.StatusCode);
        var created = (await orderResp.Content.ReadFromJsonAsync<ApiResponse<CreateOrderResponseDto>>(JsonOpts))!.Data!;
        Assert.Equal(50000m, created.ShippingFee);
        Assert.Equal(2050000m, created.TotalAmount);
    }
}
