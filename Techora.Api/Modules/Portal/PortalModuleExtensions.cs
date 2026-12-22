using Techora.Api.Data;
using Techora.Portal.Data;
using Techora.Portal.Services;
using Techora.Shared.Contracts;

namespace Techora.Api.Modules.Portal;

public static class PortalModuleExtensions
{
    public static IServiceCollection AddPortalModule(this IServiceCollection services)
    {
        services.AddScoped<IPortalDbContext>(sp => sp.GetRequiredService<TechoraDbContext>());
        services.AddScoped<IFaqService, FaqService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ISupportTicketService, SupportTicketService>();
        services.AddScoped<IChatService, ChatService>();
        services.AddScoped<IAdminAuditLogService, AdminAuditLogService>();
        services.AddScoped<IAdminReportsService, AdminReportsService>();
        services.AddSingleton<IPortalSseBroadcaster, PortalSseBroadcaster>();
        services.AddSingleton<IStorefrontRealtimeNotifier, SignalRStorefrontRealtimeNotifier>();
        services.AddSingleton<IAdminRealtimeNotifier, PortalAdminRealtimeNotifier>();
        return services;
    }
}
