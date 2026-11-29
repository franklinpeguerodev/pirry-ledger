using PirryLedger.Core.Notifications.Infrastructure;

namespace PirryLedger.Core.Notifications.Tests;

public sealed class PruebasDeLaConfiguracionSmtp
{
    [Fact]
    public void UnServidorSinCredencialesDeshabilitaElEnvio()
    {
        var configuration = Create(user: string.Empty, password: string.Empty);

        Assert.False(configuration.IsConfigured);
    }

    [Fact]
    public void UnServidorConCredencialesCompletasEstaConfigurado()
    {
        var configuration = Create(user: "cuenta@ejemplo.com", password: "secreto");

        Assert.True(configuration.IsConfigured);
    }

    [Fact]
    public void UnServidorConSoloUsuarioNoEstaConfigurado()
    {
        var configuration = Create(user: "cuenta@ejemplo.com", password: string.Empty);

        Assert.False(configuration.IsConfigured);
    }

    [Fact]
    public void UnServidorSinRemitenteNoEstaConfigurado()
    {
        var configuration = Create(
            from: string.Empty);

        Assert.False(configuration.IsConfigured);
    }

    [Fact]
    public void UnServidorSinNombreNoEstaConfigurado()
    {
        var configuration = Create(
            server: string.Empty);

        Assert.False(configuration.IsConfigured);
    }

    [Fact]
    public void LaConfiguracionVaciaNoEstaConfigurada()
    {
        Assert.False(SmtpConfiguration.Empty.IsConfigured);
    }

    private static SmtpConfiguration Create(
        string server = "mailpit",
        string user = "cuenta@ejemplo.com",
        string password = "secreto",
        string from = "pirry-ledger@ejemplo.com") =>
        new(server, 1025, SslMode.None, user, password, from);
}
