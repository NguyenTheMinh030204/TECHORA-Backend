using Techora.Api.Data;
using Techora.Identity.Data;
using Techora.Identity.Services;

namespace Techora.Api.Modules.Identity;

public static class IdentityModuleExtensions
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        services.AddScoped<IIdentityDbContext>(sp => sp.GetRequiredService<TechoraDbContext>());
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<IUsersService, UsersService>();
        services.AddScoped<IAdminUsersService, AdminUsersService>();
        return services;
    }
}
