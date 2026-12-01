using Microsoft.EntityFrameworkCore;
using PirryLedger.Core.Contracts.Persistence;

namespace PirryLedger.Core.Files.Infrastructure.Persistence;

// ADR 018: el paso de migracion de la pieza de documentos.
internal sealed class FilesMigration : IModuleMigration
{
    private readonly FilesDbContext _context;

    public FilesMigration(FilesDbContext context)
    {
        _context = context;
    }

    public string Name => "Files";

    public Task ApplyAsync(CancellationToken cancellationToken) =>
        _context.Database.MigrateAsync(cancellationToken);
}
