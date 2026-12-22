using Techora.Api.Data;
using Techora.Api.Infrastructure;
using Techora.Catalog.Data;
using Techora.Catalog.Services;
using Techora.Shared.Contracts;

namespace Techora.Api.Modules.Catalog;

public static class CatalogModuleExtensions
{
    public static IServiceCollection AddCatalogModule(this IServiceCollection services)
    {
        services.AddScoped<ICatalogDbContext>(sp => sp.GetRequiredService<TechoraDbContext>());
        services.AddScoped<MinioStorageService>();
        services.AddScoped<IStorageService>(sp => sp.GetRequiredService<MinioStorageService>());
        services.AddScoped<IMediaUrlResolver>(sp => sp.GetRequiredService<MinioStorageService>());
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IBrandService, BrandService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IReviewService, ReviewService>();
        return services;
    }
}
