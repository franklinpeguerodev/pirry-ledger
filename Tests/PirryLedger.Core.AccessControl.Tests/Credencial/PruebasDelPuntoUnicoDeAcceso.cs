using PirryLedger.Core.AccessControl.Api;
using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using PirryLedger.Core.AccessControl.Infrastructure;
using PirryLedger.Core.Audit.Application;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Business.Api;
using PirryLedger.Core.Files.Api;
using PirryLedger.Core.Permissions.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace PirryLedger.Core.AccessControl.Tests.Credencial;

// RF-CA-05: "existe un punto del Code donde se puede leer la Requirement de Role
// de cada Operation". El criterio tiene una parte que es facil de cumplir de
// mentira: basta con escribir una tabla bonita y dejar fuera la mitad de las
// rutas. Estas pruebas lo evitan.
//
// La diferencia con una lista escrita a mano es toda: estas pruebas leen las
// rutas de verdad que produce MapAccessControl. Si alguien anade un MapGet nuevo y
// no lo declara, esto falla sin que nadie tenga que acordarse de updating una
// lista.
public class PruebasDelPuntoUnicoDeAcceso
{
    [Theory]
    [InlineData("POST", "/api/documents", Operation.UploadDocument)]
    [InlineData("GET", "/api/documents", Operation.ListDocuments)]
    [InlineData("GET", "/api/documents/{id:guid}/download", Operation.DownloadDocument)]
    [InlineData("DELETE", "/api/documents/{id:guid}", Operation.DeleteDocument)]
    public void CadaRutaDeDocumentosConservaSuOperacion(string method, string path, Operation operation)
    {
        var routes = RutasReales();

        var route = Assert.Single(routes, candidate => candidate.RoutePattern.RawText == path
            && candidate.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains(method));

        Assert.Equal(operation, route.Metadata.GetMetadata<OperationMetadata>()!.Operation);
    }

    [Fact]
    public void LaRutaDeAuditoriaDeclaraLaConsultaAdministrativa()
    {
        var routes = RutasReales();
        var route = Assert.Single(routes, candidate =>
            candidate.RoutePattern.RawText == "/api/audit"
            && candidate.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("GET"));

        Assert.Equal(Operation.QueryAudit, route.Metadata.GetMetadata<OperationMetadata>()!.Operation);
        Assert.DoesNotContain(routes, candidate =>
            candidate.RoutePattern.RawText == "/api/audit"
            && candidate.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Any(method =>
                method is "POST" or "PUT" or "PATCH" or "DELETE"));
    }

    [Fact]
    public void LaConsultaDeAuditoriaExigeAdministrador()
    {
        Assert.Equal(Role.Administrator, RoleRequirements.RequiredRole(Operation.QueryAudit));
    }

    [Theory]
    [InlineData("POST", "/api/permissions/requests", Operation.CreatePermissionRequest)]
    [InlineData("GET", "/api/permissions/requests/mine", Operation.ListOwnPermissionRequests)]
    [InlineData("GET", "/api/permissions/requests/pending", Operation.ListPendingPermissionRequests)]
    [InlineData("POST", "/api/permissions/requests/{id:guid}/approve", Operation.ApprovePermissionRequest)]
    [InlineData("POST", "/api/permissions/requests/{id:guid}/reject", Operation.RejectPermissionRequest)]
    public void CadaRutaDePermisosConservaSuOperacion(string method, string path, Operation operation)
    {
        var routes = RutasReales();

        var route = Assert.Single(routes, candidate => candidate.RoutePattern.RawText == path);

        Assert.Equal(method, Assert.Single(route.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods));
        Assert.Equal(operation, route.Metadata.GetMetadata<OperationMetadata>()!.Operation);
    }

    [Theory]
    [InlineData("/api/reports/permission-requests", Operation.ViewPermissionRequestReport)]
    [InlineData("/api/reports/business/sales", Operation.ViewSalesReport)]
    [InlineData("/api/reports/business/collections", Operation.ViewCollectionReport)]
    [InlineData("/api/reports/business/products", Operation.ViewProductReport)]
    [InlineData("/api/reports/business/exclusions", Operation.ViewExclusionReport)]
    [InlineData("/api/reports/business/employees", Operation.ViewEmployeeReport)]
    [InlineData("/api/reports/business/debts/pending", Operation.ViewPendingDebtReport)]
    [InlineData("/api/reports/business/debts/settled", Operation.ViewSettledDebtReport)]
    [InlineData("/api/reports/business/closings", Operation.ViewClosingReport)]
    [InlineData("/api/reports/business/open-sales", Operation.ViewOpenSalesReport)]
    public void CadaRutaDeReportesConservaSuOperacion(string path, Operation operation)
    {
        var routes = RutasReales();

        var route = Assert.Single(routes, candidate => candidate.RoutePattern.RawText == path);

        Assert.Equal(["GET"], route.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods);
        Assert.Equal(operation, route.Metadata.GetMetadata<OperationMetadata>()!.Operation);
    }

    [Theory]
    [InlineData("GET", "/api/notifications/email-queue", Operation.InspectEmailQueue)]
    [InlineData("GET", "/api/notifications", Operation.ListOwnNotifications)]
    [InlineData("POST", "/api/notifications/{id:guid}/read", Operation.MarkNotificationRead)]
    [InlineData("POST", "/api/notifications/read-all", Operation.MarkAllNotificationsRead)]
    [InlineData("GET", "/api/notifications/email-preference", Operation.GetNotificationEmailPreference)]
    [InlineData("PUT", "/api/notifications/email-preference", Operation.UpdateNotificationEmailPreference)]
    public void CadaRutaDeNotificacionesConservaSuOperacion(string method, string path, Operation operation)
    {
        var routes = RutasReales();

        var route = Assert.Single(routes, route => route.RoutePattern.RawText == path
            && route.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains(method));

        Assert.Equal(operation, route.Metadata.GetMetadata<OperationMetadata>()!.Operation);
    }

    [Theory]
    [InlineData("POST", "/api/billing/invoices/{id:guid}/recover", Operation.RecoverUndeliveredInvoice)]
    [InlineData("GET", "/api/billing/categories", Operation.ListProductClassification)]
    [InlineData("POST", "/api/admin/categories", Operation.ManageProductClassification)]
    [InlineData("PUT", "/api/admin/categories/{id:guid}", Operation.ManageProductClassification)]
    [InlineData("POST", "/api/admin/categories/{categoryId:guid}/subcategories", Operation.ManageProductClassification)]
    [InlineData("PUT", "/api/admin/categories/{categoryId:guid}/subcategories/{id:guid}", Operation.ManageProductClassification)]
    [InlineData("POST", "/api/admin/products", Operation.CreateProduct)]
    [InlineData("PUT", "/api/admin/products/{id:guid}", Operation.UpdateProduct)]
    [InlineData("POST", "/api/admin/products/{id:guid}/active", Operation.SetProductActive)]
    [InlineData("GET", "/api/billing/products", Operation.ListProducts)]
    [InlineData("PUT", "/api/admin/products/{id:guid}/image", Operation.SetProductImage)]
    [InlineData("DELETE", "/api/admin/products/{id:guid}/image", Operation.RemoveProductImage)]
    [InlineData("POST", "/api/billing/product-images/sync", Operation.SyncProductImages)]
    [InlineData("POST", "/api/billing/invoices", Operation.IssueInvoice)]
    [InlineData("POST", "/api/billing/invoices/{id:guid}/collect", Operation.CollectInvoicePayment)]
    [InlineData("POST", "/api/billing/invoices/{id:guid}/debt", Operation.LeaveInvoiceAsDebt)]
    [InlineData("PUT", "/api/billing/invoices/{id:guid}/items", Operation.EditInvoiceItems)]
    [InlineData("POST", "/api/billing/invoices/{id:guid}/not-delivered", Operation.MarkInvoiceAsNotDelivered)]
    [InlineData("POST", "/api/billing/invoices/{id:guid}/cancel", Operation.CancelInvoice)]
    [InlineData("POST", "/api/billing/invoices/{id:guid}/transfers/confirm", Operation.ConfirmInvoiceTransfer)]
    [InlineData("POST", "/api/billing/invoices/{id:guid}/transfers/reject", Operation.RejectInvoiceTransfer)]
    [InlineData("POST", "/api/billing/invoices/{id:guid}/payments", Operation.RegisterDebtPayment)]
    [InlineData("GET", "/api/billing/invoices", Operation.ListInvoices)]
    [InlineData("GET", "/api/billing/invoices/{id:guid}", Operation.GetInvoice)]
    [InlineData("GET", "/api/billing/invoices/{id:guid}/edits", Operation.ListInvoiceEdits)]
    [InlineData("GET", "/api/billing/debts", Operation.ListDebts)]
    [InlineData("GET", "/api/billing/debts/{id:guid}", Operation.GetDebt)]
    [InlineData("GET", "/api/admin/debts/{id:guid}/payments", Operation.GetDebtPaymentHistory)]
    [InlineData("POST", "/api/admin/debts/{id:guid}/payments/{paymentId:guid}/confirm", Operation.ConfirmDebtTransfer)]
    [InlineData("POST", "/api/admin/debts/{id:guid}/payments/{paymentId:guid}/reject", Operation.RejectDebtTransfer)]
    [InlineData("GET", "/api/billing/branches/{branchId:guid}/business-days/current", Operation.GetBusinessDay)]
    [InlineData("POST", "/api/billing/branches/{branchId:guid}/business-days/{id:guid}/close", Operation.CloseBusinessDay)]
    [InlineData("POST", "/api/billing/branches/{branchId:guid}/business-days/{id:guid}/reopen", Operation.ReopenBusinessDay)]
    public void CadaRutaDeFacturacionConservaSuOperacion(string method, string path, Operation operation)
    {
        var route = Assert.Single(RutasReales(), candidate => candidate.RoutePattern.RawText == path
            && candidate.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains(method));

        Assert.Equal(operation, route.Metadata.GetMetadata<OperationMetadata>()!.Operation);
    }

    // Los tipos que los handlers piden por inyeccion. Se sustituyen por
    // instancias sin construir porque esta prueba NUNCA ejecuta un endpoint: solo
    // lee metadatos. Aun asi hay que registrarlos, porque Minimal API valida los
    // parametros al construir la Route y falla si no encuentra el servicio.
    private static readonly Type[] ServiciosDeLasRutas =
    [
        typeof(PirryLedger.Core.Reports.Application.GetPermissionRequestReport),
        typeof(PirryLedger.Core.Reports.Application.GetBusinessReports),
        typeof(CreateUserByAdministrator),
        typeof(ActivateAccount),
        typeof(ResendActivationLink),
        typeof(Login),
        typeof(Logout),
        typeof(Authenticate),
        typeof(ListUsers),
        typeof(ChangeUserRole),
        typeof(DeactivateUser),
        typeof(UnlockUser),
        typeof(CreateBranch),
        typeof(UpdateBranch),
        typeof(AssignUserBranch),
        typeof(ListBranches),
        typeof(IBranchDirectory),
        typeof(PirryLedger.Core.Contracts.Time.IClock),
        // Casos de uso del modulo de Permissions que el filtro resuelve al
        // construir las Route de MapPermissions().
        typeof(PirryLedger.Core.Permissions.Application.UseCases.CreatePermissionRequest),
        typeof(PirryLedger.Core.Permissions.Application.UseCases.ListOwnPermissionRequests),
        typeof(PirryLedger.Core.Permissions.Application.UseCases.ListPendingPermissionRequests),
        typeof(PirryLedger.Core.Permissions.Application.UseCases.ApprovePermissionRequest),
        typeof(PirryLedger.Core.Permissions.Application.UseCases.RejectPermissionRequest),
        // Casos de uso del negocio que las Route de MapBusiness() piden por
        // inyeccion. Igual que arriba, esta prueba no ejecuta ninguno.
        typeof(PirryLedger.Business.Application.UseCases.IssueInvoice),
        typeof(PirryLedger.Business.Application.UseCases.CollectInvoicePayment),
        typeof(PirryLedger.Business.Application.UseCases.LeaveInvoiceAsDebt),
        typeof(PirryLedger.Business.Application.UseCases.EditInvoiceItems),
        typeof(PirryLedger.Business.Application.UseCases.MarkInvoiceAsNotDelivered),
        typeof(PirryLedger.Business.Application.UseCases.CancelInvoice),
        typeof(PirryLedger.Business.Application.UseCases.ConfirmInvoiceTransfer),
        typeof(PirryLedger.Business.Application.UseCases.RejectInvoiceTransfer),
        typeof(PirryLedger.Business.Application.UseCases.RegisterDebtPayment),
        typeof(PirryLedger.Business.Application.UseCases.ListInvoices),
        typeof(PirryLedger.Business.Application.UseCases.GetInvoice),
        typeof(PirryLedger.Business.Application.UseCases.ListInvoiceEdits),
        typeof(PirryLedger.Business.Application.UseCases.CreateProduct),
        typeof(PirryLedger.Business.Application.UseCases.UpdateProduct),
        typeof(PirryLedger.Business.Application.UseCases.SetProductActive),
        typeof(PirryLedger.Business.Application.UseCases.ListProducts),
        typeof(PirryLedger.Business.Application.UseCases.ManageClassification),
        // Los casos de uso de las imagenes del catalogo (ADR 015) y las
        // reglas de la imagen que vienen de la configuracion.
        typeof(PirryLedger.Business.Application.UseCases.SetProductImage),
        typeof(PirryLedger.Business.Application.UseCases.RemoveProductImage),
        typeof(PirryLedger.Business.Application.UseCases.SyncProductImages),
        typeof(PirryLedger.Business.Application.Ports.IProductImageRepository),
        // Casos de uso de la pieza de documentos y sus opciones de subida, que
        // las rutas de MapFiles piden por inyeccion.
        typeof(PirryLedger.Core.Files.Application.UseCases.UploadDocument),
        typeof(PirryLedger.Core.Files.Application.UseCases.ListDocuments),
        typeof(PirryLedger.Core.Files.Application.UseCases.DownloadDocument),
        typeof(PirryLedger.Core.Files.Application.UseCases.DeleteDocument),
        typeof(PirryLedger.Core.Files.Application.DocumentUploadOptions),
        typeof(QueryAudit),
    ];

    // Las rutas reales, leidas de la aplicacion construida. No hay ningun array de
    // cadenas en esta clase.
    private static IReadOnlyList<RouteEndpoint> RutasReales()
    {
        var builder = WebApplication.CreateBuilder();

        foreach (var Type in ServiciosDeLasRutas)
        {
            builder.Services.AddSingleton(
                Type,
                _ => System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(Type));
        }

        builder.Services.AddSingleton<PirryLedger.Core.Contracts.Files.IPrivateImageFiles>(
            _ => throw new InvalidOperationException("Este servidor solo inspecciona las rutas."));
        builder.Services.AddOperationRevalidation();
        var app = builder.Build();
        var routes = app.MapAuthorizedRoutes();

        PirryLedger.Core.Reports.Api.EndpointRegistration.MapReports(routes);
        routes.MapAccessControl(TimeSpan.FromHours(24), new RequestRateLimitMetadata(5, TimeSpan.FromMinutes(10)));
        routes.MapPermissions();
        routes.MapBusiness(new RequestRateLimitMetadata(20, TimeSpan.FromMinutes(10)));
        routes.MapFiles();
        PirryLedger.Core.Notifications.Api.EndpointRegistration.MapNotifications(routes);
        PirryLedger.Core.Audit.Api.EndpointRegistration.MapAudit(routes);

        return ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(fuente => fuente.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(Route => !string.IsNullOrEmpty(Route.RoutePattern.RawText))
            .ToList();
    }

    [Fact]
    public void ElResumenDemostrativoNoTieneRuta()
    {
        Assert.DoesNotContain(RutasReales(), route => route.RoutePattern.RawText == "/api/permissions/sales-summary");
    }

    // Ninguna Route se queda sin declarar. Una Route sin WithAccess no tiene
    // metadato, y ademas el middleware la rechazaria en ejecucion: esta prueba es
    // la que avisa en la compilacion.
    [Fact]
    public void TodaRutaDeclaraSuOperacion()
    {
        var sinDeclarar = RutasReales()
            .Where(Route => Route.Metadata.GetMetadata<OperationMetadata>() is null)
            .Select(Route => Route.RoutePattern.RawText!)
            .ToList();

        Assert.True(
            sinDeclarar.Count == 0,
            "Estas rutas no declaran su Operation en RoleRequirements: "
            + string.Join(", ", sinDeclarar));
    }

    // Y al reves: cada entrada de la tabla tiene que tener una Route. Una entrada
    // sin Route es una Operation que nadie puede ejecutar, que es Code muerto
    // disfrazado de requisito.
    [Fact]
    public void TodaOperacionDeLaTablaTieneUnaRuta()
    {
        var declaradas = RutasReales()
            .Select(Route => Route.Metadata.GetMetadata<OperationMetadata>()?.Operation)
            .Where(Operation => Operation is not null)
            .ToHashSet();

        var sinRuta = RoleRequirements.DeclaredOperations()
            .Where(Operation => !declaradas.Contains(Operation))
            .ToList();

        Assert.True(
            sinRuta.Count == 0,
            "Estas operaciones estan en la tabla pero ninguna Route las usa: "
            + string.Join(", ", sinRuta));
    }

    // Y el tercer lado: cada Operation del enum tiene que estar en la tabla.
    // Estos tres juntos cierran el circulo enum <-> tabla <-> rutas, sin que
    // sobre nada ni falte nada.
    [Fact]
    public void CadaOperacionDelEnumEstaEnLaTabla()
    {
        foreach (var Operation in Enum.GetValues<Operation>())
        {
            // Que no lance es la propia prueba: RequiredLevel lanza
            // OperationWithoutRoleRequirementException si falta la entrada.
            var level = RoleRequirements.RequiredLevel(Operation);

            Assert.True(
                Enum.IsDefined(level),
                $"{Operation} devolvio un nivel que no existe: {level}");
        }
    }

    // Los tres niveles tienen que existir de verdad. Una tabla que solo usara
    // Administrator y Public tendria un nivel muerto, y uno que solo usara
    // Administrator no estaria cumpliendo el criterio.
    [Fact]
    public void LaTablaUsaLosCuatroNiveles()
    {
        var niveles = RoleRequirements.DeclaredOperations()
            .Select(RoleRequirements.RequiredLevel)
            .ToHashSet();

        Assert.Contains(AccessLevel.Public, niveles);
        Assert.Contains(AccessLevel.AnySession, niveles);
        Assert.Contains(AccessLevel.Standard, niveles);
        Assert.Contains(AccessLevel.Administrator, niveles);
    }

    // RF-NEG-06: quien cobra es el cajero. Las siete operaciones de mostrador
    // exigen Standard y un Administrator recibe 403; el rol concreto se pide a
    // la tabla, no se escribe en el endpoint.
    [Theory]
    [InlineData(Operation.IssueInvoice)]
    [InlineData(Operation.CollectInvoicePayment)]
    [InlineData(Operation.RecoverUndeliveredInvoice)]
    [InlineData(Operation.LeaveInvoiceAsDebt)]
    [InlineData(Operation.EditInvoiceItems)]
    [InlineData(Operation.MarkInvoiceAsNotDelivered)]
    [InlineData(Operation.CancelInvoice)]
    public void LasOperacionesDeMostradorExigenElRolDeCajero(Operation operation)
    {
        Assert.Equal(AccessLevel.Standard, RoleRequirements.RequiredLevel(operation));
        Assert.Equal(Role.Standard, RoleRequirements.RequiredRole(operation));
    }

    // RF-NEG-02: resolución de transferencias e historiales siguen siendo administrativos.
    [Theory]
    [InlineData(Operation.ConfirmInvoiceTransfer)]
    [InlineData(Operation.RejectInvoiceTransfer)]
    [InlineData(Operation.GetDebtPaymentHistory)]
    [InlineData(Operation.GetNotificationEmailPreference)]
    [InlineData(Operation.UpdateNotificationEmailPreference)]
    [InlineData(Operation.InspectEmailQueue)]
    [InlineData(Operation.ViewPermissionRequestReport)]
    [InlineData(Operation.ConfirmDebtTransfer)]
    [InlineData(Operation.RejectDebtTransfer)]
    [InlineData(Operation.ListInvoiceEdits)]
    public void LasOperacionesDeAdministracionDelNegocioExigenAdministrador(Operation operation)
    {
        Assert.Equal(AccessLevel.Administrator, RoleRequirements.RequiredLevel(operation));
        Assert.Equal(Role.Administrator, RoleRequirements.RequiredRole(operation));
    }

    [Theory]
    [InlineData(Operation.RegisterDebtPayment)]
    [InlineData(Operation.ListDebts)]
    [InlineData(Operation.GetDebt)]
    [InlineData(Operation.ListOwnNotifications)]
    [InlineData(Operation.MarkNotificationRead)]
    [InlineData(Operation.MarkAllNotificationsRead)]
    public void LasConsultasYLosAbonosDeDeudaAdmitenSesionValida(Operation operation)
    {
        Assert.Equal(AccessLevel.AnySession, RoleRequirements.RequiredLevel(operation));
    }

    // Consultar facturas lo puede hacer cualquier sesion valida: el cajero
    // tambien necesita verlas.
    [Theory]
    [InlineData(Operation.ListInvoices)]
    [InlineData(Operation.GetInvoice)]
    public void ConsultarFacturasEsDeCualquierSesion(Operation operation)
    {
        Assert.Equal(AccessLevel.AnySession, RoleRequirements.RequiredLevel(operation));
    }

    // Pedir el Role de una Operation publica es un error de programacion, y tiene
    // que notarse. Si devolviera un Role cualquiera, un endpoint Public podria
    // acabar exigiendo Administrator sin que nadie se entere.
    [Fact]
    public void PedirElRolDeUnaOperacionPublicaLanza()
    {
        Assert.Throws<ArgumentException>(
            () => RoleRequirements.RequiredRole(Operation.Login));
    }

    // Close Session es de "cualquier Session" pero no llega a comprobar que la
    // Session siga viva. Aqui no se puede probar el 204 con token caducado porque
    // eso vive en el endpoint y necesita la aplicacion entera; lo que se fija
    // aqui es que el nivel declarado es el que dice la nota de RoleRequirements.
    [Fact]
    public void CerrarSesionEsDeCualquierSesionYNoDeAdministrador()
    {
        Assert.Equal(
            AccessLevel.AnySession,
            RoleRequirements.RequiredLevel(Operation.Logout));
    }

    // Y que tolera la credencial invalida. Esta es la propiedad que evita la
    // regresion: sin ella, el filtro exigia una Session valida y logout devolvia
    // 401 sin token y 500 con un token corrupto. Comprobado contra la app real.
    [Fact]
    public void CerrarSesionToleraUnaCredencialInvalida()
    {
        Assert.True(RoleRequirements.ToleratesInvalidCredential(Operation.Logout));
    }

    // Ninguna otra Operation puede declararse tolerante. Si se colara una, el
    // filtro dejaria de comprobar su Session en silencio.
    [Fact]
    public void SoloCerrarSesionToleraLaCredencialInvalida()
    {
        var tolerantes = RoleRequirements.DeclaredOperations()
            .Where(RoleRequirements.ToleratesInvalidCredential)
            .ToList();

        Assert.Equal([Operation.Logout], tolerantes);
    }

    // Y en particular /yo NO puede tolerarla: ahi una credencial invalida es un
    // 401 de verdad, no un 204.
    [Fact]
    public void ConsultarSesionPropiaNoToleraLaCredencialInvalida()
    {
        Assert.False(
            RoleRequirements.ToleratesInvalidCredential(Operation.QueryOwnSession));
    }

    // Las operaciones de administracion tienen que exigir el Role concreto, y ese
    // Role se pide a la tabla, no se escribe en el endpoint.
    [Theory]
    [InlineData(Operation.CreateUserByAdministrator)]
    [InlineData(Operation.ListUsers)]
    [InlineData(Operation.ChangeUserRole)]
    [InlineData(Operation.DeactivateUser)]
    [InlineData(Operation.ReactivateUser)]
    [InlineData(Operation.UnlockUser)]
    [InlineData(Operation.CreateProduct)]
    [InlineData(Operation.ManageProductClassification)]
    [InlineData(Operation.UpdateProduct)]
    [InlineData(Operation.SetProductActive)]
    [InlineData(Operation.SetProductImage)]
    [InlineData(Operation.RemoveProductImage)]
    public void LasOperacionesDeAdministracionExigenElRolDeAdministrador(Operation operation)
    {
        Assert.Equal(AccessLevel.Administrator, RoleRequirements.RequiredLevel(operation));
        Assert.Equal(Role.Administrator, RoleRequirements.RequiredRole(operation));
    }

    // El caso que mas se repite al releer RF-CA-05: las rutas de
    // administracion declaradas, contadas desde las rutas reales. Si alguien
    // anade una mas y la deja fuera de administracion, esto salta.
    [Fact]
    public void HayExactamenteVeintitresRutasDeAdministrador()
    {
        var deAdministracion = RutasReales()
            .Where(Route => Route.RoutePattern.RawText!.StartsWith("/api/admin"))
            .ToList();

        Assert.Equal(23, deAdministracion.Count);

        foreach (var Route in deAdministracion)
        {
            Assert.Equal(
                AccessLevel.Administrator,
                RoleRequirements.RequiredLevel(
                    Route.Metadata.GetMetadata<OperationMetadata>()!.Operation));
        }
    }
}
