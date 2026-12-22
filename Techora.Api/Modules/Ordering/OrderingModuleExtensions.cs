using Techora.Api.Data;
using Techora.Ordering.Data;
using Techora.Ordering.Services;
using Techora.Ordering.Workers;
using Techora.Shared.Contracts;

namespace Techora.Api.Modules.Ordering;

public static class OrderingModuleExtensions
{
    public static IServiceCollection AddOrderingModule(this IServiceCollection services)
    {
        services.AddScoped<IOrderingDbContext>(sp => sp.GetRequiredService<TechoraDbContext>());
        services.AddSingleton<IQrPaymentTokenService, QrPaymentTokenService>();
        services.AddSingleton<IQrPaymentRealtimeBroadcaster, QrPaymentRealtimeBroadcaster>();

        services.AddScoped<IOrdersService, OrdersService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IShipmentService, ShipmentService>();
        services.AddScoped<IReturnService, ReturnService>();
        services.AddScoped<IOrderPurchaseVerifier, OrderPurchaseVerifier>();
        services.AddScoped<IOrderCodeLookup, OrderCodeLookup>();

        services.AddScoped<IOrderExpirationProcessor, OrderExpirationProcessor>();
        services.AddScoped<IOutboxEventDispatcher, InProcessOutboxEventDispatcher>();
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();

        services.AddHostedService<OrderExpirationBackgroundService>();
        services.AddHostedService<OutboxPublisherBackgroundService>();
        return services;
    }
}
