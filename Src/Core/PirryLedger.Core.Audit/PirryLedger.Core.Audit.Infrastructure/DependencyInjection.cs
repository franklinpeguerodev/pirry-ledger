using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Core.Audit.Application;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Persistence;

namespace PirryLedger.Core.Audit.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAudit(
        this IServiceCollection services,
        string connectionString,
        TimeZoneInfo businessTimeZone)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(businessTimeZone);

        services.AddDbContext<AuditDbContext>((provider, options) =>
        {
            var shared = provider.GetService<IModuleDatabaseConnection>();
            if (shared is null)
                options.UseNpgsql(connectionString);
            else
                options.UseNpgsql(shared.Connection);
        });
        services.AddScoped<IModuleTransactionParticipant>(provider => provider.GetRequiredService<AuditDbContext>());
        services.AddScoped<IModuleMigration, AuditMigration>();
        services.AddScoped<AuditRepository>();
        services.AddScoped<IAuditWriter>(provider => provider.GetRequiredService<AuditRepository>());
        services.AddScoped<IAuditQueryRepository>(provider => provider.GetRequiredService<AuditRepository>());
        services.AddScoped(provider => new QueryAudit(
            provider.GetRequiredService<IAuditQueryRepository>(),
            provider.GetRequiredService<PirryLedger.Core.Contracts.Auth.ICurrentOperationAuthorization>(),
            businessTimeZone));
        return services;
    }
}
