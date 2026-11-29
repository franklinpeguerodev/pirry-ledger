using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Documents.Application;
using PirryLedger.Core.Documents.Application.Ports;
using PirryLedger.Core.Documents.Application.UseCases;
using PirryLedger.Core.Documents.Infrastructure.Persistence;
using PirryLedger.Core.Documents.Infrastructure.Storage;

namespace PirryLedger.Core.Documents.Infrastructure;

// La pieza se registra a si misma. El Host solo llama a este metodo y no
// necesita saber que DbContext, repositorio o almacenamiento existen aqui
// (RD-01).
public static class DependencyInjection
{
    public static IServiceCollection AddDocuments(
        this IServiceCollection services,
        string connectionString,
        DocumentStorageConfiguration? storage = null,
        DocumentUploadOptions? uploadOptions = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<DocumentDbContext>(options =>
            options.UseNpgsql(connectionString));

        // ADR 018: el paso de migracion de la pieza.
        services.AddScoped<PirryLedger.Core.Contracts.Persistence.IModuleMigration, DocumentsMigration>();

        services.AddScoped<IDocumentRepository, DocumentRepository>();

        var configuration = storage ?? DocumentStorageConfiguration.Empty;

        services.AddSingleton(uploadOptions ?? DocumentUploadOptions.Default);

        if (configuration.IsConfigured)
        {
            services.AddSingleton(configuration);
            services.AddSingleton<IDocumentStore, SeaweedDocumentStore>();
        }
        else
        {
            // Sin configuracion la aplicacion arranca igual y las operaciones
            // de documentos responden 503 controlado (ADR 017, decision 9).
            services.AddSingleton<IDocumentStore, UnavailableDocumentStore>();
        }

        // Casos de uso conectados a los contratos compartidos de autorización y tiempo.
        services.AddScoped<UploadDocument>(provider => new UploadDocument(
            provider.GetRequiredService<IDocumentRepository>(),
            provider.GetRequiredService<IDocumentStore>(),
            provider.GetRequiredService<ICurrentOperationAuthorization>(),
            provider.GetRequiredService<IClock>(),
            provider.GetRequiredService<DocumentUploadOptions>()));

        services.AddScoped<ListDocuments>(provider => new ListDocuments(
            provider.GetRequiredService<IDocumentRepository>(),
            provider.GetRequiredService<ICurrentOperationAuthorization>()));

        services.AddScoped<DownloadDocument>(provider => new DownloadDocument(
            provider.GetRequiredService<IDocumentRepository>(),
            provider.GetRequiredService<IDocumentStore>(),
            provider.GetRequiredService<ICurrentOperationAuthorization>()));

        services.AddScoped<DeleteDocument>(provider => new DeleteDocument(
            provider.GetRequiredService<IDocumentRepository>(),
            provider.GetRequiredService<ICurrentOperationAuthorization>(),
            provider.GetRequiredService<IClock>()));

        return services;
    }
}
