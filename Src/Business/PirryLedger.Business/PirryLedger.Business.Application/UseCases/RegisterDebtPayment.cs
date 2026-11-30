using PirryLedger.Business.Application.Ports;
using PirryLedger.Business.Domain.Entities;
using PirryLedger.Business.Domain.Enums;
using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Business.Application.UseCases;

// RF-NEG-02: abono protegido por sucursal y transacción en producción.
// La sobrecarga sin gestor mantiene las pruebas aisladas existentes.
public sealed class RegisterDebtPayment
{
    private readonly IInvoiceRepository _invoices;
    private readonly IClock _clock;
    private readonly TransferVerificationWindow _transferWindow;
    private readonly ManageDebtPayments? _manager;

    public RegisterDebtPayment(IInvoiceRepository invoices, IClock clock, TransferVerificationWindow transferWindow)
    {
        _invoices = invoices;
        _clock = clock;
        _transferWindow = transferWindow;
    }

    public RegisterDebtPayment(IInvoiceRepository invoices, IClock clock, TransferVerificationWindow transferWindow,
        ManageDebtPayments manager)
        : this(invoices, clock, transferWindow)
    {
        _manager = manager;
    }

    public async Task<Invoice> ExecuteAsync(
        Guid invoiceId,
        decimal amount,
        Guid registeredByUserId,
        CancellationToken cancellationToken = default,
        PaymentMethod method = PaymentMethod.Cash)
    {
        if (_manager is not null)
        {
            return await _manager.RegisterAsync(invoiceId, amount, method, cancellationToken);
        }

        var invoice = await _invoices.GetRequiredAsync(invoiceId, cancellationToken);

        var registeredAtUtc = _clock.UtcNow;
        var deadline = method == PaymentMethod.Transfer ? _transferWindow.DeadlineFor(registeredAtUtc) : (DateTime?)null;
        invoice.RegisterDebtPayment(amount, registeredAtUtc, registeredByUserId, method, deadline);

        await _invoices.SaveChangesAsync(cancellationToken);

        return invoice;
    }
}
