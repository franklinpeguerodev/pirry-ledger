using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace PirryLedger.Core.AccessControl.Infrastructure;

internal sealed class RecoveryCodeRepository : IRecoveryCodeRepository
{
    private readonly AccessControlDbContext _context;

    public RecoveryCodeRepository(AccessControlDbContext context) => _context = context;

    public Task<RecoveryCode?> FindByHashAsync(
        string codeHash,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(codeHash))
        {
            return Task.FromResult<RecoveryCode?>(null);
        }

        var normalized = codeHash.Trim().ToLowerInvariant();
        return _context.RecoveryCodes.AsNoTracking()
            .FirstOrDefaultAsync(code => code.CodeHash == normalized, cancellationToken);
    }

    public async Task<RecoveryCode?> FindByHashForUpdateAsync(
        string codeHash,
        CancellationToken cancellationToken = default)
    {
        if (_context.Database.CurrentTransaction is null)
            throw new InvalidOperationException("La búsqueda bloqueada requiere una transacción activa.");
        if (string.IsNullOrWhiteSpace(codeHash))
            return null;

        var normalized = codeHash.Trim().ToLowerInvariant();
        var tracked = _context.RecoveryCodes.Local.FirstOrDefault(code => code.CodeHash == normalized);
        if (tracked is not null)
        {
            var entry = _context.Entry(tracked);
            if (entry.State != EntityState.Unchanged)
                throw new InvalidOperationException("El código tiene cambios pendientes de guardar.");
            entry.State = EntityState.Detached;
        }

        return await _context.RecoveryCodes.FromSqlInterpolated($"""
            SELECT * FROM ac_recovery_codes WHERE code_hash = {normalized} FOR UPDATE
            """).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> HasPendingAsync(Guid userId, DateTime utcNow, CancellationToken cancellationToken = default) =>
        _context.RecoveryCodes.AnyAsync(code =>
            code.UserId == userId && code.UsedAtUtc == null && code.ExpiresAtUtc > utcNow, cancellationToken);

    public async Task InvalidatePendingAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await _context.RecoveryCodes
            .Where(code => code.UserId == userId && code.UsedAtUtc == null)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task SaveAsync(RecoveryCode code, CancellationToken cancellationToken = default)
    {
        if (_context.RecoveryCodes.Local.Any(existing => existing.Id == code.Id))
        {
            _context.RecoveryCodes.Update(code);
        }
        else
        {
            _context.RecoveryCodes.Add(code);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
