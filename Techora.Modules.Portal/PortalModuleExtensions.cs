using Microsoft.Extensions.DependencyInjection;
using Techora.Modules.Portal.Services;

namespace Techora.Modules.Portal;

public static class PortalModuleExtensions
{
    public static IServiceCollection AddPortalModule(this IServiceCollection services)
    {
        services.AddScoped<IFaqService, FaqService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ISupportTicketService, SupportTicketService>();
        services.AddScoped<IChatService, ChatService>();
        services.AddScoped<IAdminAuditLogService, AdminAuditLogService>();
        services.AddScoped<IAdminReportsService, AdminReportsService>();
        services.AddSingleton<IPortalSseBroadcaster, PortalSseBroadcaster>();
        return services;
    }
}
