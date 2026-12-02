using PirryLedger.Core.Contracts.Permissions;
using PirryLedger.Core.Permissions.Application.Exceptions;
using PirryLedger.Core.Permissions.Application.UseCases;
using PirryLedger.Core.Permissions.Domain.Enums;

namespace PirryLedger.Core.Permissions.Tests.CasosDeUso;

// RF-GP-03 + RF-GP-05 + RF-GP-06 + RF-GP-07: aprobar pasa por tres mutaciones
// en una sola operacion (Pending -> Approved -> Applied + INSERT en
// per_permission_grants). La regla de auto-resolucion (RF-GP-07) compara
// identidades (Id), no roles.
public sealed class PruebasDeApprovePermissionRequest
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AprobacionSinAutorizacionVigenteDejaSolicitudYConcesionesIntactas(bool closeSession)
    {
        var (scenario, requests, grants, _, useCase, standardToken, adminToken) = await BuildAsync();
        var requestId = await CreatePendingAsync(scenario, requests, standardToken);
        var operation = closeSession
            ? PirryLedger.Core.Contracts.Auth.Operation.ApprovePermissionRequest
            : PirryLedger.Core.Contracts.Auth.Operation.RejectPermissionRequest;
        await scenario.Authenticate.AuthorizeOperationAsync(adminToken, operation);
        scenario.Authorization.Autorizar(operation, adminToken);
        if (closeSession)
            await new PirryLedger.Core.AccessControl.Application.Logout(scenario.Sessions, scenario.Clock).ExecuteAsync(adminToken);
        var previousSaves = requests.SavedCount;

        var error = await Record.ExceptionAsync(() => useCase.ExecuteAsync(requestId));

        if (closeSession)
            Assert.IsType<PirryLedger.Core.AccessControl.Application.InvalidSessionException>(error);
        else
            Assert.IsType<PirryLedger.Core.AccessControl.Application.InsufficientRoleException>(error);
        Assert.Equal(PermissionRequestState.Pending, (await requests.FindByIdAsync(requestId))!.State);
        Assert.Equal(previousSaves, requests.SavedCount);
        Assert.Equal(0, grants.SavedCount);
    }

    private const string PermissionName = PermissionNames.ChangePassword;

    [Fact]
    public async Task AprobarUnaSolicitudDeUnPermisoRetiradoConservaSuEstadoYNoConcedeNada()
    {
        var (escenario, requests, grants, _, caso, _, adminToken) = await BuildAsync();
        var request = requests.Create(escenario.Standard.Id, "ViewSalesSummary", escenario.Clock.UtcNow);

        var error = await Assert.ThrowsAsync<PermissionRequestRejectedException>(
            () => escenario.EjecutarAsync(caso, adminToken, request.Id, CancellationToken.None));

        Assert.Equal("El permiso solicitado ya no está disponible.", error.Message);
        Assert.Equal(PermissionRequestState.Pending, request.State);
        Assert.Equal(0, requests.SavedCount);
        Assert.Equal(0, grants.SavedCount);
        Assert.Empty(escenario.AuditWriter.Events);
    }

    // Helper: escenario + repositorios + caso de uso de aprobacion.
    private static async Task<(EscenarioDePermisos escenario, FakePermissionRequestRepository requests, FakePermissionGrantRepository grants, FakePasswordResetIssuer issuer, ApprovePermissionRequest caso, string standardToken, string adminToken)>
        BuildAsync()
    {
        var escenario = new EscenarioDePermisos();
        var standardToken = await escenario.OpenStandardSessionAsync();
        var adminToken = await escenario.OpenAdminSessionAsync();
        var requests = new FakePermissionRequestRepository();
        var grants = new FakePermissionGrantRepository();
        var issuer = new FakePasswordResetIssuer();
        var caso = new ApprovePermissionRequest(
            requests, grants, escenario.Authorization, issuer, escenario.Clock,
            escenario.AuditWriter, escenario.Transaction);
        return (escenario, requests, grants, issuer, caso, standardToken, adminToken);
    }

    private static async Task<Guid> CreatePendingAsync(
        EscenarioDePermisos escenario,
        FakePermissionRequestRepository requests,
        string standardToken)
    {
        var crear = new CreatePermissionRequest(
            requests, escenario.Authority, escenario.Authorization, escenario.Branches, escenario.Clock);
        return await escenario.EjecutarAsync(crear, standardToken, PermissionName, CancellationToken.None);
    }

    [Fact]
    public async Task AprobarUnaSolicitudPendienteLaPasaAAplicadaYRegistraConcesion()
    {
        // Arrange: el Standard crea, el Admin aprueba.
        var (escenario, requests, grants, _, caso, standardToken, adminToken) = await BuildAsync();
        var requestId = await CreatePendingAsync(escenario, requests, standardToken);

        // Act
        await escenario.EjecutarAsync(caso, adminToken, requestId, CancellationToken.None);

        // Assert
        var aprobada = await requests.FindByIdAsync(requestId);
        Assert.NotNull(aprobada);
        Assert.Equal(PermissionRequestState.Applied, aprobada!.State);
        Assert.Equal(escenario.Admin.Id, aprobada.ApproverId);
        Assert.NotNull(aprobada.ApprovedAtUtc);
        Assert.NotNull(aprobada.AppliedAtUtc);

        // RF-GP-05 + ADR 008: la fila en per_permission_grants existe.
        Assert.True(await grants.ExistsAsync(escenario.Standard.Id, PermissionName));
        Assert.Equal(1, grants.SavedCount);

        var audit = Assert.Single(escenario.AuditWriter.Events);
        Assert.Equal(escenario.Admin.Id, audit.ActorId);
        Assert.Equal("PermissionApproved", audit.Action);
        Assert.Equal("PermissionRequest", audit.Entity);
        Assert.Equal(requestId, audit.EntityId);
        Assert.Equal(escenario.Clock.UtcNow, audit.OccurredAtUtc);
        Assert.Equal("Pending", audit.BeforeValue.GetProperty("state").GetString());
        Assert.Equal("Applied", audit.AfterValue.GetProperty("state").GetString());
    }

    [Fact]
    public async Task AprobarUnaSolicitudYaAprobadaNoCambiaElEstado()
    {
        // Arrange: el Standard crea, el Admin aprueba una vez. La segunda
        // aprobacion tiene que fallar (RF-GP-06: transicion prohibida).
        var (escenario, requests, grants, _, caso, standardToken, adminToken) = await BuildAsync();
        var requestId = await CreatePendingAsync(escenario, requests, standardToken);

        await escenario.EjecutarAsync(caso, adminToken, requestId, CancellationToken.None);

        // Act + Assert: una segunda aprobacion lanza porque el estado ya
        // no es Pending. El estado se queda donde esta (Applied); no hay
        // segundo INSERT en per_permission_grants.
        await Assert.ThrowsAsync<InvalidPermissionRequestTransitionApplicationException>(
            () => escenario.EjecutarAsync(caso, adminToken, requestId, CancellationToken.None));

        var despues = await requests.FindByIdAsync(requestId);
        Assert.Equal(PermissionRequestState.Applied, despues!.State);
        Assert.Equal(1, grants.SavedCount);
    }

    [Fact]
    public async Task AprobarUnaSolicitudInexistenteSeRechaza()
    {
        // Arrange
        var (escenario, requests, grants, _, caso, _, adminToken) = await BuildAsync();
        var inexistente = Guid.NewGuid();

        // Act + Assert
        await Assert.ThrowsAsync<PermissionRequestRejectedException>(
            () => escenario.EjecutarAsync(caso, adminToken, inexistente, CancellationToken.None));
        Assert.Equal(0, grants.SavedCount);
    }

    [Fact]
    public async Task UnAdministradorNoPuedeAprobarSuPropiaSolicitud()
    {
        // Arrange: el Admin crea la solicitud y luego intenta aprobarla.
        // Esta es la version "directa" de RF-GP-07: la misma persona
        // intenta resolver su propia solicitud.
        var (escenario, requests, grants, _, caso, _, adminToken) = await BuildAsync();
        var requestId = await CreatePendingAsync(escenario, requests, adminToken);

        // Act + Assert: la regla compara identidades (admin.Id == request.RequesterId).
        await Assert.ThrowsAsync<SelfResolutionRejectedException>(
            () => escenario.EjecutarAsync(caso, adminToken, requestId, CancellationToken.None));

        var sinTocar = await requests.FindByIdAsync(requestId);
        Assert.Equal(PermissionRequestState.Pending, sinTocar!.State);
        Assert.Null(sinTocar.ApproverId);
        Assert.Equal(0, grants.SavedCount);
    }

    [Fact]
    public async Task UnEstandarAscendidoNoPuedeAprobarSuPropiaSolicitud()
    {
        // Arrange: el camino "realista" de RF-GP-07. Un Standard crea, el
        // Admin lo asciende (lo que invalida su sesion por ADR 009), el
        // Standard re-inicia sesion, ya como Administrator, intenta aprobar
        // su propia solicitud y la regla lo rechaza.
        var escenario = new EscenarioDePermisos();
        var standardToken = await escenario.OpenStandardSessionAsync();
        var adminToken = await escenario.OpenAdminSessionAsync();
        var requests = new FakePermissionRequestRepository();
        var grants = new FakePermissionGrantRepository();
        var caso = new ApprovePermissionRequest(
            requests, grants, escenario.Authorization, new FakePasswordResetIssuer(), escenario.Clock,
            escenario.AuditWriter, escenario.Transaction);

        // El Standard crea la solicitud.
        var crear = new CreatePermissionRequest(requests, escenario.Authority, escenario.Authorization, escenario.Branches, escenario.Clock);
        var requestId = await escenario.EjecutarAsync(crear, standardToken, PermissionName, CancellationToken.None);

        // El Admin asciende al Standard: cambia el rol e invalida la sesion
        // (ADR 009). User.ChangeRole incrementa CredentialVersion.
        var standard = escenario.Standard;
        standard.ChangeRole(PirryLedger.Core.AccessControl.Domain.Enums.Role.Administrator);

        // El Standard re-inicia sesion con el rol nuevo.
        var newStandardToken = await escenario.OpenStandardSessionAsync();

        // Act + Assert: ya es Administrator, pero su Id es el mismo que el
        // solicitante de la solicitud. La regla lo rechaza por identidad.
        await Assert.ThrowsAsync<SelfResolutionRejectedException>(
            () => escenario.EjecutarAsync(caso, newStandardToken, requestId, CancellationToken.None));

        var sinTocar = await requests.FindByIdAsync(requestId);
        Assert.Equal(PermissionRequestState.Pending, sinTocar!.State);
        Assert.Equal(0, grants.SavedCount);
    }

    // ADR 014, decision 2: aprobar un ResetPassword es lo que dispara el codigo
    // de recuperacion. Antes de la aprobacion no se emitio nada; despues, si.
    [Fact]
    public async Task AprobarResetPasswordEmiteElCodigoDeRecuperacion()
    {
        // Arrange: el Standard pide el permiso de recuperacion y el Admin lo
        // deja pendiente. El permiso ya es conocido por el catalogo falso.
        var (escenario, requests, _, issuer, caso, standardToken, adminToken) = await BuildAsync();
        var crear = new CreatePermissionRequest(
            requests, escenario.Authority, escenario.Authorization, escenario.Branches, escenario.Clock);
        var requestId = await escenario.EjecutarAsync(crear, standardToken, PermissionNames.ResetPassword, CancellationToken.None);

        Assert.Empty(issuer.IssuedFor);

        // Act
        await escenario.EjecutarAsync(caso, adminToken, requestId, CancellationToken.None);

        // Assert: el codigo se emitio para el solicitante, no para el aprobador.
        var emitidoPara = Assert.Single(issuer.IssuedFor);
        Assert.Equal(escenario.Standard.Id, emitidoPara);
    }

    // ADR 014: la emision es exclusiva de ResetPassword. Aprobar cualquier otro
    // permiso no debe enviar un codigo de recuperacion.
    [Fact]
    public async Task AprobarOtroPermisoNoEmiteCodigoDeRecuperacion()
    {
        // Arrange
        var (escenario, requests, _, issuer, caso, standardToken, adminToken) = await BuildAsync();
        var requestId = await CreatePendingAsync(escenario, requests, standardToken);

        // Act
        await escenario.EjecutarAsync(caso, adminToken, requestId, CancellationToken.None);

        // Assert
        Assert.Empty(issuer.IssuedFor);
    }
}
