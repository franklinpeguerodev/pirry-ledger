using Microsoft.EntityFrameworkCore;
using PirryLedger.Core.Permissions.Application.Ports;
using PirryLedger.Core.Permissions.Domain.Entities;

namespace PirryLedger.Core.Permissions.Infrastructure.Persistence;

internal sealed class PermissionGrantRepository : IPermissionGrantRepository
{
    private readonly PermissionsDbContext _context;

    public PermissionGrantRepository(PermissionsDbContext context)
    {
        _context = context;
    }

    public async Task SaveAsync(PermissionGrant grant, CancellationToken cancellationToken = default)
    {
        if (_context.Database.IsRelational())
        {
            await SaveAtomicAsync(grant, cancellationToken);
            return;
        }

        // El proveedor en memoria conserva el camino usado por las pruebas existentes.
        var existing = await _context.PermissionGrants
            .FirstOrDefaultAsync(g =>
                g.UserId == grant.UserId &&
                g.PermissionName == grant.PermissionName,
                cancellationToken);

        if (existing is not null)
        {
            existing.Regrant(grant.GrantedAtUtc, grant.GrantedByUserId);
        }
        else
        {
            if (!_context.PermissionGrants.Local.Any(local => local.Id == grant.Id))
            {
                _context.PermissionGrants.Add(grant);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task SaveAtomicAsync(PermissionGrant grant, CancellationToken cancellationToken)
    {
        await using var transaction = _context.Database.CurrentTransaction is null
            ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;
        var rows = await _context.PermissionGrants.FromSqlInterpolated($"""
            INSERT INTO per_permission_grants (id, user_id, permission_name, granted_at_utc, granted_by_user_id)
            VALUES ({grant.Id}, {grant.UserId}, {grant.PermissionName}, {grant.GrantedAtUtc}, {grant.GrantedByUserId})
            ON CONFLICT (user_id, permission_name) DO UPDATE SET
                granted_at_utc = EXCLUDED.granted_at_utc,
                granted_by_user_id = EXCLUDED.granted_by_user_id
            RETURNING *;
            """).AsNoTracking().ToListAsync(cancellationToken);
        var saved = rows.Single();

        // El SQL conserva la identidad existente. Actualizar también su copia seguida.
        var tracked = _context.PermissionGrants.Local.FirstOrDefault(item => item.Id == saved.Id);
        if (tracked is not null)
        {
            var entry = _context.Entry(tracked);
            entry.CurrentValues.SetValues(saved);
            entry.OriginalValues.SetValues(saved);
            entry.State = EntityState.Unchanged;
        }

        // La aprobación puede tener cambios pendientes en el mismo contexto.
        await _context.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(
        Guid userId,
        string permissionName,
        CancellationToken cancellationToken = default) =>
        _context.PermissionGrants
            .AsNoTracking()
            .AnyAsync(grant =>
                grant.UserId == userId
                && grant.PermissionName == permissionName,
                cancellationToken);

    public async Task<bool> ConsumeAsync(
        Guid userId,
        string permissionName,
        CancellationToken cancellationToken = default)
    {
        var grant = await _context.PermissionGrants
            .FirstOrDefaultAsync(candidate =>
                candidate.UserId == userId
                && candidate.PermissionName == permissionName,
                cancellationToken);

        if (grant is null)
        {
            return false;
        }

        _context.PermissionGrants.Remove(grant);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Otra peticion borro la fila entre la consulta y el DELETE. El
            // perdedor devuelve false, que es la verdad: ya no hay concesion.
            _context.Entry(grant).State = EntityState.Detached;
            return false;
        }

        return true;
    }
}
