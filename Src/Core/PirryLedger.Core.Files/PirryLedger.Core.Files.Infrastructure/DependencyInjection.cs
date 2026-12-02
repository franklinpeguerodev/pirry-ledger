using Microsoft.EntityFrameworkCore;
using PirryLedger.Core.Contracts.Files;
using PirryLedger.Core.Contracts.Time;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Core.Files.Application;
using PirryLedger.Core.Files.Application.Ports;
using PirryLedger.Core.Files.Application.UseCases;
using PirryLedger.Core.Files.Infrastructure.Persistence;
using PirryLedger.Core.Files.Infrastructure.Storage;
using PirryLedger.Core.Contracts.Persistence;

namespace PirryLedger.Core.Files.Infrastructure;

// La pieza se registra a si misma. El Host solo llama a este metodo y no
// necesita saber que DbContext, repositorio o almacenamiento existen aqui
// (RD-01).
public static class DependencyInjection
{
    public static IServiceCollection AddPrivateImageFiles(
        this IServiceCollection services, R2StorageConfiguration configuration)
    {
        services.AddSingleton<IPrivateImageFiles>(provider =>
            new PrivateImageFiles(new R2ImageStore(configuration), configuration, provider.GetRequiredService<IClock>()));
        return services;
    }

    public static IServiceCollection AddFiles(
        this IServiceCollection services,
        string connectionString,
        DocumentStorageConfiguration? storage,
        DocumentUploadOptions uploadOptions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<FilesDbContext>((provider, options) =>
        {
            var shared = provider.GetService<IModuleDatabaseConnection>();
            if (shared is null)
                options.UseNpgsql(connectionString);
            else
                options.UseNpgsql(shared.Connection);
        });
        services.AddScoped<IModuleTransactionParticipant>(provider => provider.GetRequiredService<FilesDbContext>());

        // ADR 018: el paso de migracion de la pieza.
        services.AddScoped<PirryLedger.Core.Contracts.Persistence.IModuleMigration, FilesMigration>();

        services.AddScoped<IDocumentRepository, DocumentRepository>();

        var configuration = storage ?? DocumentStorageConfiguration.Empty;

        services.AddSingleton(uploadOptions);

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

        services.AddScoped<UploadDocument>();
        services.AddScoped<ListDocuments>();
        services.AddScoped<DownloadDocument>();
        services.AddScoped<DeleteDocument>();

        return services;
    }
}
