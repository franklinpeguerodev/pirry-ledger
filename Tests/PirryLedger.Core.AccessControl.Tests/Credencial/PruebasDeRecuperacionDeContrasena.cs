using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using PirryLedger.Core.Contracts.Notifications;
using PirryLedger.Core.Contracts.Permissions;

namespace PirryLedger.Core.AccessControl.Tests.Credencial;

// RF-CA-09, RF-CA-10 y RF-CA-11, y docs/adr/014-password-change-permission.md.
//
// Lo que estas pruebas fijan, y que cambio con ADR 014:
//
// - Un Standard NO recibe codigo al pedir la recuperacion: se crea una
//   solicitud ResetPassword y el codigo sale cuando un Administrator la aprueba.
// - Un Administrator esta exento y recibe su codigo de inmediato, porque con un
//   solo Administrator RF-GP-07 haria imposible aprobar su propia solicitud.
// - El código vence con la vigencia que recibe el emisor.
// - Completar la recuperacion consume la concesion una sola vez.
public sealed class PruebasDeRecuperacionDeContrasena
{
    private static readonly DateTime utcNow = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
    private const string StandardEmail = "empleado@ejemplo.com";
    private const string AdminEmail = "admin@ejemplo.com";
    private const string OldPassword = "old12345";
    private const string NewPassword = "new12345";

    private static Escenario CrearEscenario(Role role = Role.Standard, TimeSpan? validity = null)
    {
        var clock = new FakeClock(utcNow);
        var users = new FakeUserRepository();
        var email = role == Role.Administrator ? AdminEmail : StandardEmail;
        var user = users.Create("Ana", email, $"hash:{OldPassword}", utcNow, active: true, role: role);
        var codes = new InMemoryRecoveryCodeRepository();
        var queue = new InMemoryEmailQueue();
        var hasher = new FakePasswordHasher();
        var issuer = new PasswordResetIssuer(
            users, codes, queue, clock, validity ?? TimeSpan.FromHours(4), new ImmediateApplicationTransaction());
        var permissions = new FakePermissionAuthority(
            PermissionNames.ResetPassword,
            PermissionNames.ChangePassword);
        var requests = new FakePermissionRequestGateway();
        var auditWriter = new RecordingAuditWriter();
        var caso = new PasswordRecovery(
            users, codes, issuer, permissions, requests, clock, hasher,
            auditWriter, new ImmediateApplicationTransaction());

        return new Escenario(clock, users, user, codes, queue, permissions, requests, issuer, caso, auditWriter);
    }

    // Extrae el codigo en claro del cuerpo del correo. Solo vive ahi.
    private static string CodigoDelCorreo(QueuedEmail email) =>
        email.Body.Split('\n', StringSplitOptions.TrimEntries)
            .Single(line => line.Length == OneTimeCodeGenerator.LengthInBytes * 2);

    [Fact]
    public async Task UnEstandarNoRecibeCodigoHastaQueUnAdministradorAprueba()
    {
        var escenario = CrearEscenario();

        await escenario.Caso.RequestAsync(StandardEmail);

        // ADR 014, decision 2: ni correo ni codigo todavia.
        Assert.Empty(escenario.Queue.Emails);
        Assert.Empty(escenario.Codes.Saved);

        // Lo que si ocurrio: la solicitud quedo pendiente.
        var pendiente = Assert.Single(escenario.Requests.Pending);
        Assert.Equal(escenario.User.Id, pendiente.RequesterId);
        Assert.Equal(PermissionNames.ResetPassword, pendiente.Permission);
    }

    [Fact]
    public async Task UnAdministradorRecibeSuCodigoSinAprobacion()
    {
        var escenario = CrearEscenario(Role.Administrator);

        await escenario.Caso.RequestAsync(AdminEmail);

        // ADR 014, decision 6: el Administrator esta exento.
        var correo = Assert.Single(escenario.Queue.Emails);
        Assert.Equal(AdminEmail, correo.Recipient);
        var code = Assert.Single(escenario.Codes.Saved);
        Assert.Equal(PasswordResetOrigin.Self, code.Origin);
        Assert.Equal(escenario.User.Id, code.InitiatedByUserId);
        Assert.Empty(escenario.Requests.Pending);

        // El texto del correo sigue la duracion real, no un numero escrito a mano.
        Assert.Contains("4 horas", correo.Body);

        // Y con el codigo se completa sin concesion: no hay aprobacion de nadie.
        await escenario.Caso.CompleteAsync(CodigoDelCorreo(correo), NewPassword);

        Assert.Equal($"hash:{NewPassword}", escenario.User.PasswordHash);
        var audit = Assert.Single(escenario.AuditWriter.Events);
        Assert.Equal(escenario.User.Id, audit.ActorId);
        Assert.Equal("PasswordResetCompleted", audit.Action);
        Assert.Equal("User", audit.Entity);
        Assert.Equal(escenario.User.Id, audit.EntityId);
        Assert.Equal(escenario.Clock.UtcNow, audit.OccurredAtUtc);
        Assert.Equal("Self", audit.BeforeValue.GetProperty("origin").GetString());
        Assert.Equal("Self", audit.AfterValue.GetProperty("origin").GetString());
        Assert.Equal("not-completed", audit.BeforeValue.GetProperty("resetStatus").GetString());
        Assert.Equal("completed", audit.AfterValue.GetProperty("resetStatus").GetString());
        Assert.Equal(escenario.User.Id, audit.BeforeValue.GetProperty("initiatedByUserId").GetGuid());
        Assert.Equal(escenario.User.Id, audit.AfterValue.GetProperty("initiatedByUserId").GetGuid());
        var values = audit.BeforeValue.ToString() + audit.AfterValue;
        Assert.DoesNotContain("password", values, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", values, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("code", values, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnCodigoReemplazadoMientrasSeBloqueaLaCuentaNoCambiaLaContrasena()
    {
        var escenario = CrearEscenario(Role.Administrator);
        await escenario.Caso.RequestAsync(AdminEmail);
        var anterior = CodigoDelCorreo(Assert.Single(escenario.Queue.Emails));
        escenario.Users.BeforeFindForUpdate = id =>
        {
            escenario.Users.BeforeFindForUpdate = null;
            return escenario.Issuer.IssueForcedAsync(id, Guid.NewGuid());
        };

        await Assert.ThrowsAsync<RecoveryRejectedException>(
            () => escenario.Caso.CompleteAsync(anterior, NewPassword));

        Assert.Equal($"hash:{OldPassword}", escenario.User.PasswordHash);
        Assert.Empty(escenario.AuditWriter.Events);
        Assert.Equal(PasswordResetOrigin.Administrator, Assert.Single(escenario.Codes.Saved).Origin);
    }

    [Fact]
    public async Task ElCodigoEsDeUnSoloUsoYVenceEnElInstanteConfigurado()
    {
        var vigencia = TimeSpan.FromHours(1);
        var escenario = CrearEscenario(Role.Administrator, vigencia);

        // Primer codigo: se usa una vez y no sirve una segunda.
        await escenario.Caso.RequestAsync(AdminEmail);
        var primero = CodigoDelCorreo(escenario.Queue.Emails[0]);

        escenario.Clock.Advance(vigencia - TimeSpan.FromTicks(1));
        await escenario.Caso.CompleteAsync(primero, NewPassword);
        await Assert.ThrowsAsync<RecoveryRejectedException>(
            () => escenario.Caso.CompleteAsync(primero, "other123"));

        // Segundo codigo: se deja vencer.
        await escenario.Caso.RequestAsync(AdminEmail);
        var segundo = CodigoDelCorreo(escenario.Queue.Emails[1]);
        var codigoGuardado = escenario.Codes.Saved.Single(code => !code.IsUsed);

        Assert.Equal(escenario.Clock.UtcNow.Add(vigencia), codigoGuardado.ExpiresAtUtc);
        Assert.Contains("1 hora", escenario.Queue.Emails[1].Body);
        escenario.Clock.Advance(vigencia);

        await Assert.ThrowsAsync<RecoveryRejectedException>(
            () => escenario.Caso.CompleteAsync(segundo, "other123"));
    }

    [Fact]
    public async Task ElEstandarNecesitaLaConcesionYLaConsumeUnaSolaVez()
    {
        var escenario = CrearEscenario();

        await escenario.Caso.RequestAsync(StandardEmail);

        // Simula la aprobacion: el Administrator concedio ResetPassword y el
        // codigo se emitio entonces (ApprovePermissionRequest lo hace).
        escenario.Permissions.Grant(escenario.User.Id, PermissionNames.ResetPassword);
        await escenario.Issuer.IssueSelfAsync(escenario.User.Id);

        var codigo = CodigoDelCorreo(Assert.Single(escenario.Queue.Emails));

        // Con la concesion, el codigo completa la recuperacion...
        await escenario.Caso.CompleteAsync(codigo, NewPassword);
        Assert.Equal($"hash:{NewPassword}", escenario.User.PasswordHash);

        // ...y la concesion queda consumida: el mismo codigo ya no sirve.
        Assert.False(await escenario.Permissions.UserHasPermissionAsync(
            escenario.User.Id, PermissionNames.ResetPassword));
        await Assert.ThrowsAsync<RecoveryRejectedException>(
            () => escenario.Caso.CompleteAsync(codigo, "other123"));
    }

    [Fact]
    public async Task UnaSolicitudDeCorreoDesconocidoNoHaceNada()
    {
        var escenario = CrearEscenario();

        await escenario.Caso.RequestAsync("no-existe@ejemplo.com");

        Assert.Empty(escenario.Queue.Emails);
        Assert.Empty(escenario.Codes.Saved);
        Assert.Empty(escenario.Requests.Pending);
    }

    [Theory]
    [InlineData(1, "1 hora")]
    [InlineData(4, "4 horas")]
    public void ElTextoDescribeLasHorasConfiguradas(int horas, string texto)
    {
        Assert.Equal(texto, RecoveryCodePolicy.Describe(TimeSpan.FromHours(horas)));
    }

    private sealed record Escenario(
        FakeClock Clock,
        FakeUserRepository Users,
        User User,
        InMemoryRecoveryCodeRepository Codes,
        InMemoryEmailQueue Queue,
        FakePermissionAuthority Permissions,
        FakePermissionRequestGateway Requests,
        PasswordResetIssuer Issuer,
        PasswordRecovery Caso,
        RecordingAuditWriter AuditWriter);
}
