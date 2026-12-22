using Techora.Api.Data;
using Techora.Commerce.Data;
using Techora.Commerce.Services;
using Techora.Shared.Contracts;

namespace Techora.Api.Modules.Commerce;

public static class CommerceModuleExtensions
{
    public static IServiceCollection AddCommerceModule(this IServiceCollection services)
    {
        services.AddScoped<ICommerceDbContext>(sp => sp.GetRequiredService<TechoraDbContext>());
        services.AddSingleton<IInventoryResilienceGuard, InventoryResilienceGuard>();
        services.AddScoped<IStockReservationService, StockReservationService>();
        services.AddScoped<IAdminInventoryService, AdminInventoryService>();
        services.AddScoped<ImeiService>();
        services.AddScoped<IImeiService>(sp => sp.GetRequiredService<ImeiService>());
        services.AddScoped<IImeiManager>(sp => sp.GetRequiredService<ImeiService>());
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IWishlistService, WishlistService>();
        services.AddScoped<IPromotionService, PromotionService>();
        services.AddScoped<IVoucherService, VoucherService>();
        return services;
    }
}
