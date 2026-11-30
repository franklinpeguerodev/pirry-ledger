using PirryLedger.Core.Notifications.Api;
using PirryLedger.Core.Notifications.Application;
using PirryLedger.Core.Notifications.Infrastructure;
using PirryLedger.Core.AccessControl.Api;
using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.AccessControl.Infrastructure;
using PirryLedger.Core.Documents.Application;
using PirryLedger.Core.Documents.Infrastructure.Storage;
using PirryLedger.Business.Infrastructure.Storage;

namespace PirryLedger.Host;

// Lectura de las variables de entorno (RD-10). Vive en el Host porque el Host es
// el unico sitio con acceso a IConfiguration: las piezas de Infrastructure
// reciben estructuras ya construidas y no saben de donde salieron.
//
// El Host comunica el ajuste que debe revisarse sin exponer sus datos (RD-08).
internal static class EnvironmentConfiguration
{
    // Email saliente. La contrasena es la contrasena de aplicacion del
    // proveedor, nunca la de la cuenta.
    public const string SmtpServerVariable = "PIRRY_LEDGER_SMTP_HOST";
    public const string SmtpPortVariable = "PIRRY_LEDGER_SMTP_PORT";
    public const string SmtpSecurityVariable = "PIRRY_LEDGER_SMTP_SECURITY";
    public const string SmtpUserVariable = "PIRRY_LEDGER_SMTP_USER";
    public const string SmtpPasswordVariable = "PIRRY_LEDGER_SMTP_PASSWORD";
    public const string FromEmailVariable = "PIRRY_LEDGER_SMTP_FROM";

    // Direccion publica de la aplicacion. Es con la que se arman los enlaces de
    // activacion, para que funcionen al abrirse en un navegador, y con la que se
    // fija el host:puerto donde escucha la API. La recuperacion no lleva enlace:
    // lleva un codigo suelto, asi que esa variable no se usa ahi.
    public const string PortVariable = "PORT";
    public const string BaseUrlVariable = "PIRRY_LEDGER_PUBLIC_BASE_URL";
    public const string SessionHoursVariable = "PIRRY_LEDGER_SESSION_HOURS";
    public const string ActivationTokenHoursVariable = "PIRRY_LEDGER_ACTIVATION_TOKEN_HOURS";
    public const string RecoveryCodeHoursVariable = "PIRRY_LEDGER_RECOVERY_CODE_HOURS";
    public const string AuthEmailMaxRequestsVariable = "PIRRY_LEDGER_AUTH_EMAIL_MAX_REQUESTS";
    public const string AuthEmailWindowMinutesVariable = "PIRRY_LEDGER_AUTH_EMAIL_WINDOW_MINUTES";
    public const string ImageSyncMaxRequestsVariable = "PIRRY_LEDGER_IMAGE_SYNC_MAX_REQUESTS";
    public const string ImageSyncWindowMinutesVariable = "PIRRY_LEDGER_IMAGE_SYNC_WINDOW_MINUTES";
    public const string BusinessTimeZoneVariable = "PIRRY_LEDGER_BUSINESS_TIME_ZONE";
    public const string BusinessDayCutoffVariable = "PIRRY_LEDGER_BUSINESS_DAY_CUTOFF_LOCAL";
    public const string TransferOverdueDaysVariable = "PIRRY_LEDGER_TRANSFER_OVERDUE_DAYS";

    // Primer administrador (ADR 002). El grupo se configura completo o se omite.
    public const string FirstAdminEmailVariable = "PIRRY_LEDGER_FIRST_ADMIN_EMAIL";
    public const string FirstAdminPasswordVariable = "PIRRY_LEDGER_FIRST_ADMIN_PASSWORD";
    public const string FirstAdminNameVariable = "PIRRY_LEDGER_FIRST_ADMIN_NAME";

    public static (string Name, string Email, string Password)? ReadFirstAdministrator(IConfiguration configuration)
    {
        var name = configuration[FirstAdminNameVariable];
        var email = configuration[FirstAdminEmailVariable];
        var password = configuration[FirstAdminPasswordVariable];

        if (string.IsNullOrWhiteSpace(name) &&
            string.IsNullOrWhiteSpace(email) &&
            string.IsNullOrWhiteSpace(password))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(name) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new FirstAdministratorNotSeededException("Completa el nombre, el correo y la contraseña del primer administrador.");
        }

        SeedFirstAdministrator.Validate(name, email, password);
        return (name, email, password);
    }

    // Almacenamiento de imagenes en Cloudflare R2 (ADR 015). Las siete
    // variables son obligatorias: si falta una, la aplicacion no arranca.
    public const string R2AccountIdVariable = "PIRRY_LEDGER_R2_ACCOUNT_ID";
    public const string R2AccessKeyIdVariable = "PIRRY_LEDGER_R2_ACCESS_KEY_ID";
    public const string R2SecretAccessKeyVariable = "PIRRY_LEDGER_R2_SECRET_ACCESS_KEY";
    public const string R2BucketVariable = "PIRRY_LEDGER_R2_BUCKET";
    public const string R2EndpointVariable = "PIRRY_LEDGER_R2_ENDPOINT";
    public const string ImageSignatureMinutesVariable = "PIRRY_LEDGER_IMAGE_SIGNATURE_MINUTES";
    public const string ImageMaxBytesVariable = "PIRRY_LEDGER_IMAGE_MAX_BYTES";

    // Almacenamiento de documentos en SeaweedFS (ADR 017). Las cuatro son
    // OPCIONALES al arrancar: sin ellas la aplicacion levanta y las operaciones
    // de documentos responden 503 controlado, porque la seccion 1.4 del
    // enunciado exige que el resto del proyecto siga funcionando.
    public const string DocumentStorageEndpointVariable = "PIRRY_LEDGER_STORAGE_ENDPOINT";
    public const string DocumentStorageAccessKeyVariable = "PIRRY_LEDGER_STORAGE_ACCESS_KEY";
    public const string DocumentStorageSecretKeyVariable = "PIRRY_LEDGER_STORAGE_SECRET_KEY";
    public const string DocumentStorageBucketVariable = "PIRRY_LEDGER_STORAGE_BUCKET";

    // Tope obligatorio de una subida en bytes.
    public const string DocumentMaxBytesVariable = "PIRRY_LEDGER_DOCUMENT_MAX_BYTES";

    // Lee la configuracion del almacenamiento de documentos. Devuelve una
    // configuracion vacia si falta algo, y la pieza registra entonces el
    // almacenamiento que rechaza de forma controlada.
    public static DocumentStorageConfiguration ReadDocumentStorage(IConfiguration configuration)
    {
        return new DocumentStorageConfiguration(
            configuration[DocumentStorageEndpointVariable] ?? string.Empty,
            configuration[DocumentStorageAccessKeyVariable] ?? string.Empty,
            configuration[DocumentStorageSecretKeyVariable] ?? string.Empty,
            configuration[DocumentStorageBucketVariable] ?? string.Empty);
    }

    public static DocumentUploadOptions? ReadDocumentUploadOptions(IConfiguration configuration)
    {
        var text = configuration[DocumentMaxBytesVariable];

        if (!long.TryParse(text, out var maxBytes) || !DocumentUploadOptions.IsSupportedSize(maxBytes))
        {
            return null;
        }

        return new DocumentUploadOptions(maxBytes);
    }

    // Lee la configuracion del almacenamiento de imagenes.
    //
    // TODAS sus variables son obligatorias (ADR 015). Una configuracion a
    // medias es la fuente clasica de errores que aparecen en produccion y
    // no en desarrollo: la aplicacion levanta sin almacenamiento y cada
    // subida falla con un 503 que nadie sabe explicar. Con las variables
    // obligatorias, el Host puede informar el problema al arrancar.
    //
    public static ImageStorageConfiguration? ReadImageStorage(IConfiguration configuration)
    {
        var accountId = configuration[R2AccountIdVariable];
        var accessKeyId = configuration[R2AccessKeyIdVariable];
        var secretAccessKey = configuration[R2SecretAccessKeyVariable];
        var bucket = configuration[R2BucketVariable];
        var endpoint = configuration[R2EndpointVariable];
        var signatureMinutes = configuration[ImageSignatureMinutesVariable];
        var maxBytes = configuration[ImageMaxBytesVariable];

        if (string.IsNullOrWhiteSpace(accountId) ||
            string.IsNullOrWhiteSpace(accessKeyId) ||
            string.IsNullOrWhiteSpace(secretAccessKey) ||
            string.IsNullOrWhiteSpace(bucket) ||
            string.IsNullOrWhiteSpace(endpoint))
        {
            return null;
        }

        if (!int.TryParse(signatureMinutes, out var minutes) || minutes < 1 || minutes > 1440)
        {
            return null;
        }

        if (!long.TryParse(maxBytes, out var limit) || limit < 1)
        {
            return null;
        }

        return new ImageStorageConfiguration(
            accountId!.Trim(),
            accessKeyId!.Trim(),
            secretAccessKey!.Trim(),
            bucket!.Trim(),
            endpoint!.Trim(),
            minutes,
            limit);
    }

    // La API puede encolar con el envío deshabilitado (RF-NOT-08).
    public static SmtpConfiguration ReadSmtp(IConfiguration configuration)
    {
        if (!int.TryParse(configuration[SmtpPortVariable], out var port) ||
            ReadSecurityMode(configuration[SmtpSecurityVariable]) is not { } security)
        {
            return SmtpConfiguration.Empty;
        }

        return new SmtpConfiguration(
            configuration[SmtpServerVariable]?.Trim() ?? string.Empty,
            port,
            security,
            configuration[SmtpUserVariable] ?? string.Empty,
            configuration[SmtpPasswordVariable] ?? string.Empty,
            configuration[FromEmailVariable]?.Trim() ?? string.Empty);
    }

    private static SslMode? ReadSecurityMode(string? text) => text?.Trim().ToLowerInvariant() switch
    {
        "ninguno" or "none" => SslMode.None,
        "starttls" => SslMode.StartTls,
        "ssl" or "sslsobretls" or "ssl_on_connect" => SslMode.Ssl,
        _ => null,
    };
}
