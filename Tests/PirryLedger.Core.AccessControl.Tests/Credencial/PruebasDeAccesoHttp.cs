using PirryLedger.Core.AccessControl.Api;
using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using PirryLedger.Core.AccessControl.Infrastructure;
using PirryLedger.Core.Contracts.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace PirryLedger.Core.AccessControl.Tests.Credencial;

// Verifica la frontera HTTP del filtro sin levantar el Host ni PostgreSQL.
// Las pruebas de casos de uso cubren las reglas; estas fijan los estados que
// recibe una petición construida manualmente (RD-06, RD-07 y RD-08).
public sealed class PruebasDeAccesoHttp
{
    private static readonly DateTime utcNow = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task UsuarioEstandarRecibe403EnUnaOperacionAdministrativa()
    {
        var scenario = new SessionScenario(utcNow);
        var token = await scenario.OpenSessionAsync();
        var result = await EjecutarFiltroAsync(
            scenario.Authenticate,
            token,
            Operation.ListUsers);

        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task UnaSesionEstandarNoEjecutaLaConsultaDeAuditoria()
    {
        var scenario = new SessionScenario(utcNow);
        var token = await scenario.OpenSessionAsync();
        var context = CrearContexto(scenario.Authenticate, token, Operation.QueryAudit);
        var consultado = false;

        var resultado = await AccessFilter.ApplyAsync(EndpointFilterInvocationContext.Create(context), _ =>
        {
            consultado = true;
            return ValueTask.FromResult<object?>(Results.Ok());
        });

        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsAssignableFrom<IStatusCodeHttpResult>(resultado).StatusCode);
        Assert.False(consultado);
    }

    [Fact]
    public async Task PeticionSinCredencialRecibe401AntesDeComprobarElRol()
    {
        var scenario = new SessionScenario(utcNow);
        var result = await EjecutarFiltroAsync(
            scenario.Authenticate,
            string.Empty,
            Operation.ListUsers);

        Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
    }

    [Fact]
    public async Task OperacionPublicaLlegaAlHandler()
    {
        var scenario = new SessionScenario(utcNow);
        var context = CrearContexto(
            scenario.Authenticate,
            string.Empty,
            Operation.Login);
        var llamada = EndpointFilterInvocationContext.Create(context);

        var result = await AccessFilter.ApplyAsync(
            llamada,
            _ => ValueTask.FromResult<object?>("ejecutado"));

        Assert.Equal("ejecutado", result);
    }

    [Fact]
    public async Task LaRevocacionEntreFiltroYRevalidacionDevuelve401()
    {
        var scenario = new SessionScenario(utcNow);
        scenario.User.ChangeRole(Role.Administrator);
        var token = await scenario.OpenSessionAsync();
        var context = CrearContexto(scenario.Authenticate, token, Operation.ApprovePermissionRequest);

        await RevalidarConFiltroAsync(context, Operation.ApprovePermissionRequest,
            () => scenario.Logout.ExecuteAsync(token));

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task LaAutorizacionDeAprobacionNoAutorizaElRechazo()
    {
        var scenario = new SessionScenario(utcNow);
        scenario.User.ChangeRole(Role.Administrator);
        var token = await scenario.OpenSessionAsync();
        var context = CrearContexto(scenario.Authenticate, token, Operation.ApprovePermissionRequest);

        await RevalidarConFiltroAsync(context, Operation.RejectPermissionRequest, () => Task.CompletedTask);

        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    private static async Task RevalidarConFiltroAsync(DefaultHttpContext context, Operation operation, Func<Task> afterFilter)
    {
        var accessor = context.RequestServices.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = context;
        try
        {
            await ApiErrorHandling.HandleErrorsAsync(context, async ctx =>
            {
                var result = await AccessFilter.ApplyAsync(EndpointFilterInvocationContext.Create(ctx), async _ =>
                {
                    await afterFilter();
                    var authorization = ctx.RequestServices.GetRequiredService<ICurrentOperationAuthorization>();
                    await authorization.RevalidateAsync(operation);
                    return Results.NoContent();
                });
                await Assert.IsAssignableFrom<IResult>(result).ExecuteAsync(ctx);
            });
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }

    private static async Task<HttpResponse> EjecutarFiltroAsync(
        Authenticate authenticate,
        string token,
        Operation operation)
    {
        var context = CrearContexto(authenticate, token, operation);
        var llamada = EndpointFilterInvocationContext.Create(context);

        var result = await AccessFilter.ApplyAsync(
            llamada,
            _ => ValueTask.FromResult<object?>("no deberia ejecutarse"));

        var response = Assert.IsAssignableFrom<IResult>(result);
        await response.ExecuteAsync(context);

        return context.Response;
    }

    private static DefaultHttpContext CrearContexto(
        Authenticate authenticate,
        string token,
        Operation operation)
    {
        var builder = new ServiceCollection()
            .AddSingleton(authenticate)
            .AddScoped<IBranchScopeAccessor, BranchScopeAccessor>()
            .AddLogging();
        builder.AddOperationRevalidation();
        var context = new DefaultHttpContext
        {
            RequestServices = builder.BuildServiceProvider(),
            Response = { Body = new MemoryStream() },
        };
        context.Request.Headers.Authorization = string.IsNullOrEmpty(token)
            ? string.Empty
            : $"Bearer {token}";
        context.SetEndpoint(new Endpoint(
            _ => Task.CompletedTask,
            new EndpointMetadataCollection(new OperationMetadata(operation)),
            "prueba"));

        return context;
    }
}
