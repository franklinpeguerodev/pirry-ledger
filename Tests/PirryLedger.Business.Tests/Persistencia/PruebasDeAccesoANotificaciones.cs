using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Business.Tests.Imagenes;
using PirryLedger.Core.Notifications.Application;
using PirryLedger.Core.Notifications.Domain.Entities;

namespace PirryLedger.Business.Tests.Persistencia;

public sealed class PruebasDeAccesoANotificaciones
{
    [Theory]
    [InlineData("GET", "/api/notifications")]
    [InlineData("GET", "/api/notifications/email-queue")]
    [InlineData("GET", "/api/notifications/email-preference")]
    [InlineData("PUT", "/api/notifications/email-preference")]
    [InlineData("POST", "/api/notifications/read-all")]
    [InlineData("POST", "/api/notifications/00000000-0000-0000-0000-000000000001/read")]
    public async Task CadaRutaSinSesionResponde401(string method, string path)
    {
        await using var server = new ServidorDePruebasHttp(RegistrarCasosSinEjecutar);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "PUT") request.Content = JsonContent.Create(new { emailEnabled = false });

        using var response = await server.Cliente.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("PUT", "application/json", "{", HttpStatusCode.BadRequest)]
    [InlineData("PUT", "text/plain", "texto", HttpStatusCode.UnsupportedMediaType)]
    [InlineData("DELETE", "application/json", "{}", HttpStatusCode.MethodNotAllowed)]
    public async Task ElEnrutamientoYElEnlaceConservanSusRechazosSinSesion(
        string method, string mediaType, string body, HttpStatusCode status)
    {
        await using var server = new ServidorDePruebasHttp(RegistrarCasosSinEjecutar);
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/notifications/email-preference")
        {
            Content = new StringContent(body, Encoding.UTF8, mediaType),
        };

        using var response = await server.Cliente.SendAsync(request);

        Assert.Equal(status, response.StatusCode);
    }

    [Fact]
    public async Task EstandarNoConsultaLaColaYAdministradorSiPuede()
    {
        var inspection = new ConsultaDeCola();
        await using var server = new ServidorDePruebasHttp(services =>
        {
            services.AddSingleton<IEmailQueueInspection>(inspection);
            services.AddScoped<InspectEmailQueue>();
        });
        var client = server.Cliente;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", server.TokenDeStandard());

        using var forbidden = await client.GetAsync("/api/notifications/email-queue");

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(0, inspection.Calls);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", server.TokenDeAdministrator());
        using var allowed = await client.GetAsync("/api/notifications/email-queue");

        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(1, inspection.Calls);
    }

    [Fact]
    public async Task LaBandejaUsaLaIdentidadDelFiltroYRechazaMarcarUnAvisoAjeno()
    {
        var inbox = new Bandeja();
        await using var server = new ServidorDePruebasHttp(services =>
        {
            services.AddSingleton<INotificationInboxRepository>(inbox);
            services.AddScoped<ManageNotificationInbox>();
        });
        var token = server.TokenDeStandard();
        var user = (await server.Usuarios.FindByEmailAsync("cajero@ejemplo.com"))!;
        var own = Notification.Create(user.Id, "Propio", "Aviso", server.Clock.UtcNow);
        var foreign = Notification.Create(Guid.NewGuid(), "Ajeno", "Aviso", server.Clock.UtcNow);
        inbox.Items.AddRange([own, foreign]);
        server.Cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var lookups = server.Sesiones.Lookups;
        var items = await server.Cliente.GetFromJsonAsync<NotificationView[]>("/api/notifications");
        Assert.Equal(lookups + 1, server.Sesiones.Lookups);
        using var rejected = await server.Cliente.PostAsync($"/api/notifications/{foreign.Id}/read", null);

        Assert.Equal(own.Id, Assert.Single(items!).Id);
        Assert.Equal(HttpStatusCode.NotFound, rejected.StatusCode);
        Assert.All(inbox.Items, item => Assert.Null(item.ReadAtUtc));
    }

    private static void RegistrarCasosSinEjecutar(IServiceCollection services)
    {
        services.AddSingleton((InspectEmailQueue)RuntimeHelpers.GetUninitializedObject(typeof(InspectEmailQueue)));
        services.AddSingleton((ManageNotificationInbox)RuntimeHelpers.GetUninitializedObject(typeof(ManageNotificationInbox)));
        services.AddSingleton((ManageNotificationPreference)RuntimeHelpers.GetUninitializedObject(typeof(ManageNotificationPreference)));
    }

    private sealed class ConsultaDeCola : IEmailQueueInspection
    {
        public int Calls { get; private set; }
        public Task<EmailQueuePage> ListAsync(EmailQueueFilter filter, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new EmailQueuePage([], 0));
        }
    }

    private sealed class Bandeja : INotificationInboxRepository
    {
        public List<Notification> Items { get; } = [];
        public Task<IReadOnlyList<Notification>> ListOwnAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Notification>>(Items.Where(item => item.RecipientUserId == userId).ToArray());

        public Task<bool> MarkReadAsync(Guid userId, Guid notificationId, DateTime readAtUtc, CancellationToken cancellationToken)
        {
            var item = Items.SingleOrDefault(item => item.Id == notificationId && item.RecipientUserId == userId);
            item?.MarkRead(readAtUtc);
            return Task.FromResult(item is not null);
        }

        public Task<int> MarkAllReadAsync(Guid userId, DateTime readAtUtc, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
