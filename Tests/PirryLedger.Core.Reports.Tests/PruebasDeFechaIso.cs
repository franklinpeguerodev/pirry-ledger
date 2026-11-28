using PirryLedger.Core.Reports.Api.Binding;

namespace PirryLedger.Core.Reports.Tests;

public sealed class PruebasDeFechaIso
{
    [Theory]
    [InlineData("2026-11-28", 2026, 11, 28)]
    [InlineData("2024-02-29", 2024, 2, 29)]
    public void H02UnaFechaIsoValidaEntregaSuValor(string texto, int anio, int mes, int dia)
    {
        // Preparar.
        var esperado = new DateOnly(anio, mes, dia);

        // Actuar.
        var valido = IsoDate.TryParse(texto, out var fecha);

        // Verificar.
        Assert.True(valido);
        Assert.Equal(esperado, fecha.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("02/11/2026")]
    [InlineData("2026-2-03")]
    [InlineData("2026-02-29")]
    [InlineData(" 2026-11-28")]
    public void H02UnaFechaFueraDelContratoNoSeConvierte(string? texto)
    {
        // Preparar.
        var esperado = default(IsoDate);

        // Actuar.
        var valido = IsoDate.TryParse(texto, out var fecha);

        // Verificar.
        Assert.False(valido);
        Assert.Equal(esperado, fecha);
    }
}
