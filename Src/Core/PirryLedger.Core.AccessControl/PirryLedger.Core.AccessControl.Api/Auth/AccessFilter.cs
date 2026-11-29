using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using PirryLedger.Core.Contracts.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace PirryLedger.Core.AccessControl.Api;

// RF-CA-05: lo que hace que la tabla sea la fuente de verdad.
//
// Cada endpoint declara su operación. El filtro del grupo consulta la tabla
// y aplica la política antes de ejecutar el manejador.
public static class AccessFilter
{
    public static RouteGroupBuilder MapAuthorizedRoutes(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(string.Empty);
        group.WithMetadata(new AuthorizedRouteMetadata());
        group.AddEndpointFilter(ApplyAsync);
        return group;
    }

    public static void AllowInfrastructureRoute(this IEndpointConventionBuilder builder) =>
        builder.WithMetadata(new InfrastructureRouteMetadata());

    // Conserva la declaración de los módulos que todavía llaman a WithAccess.
    public static RouteHandlerBuilder WithAccess(
        this RouteHandlerBuilder builder,
        Operation operation) => builder.WithMetadata(new OperationMetadata(operation));

    // El filtro. Se ejecuta antes que el codigo del endpoint, de modo que un
    // rechazo de role ocurre en el SERVIDOR (RD-06) sin llegar a la logica.
    public static async ValueTask<object?> ApplyAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var operation = context.HttpContext.GetEndpoint()?
            .Metadata.GetMetadata<OperationMetadata>()?.Operation;

        // Sin declaracion no se ejecuta nada. Es el reverso de "si no esta
        // declarado, se abre": aqui una ruta sin declarar se cierra.
        if (operation is null)
        {
            throw new OperationNotDeclaredException(
                context.HttpContext.GetEndpoint()?.DisplayName ?? "(ruta sin nombre)");
        }

        var level = RoleRequirements.RequiredLevel(operation.Value);

        if (level == AccessLevel.Public)
        {
            return await next(context);
        }

        var plainToken = ReadToken(context.HttpContext);

        // Logout es de "cualquier sesion" pero tolera una credencial que no
        // sea valida: responde 204 siempre para no decir si el token existio
        // alguna vez (RF-CA-18). La tolerancia se lee de la tabla, no se decide
        // aqui: si estuviera en el filtro, el endpoint y el filtro contarian dos
        // veces la misma regla y volveriamos al problema que la tabla evita.
        if (RoleRequirements.ToleratesInvalidCredential(operation.Value))
        {
            return await next(context);
        }

        if (string.IsNullOrEmpty(plainToken))
        {
            return InvalidSession();
        }

        var authenticate = context.HttpContext.RequestServices.GetRequiredService<Authenticate>();

        if (level == AccessLevel.AnySession)
        {
            var sessionRejection = await ValidateSessionAsync(context, authenticate, plainToken);

            return sessionRejection ?? await next(context);
        }

        // RF-GP-05: la operation exige un permiso concedido. La pieza de
        // Permissions implementa IPermissionAuthority (consulta per_permission_grants);
        // el filtro solo conoce el contrato. Authenticate distingue el 401 del 403:
        // primero la sesion, despues el permiso (mismo orden que con role).
        if (level == AccessLevel.Permission)
        {
            var permissionRejection = await ValidatePermissionAsync(
                context,
                authenticate,
                plainToken,
                RoleRequirements.RequiredPermission(operation.Value));

            return permissionRejection ?? await next(context);
        }

        // Standard o Administrator. Authenticate distingue el 401 del 403: primero
        // comprueba la sesion y despues el role (RF-CA-06). El role concreto sale
        // de la tabla, nunca se escribe aqui.
        var roleRejection = await ValidateRoleAsync(
            context,
            authenticate,
            plainToken,
            RoleRequirements.RequiredRole(operation.Value));

        return roleRejection ?? await next(context);
    }

    // El filtro corre ANTES que el caso de uso, asi que es el primero que ve las
    // excepciones de Authenticate y el primero que tiene que traducirlas. Sin esto,
    // InvalidSessionException e InsufficientRoleException saldrian como 500 con
    // traza (RD-07 y RD-08), y las rutas de administracion perderian el 401 y el
    // 403 que antes devolvia el endpoint.
    //
    // Devuelven null cuando todo va bien, y el rechazo ya construido cuando no.
    private static async Task<IResult?> ValidateSessionAsync(
        EndpointFilterInvocationContext context,
        Authenticate authenticate,
        string plainToken)
    {
        try
        {
            var user = await authenticate.ExecuteAsync(plainToken, context.HttpContext.RequestAborted);
            SetBranchScope(context.HttpContext, user);
            return null;
        }
        catch (InvalidSessionException error)
        {
            return AccessDenied(error.Message, isRoleShortage: false);
        }
    }

    private static async Task<IResult?> ValidateRoleAsync(
        EndpointFilterInvocationContext context,
        Authenticate authenticate,
        string plainToken,
        Role role)
    {
        try
        {
            var user = await authenticate.ExecuteWithRoleAsync(
                plainToken,
                role,
                context.HttpContext.RequestAborted);
            SetBranchScope(context.HttpContext, user);

            return null;
        }
        catch (InvalidSessionException error)
        {
            // El 401 tiene que salir antes que el 403: primero se comprueba la
            // sesion, despues el role.
            return AccessDenied(error.Message, isRoleShortage: false);
        }
        catch (InsufficientRoleException error)
        {
            return AccessDenied(error.Message, isRoleShortage: true);
        }
    }

    // RF-GP-05: misma forma que ValidateRoleAsync pero para AccessLevel.Permission.
    // El 401 sale antes que el 403 porque sin sesion no se puede saber que
    // permisos tiene.
    private static async Task<IResult?> ValidatePermissionAsync(
        EndpointFilterInvocationContext context,
        Authenticate authenticate,
        string plainToken,
        string permissionName)
    {
        try
        {
            var user = await authenticate.ExecuteWithPermissionAsync(
                plainToken,
                permissionName,
                context.HttpContext.RequestAborted);
            SetBranchScope(context.HttpContext, user);

            return null;
        }
        catch (InvalidSessionException error)
        {
            return AccessDenied(error.Message, isRoleShortage: false);
        }
        catch (InsufficientPermissionException error)
        {
            return AccessDenied(error.Message, isRoleShortage: true);
        }
    }

    // El middleware que convierte "una ruta sin declarar no se abre" en algo que
    // se cumple en cada peticion, y no solo en una prueba.
    //
    // La ruta debe declarar una operación y pertenecer al grupo protegido.
    // El rechazo ocurre antes de ejecutar el manejador.
    //
    // Por que lanza y no devuelve 403: es un fallo de programacion, no una
    // peticion invalida. Un 403 diria al cliente que su credencial es la que no
    // vale, y no es verdad.
    public static async Task RequireDeclaredOperationAsync(
        HttpContext context,
        RequestDelegate next)
    {
        // Un endpoint sin OperationMetadata puede ser una respuesta del propio
        // framework y no una ruta nuestra: cuando el Content-Type de la
        // peticion no es el que la ruta admite, el enrutador selecciona un
        // endpoint propio del framework (un Microsoft.AspNetCore.Http.Endpoint
        // sin RoutePattern) que responde 415 Unsupported Media Type, y otro
        // para 405 Method Not Allowed. Esos endpoints no son rutas de negocio
        // y no declaran operacion porque no la tienen: se dejan pasar para que
        // el framework conteste con su status. Antes esto devolvia un 500 con
        // un mensaje que culpaba al cliente de algo que no habia hecho.
        if (context.GetEndpoint() is not RouteEndpoint endpoint)
        {
            await next(context);
            return;
        }

        var operation = endpoint.Metadata.GetMetadata<OperationMetadata>();
        var belongsToGroup = endpoint.Metadata.GetMetadata<AuthorizedRouteMetadata>() is not null;

        // La excepción de infraestructura se declara al registrar OpenAPI.
        var isInfrastructure = endpoint.Metadata.GetMetadata<InfrastructureRouteMetadata>() is not null;
        if (!isInfrastructure || belongsToGroup || operation is not null)
        {
            var route = endpoint.DisplayName ?? "(ruta sin nombre)";
            if (operation is null)
                throw new OperationNotDeclaredException(route);

            if (!belongsToGroup)
                throw new InvalidOperationException($"La ruta {route} está fuera del grupo de autorización.");
        }

        await next(context);
    }

    private static string? ReadToken(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";

        if (!header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = header[prefix.Length..].Trim();

        return string.IsNullOrEmpty(token) ? null : token;
    }

    private static void SetBranchScope(HttpContext context, AuthenticatedUser user)
    {
        var scope = context.RequestServices.GetRequiredService<IBranchScopeAccessor>();
        scope.BranchId = user.Role == Role.Administrator ? null : user.BranchId;
        scope.IsGlobal = user.Role == Role.Administrator;
        scope.UserId = user.Id;
    }

    private static IResult InvalidSession() => AccessDenied("Sesion no valida.", isRoleShortage: false);

    // El 401 y el 403 salen de aqui y no del caso de uso, porque el filtro corre
    // antes. El cuerpo es el mismo que usaba el endpoint: {"message": "..."}.
    private static IResult AccessDenied(string message, bool isRoleShortage) =>
        Results.Json(
            new ErrorResponse(message),
            statusCode: isRoleShortage
                ? StatusCodes.Status403Forbidden
                : StatusCodes.Status401Unauthorized);

    private sealed class AuthorizedRouteMetadata { }
    private sealed class InfrastructureRouteMetadata { }
}

// Distinta de OperationWithoutRoleRequirementException a proposito: una es "esta
// operacion no esta en la tabla" y la otra es "esta ruta no dijo que operacion
// es". Las dos son fallos de programacion, no peticiones invalidas del cliente.
public sealed class OperationNotDeclaredException(string route)
    : InvalidOperationException($"La ruta {route} no declara su operacion en el filtro de acceso.");
