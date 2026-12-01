using Microsoft.EntityFrameworkCore;
using PirryLedger.Core.Files.Domain.Entities;

namespace PirryLedger.Core.Files.Infrastructure.Persistence;

// Contexto propio de la pieza de documentos. Es duenia de sus tablas
// (doc_*): no ve las de AccessControl (ac_*), Notifications (not_*) ni
// Permissions (per_*), y ellas no ven esta (RD-01).
//
// El vinculo con otras piezas ocurre por identidad (ids) y por los contratos de
// PirryLedger.Core.Contracts, nunca por relaciones entre tablas: por eso no hay
// claves foraneas hacia ac_users ni hacia las sucursales.
public sealed partial class FilesDbContext : DbContext
{
    public FilesDbContext(DbContextOptions<FilesDbContext> options)
        : base(options)
    {
    }

    public DbSet<Document> Documents => Set<Document>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FilesDbContext).Assembly);
    }
}
