using System.Text.Json;
using PirryLedger.Core.Audit.Application;
using PirryLedger.Core.Contracts.Auth;

namespace PirryLedger.Core.Audit.Tests;

public sealed class PruebasDeConsultaDeAuditoria
{
    [Fact]
    public async Task ConvierteDiasLocalesEnLimitesUtcExclusivosYFiltraPorActor()
    {
        var repository = new RecordingAuditQueryRepository(26);
        var authorization = new RecordingAuthorization();
        var query = new QueryAudit(
            repository,
            authorization,
            TimeZoneInfo.CreateCustomTimeZone("negocio", TimeSpan.FromHours(-4), "negocio", "negocio"));
        var actorId = Guid.NewGuid();

        var page = await query.ExecuteAsync(
            actorId.ToString(),
            "User",
            "2026-11-29",
            "2026-11-29",
            "10",
            "25");

        Assert.Equal(Operation.QueryAudit, authorization.LastOperation);
        Assert.Equal(actorId, repository.Criteria!.ActorId);
        Assert.Equal("User", repository.Criteria.Entity);
        Assert.Equal(new DateTime(2026, 11, 29, 4, 0, 0, DateTimeKind.Utc), repository.Criteria.FromUtc);
        Assert.Equal(new DateTime(2026, 11, 30, 4, 0, 0, DateTimeKind.Utc), repository.Criteria.UntilUtc);
        Assert.Equal(10, repository.Offset);
        Assert.Equal(26, repository.Limit);
        Assert.Equal(25, page.Entries.Count);
        Assert.Equal(35, page.NextOffset);
    }

    [Fact]
    public async Task RangoInvertidoSeRechazaAntesDeConsultar()
    {
        var repository = new RecordingAuditQueryRepository();
        var query = CreateQuery(repository);

        await Assert.ThrowsAsync<AuditQueryRejectedException>(
            () => query.ExecuteAsync(null, null, "2026-11-30", "2026-11-29", null, null));

        Assert.Null(repository.Criteria);
    }

    [Fact]
    public async Task IdentificadorDeActorInvalidoSeRechazaAntesDeConsultar()
    {
        var repository = new RecordingAuditQueryRepository();
        var query = CreateQuery(repository);

        await Assert.ThrowsAsync<AuditQueryRejectedException>(
            () => query.ExecuteAsync("invalid", null, null, null, null, null));

        Assert.Null(repository.Criteria);
    }

    [Fact]
    public async Task FechaFinalMaximaSeRechazaDeFormaControlada()
    {
        var repository = new RecordingAuditQueryRepository();
        var query = CreateQuery(repository);

        await Assert.ThrowsAsync<AuditQueryRejectedException>(
            () => query.ExecuteAsync(null, null, null, "9999-12-31", null, null));

        Assert.Null(repository.Criteria);
    }

    [Fact]
    public async Task IncluyeElDiaLocalAunqueElRelojSalteLaMedianoche()
    {
        var repository = new RecordingAuditQueryRepository();
        var query = new QueryAudit(repository, new RecordingAuthorization(),
            TimeZoneInfo.FindSystemTimeZoneById("America/Santiago"));

        await query.ExecuteAsync(null, null, "2026-09-06", "2026-09-06", null, null);

        Assert.Equal(new DateTime(2026, 9, 6, 4, 0, 0, DateTimeKind.Utc), repository.Criteria!.FromUtc);
        Assert.Equal(new DateTime(2026, 9, 7, 3, 0, 0, DateTimeKind.Utc), repository.Criteria.UntilUtc);
    }

    private static QueryAudit CreateQuery(RecordingAuditQueryRepository repository) =>
        new(repository, new RecordingAuthorization(), TimeZoneInfo.Utc);

    private sealed class RecordingAuthorization : ICurrentOperationAuthorization
    {
        public Operation? LastOperation { get; private set; }

        public Task<OperationCaller> RevalidateAsync(Operation operation, CancellationToken cancellationToken = default)
        {
            LastOperation = operation;
            return Task.FromResult(new OperationCaller(Guid.NewGuid(), "Administrador", Guid.Empty, true));
        }
    }

    private sealed class RecordingAuditQueryRepository(int count = 0) : IAuditQueryRepository
    {
        public AuditQueryCriteria? Criteria { get; private set; }
        public int Offset { get; private set; }
        public int Limit { get; private set; }

        public Task<IReadOnlyList<AuditRecord>> QueryAsync(
            AuditQueryCriteria criteria,
            int offset,
            int limit,
            CancellationToken cancellationToken = default)
        {
            Criteria = criteria;
            Offset = offset;
            Limit = limit;
            var records = Enumerable.Range(0, Math.Min(count, limit))
                .Select(index => new AuditRecord(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "UserRoleChanged",
                    "User",
                    Guid.NewGuid(),
                    DateTime.SpecifyKind(new DateTime(2026, 11, 29), DateTimeKind.Utc),
                    JsonSerializer.SerializeToElement(new { role = "Standard" }),
                    JsonSerializer.SerializeToElement(new { role = "Administrator" })))
                .ToArray();
            return Task.FromResult<IReadOnlyList<AuditRecord>>(records);
        }
    }
}
