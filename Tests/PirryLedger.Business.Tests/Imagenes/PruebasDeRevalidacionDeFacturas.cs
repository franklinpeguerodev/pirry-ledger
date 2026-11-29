using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PirryLedger.Core.AccessControl.Application;

namespace PirryLedger.Business.Tests.Imagenes;

public sealed class PruebasDeRevalidacionDeFacturas
{
    [Fact]
    public async Task RevocarLaSesionDespuesDelFiltroImpideEmitirLaFactura()
    {
        await using var servidor = new ServidorDePruebasHttp();
        var token = servidor.TokenDeStandard();
        var producto = servidor.CrearProducto();
        var hash = SessionTokenGenerator.CalculateHash(token);
        servidor.Sesiones.BeforeCurrentLookup = () =>
            servidor.Sesiones.CloseByHashAsync(hash, servidor.Clock.UtcNow);
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, "/api/billing/invoices");
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        solicitud.Content = JsonContent.Create(new
        {
            isDelivery = false,
            items = new[] { new { productId = producto.Id, quantity = 1 } }
        });

        using var respuesta = await servidor.Cliente.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal(2, servidor.Sesiones.Lookups);
    }
}
