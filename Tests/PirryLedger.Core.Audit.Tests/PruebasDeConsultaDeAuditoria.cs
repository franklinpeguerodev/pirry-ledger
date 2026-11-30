using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.AccessControl.Domain.Enums;
using PirryLedger.Core.Audit.Api;
using PirryLedger.Core.Audit.Application;
using PirryLedger.Core.Contracts.Auth;

namespace PirryLedger.Core.Audit.Tests;

public sealed class PruebasDeConsultaDeAuditoria
{
    [Fact]
    public async Task UnEstandarNoConsultaElHistorial()
    {
        var reader = new LectorDeAuditoria();
        var query = new QueryAudit(new AutorizacionDeConsulta(Role.Standard), reader, TimeZoneInfo.Utc);

        await Assert.ThrowsAsync<InsufficientRoleException>(
            () => query.ExecuteAsync(null, null, null, null, 0, default));

        Assert.Null(reader.Filter);
    }

    [Fact]
    public async Task ConsultarUnDiaIncluyeTodoElDiaLocalYCombinaLosFiltros()
    {
        var actor = Guid.NewGuid();
        var day = new DateOnly(2026, 11, 29);
        var zone = TimeZoneInfo.CreateCustomTimeZone("Zona de prueba", TimeSpan.FromHours(-4), "Zona de prueba", "Zona de prueba");
        var reader = new LectorDeAuditoria();
        var query = new QueryAudit(new AutorizacionDeConsulta(Role.Administrator), reader, zone);

        await query.ExecuteAsync(actor, "document", day, day, 0, default);

        Assert.Equal(new AuditFilter(actor, "Document", new DateTime(2026, 11, 29, 4, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 11, 30, 4, 0, 0, DateTimeKind.Utc)), reader.Filter);
    }

    [Fact]
    public async Task UnFiltroDeEntidadInvalidoSeRechazaSinConsultar()
    {
        var reader = new LectorDeAuditoria();
        var query = new QueryAudit(new AutorizacionDeConsulta(Role.Administrator), reader, TimeZoneInfo.Utc);

        await Assert.ThrowsAsync<AuditFilterException>(
            () => query.ExecuteAsync(null, "1", null, null, 0, default));

        Assert.Null(reader.Filter);
    }

    [Fact]
    public async Task LaApiSoloExponeLaConsultaDelHistorial()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddScoped<QueryAudit>();
        await using var app = builder.Build();
        IEndpointRouteBuilder routes = app;

        routes.MapAudit();

        var endpoint = Assert.Single(routes.DataSources.SelectMany(source => source.Endpoints));
        Assert.Equal("GET", Assert.Single(endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods));
        Assert.Equal(Operation.ViewAudit, endpoint.Metadata.GetMetadata<OperationMetadata>()!.Operation);
    }

    private sealed class LectorDeAuditoria : IAuditReader
    {
        public AuditFilter? Filter { get; private set; }

        public Task<AuditPage> ReadAsync(AuditFilter filter, int offset, CancellationToken cancellationToken)
        {
            Filter = filter;
            return Task.FromResult(new AuditPage([], null));
        }
    }

    private sealed class AutorizacionDeConsulta(Role role) : ICurrentOperationAuthorization
    {
        public Task<OperationCaller> RevalidateAsync(Operation operation, CancellationToken cancellationToken)
        {
            if (RoleRequirements.RequiredRole(operation) != role)
                throw new InsufficientRoleException();

            return Task.FromResult(new OperationCaller(Guid.NewGuid(), "Administrador", Guid.Empty, true));
        }
    }
}
