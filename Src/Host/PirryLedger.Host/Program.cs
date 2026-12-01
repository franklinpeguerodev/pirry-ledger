using PirryLedger.Core.Reports.Api;
using PirryLedger.Core.Reports.Infrastructure;
using PirryLedger.Core.Audit.Api;
using PirryLedger.Core.Audit.Infrastructure;
using PirryLedger.Core.Notifications.Api;
using PirryLedger.Core.Notifications.Application;
using PirryLedger.Core.AccessControl.Api;
using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.AccessControl.Infrastructure;
using PirryLedger.Core.Permissions.Api;
using PirryLedger.Core.Permissions.Infrastructure;
using PirryLedger.Core.Files.Api;
using PirryLedger.Core.Files.Application;
using PirryLedger.Core.Files.Infrastructure;
using PirryLedger.Core.Files.Infrastructure.Storage;
using PirryLedger.Business.Infrastructure;
using PirryLedger.Business.Api;
using PirryLedger.Business.Application;
using System.Globalization;
// Host: composicion y arranque. Sin logica de negocio (RD-02) y sin controllers:
// cada pieza expone los suyos (RD-01).
using DotNetEnv;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Features;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Notifications.Infrastructure;
using PirryLedger.Host;

const string SendMailCommand = "--send-mail";
const string NotifyOverdueCommand = "--notify-overdue";
const string ProcessNotificationsCommand = "--process-notifications";
const string MigrateCommand = "--migrate";

// Archivo .env de desarrollo local: si existe, se cargan sus variables ANTES de
// construir la configuracion, que las lee del entorno (RD-10: al final siguen
// siendo variables de entorno, no un mecanismo distinto). NoClobber: una
// variable ya definida en la terminal o en el sistema no la toca el archivo,
// asi que un despliegue con variables reales sigue mandando. Si no hay archivo,
// no pasa nada y siguen mandando las definidas de otra forma (README, paso 4).
LoadEnvFile();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

// RF-CA-21: el listado de usuarios dice el role de cada uno, y un role
// serializado como numero (0 = Administrator, 1 = Standard) no lo dice:
// depende de que el cliente sepa el orden del enum. Con este converter el
// role viaja como texto ("Administrator" / "Standard"), que es lo que dice el
// README y lo que el enunciado pide.
//
// Afecta a todos los enums que se serialicen. Hoy solo se serializa Role:
// PermissionRequestState se convierte a texto a mano en el mapeo de la pieza
// de permisos, y Operation, AccessLevel y RoleRequirements no viajan nunca
// en una respuesta.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Un solo reloj en todo el sistema (RD-11): las dos piezas reciben IClock y
// ninguna llama a DateTime.UtcNow por su cuenta.
IClock clock = new SystemClock();
builder.Services.AddSingleton(clock);

// Las dos piezas reciben la misma cadena de conexion: una sola base de datos,
// tablas separadas por prefijo. Ninguna de las dos ve los contextos de la otra.
var connection = ReadRequiredConnection(builder.Configuration);

var baseUrl = ReadRequiredBaseUrl(builder.Configuration);
var port = ReadRequiredPort(builder.Configuration);
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var nowUtc = clock.UtcNow;
var sessionLifetime = ReadRequiredLifetime(
    builder.Configuration, EnvironmentConfiguration.SessionHoursVariable, "la sesión", nowUtc);
var activationLifetime = ReadRequiredLifetime(
    builder.Configuration, EnvironmentConfiguration.ActivationTokenHoursVariable, "el enlace de activación", nowUtc);
var recoveryLifetime = ReadRequiredLifetime(
    builder.Configuration, EnvironmentConfiguration.RecoveryCodeHoursVariable, "el código de recuperación", nowUtc);
var authEmailRateLimit = ReadRequiredRateLimit(
    builder.Configuration, EnvironmentConfiguration.AuthEmailMaxRequestsVariable,
    EnvironmentConfiguration.AuthEmailWindowMinutesVariable, "los correos de acceso");
var imageSyncRateLimit = ReadRequiredRateLimit(
    builder.Configuration, EnvironmentConfiguration.ImageSyncMaxRequestsVariable,
    EnvironmentConfiguration.ImageSyncWindowMinutesVariable, "la sincronización de imágenes");
var businessZone = ReadRequiredBusinessZone(builder.Configuration);
var businessDayCalendar = new BusinessDayCalendar(businessZone, ReadRequiredBusinessDayCutoff(builder.Configuration));
var transferWindow = ReadRequiredTransferWindow(builder.Configuration, nowUtc);
builder.Services.AddAccessControl(connection, baseUrl, sessionLifetime, recoveryLifetime);
builder.Services.AddOperationRevalidation();
builder.Services.AddNotifications(
    connection,
    EnvironmentConfiguration.ReadSmtp(builder.Configuration));
builder.Services.AddPermissions(connection);
builder.Services.AddReports(businessZone);

// Almacenamiento de imagenes (ADR 015). Las siete variables son obligatorias:
// si falta una, la aplicacion indica que hay que revisar las imagenes. Se lee antes de
// construir el contenedor para no registrar un modulo a medio configurar.
var imageStorage = EnvironmentConfiguration.ReadImageStorage(builder.Configuration);

if (imageStorage is null)
{
    Console.Error.WriteLine("Para iniciar el servicio, completa la configuración del almacenamiento y los límites de las imágenes del catálogo.");
    Environment.Exit(1);
}

// ADR 015: el limite general del cuerpo de una peticion. Kestrel acepta 30
// MB por defecto y las rutas de JSON del negocio reciben cuerpos pequenos:
// una foto de 5 MiB no cabe en el general, asi que la ruta de subida levanta
// el limite solo para ella.
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 1024 * 1024;
});

var documentUpload = EnvironmentConfiguration.ReadDocumentUploadOptions(builder.Configuration);
if (documentUpload is null)
{
    Console.Error.WriteLine("Para iniciar el servicio, indica un tamaño máximo de documento mayor que cero y dentro del intervalo admitido.");
    Environment.Exit(1);
}

// Cada ruta impone su límite de archivo. El lector multipart debe admitir
// el mayor de ellos más el margen de las cabeceras del formulario.
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = Math.Max(imageStorage.MaxBytes, documentUpload.MaxBytes) + (64 * 1024);
});

builder.Services.AddBusiness(connection, businessDayCalendar, transferWindow);

// Manejador de documentos (RF-DOC-01..04, ADR 017). La configuracion del
// almacenamiento es opcional: si falta, la aplicacion arranca y las operaciones
// de documentos responden 503 controlado; el resto del proyecto no se entera.
builder.Services.AddFiles(
    connection,
    EnvironmentConfiguration.ReadDocumentStorage(builder.Configuration),
    documentUpload);
builder.Services.AddPrivateImageFiles(imageStorage!);
builder.Services.AddAudit(connection, businessZone);

var app = builder.Build();

await using (var compositionScope = app.Services.CreateAsyncScope())
{
    _ = compositionScope.ServiceProvider.GetRequiredService<IAuditWriter>();
    _ = compositionScope.ServiceProvider.GetRequiredService<IApplicationTransaction>();
}

// ADR 018: aplica el esquema de todas las piezas y termina. Es el comando que
// ejecuta el servicio "migrate" de la composicion, antes de que arranque la
// API y antes de los seeds: el esquema primero, los datos de arranque despues.
if (args.Any(argument => string.Equals(argument, MigrateCommand, StringComparison.OrdinalIgnoreCase)))
{
    await ApplyMigrations(app);
    return;
}

// Validar la configuración antes de escribir los datos iniciales (ADR 002).
(string Name, string Email, string Password)? firstAdministrator;
try
{
    firstAdministrator = EnvironmentConfiguration.ReadFirstAdministrator(app.Configuration);
}
catch (FirstAdministratorNotSeededException error)
{
    Console.Error.WriteLine($"Para iniciar el servicio, revisa los datos del primer administrador. {error.Message}");
    Environment.ExitCode = 1;
    return;
}

await EnsureGlobalBranchSeed(app);
if (firstAdministrator is { } settings)
{
    await SeedFirstAdministratorAsync(app, settings);
}

if (args.Any(argument => string.Equals(argument, ProcessNotificationsCommand, StringComparison.OrdinalIgnoreCase)))
{
    await using var scope = app.Services.CreateAsyncScope();
    try
    {
        var result = await scope.ServiceProvider.GetRequiredService<ProcessNotifications>().ExecuteAsync();
        PrintOverdueResult(result.Overdue);
        PrintEmailResult(result.Email);
        if (result.Overdue.Failures > 0 || result.Email.SendingDisabled) Environment.ExitCode = 1;
    }
    catch (Exception)
    {
        Console.Error.WriteLine("No se pudo completar el procesamiento de notificaciones. Los casos sin confirmar se revisarán en otra ejecución.");
        Environment.ExitCode = 1;
    }
    return;
}

if (args.Any(argument => string.Equals(argument, NotifyOverdueCommand, StringComparison.OrdinalIgnoreCase)))
{
    await using var scope = app.Services.CreateAsyncScope();
    try
    {
        var result = await scope.ServiceProvider.GetRequiredService<ProcessOverdueNotifications>().ExecuteAsync();
        PrintOverdueResult(result);
        if (result.Failures > 0) Environment.ExitCode = 1;
    }
    catch (Exception)
    {
        Console.Error.WriteLine("No se pudo completar la revisión de atrasos.");
        Environment.ExitCode = 1;
    }
    return;
}

// El emisor de Email es un comando, no un endpoint ni un proceso que arranque
// solo (RF-NOT-09). Se lanza cuando alguien lo lanza, y correrlo dos veces no
// duplica ningun envio (RF-NOT-12).
if (args.Any(argument => string.Equals(argument, SendMailCommand, StringComparison.OrdinalIgnoreCase)))
{
    await using var scope = app.Services.CreateAsyncScope();

    var processor = scope.ServiceProvider.GetRequiredService<ProcessEmailQueue>();
    ProcessingResult result;
    try { result = await processor.ExecuteAsync(); }
    catch (Exception)
    {
        Console.Error.WriteLine("No se pudo completar el procesamiento de correos. Consulte la cola; no se reenvían entregas inciertas automáticamente.");
        Environment.ExitCode = 1;
        return;
    }

    PrintEmailResult(result);
    if (result.SendingDisabled) Environment.ExitCode = 1;
    return;
}

static void PrintOverdueResult(OverdueProcessingResult result)
{
    Console.WriteLine($"Casos de atraso registrados: {result.Recorded}");
    Console.WriteLine($"Casos omitidos: {result.Skipped}");
    Console.WriteLine($"Casos u orígenes con fallos: {result.Failures}");
}

static void PrintEmailResult(ProcessingResult result)
{
    if (result.SendingDisabled)
    {
        Console.Error.WriteLine("El envío de correos está deshabilitado. Pide al administrador que revise el servicio de correo.");
        return;
    }

    if (result.AlreadyRunning)
    {
        Console.WriteLine("Ya hay un enviador de correos activo; esta ejecución no tomó mensajes.");
        return;
    }

    Console.WriteLine($"Correos tomados: {result.Pending}");
    Console.WriteLine($"Correos enviados: {result.Sent}");
    Console.WriteLine($"Correos fallidos definitivos: {result.Failed}");
    Console.WriteLine($"Correos con entrega incierta: {result.Uncertain}");
    Console.WriteLine($"Correos cancelados: {result.Cancelled}");

    if (result.Failures.Count == 0)
    {
        Console.WriteLine("Correos fallidos: 0");
    }
    else
    {
        Console.WriteLine($"Correos fallidos: {result.Failures.Count}");

        foreach (var failure in result.Failures)
        {
            Console.WriteLine($"  - {failure.Recipient}: {failure.Error}");
        }
    }

    if (result.Pending == 0)
    {
        Console.WriteLine("No habia correos pendientes de enviar.");
    }
    else if (result.Sent == 0)
    {
        Console.WriteLine(
            "Consulte la cola: solo se reintentan pendientes con menos de cinco intentos; fallidos e inciertos no se reenvían.");
    }
    else
    {
        Console.WriteLine(
            "Los correos enviados no se volveran a enviar aunque se ejecute el comando otra vez.");
    }

    return;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowInfrastructureRoute();
}

// El proxy de Render termina TLS y reenvía por HTTP a Kestrel.

// RD-07 y RD-08: la frontera de error del API. Este middleware envuelve la
// ejecucion de la ruta y convierte cualquier excepcion en un rechazo
// controlado con el formato {"message": "..."}, sin trazas, sin rutas de
// fichero y sin cabeceras de la peticion. Va fuera del filtro de acceso
// porque el cuerpo de la peticion lo lee el framework antes de los filtros:
// un JSON mal formado lo lanza por encima de ellos.
//
// El Host solo lo registra: la regla vive en la pieza que define el formato
// de error (PirryLedger.Core.AccessControl.Api). El Host es composicion.
app.UseRouting();
app.Use(ApiErrorHandling.HandleErrorsAsync);

// RF-CA-05: toda ruta de negocio declara su operación y pertenece al grupo protegido.
app.Use(AccessFilter.RequireDeclaredOperationAsync);

// RF-CA-09: limite de solicitudes por IP en los flujos que mandan correo. Va
// despues del enrutado porque lee el RequestRateLimitMetadata del endpoint
// resuelto, y antes de los endpoints para no ejecutar el caso de uso cuando ya
// se sabe que la peticion se rechaza.
app.UseMiddleware<PirryLedger.Core.AccessControl.Api.RequestRateLimitMiddleware>();

var routes = app.MapAuthorizedRoutes();
routes.MapAccessControl(activationLifetime, authEmailRateLimit);
routes.MapNotifications();
routes.MapPermissions();
routes.MapReports();
routes.MapBusiness(imageSyncRateLimit);
routes.MapFiles();
routes.MapAudit();

app.Run();

// ADR 018: recorre los pasos de migracion registrados por las piezas y para en
// el primero que falla. El Host no conoce el DbContext de ninguna pieza: solo
// pide IModuleMigration y lo ejecuta.
static async Task ApplyMigrations(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();

    var migrations = scope.ServiceProvider.GetServices<IModuleMigration>();

    if (!migrations.Any())
    {
        Console.Error.WriteLine("No hay pasos de migracion registrados. Código: MIGRATION_MISSING.");
        Environment.Exit(1);
    }

    foreach (var migration in migrations)
    {
        try
        {
            await migration.ApplyAsync(CancellationToken.None);

            Console.WriteLine($"Migraciones aplicadas: {migration.Name}.");
        }

        catch (Exception error)
        {
            // El codigo de salida hace que la composicion no arranque la API.
            // Se escribe la pieza y un codigo corto, y el mensaje del fallo para
            // poder diagnosticarlo. Nada de esto sale en una respuesta de la
            // API (RD-08).
            Console.Error.WriteLine(
                $"No se pudieron aplicar las migraciones de {migration.Name}. " +
                $"Código: MIGRATION_FAILED. {error.Message}");

            Environment.Exit(1);
        }
    }
}

// Busca un .env desde el directorio de trabajo hacia arriba y lo carga en el
// proceso. No es un error que falte: no encontrarlo significa que las variables
// vienen de otro sitio (entorno del User o de la terminal).
static void LoadEnvFile()
{
    var directory = Directory.GetCurrentDirectory();

    while (!string.IsNullOrWhiteSpace(directory))
    {
        var file = Path.Combine(directory, ".env");

        if (File.Exists(file))
        {
            Env.NoClobber().Load(file);
            return;
        }

        directory = Directory.GetParent(directory)?.FullName;
    }
}

// Lee la cadena de conexion de ConnectionStrings__PirryLedger. Si falta, avisa
// con una indicación para el operador, sin exponer detalles internos (RD-08).
static string ReadRequiredConnection(IConfiguration configuration)
{
    var value = configuration.GetConnectionString(DatabaseConfiguration.ConnectionName);

    if (string.IsNullOrWhiteSpace(value))
    {
        Console.Error.WriteLine("Para iniciar el servicio, completa la conexión a la base de datos.");
        Environment.Exit(1);
    }

    return value;
}

// La dirección pública se usa para generar los enlaces de activación.
static string ReadRequiredBaseUrl(IConfiguration configuration)
{
    var value = configuration[EnvironmentConfiguration.BaseUrlVariable];

    if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
        (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
        string.IsNullOrEmpty(uri.Host) ||
        !string.IsNullOrEmpty(uri.UserInfo) ||
        !string.IsNullOrEmpty(uri.Query) ||
        !string.IsNullOrEmpty(uri.Fragment))
    {
        Console.Error.WriteLine(
            "Para iniciar el servicio, indica una dirección pública HTTP o HTTPS válida, sin credenciales, consulta ni fragmento.");
        Environment.Exit(1);
    }

    return value.Trim().TrimEnd('/');
}

static TimeSpan ReadRequiredLifetime(IConfiguration configuration, string key, string credential, DateTime nowUtc)
{
    var maximumHours = (DateTime.MaxValue - nowUtc).Ticks / TimeSpan.TicksPerHour;
    if (!int.TryParse(configuration[key], out var hours) || hours < 1 || hours > maximumHours)
    {
        Console.Error.WriteLine($"Para iniciar el servicio, indica en horas la vigencia de {credential}. Usa un número entero positivo dentro del intervalo admitido.");
        Environment.Exit(1);
    }

    return TimeSpan.FromHours(hours);
}

static RequestRateLimitMetadata ReadRequiredRateLimit(
    IConfiguration configuration, string maximumKey, string windowKey, string operation)
{
    if (!int.TryParse(configuration[maximumKey], out var maximum) || maximum < 1)
    {
        Console.Error.WriteLine($"Para iniciar el servicio, indica el máximo de solicitudes por IP para {operation}. Usa un número entero positivo.");
        Environment.Exit(1);
    }

    // Retry-After se expresa en segundos como un entero de 32 bits.
    const int maximumMinutes = int.MaxValue / 60;
    if (!int.TryParse(configuration[windowKey], out var minutes) || minutes is < 1 or > maximumMinutes)
    {
        Console.Error.WriteLine($"Para iniciar el servicio, indica la duración de la ventana para {operation}. Usa un número entero de minutos entre 1 y {maximumMinutes}.");
        Environment.Exit(1);
    }

    return new RequestRateLimitMetadata(maximum, TimeSpan.FromMinutes(minutes));
}

static TimeZoneInfo ReadRequiredBusinessZone(IConfiguration configuration)
{
    var id = configuration[EnvironmentConfiguration.BusinessTimeZoneVariable]?.Trim() ?? string.Empty;
    if (!TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ||
        !zone.HasIanaId)
    {
        Console.Error.WriteLine("Para iniciar el servicio, indica una zona horaria IANA válida para el negocio.");
        Environment.Exit(1);
    }

    return zone;
}

static TimeOnly ReadRequiredBusinessDayCutoff(IConfiguration configuration)
{
    if (!TimeOnly.TryParseExact(configuration[EnvironmentConfiguration.BusinessDayCutoffVariable],
            "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var cutoff))
    {
        Console.Error.WriteLine("Para iniciar el servicio, indica la hora local de corte de la jornada en formato HH:mm de 24 horas.");
        Environment.Exit(1);
    }

    return cutoff;
}

static TransferVerificationWindow ReadRequiredTransferWindow(IConfiguration configuration, DateTime nowUtc)
{
    var maximumDays = (DateTime.MaxValue - nowUtc).Ticks / TimeSpan.TicksPerDay;
    if (!int.TryParse(configuration[EnvironmentConfiguration.TransferOverdueDaysVariable], out var days)
        || days < 1 || days > maximumDays)
    {
        Console.Error.WriteLine(
            "Para iniciar el servicio, indica el plazo de verificación de transferencias en días enteros positivos dentro del intervalo admitido.");
        Environment.Exit(1);
    }

    return new TransferVerificationWindow(TimeSpan.FromDays(days));
}

static int ReadRequiredPort(IConfiguration configuration)
{
    var value = configuration[EnvironmentConfiguration.PortVariable];

    if (!int.TryParse(value, out var port) || port is < 1 or > 65535)
    {
        Console.Error.WriteLine(
            "Para iniciar el servicio, indica un puerto de escucha entre 1 y 65535.");
        Environment.Exit(1);
    }

    return port;
}

static async Task SeedFirstAdministratorAsync(
    WebApplication app,
    (string Name, string Email, string Password) settings)
{
    // Ambito propio porque IUserRepository es scoped y el caso de uso recibe un
    // IUserRepository ya resuelto.
    await using var scope = app.Services.CreateAsyncScope();

    var seeder = scope.ServiceProvider.GetRequiredService<SeedFirstAdministrator>();

    try
    {
        var created = await seeder.ExecuteAsync(settings.Name, settings.Email, settings.Password);

        // Un solo mensaje. En el caso normal no dice nada, para no ensuciar el
        // arranque de una base que ya tiene su Administrator.
        if (created)
        {
            Console.WriteLine("Se creó el primer administrador.");
        }
    }

    catch (FirstAdministratorNotSeededException error)
    {
        // Puede existir una cuenta Estándar con el correo elegido.
        Console.Error.WriteLine($"No se pudo crear el primer administrador. {error.Message}");
    }
}

static async Task EnsureGlobalBranchSeed(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var seeder = scope.ServiceProvider.GetRequiredService<EnsureGlobalBranch>();
    await seeder.ExecuteAsync();
}
