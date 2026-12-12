using Microsoft.Extensions.DependencyInjection;
using Techora.Modules.Commerce.Services;

namespace Techora.Modules.Commerce;

public static class CommerceModuleExtensions
{
    public static IServiceCollection AddCommerceModule(this IServiceCollection services)
    {
        services.AddSingleton<IInventoryResilienceGuard, InventoryResilienceGuard>();
        services.AddScoped<IStockReservationService, StockReservationService>();
        services.AddScoped<IAdminInventoryService, AdminInventoryService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IWishlistService, WishlistService>();
        services.AddScoped<IPromotionService, PromotionService>();
        services.AddScoped<IVoucherService, VoucherService>();
        return services;
    }
}
