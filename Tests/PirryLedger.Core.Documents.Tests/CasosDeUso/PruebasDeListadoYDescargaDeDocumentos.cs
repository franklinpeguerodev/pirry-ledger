using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Documents.Application.Exceptions;
using PirryLedger.Core.Documents.Domain.Entities;

namespace PirryLedger.Core.Documents.Tests.CasosDeUso;

// RF-DOC-02, RF-DOC-03 y RF-DOC-04: listar, descargar y eliminar, con la
// regla de propiedad y el rechazo de los eliminados.
public sealed class PruebasDeListadoYDescargaDeDocumentos
{
    [Fact]
    public async Task SesionRevocadaAntesDeEliminarConservaElRegistroYLosBytes()
    {
        var scenario = new EscenarioDeDocumentos();
        var token = await scenario.OpenStandardSessionAsync();
        var document = await scenario.NewUpload(token).ExecuteAsync("factura.pdf", "application/pdf", Content);
        await scenario.Authenticate.AuthorizeOperationAsync(token, Operation.DeleteDocument);
        var delete = scenario.NewDelete(token);
        await new Logout(scenario.Sessions, scenario.Clock).ExecuteAsync(token);

        await Assert.ThrowsAsync<InvalidSessionException>(() => delete.ExecuteAsync(document.Id));

        Assert.False((await scenario.Documents.FindAsync(document.Id))!.IsDeleted);
        Assert.Equal(1, scenario.Documents.SaveCount);
        Assert.Equal(Content, Assert.Single(scenario.Store.Objects.Values));
    }

    private static readonly byte[] Content = [1, 2, 3, 4];

    [Fact]
    public async Task ListarDocumentosMuestraSoloLosPropiosDelUsuarioEstandar()
    {
        var scenario = new EscenarioDeDocumentos();
        var standardToken = await scenario.OpenStandardSessionAsync();
        var otherToken = await scenario.OpenOtherSessionAsync();

        await scenario.NewUpload(standardToken).ExecuteAsync("mio.pdf", "application/pdf", Content);
        await scenario.NewUpload(otherToken).ExecuteAsync("ajeno.pdf", "application/pdf", Content);

        var documents = await scenario.NewList(standardToken).ExecuteAsync();

        var document = Assert.Single(documents);
        Assert.Equal("mio.pdf", document.Name);
    }

    [Fact]
    public async Task ListarDocumentosMuestraTodosAlAdministrador()
    {
        var scenario = new EscenarioDeDocumentos();
        var standardToken = await scenario.OpenStandardSessionAsync();
        var otherToken = await scenario.OpenOtherSessionAsync();
        var adminToken = await scenario.OpenAdminSessionAsync();

        await scenario.NewUpload(standardToken).ExecuteAsync("mio.pdf", "application/pdf", Content);
        await scenario.NewUpload(otherToken).ExecuteAsync("ajeno.pdf", "application/pdf", Content);

        var documents = await scenario.NewList(adminToken).ExecuteAsync();

        Assert.Equal(2, documents.Count);
    }

    [Fact]
    public async Task ListarDocumentosNoMuestraLosEliminados()
    {
        var scenario = new EscenarioDeDocumentos();
        var token = await scenario.OpenStandardSessionAsync();
        var document = await scenario.NewUpload(token).ExecuteAsync("factura.pdf", "application/pdf", Content);

        await scenario.NewDelete(token).ExecuteAsync(document.Id);
        var documents = await scenario.NewList(token).ExecuteAsync();

        Assert.Empty(documents);
    }

    [Fact]
    public async Task DescargarDocumentoPropioDevuelveLosBytes()
    {
        var scenario = new EscenarioDeDocumentos();
        var token = await scenario.OpenStandardSessionAsync();
        var document = await scenario.NewUpload(token).ExecuteAsync("factura.pdf", "application/pdf", Content);

        var content = await scenario.NewDownload(token).ExecuteAsync(document.Id);

        Assert.Equal(Content, content.Content);
        Assert.Equal("factura.pdf", content.Name);
        Assert.Equal("application/pdf", content.ContentType);
    }

    [Fact]
    public async Task DescargarDocumentoAjenoSeRechazaParaElUsuarioEstandar()
    {
        var scenario = new EscenarioDeDocumentos();
        var ownerToken = await scenario.OpenStandardSessionAsync();
        var otherToken = await scenario.OpenOtherSessionAsync();
        var document = await scenario.NewUpload(ownerToken).ExecuteAsync("factura.pdf", "application/pdf", Content);

        await Assert.ThrowsAsync<DocumentAccessDeniedException>(
            () => scenario.NewDownload(otherToken).ExecuteAsync(document.Id));

        var stored = await scenario.Documents.FindAsync(document.Id);
        Assert.False(stored!.IsDeleted);
        Assert.Single(scenario.Store.Objects);
    }

    [Fact]
    public async Task DescargarDocumentoAjenoFuncionaParaElAdministrador()
    {
        var scenario = new EscenarioDeDocumentos();
        var ownerToken = await scenario.OpenStandardSessionAsync();
        var adminToken = await scenario.OpenAdminSessionAsync();
        var document = await scenario.NewUpload(ownerToken).ExecuteAsync("factura.pdf", "application/pdf", Content);

        var content = await scenario.NewDownload(adminToken).ExecuteAsync(document.Id);

        Assert.Equal(Content, content.Content);
    }

    [Fact]
    public async Task DescargarUnDocumentoEliminadoSeRechaza()
    {
        var scenario = new EscenarioDeDocumentos();
        var token = await scenario.OpenStandardSessionAsync();
        var document = await scenario.NewUpload(token).ExecuteAsync("factura.pdf", "application/pdf", Content);
        await scenario.NewDelete(token).ExecuteAsync(document.Id);

        await Assert.ThrowsAsync<DocumentNotFoundException>(
            () => scenario.NewDownload(token).ExecuteAsync(document.Id));
    }

    [Fact]
    public async Task EliminarDocumentoEsLogicoYElRegistroYElObjetoPermanece()
    {
        var scenario = new EscenarioDeDocumentos();
        var token = await scenario.OpenStandardSessionAsync();
        var document = await scenario.NewUpload(token).ExecuteAsync("factura.pdf", "application/pdf", Content);

        await scenario.NewDelete(token).ExecuteAsync(document.Id);

        var stored = await scenario.Documents.FindAsync(document.Id);
        Assert.NotNull(stored);
        Assert.True(stored!.IsDeleted);
        Assert.Equal(scenario.Standard.Id, stored.DeletedByUserId);
        Assert.Equal(scenario.Clock.UtcNow, stored.DeletedAtUtc);
        Assert.Single(scenario.Store.Objects);
        Assert.Equal(2, scenario.AuditWriter.Events.Count);
        var audit = scenario.AuditWriter.Events[1];
        Assert.Equal(scenario.Standard.Id, audit.ActorId);
        Assert.Equal("DocumentDeleted", audit.Action);
        Assert.Equal("Document", audit.Entity);
        Assert.Equal(document.Id, audit.EntityId);
        Assert.Equal(stored.DeletedAtUtc, audit.OccurredAtUtc);
        Assert.False(audit.BeforeValue.GetProperty("deleted").GetBoolean());
        Assert.True(audit.AfterValue.GetProperty("deleted").GetBoolean());
    }

    [Fact]
    public async Task EliminarDocumentoAjenoSeRechazaParaElUsuarioEstandar()
    {
        var scenario = new EscenarioDeDocumentos();
        var ownerToken = await scenario.OpenStandardSessionAsync();
        var otherToken = await scenario.OpenOtherSessionAsync();
        var document = await scenario.NewUpload(ownerToken).ExecuteAsync("factura.pdf", "application/pdf", Content);

        await Assert.ThrowsAsync<DocumentAccessDeniedException>(
            () => scenario.NewDelete(otherToken).ExecuteAsync(document.Id));

        var stored = await scenario.Documents.FindAsync(document.Id);
        Assert.NotNull(stored);
        Assert.False(stored!.IsDeleted);
        Assert.Single(scenario.AuditWriter.Events);
    }

    [Fact]
    public async Task EliminarDocumentoAjenoFuncionaParaElAdministrador()
    {
        var scenario = new EscenarioDeDocumentos();
        var ownerToken = await scenario.OpenStandardSessionAsync();
        var adminToken = await scenario.OpenAdminSessionAsync();
        var document = await scenario.NewUpload(ownerToken).ExecuteAsync("factura.pdf", "application/pdf", Content);

        await scenario.NewDelete(adminToken).ExecuteAsync(document.Id);

        var stored = await scenario.Documents.FindAsync(document.Id);
        Assert.True(stored!.IsDeleted);
        Assert.Equal(scenario.Admin.Id, stored.DeletedByUserId);
    }

    [Fact]
    public async Task DescargarUnDocumentoInexistenteSeRechaza()
    {
        var scenario = new EscenarioDeDocumentos();
        var token = await scenario.OpenStandardSessionAsync();

        await Assert.ThrowsAsync<DocumentNotFoundException>(
            () => scenario.NewDownload(token).ExecuteAsync(Guid.NewGuid()));
    }
}
