using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using PirryLedger.Core.Permissions.Domain.Entities;
using PirryLedger.Core.Permissions.Infrastructure.Persistence;

namespace PirryLedger.Core.Permissions.Tests.Concesiones;

public sealed class PruebasDeConcesionConcurrente
{
    [Fact]
    public async Task H03DosConcesionesConcurrentesTerminanConUnaFila()
    {
        // Preparar.
        var database = new Almacen(2);
        await using var first = CrearContexto(database);
        await using var second = CrearContexto(database);
        var userId = Guid.NewGuid();
        var now = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
        var a = PermissionGrant.Create(userId, "ViewSalesSummary", now, Guid.NewGuid());
        var b = PermissionGrant.Create(userId, "ViewSalesSummary", now.AddMinutes(1), Guid.NewGuid());

        // Actuar.
        await Task.WhenAll(new PermissionGrantRepository(first).SaveAsync(a),
            new PermissionGrantRepository(second).SaveAsync(b));

        // Verificar.
        var row = Assert.Single(database.Rows);
        Assert.Equal(userId, row.UserId);
        Assert.Equal("ViewSalesSummary", row.PermissionName);
        Assert.Contains(row.Id, new[] { a.Id, b.Id });
        var last = row.GrantedAtUtc == a.GrantedAtUtc ? a : b;
        Assert.Equal(last.GrantedAtUtc, row.GrantedAtUtc);
        Assert.Equal(last.GrantedByUserId, row.GrantedByUserId);
    }

    [Fact]
    public async Task H03ReotorgarConservaIdentidadYActualizaLaEntidadSeguida()
    {
        // Preparar.
        var database = new Almacen();
        var now = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
        var existing = PermissionGrant.Create(Guid.NewGuid(), "ViewSalesSummary", now, Guid.NewGuid());
        database.Guardar(existing, false);
        await using var context = CrearContexto(database);
        context.PermissionGrants.Attach(existing);
        var replacement = PermissionGrant.Create(existing.UserId, existing.PermissionName,
            now.AddMinutes(1), Guid.NewGuid());

        // Actuar.
        await new PermissionGrantRepository(context).SaveAsync(replacement);

        // Verificar.
        var row = Assert.Single(database.Rows);
        Assert.Equal(existing.Id, row.Id);
        Assert.Equal(replacement.GrantedAtUtc, row.GrantedAtUtc);
        Assert.Equal(replacement.GrantedByUserId, row.GrantedByUserId);
        Assert.Same(existing, Assert.Single(context.PermissionGrants.Local));
        Assert.Equal(replacement.GrantedAtUtc, existing.GrantedAtUtc);
        Assert.Equal(replacement.GrantedByUserId, existing.GrantedByUserId);
        Assert.False(context.ChangeTracker.HasChanges());
    }

    private static PermissionsDbContext CrearContexto(Almacen database)
    {
        var options = new DbContextOptionsBuilder<PermissionsDbContext>()
            .UseNpgsql("Host=prueba")
            .ReplaceService<IRelationalConnection, ConexionRelacional>()
            .AddInterceptors(new GuardadoSimulado(database)).Options;
        var context = new PermissionsDbContext(options);
        ((Conexion)context.Database.GetDbConnection()).Almacen = database;
        return context;
    }

    private sealed record Fila(Guid Id, Guid UserId, string PermissionName,
        DateTime GrantedAtUtc, Guid? GrantedByUserId);

    private sealed class Almacen(int participants = 0)
    {
        private readonly object _gate = new();
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly List<Fila> _rows = [];
        private int _arrivals;
        public Fila[] Rows { get { lock (_gate) return _rows.ToArray(); } }

        public Task SincronizarAsync(CancellationToken ct)
        {
            if (participants == 0) return Task.CompletedTask;
            if (Interlocked.Increment(ref _arrivals) == participants) _ready.TrySetResult();
            return _ready.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        }

        public void Guardar(PermissionGrant grant, bool insert) => Guardar(new Fila(grant.Id,
            grant.UserId, grant.PermissionName, grant.GrantedAtUtc, grant.GrantedByUserId), insert);

        public void Guardar(Fila row, bool insert)
        {
            lock (_gate)
            {
                var index = _rows.FindIndex(item => item.UserId == row.UserId && item.PermissionName == row.PermissionName);
                if (index >= 0)
                {
                    if (insert) throw new InvalidOperationException("23505: concesión duplicada.");
                    _rows[index] = row with { Id = _rows[index].Id };
                }
                else _rows.Add(row);
            }
        }

        public static DbDataReader Leer(IEnumerable<Fila> rows)
        {
            var table = new DataTable();
            table.Columns.Add("id", typeof(Guid));
            table.Columns.Add("granted_at_utc", typeof(DateTime)).DateTimeMode = DataSetDateTime.Utc;
            table.Columns.Add("granted_by_user_id", typeof(Guid));
            table.Columns.Add("permission_name", typeof(string));
            table.Columns.Add("user_id", typeof(Guid));
            foreach (var row in rows)
                table.Rows.Add(row.Id, row.GrantedAtUtc, (object?)row.GrantedByUserId ?? DBNull.Value, row.PermissionName, row.UserId);
            return table.CreateDataReader();
        }
    }

    private sealed class GuardadoSimulado(Almacen database) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            foreach (var entry in eventData.Context!.ChangeTracker.Entries<PermissionGrant>())
                if (entry.State is EntityState.Added or EntityState.Modified)
                    database.Guardar(entry.Entity, entry.State == EntityState.Added);
            eventData.Context.ChangeTracker.AcceptAllChanges();
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
        }
    }

    private sealed class ConexionRelacional(RelationalConnectionDependencies dependencies)
        : RelationalConnection(dependencies)
    {
        protected override DbConnection CreateDbConnection() => new Conexion();
    }

    private sealed class Conexion : DbConnection
    {
        public Almacen Almacen { get; set; } = null!;
        [AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => "Prueba";
        public override string DataSource => "Prueba";
        public override string ServerVersion => "17.0";
        public override ConnectionState State => ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) { }
        public override void Open() { }
        public override void Close() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => new Transaccion(this);
        protected override DbCommand CreateDbCommand() => new Comando { Connection = this };
    }

    private sealed class Transaccion(DbConnection connection) : DbTransaction
    {
        public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
        protected override DbConnection DbConnection => connection;
        public override void Commit() { }
        public override void Rollback() { }
    }

    private sealed class Comando : DbCommand
    {
        private readonly NpgsqlCommand _parameters = new();
        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; }
        protected override DbTransaction? DbTransaction { get; set; }
        protected override DbParameterCollection DbParameterCollection => _parameters.Parameters;
        public override void Cancel() { }
        public override void Prepare() { }
        public override int ExecuteNonQuery() => throw new NotSupportedException();
        public override object? ExecuteScalar() => throw new NotSupportedException();
        protected override DbParameter CreateDbParameter() => new NpgsqlParameter();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();

        protected override async Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken ct)
        {
            var database = ((Conexion)Connection!).Almacen;
            if (CommandText.TrimStart().StartsWith("INSERT", StringComparison.OrdinalIgnoreCase))
            {
                await database.SincronizarAsync(ct);
                var parameters = _parameters.Parameters;
                var row = new Fila((Guid)parameters[0].Value!, (Guid)parameters[1].Value!,
                    (string)parameters[2].Value!, (DateTime)parameters[3].Value!,
                    parameters[4].Value is Guid approver ? approver : null);
                database.Guardar(row, !CommandText.Contains("ON CONFLICT", StringComparison.OrdinalIgnoreCase));
                return Almacen.Leer(database.Rows);
            }
            var snapshot = Almacen.Leer(database.Rows);
            await database.SincronizarAsync(ct);
            return snapshot;
        }
    }
}
