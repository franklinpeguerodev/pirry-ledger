using PirryLedger.Business.Domain.Enums;
using PirryLedger.Business.Domain.Rules;

namespace PirryLedger.Business.Tests.Reglas;

public sealed class PruebasDeVencimientos
{
    private static readonly DateTime Registro = new(2026, 11, 20, 22, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void TransferenciaSoloAvisaDespuesDelVencimientoGuardado(int ticks, bool expected)
    {
        var deadline = Registro.AddDays(2);
        var now = deadline.AddTicks(ticks);

        var due = OverdueBillingRules.IsTransferDue(PaymentMethod.Transfer, PaymentStatus.Registered,
            InvoiceState.InDebt, deadline, now);

        Assert.Equal(expected, due);
    }

    [Theory]
    [InlineData(PaymentMethod.Cash, PaymentStatus.Confirmed, InvoiceState.Paid)]
    [InlineData(PaymentMethod.Transfer, PaymentStatus.Confirmed, InvoiceState.Paid)]
    [InlineData(PaymentMethod.Transfer, PaymentStatus.Rejected, InvoiceState.InDebt)]
    [InlineData(PaymentMethod.Transfer, PaymentStatus.Registered, InvoiceState.Cancelled)]
    public void PagoResueltoEfectivoOFacturaAnuladaNoAvisa(PaymentMethod method, PaymentStatus status, InvoiceState state)
    {
        var due = OverdueBillingRules.IsTransferDue(method, status, state, Registro, Registro.AddDays(5));

        Assert.False(due);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void JornadaAbiertaVenceEnSuCorteGuardado(int ticks, bool expected)
    {
        var deadline = new DateTime(2026, 11, 25, 20, 0, 0, DateTimeKind.Utc);

        var due = OverdueBillingRules.IsBusinessDayDue(true, deadline, deadline.AddTicks(ticks));

        Assert.Equal(expected, due);
    }

    [Fact]
    public void JornadaCerradaNoAvisaAunqueHayaSuperadoElLimite()
    {
        Assert.False(OverdueBillingRules.IsBusinessDayDue(false, Registro, Registro.AddDays(5)));
    }

    [Fact]
    public void FechaSinUtcSeRechaza()
    {
        Assert.Throws<ArgumentException>(() => OverdueBillingRules.IsTransferDue(PaymentMethod.Transfer,
            PaymentStatus.Registered, InvoiceState.InDebt, Registro, DateTime.SpecifyKind(Registro, DateTimeKind.Unspecified)));
    }
}
