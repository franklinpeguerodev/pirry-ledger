using PirryLedger.Core.Contracts.Reports;
using PirryLedger.Core.Contracts.Notifications;
using PirryLedger.Core.Contracts.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Permissions;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Permissions.Application.Ports;
using PirryLedger.Core.Permissions.Application.Services;
using PirryLedger.Core.Permissions.Application.UseCases;
using PirryLedger.Core.Permissions.Infrastructure.Persistence;
using PirryLedger.Core.Permissions.Infrastructure.Security;

namespace PirryLedger.Core.Permissions.Infrastructure;

// El modulo se registra a si mismo. El Host solo llama a este metodo y no
// necesita saber que DbContext, repositorios o autoridades existen aqui (RD-01).
public static class DependencyInjection
{
    public static IServiceCollection AddPermissions(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<PermissionsDbContext>((provider, options) =>
        {
            var shared = provider.GetService<IModuleDatabaseConnection>();
            if (shared is null) options.UseNpgsql(connectionString);
            else options.UseNpgsql(shared.Connection);
        });
        services.AddScoped<IModuleTransactionParticipant>(provider => provider.GetRequiredService<PermissionsDbContext>());

        // ADR 018: el paso de migracion de la pieza.
        services.AddScoped<PirryLedger.Core.Contracts.Persistence.IModuleMigration, Persistence.PermissionsMigration>();

        services.AddScoped<IPermissionRequestRepository, PermissionRequestRepository>();
        services.AddScoped<IPermissionGrantRepository, PermissionGrantRepository>();

        // IPermissionAuthority es el contrato que vive en Core.Contracts.
        // Aqui registramos la implementacion que vive en Infrastructure. El
        // resto del sistema pide IPermissionAuthority por DI.
        services.AddScoped<IPermissionRequestReportSource, PermissionRequestReportSource>();
        services.AddScoped<IPermissionAuthority, EfPermissionAuthority>();
        services.AddScoped<IPendingInvoiceCancellations, PendingInvoiceCancellations>();

        // ADR 012: el negocio pide el permiso en nombre del usuario a traves
        // de este contrato de Core.Contracts. La implementacion vive en
        // Application y usa los mismos puertos y el mismo reloj.
        services.AddScoped<IPermissionRequestGateway, PermissionRequestGateway>();

        // Casos de uso. Cada uno recibe sus dependencias por el constructor;
        // los puertos compartidos se resuelven mediante Core.Contracts.
        services.AddScoped<CreatePermissionRequest>(provider => new CreatePermissionRequest(
            provider.GetRequiredService<IPermissionRequestRepository>(),
            provider.GetRequiredService<IPermissionAuthority>(),
            provider.GetRequiredService<ICurrentOperationAuthorization>(),
            provider.GetRequiredService<IBranchDirectory>(),
            provider.GetRequiredService<IClock>(),
            provider.GetRequiredService<INotificationPublisher>(),
            provider.GetRequiredService<IApplicationTransaction>()));

        services.AddScoped<ListOwnPermissionRequests>(provider => new ListOwnPermissionRequests(
            provider.GetRequiredService<IPermissionRequestRepository>(),
            provider.GetRequiredService<ICurrentOperationAuthorization>()));

        services.AddScoped<ListPendingPermissionRequests>(provider => new ListPendingPermissionRequests(
            provider.GetRequiredService<IPermissionRequestRepository>(),
            provider.GetRequiredService<ICurrentOperationAuthorization>()));

        services.AddScoped<ApprovePermissionRequest>(provider => new ApprovePermissionRequest(
            provider.GetRequiredService<IPermissionRequestRepository>(),
            provider.GetRequiredService<IPermissionGrantRepository>(),
            provider.GetRequiredService<ICurrentOperationAuthorization>(),
            // ADR 014: AccessControl registra la implementacion de este contrato.
            // Permissions solo lo pide; no conoce PasswordResetIssuer.
            provider.GetRequiredService<IPasswordResetIssuer>(),
            provider.GetRequiredService<IClock>(),
            provider.GetService<IApprovedInvoiceCancellation>(),
            provider.GetRequiredService<INotificationPublisher>(),
            provider.GetRequiredService<IApplicationTransaction>(),
            provider.GetRequiredService<PirryLedger.Core.Contracts.Audit.IAuditWriter>()));

        services.AddScoped<RejectPermissionRequest>(provider => new RejectPermissionRequest(
            provider.GetRequiredService<IPermissionRequestRepository>(),
            provider.GetRequiredService<ICurrentOperationAuthorization>(),
            provider.GetRequiredService<IClock>(),
            provider.GetRequiredService<INotificationPublisher>(),
            provider.GetRequiredService<IApplicationTransaction>(),
            provider.GetRequiredService<PirryLedger.Core.Contracts.Audit.IAuditWriter>()));

        return services;
    }
}
