using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Core.Audit.Application;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Persistence;

namespace PirryLedger.Core.Audit.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAudit(this IServiceCollection services, TimeZoneInfo businessZone)
    {
        services.AddDbContext<AuditDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<IModuleDatabaseConnection>().Connection));
        services.AddScoped<IModuleTransactionParticipant>(provider => provider.GetRequiredService<AuditDbContext>());
        services.AddScoped<IModuleMigration, AuditMigration>();
        services.AddScoped<AuditRepository>();
        services.AddScoped<IAuditWriter>(provider => provider.GetRequiredService<AuditRepository>());
        services.AddScoped<IAuditReader>(provider => provider.GetRequiredService<AuditRepository>());
        services.AddScoped(provider => new QueryAudit(
            provider.GetRequiredService<PirryLedger.Core.Contracts.Auth.ICurrentOperationAuthorization>(),
            provider.GetRequiredService<IAuditReader>(), businessZone));
        return services;
    }
}

internal sealed class AuditMigration(AuditDbContext context) : IModuleMigration
{
    public string Name => "Audit";

    public Task ApplyAsync(CancellationToken cancellationToken) => context.Database.MigrateAsync(cancellationToken);
}
