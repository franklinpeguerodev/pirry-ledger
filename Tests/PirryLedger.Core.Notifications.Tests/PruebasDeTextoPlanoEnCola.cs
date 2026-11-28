using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PirryLedger.Core.Contracts.Notifications;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Notifications.Application;
using PirryLedger.Core.Notifications.Infrastructure;

namespace PirryLedger.Core.Notifications.Tests;

public sealed class PruebasDeTextoPlanoEnCola
{
    [Theory]
    [InlineData("Auditoría & Dos solicitó un permiso.")]
    [InlineData("El texto literal &amp; y <pendiente> conserva sus caracteres.")]
    public async Task H01ElCorreoEncoladoConservaElTextoDelAviso(string contenido)
    {
        // Preparar.
        var options = new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseNpgsql("Host=prueba")
            .ReplaceService<IRelationalConnection, ConexionRelacional>()
            .AddInterceptors(new GuardadoSimulado()).Options;
        await using var context = new NotificationsDbContext(options);
        await using var transaction = await context.Database.BeginTransactionAsync();
        var clock = new Reloj();
        var store = new NotificationDeliveryStore(context, clock);
        var recipient = new NotificationRecipient(Guid.NewGuid(), "auditoria@example.test", true, null);

        // Actuar.
        await store.DeliverAsync("PermissionRequested:" + Guid.NewGuid(), recipient,
            "Solicitud pendiente", contenido, clock.UtcNow, true, CancellationToken.None);

        // Verificar.
        var email = Assert.Single(context.EmailQueueItems.Local);
        Assert.Equal(contenido, email.Body);
        Assert.Equal(recipient.UserId, email.NotificationRecipientUserId);
        Assert.Equal(clock.UtcNow, email.CreatedAtUtc);
    }

    private sealed class Reloj : IClock
    {
        public DateTime UtcNow => new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task H01ReclamarPendienteConservaElContenidoOriginal(bool notificable)
    {
        // Preparar.
        const string contenido = "Auditoría &amp; <válida>";
        var options = new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseNpgsql("Host=prueba").ReplaceService<IRelationalConnection, ConexionRelacional>().Options;
        await using var context = new NotificationsDbContext(options);
        var connection = (Conexion)context.Database.GetDbConnection();
        connection.Notificable = notificable;
        connection.Original = contenido;
        connection.Guardado = notificable ? System.Net.WebUtility.HtmlEncode(contenido) : contenido;
        var services = new ServiceCollection();
        services.AddNotifications("Host=prueba", SmtpConfiguration.Empty);
        services.AddSingleton(context);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IEmailQueueRepository>();

        // Actuar.
        var claimed = await repository.ClaimAsync(connection.Id, new Reloj().UtcNow);

        // Verificar.
        Assert.NotNull(claimed);
        Assert.Equal(contenido, claimed.Body);
        Assert.Equal(1, claimed.Attempts);
    }

    private sealed class GuardadoSimulado : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
    }

    private sealed class ConexionRelacional(RelationalConnectionDependencies dependencies)
        : RelationalConnection(dependencies)
    {
        protected override DbConnection CreateDbConnection() => new Conexion();
    }

    private sealed class Conexion : DbConnection
    {
        public Guid Id { get; } = Guid.NewGuid();
        public bool Notificable { get; set; }
        public string Original { get; set; } = string.Empty;
        public string Guardado { get; set; } = string.Empty;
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
        public override int ExecuteNonQuery() => 1;
        public override object? ExecuteScalar() => throw new NotSupportedException();
        protected override DbParameter CreateDbParameter() => new NpgsqlParameter();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            var connection = (Conexion)Connection!;
            var body = connection.Notificable && CommandText.Contains("body =", StringComparison.Ordinal)
                ? connection.Original : connection.Guardado;
            var now = new Reloj().UtcNow;
            var fields = new (string Name, Type Type, object Value)[]
            {
                ("id", typeof(Guid), connection.Id), ("recipient", typeof(string), "auditoria@example.test"),
                ("subject", typeof(string), "Prueba"), ("body", typeof(string), body),
                ("status", typeof(int), 1), ("attempts", typeof(int), 1),
                ("created_at_utc", typeof(DateTime), now), ("sent_at_utc", typeof(DateTime), DBNull.Value),
                ("last_error", typeof(string), DBNull.Value), ("last_attempt_at_utc", typeof(DateTime), now),
                ("status_changed_at_utc", typeof(DateTime), now),
                ("notification_id", typeof(Guid), connection.Notificable ? Guid.NewGuid() : DBNull.Value),
                ("notification_recipient_user_id", typeof(Guid), connection.Notificable ? Guid.NewGuid() : DBNull.Value)
            };
            var table = new DataTable();
            foreach (var field in fields)
            {
                var column = table.Columns.Add(field.Name, field.Type);
                if (field.Type == typeof(DateTime)) column.DateTimeMode = DataSetDateTime.Utc;
            }
            table.Rows.Add(fields.Select(field => field.Value).ToArray());
            return table.CreateDataReader();
        }
    }
}
