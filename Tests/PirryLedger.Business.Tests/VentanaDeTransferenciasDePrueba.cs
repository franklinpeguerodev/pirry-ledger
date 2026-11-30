using PirryLedger.Business.Application;

namespace PirryLedger.Business.Tests;

internal static class VentanaDeTransferenciasDePrueba
{
    public static TransferVerificationWindow CuatroDias { get; } = new(TimeSpan.FromDays(4));
}
