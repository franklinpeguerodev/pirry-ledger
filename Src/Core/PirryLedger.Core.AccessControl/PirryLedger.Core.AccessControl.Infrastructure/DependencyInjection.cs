using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Notifications;
using PirryLedger.Core.Contracts.Permissions;
using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Core.AccessControl.Infrastructure;

// El modulo se registra a si mismo. El Host solo llama a este metodo y no
// necesita saber que DbContext, repositorios o casos de uso existen aqui (RD-01).
public static class DependencyInjection
{
    public static IServiceCollection AddAccessControl(
        this IServiceCollection services,
        string connectionString,
        string baseUrl,
        TimeSpan sessionLifetime,
        TimeSpan recoveryLifetime)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);

        services.AddDbContext<AccessControlDbContext>((provider, options) =>
        {
            var shared = provider.GetService<IModuleDatabaseConnection>();
            if (shared is null) options.UseNpgsql(connectionString);
            else options.UseNpgsql(shared.Connection);
        });
        services.AddScoped<IModuleTransactionParticipant>(provider => provider.GetRequiredService<AccessControlDbContext>());

        // ADR 018: el paso de migracion de la pieza.
        services.AddScoped<PirryLedger.Core.Contracts.Persistence.IModuleMigration, Persistence.AccessControlMigration>();

        // RF-CA-02: una sola implementacion de hash en el sistema. La registrada
        // aqui es la unica capa que ve el paquete de Argon2id.
        services.AddSingleton<Argon2Parameters>();
        services.AddSingleton<IPasswordHasher, Argon2idPasswordHasher>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<INotificationRecipientDirectory, NotificationRecipientDirectory>();
        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<IBranchDirectory, BranchDirectory>();
        services.AddScoped<IBranchScopeAccessor, BranchScopeAccessor>();
        services.AddScoped<IActivationTokenRepository, ActivationTokenRepository>();
        services.AddScoped<IRecoveryCodeRepository, RecoveryCodeRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();

        services.AddScoped<CreateUserByAdministrator>(provider => new CreateUserByAdministrator(
            provider.GetRequiredService<IUserRepository>(),
            provider.GetRequiredService<IActivationTokenRepository>(),
            provider.GetRequiredService<IPasswordHasher>(),
            provider.GetRequiredService<IEmailQueue>(),
            provider.GetRequiredService<Authenticate>(),
            provider.GetRequiredService<IClock>(),
            baseUrl,
            provider.GetRequiredService<IBranchRepository>()));

        services.AddScoped<ActivateAccount>();

        // La sesión vence en la fecha fijada al emitirla (ADR 001).
        services.AddScoped<Login>(provider => new Login(
            provider.GetRequiredService<IUserRepository>(),
            provider.GetRequiredService<ISessionRepository>(),
            provider.GetRequiredService<IPasswordHasher>(),
            provider.GetRequiredService<IClock>(),
            sessionLifetime));

        services.AddScoped<Logout>();
        services.AddScoped<Authenticate>(provider => new Authenticate(
            provider.GetRequiredService<ISessionRepository>(),
            provider.GetRequiredService<IUserRepository>(),
            provider.GetRequiredService<IClock>(),
            provider.GetRequiredService<IPermissionAuthority>()));

        // RF-CA-05, RF-CA-08, RF-CA-20 y RF-CA-21. Los tres casos de uso reciben
        // Authenticate y no el repositorio de sesiones: el rechazo de role tiene que
        // salir del punto unico (RoleRequirements) y no de una comprobacion que
        // cada endpoint pudiera escribir de su forma.
        services.AddScoped<ListUsers>();
        services.AddScoped<ChangeUserRole>();
        services.AddScoped<DeactivateUser>();
        services.AddScoped<UnlockUser>();

        // RF-CA-17. No necesita IPasswordHasher: el reenvio no toca la contrasena.
        services.AddScoped<ResendActivationLink>(provider => new ResendActivationLink(
            provider.GetRequiredService<IUserRepository>(),
            provider.GetRequiredService<IActivationTokenRepository>(),
            provider.GetRequiredService<IEmailQueue>(),
            provider.GetRequiredService<IClock>(),
            baseUrl));

        // Primer Administrator (docs/adr/002-first-administrator.md). El Host lo
        // resuelve y lo ejecuta en el arranque, no hay endpoint ni comando para
        // dispararlo: no es una operation de negocio, es parte del despliegue.
        services.AddScoped<SeedFirstAdministrator>();
        services.AddScoped<EnsureGlobalBranch>();
        services.AddScoped<CreateBranch>();
        services.AddScoped<UpdateBranch>();
        services.AddScoped<AssignUserBranch>();
        services.AddScoped<ListBranches>();

        services.AddScoped<PasswordResetIssuer>(provider => new PasswordResetIssuer(
            provider.GetRequiredService<IUserRepository>(),
            provider.GetRequiredService<IRecoveryCodeRepository>(),
            provider.GetRequiredService<IEmailQueue>(),
            provider.GetRequiredService<IClock>(),
            recoveryLifetime,
            provider.GetRequiredService<PirryLedger.Core.Contracts.Persistence.IApplicationTransaction>()));

        // ADR 014: el contrato que consume la pieza de Permissions al aprobar un
        // ResetPassword. La implementacion es de esta pieza; Permissions solo ve
        // la interfaz de Core.Contracts.
        services.AddScoped<IPasswordResetIssuer>(provider =>
            provider.GetRequiredService<PasswordResetIssuer>());

        services.AddScoped<PasswordRecovery>(provider => new PasswordRecovery(
            provider.GetRequiredService<IUserRepository>(),
            provider.GetRequiredService<IRecoveryCodeRepository>(),
            provider.GetRequiredService<IPasswordResetIssuer>(),
            provider.GetRequiredService<IPermissionAuthority>(),
            provider.GetRequiredService<IPermissionRequestGateway>(),
            provider.GetRequiredService<IClock>(),
            provider.GetRequiredService<IPasswordHasher>(),
            provider.GetRequiredService<PirryLedger.Core.Contracts.Audit.IAuditWriter>(),
            provider.GetRequiredService<PirryLedger.Core.Contracts.Persistence.IApplicationTransaction>()));

        services.AddScoped<ForcePasswordReset>(provider => new ForcePasswordReset(
            provider.GetRequiredService<IUserRepository>(),
            provider.GetRequiredService<Authenticate>(),
            provider.GetRequiredService<IPermissionAuthority>(),
            provider.GetRequiredService<IPasswordResetIssuer>(),
            provider.GetRequiredService<IClock>(),
            provider.GetRequiredService<IPasswordHasher>(),
            provider.GetRequiredService<PirryLedger.Core.Contracts.Audit.IAuditWriter>(),
            provider.GetRequiredService<PirryLedger.Core.Contracts.Persistence.IApplicationTransaction>()));

        services.AddScoped<ChangeOwnPassword>();

        return services;
    }
}
