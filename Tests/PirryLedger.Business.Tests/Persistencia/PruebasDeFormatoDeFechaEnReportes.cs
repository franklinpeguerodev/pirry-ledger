using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Business.Tests.Imagenes;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Reports;
using PirryLedger.Core.Reports.Application;

namespace PirryLedger.Business.Tests.Persistencia;

public sealed class PruebasDeFormatoDeFechaEnReportes
{
    public static IEnumerable<object[]> FechasFueraDelContrato()
    {
        var routes = new[] { "permission-requests", "business/sales", "business/collections",
            "business/products", "business/exclusions", "business/employees",
            "business/debts/pending", "business/debts/settled", "business/closings" };
        var ranges = new[] { ("02/11/2026", "02/12/2026"),
            ("11/24/2026", "2026-11-25"), ("2026-11-24", "11/25/2026") };
        foreach (var route in routes)
            foreach (var (from, to) in ranges)
                yield return [route, from, to];
    }

    [Theory]
    [MemberData(nameof(FechasFueraDelContrato))]
    public async Task H02FechaFueraDeIsoRechazaSinConsultarNiModificarDatos(string route, string from, string to)
    {
        // Preparar.
        await using var fixture = await SoporteDeReportes.CrearAsync();
        var read = new Lectura();
        var permissions = new OrigenDePermisos();
        await using var server = new ServidorDePruebasHttp(services =>
        {
            services.AddSingleton<IBusinessReportSource>(fixture.Source);
            services.AddSingleton<IBranchDirectory>(new Directorio(fixture.A, fixture.B));
            services.AddSingleton<IPermissionRequestReportSource>(permissions);
            services.AddSingleton<IReportReadSession>(read);
            services.AddScoped<GetBusinessReports>();
        });
        server.Cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", server.TokenDeAdministrator());
        var query = "?from=" + Uri.EscapeDataString(from) + "&to=" + Uri.EscapeDataString(to);

        // Actuar.
        var response = await server.Cliente.GetAsync("/api/reports/" + route + query + "&grouping=Day");

        // Verificar.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, read.Calls);
        Assert.Equal(0, permissions.Calls);
        Assert.False(fixture.Context.ChangeTracker.HasChanges());
    }

    [Theory]
    [InlineData("permission-requests", false)]
    [InlineData("permission-requests", true)]
    [InlineData("business/sales", false)]
    [InlineData("business/sales", true)]
    public async Task H02ElEnlaceInvalidoDevuelveErrorEnEspanolSinConsultar(string ruta, bool lanzarError)
    {
        // Preparar.
        await using var fixture = await SoporteDeReportes.CrearAsync();
        var read = new Lectura();
        var permissions = new OrigenDePermisos();
        await using var server = new ServidorDePruebasHttp(services =>
        {
            services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = lanzarError);
            services.AddSingleton<IBusinessReportSource>(fixture.Source);
            services.AddSingleton<IBranchDirectory>(new Directorio(fixture.A, fixture.B));
            services.AddSingleton<IPermissionRequestReportSource>(permissions);
            services.AddSingleton<IReportReadSession>(read);
            services.AddScoped<GetBusinessReports>();
        });
        server.Cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", server.TokenDeAdministrator());

        // Actuar.
        var response = await server.Cliente.GetAsync("/api/reports/" + ruta
            + "?from=02%2F11%2F2026&to=2026-11-28&grouping=Day");

        // Verificar.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("El cuerpo de la peticion no es valido.", error.RootElement.GetProperty("message").GetString());
        Assert.Equal(0, read.Calls);
        Assert.Equal(0, permissions.Calls);
        Assert.False(fixture.Context.ChangeTracker.HasChanges());
    }

    private sealed class Lectura : IReportReadSession
    {
        public int Calls { get; private set; }
        public Task<T> ExecuteAsync<T>(Func<Task<T>> query, CancellationToken ct = default)
        {
            Calls++;
            return query();
        }
    }

    private sealed class Directorio(Guid a, Guid b) : IBranchDirectory
    {
        public Task<IReadOnlyList<BranchScope>> ListAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<BranchScope>>([new(a, "A", "Prueba", false), new(b, "B", "Prueba", false)]);
        public Task<BranchScope?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<BranchScope?>(null);
    }

    private sealed class OrigenDePermisos : IPermissionRequestReportSource
    {
        public int Calls { get; private set; }
        public Task<IReadOnlyList<PermissionRequestCount>> AggregateAsync(DateTime from, DateTime until,
            IReadOnlyCollection<Guid> branches, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<PermissionRequestCount>>([]);
        }
    }
}
