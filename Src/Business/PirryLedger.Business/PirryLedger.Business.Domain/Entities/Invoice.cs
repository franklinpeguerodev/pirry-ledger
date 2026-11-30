using PirryLedger.Business.Domain.Enums;
using PirryLedger.Business.Domain.Ports;
using PirryLedger.Business.Domain.Rules;
using PirryLedger.Business.Domain.StateMachines;

namespace PirryLedger.Business.Domain.Entities;

// RF-NEG-03: entidad central del negocio que lleva el estado de la maquina.
// El borrador vive solo en el cliente, asi que nunca se guarda una fila en
// Draft: la factura se crea en memoria y se emite en la misma operacion.
public sealed class Invoice
{
    public const int MaximumDebtorNameLength = 120;

    private readonly List<InvoiceItem> _items = new();

    private readonly List<InvoicePayment> _payments = new();

    private readonly List<InvoiceEdit> _edits = new();

    private Invoice()
    {
    }

    private Invoice(Guid id)
    {
        Id = id;
        State = InvoiceState.Draft;
    }

    public Guid Id { get; private set; }

    public InvoiceState State { get; private set; }

    // Se fija al emitir. Es la fecha de la venta y la que usaran los reportes.
    public DateTime IssuedAtUtc { get; private set; }

    public bool IsDelivery { get; private set; }

    public Guid BranchId { get; private set; }

    public Guid IssuedByUserId { get; private set; }

    public string IssuedByUserName { get; private set; } = string.Empty;
    public Guid? BusinessDayId { get; private set; }

    public void AssignBusinessDay(Guid id)
    {
        if (id == Guid.Empty || BusinessDayId is not null)
            throw new InvoiceRuleViolationException("La jornada de una factura solo se asigna una vez.");
        BusinessDayId = id;
    }

    public string BranchName { get; private set; } = string.Empty;

    public string BranchAddress { get; private set; } = string.Empty;

    // Solo cuando la factura queda en deuda: el nombre de la persona.
    public string? DebtorName { get; private set; }

    // ICollection y no IReadOnlyList: EF Core necesita una coleccion escribible
    // para cargar las lineas. Los metodos del agregado son los unicos que la
    // modifican.
    public ICollection<InvoiceItem> Items => _items;

    // Igual que Items: EF Core necesita una coleccion escribible para cargar los
    // pagos. Solo los metodos del agregado la modifican.
    public ICollection<InvoicePayment> Payments => _payments;

    public ICollection<InvoiceEdit> Edits => _edits;

    public decimal Total => _items.Sum(item => item.LineTotal);

    // Ventas conservan su reserva de transferencia pendiente. Un abono de deuda
    // solo cuenta al confirmarse; rechazados nunca reducen el saldo.
    public decimal PaidAmount =>
        _payments.Where(payment => payment.Status != PaymentStatus.Rejected
                && (payment.Kind == PaymentKind.Sale || payment.Status == PaymentStatus.Confirmed))
            .Sum(payment => payment.Amount);

    public decimal ConfirmedPaidAmount => _payments
        .Where(payment => payment.Status == PaymentStatus.Confirmed).Sum(payment => payment.Amount);

    public bool HasPendingTransfer => _payments.Any(payment => payment.Method == PaymentMethod.Transfer
        && payment.Status == PaymentStatus.Registered);

    public DateTime? DebtPaidAtUtc => State == InvoiceState.Paid && DebtorName is not null
        ? _payments.Where(payment => payment.Status == PaymentStatus.Confirmed)
            .Select(payment => (DateTime?)payment.RegisteredAtUtc).Max()
        : null;

    public static Invoice Create() => new(Guid.NewGuid());

    // Draft -> Issued. El contexto se arma con los items que llegan, no con los
    // que ya tiene la factura (todavia no tiene ninguno). Si la transicion se
    // rechaza, el agregado no cambia: los items se agregan despues.
    public void Issue(IReadOnlyCollection<InvoiceItem> items, bool isDelivery, DateTime issuedAtUtc)
        => Issue(items, isDelivery, issuedAtUtc, Guid.Empty, string.Empty, string.Empty);

    public void Issue(
        IReadOnlyCollection<InvoiceItem> items,
        bool isDelivery,
        DateTime issuedAtUtc,
        Guid branchId,
        string branchName,
        string branchAddress,
        Guid issuedByUserId = default,
        string issuedByUserName = "")
    {
        ArgumentNullException.ThrowIfNull(items);

        var context = new InvoiceTransitionContext { ItemCount = items.Count };

        State = InvoiceStateMachine.Transition(State, InvoiceState.Issued, context);

        foreach (var item in items)
        {
            item.AttachTo(Id);
            _items.Add(item);
        }

        IsDelivery = isDelivery;
        IssuedAtUtc = issuedAtUtc;
        BranchId = branchId;
        IssuedByUserId = issuedByUserId;
        IssuedByUserName = issuedByUserName;
        BranchName = branchName;
        BranchAddress = branchAddress;
    }

    // Issued -> Paid o Issued -> PendingVerification. La hora y el usuario viven
    // en cada pago, no se pasan otra vez: dos fuentes para el mismo dato
    // terminarian contradiciendose.
    //
    // La cobertura del total y la presencia de una transferencia NO se repiten
    // aqui: son las condiciones de las filas Issued -> Paid e
    // Issued -> PendingVerification de la maquina (RD-04). El agregado solo
    // aplica las reglas de dinero que la maquina no puede ver.
    public void Collect(IReadOnlyCollection<InvoicePayment> payments)
    {
        if (State == InvoiceState.NotDelivered)
        {
            throw new InvoiceRuleViolationException("La factura no entregada requiere la operación de recuperación.");
        }

        ApplySalePayments(payments);
    }

    public void RecoverUndelivered(IReadOnlyCollection<InvoicePayment> payments)
    {
        if (State != InvoiceState.NotDelivered)
        {
            throw new InvoiceRuleViolationException("Solo se puede recuperar una factura no entregada.");
        }

        ApplySalePayments(payments);
    }

    private void ApplySalePayments(IReadOnlyCollection<InvoicePayment> payments)
    {
        ArgumentNullException.ThrowIfNull(payments);

        var paidAmount = payments.Sum(payment => payment.Amount);

        if (paidAmount > Total)
        {
            throw new InvoiceRuleViolationException(
                "Los pagos no pueden exceder el total de la factura.");
        }

        EnsureNoDebtPayments(payments);
        EnsureDeliveryDoesNotRegisterReceived(payments);
        EnsureCashRegistersReceived(payments, IsDelivery);

        var hasTransfer = payments.Any(payment => payment.Method == PaymentMethod.Transfer);

        var target = hasTransfer ? InvoiceState.PendingVerification : InvoiceState.Paid;

        var context = new InvoiceTransitionContext
        {
            TotalAmount = Total,
            PaidAmount = paidAmount,
            HasTransfer = hasTransfer,
            IsDelivery = IsDelivery,
        };

        State = InvoiceStateMachine.Transition(State, target, context);

        foreach (var payment in payments)
        {
            payment.AttachTo(Id);
            _payments.Add(payment);
        }
    }

    // Un abono de deuda no es un cobro de la venta: se registra desde la deuda,
    // no al emitir ni al cobrar.
    private static void EnsureNoDebtPayments(IReadOnlyCollection<InvoicePayment> payments)
    {
        if (payments.Any(payment => payment.Kind == PaymentKind.Debt))
        {
            throw new InvoiceRuleViolationException(
                "Un abono de deuda no se registra como cobro de la venta.");
        }
    }

    // En delivery no se sabe cuanto entrego ni cuanto devolvio el courier, asi
    // que un recibido o un cambio se rechazan en vez de ignorarse.
    private void EnsureDeliveryDoesNotRegisterReceived(
        IReadOnlyCollection<InvoicePayment> payments)
    {
        if (!IsDelivery)
        {
            return;
        }

        if (payments.Any(payment =>
                payment.ReceivedAmount is not null || payment.ChangeAmount is not null))
        {
            throw new InvoiceRuleViolationException(
                "Una factura de delivery no registra el monto recibido ni el cambio.");
        }
    }

    // En mostrador el cajero siempre entrega el cambio, asi que el recibido es
    // obligatorio. En delivery no se registra. La transferencia no lo lleva.
    private static void EnsureCashRegistersReceived(
        IReadOnlyCollection<InvoicePayment> payments,
        bool isDelivery)
    {
        if (isDelivery)
        {
            return;
        }

        if (payments.Any(payment =>
                payment.Method == PaymentMethod.Cash && payment.ReceivedAmount is null))
        {
            throw new InvoiceRuleViolationException(
                "El cobro en efectivo de mostrador exige el monto recibido.");
        }
    }

    // Issued -> InDebt. El nombre de la persona es obligatorio; el pago parcial
    // es opcional y los pagos que llegan ya llevan su monto, metodo y estado.
    public void LeaveAsDebt(
        string debtorName,
        IReadOnlyCollection<InvoicePayment>? payments)
    {
        var name = NormalizeDebtorName(debtorName);
        var paidAmount = payments?.Sum(payment => payment.Amount) ?? 0m;

        if (paidAmount > Total)
        {
            throw new InvoiceRuleViolationException(
                "Los pagos no pueden exceder el total de la factura.");
        }

        if (payments is not null)
        {
            EnsureNoDebtPayments(payments);
            EnsureDeliveryDoesNotRegisterReceived(payments);
            EnsureCashRegistersReceived(payments, IsDelivery);
        }

        var context = new InvoiceTransitionContext
        {
            TotalAmount = Total,
            PaidAmount = paidAmount,
            DebtorName = name,
        };

        State = InvoiceStateMachine.Transition(State, InvoiceState.InDebt, context);

        DebtorName = name;

        if (payments is not null)
        {
            foreach (var payment in payments)
            {
                payment.AttachTo(Id);
                _payments.Add(payment);
            }
        }
    }

    // InDebt -> Paid solo al completar lo confirmado. Una transferencia espera resolución.
    public void RegisterDebtPayment(decimal amount, DateTime registeredAtUtc, Guid registeredByUserId,
        PaymentMethod method = PaymentMethod.Cash, DateTime? verificationDueAtUtc = null)
    {
        if (State != InvoiceState.InDebt)
        {
            throw new InvoiceRuleViolationException(
                "Solo se puede abonar una factura que está en deuda.");
        }

        if (HasPendingTransfer)
        {
            throw new InvoiceRuleViolationException("Abono pendiente de confirmación. No se permiten más abonos en esta factura.");
        }

        if (!Money.HasExactDecimals(amount) || amount <= 0m || amount > Money.MaximumAmount)
        {
            throw new InvoiceRuleViolationException(
                "El monto del abono debe ser mayor que cero, con dos decimales exactos.");
        }

        var remaining = Total - PaidAmount;

        if (amount > remaining)
        {
            throw new InvoiceRuleViolationException(
                "El abono no puede ser mayor que lo que se debe.");
        }

        var payment = InvoicePayment.Debt(amount, registeredAtUtc, registeredByUserId, method, verificationDueAtUtc);

        var newPaidAmount = PaidAmount + (payment.Status == PaymentStatus.Confirmed ? amount : 0m);

        if (newPaidAmount >= Total)
        {
            var context = new InvoiceTransitionContext
            {
                TotalAmount = Total,
                PaidAmount = newPaidAmount,
                DebtorName = DebtorName,
            };

            // La transicion se resuelve antes de agregar el pago: si se rechaza,
            // la factura no cambia.
            State = InvoiceStateMachine.Transition(State, InvoiceState.Paid, context);
        }

        payment.AttachTo(Id);
        _payments.Add(payment);
    }

    public void ConfirmDebtTransfer(Guid paymentId, DateTime resolvedAtUtc, Guid resolvedByUserId)
    {
        var payment = PendingDebtTransfer(paymentId);
        var nextPaid = ConfirmedPaidAmount + payment.Amount;
        var nextState = State;

        if (nextPaid >= Total && !_payments.Any(other => other.Id != payment.Id
                && other.Method == PaymentMethod.Transfer && other.Status == PaymentStatus.Registered))
        {
            nextState = InvoiceStateMachine.Transition(State, InvoiceState.Paid, new InvoiceTransitionContext
            {
                TotalAmount = Total,
                PaidAmount = nextPaid,
                DebtorName = DebtorName,
            });
        }

        payment.Confirm(resolvedAtUtc, resolvedByUserId);
        State = nextState;
    }

    public void RejectDebtTransfer(Guid paymentId, DateTime resolvedAtUtc, Guid resolvedByUserId, string reason)
    {
        var payment = PendingDebtTransfer(paymentId);

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvoiceRuleViolationException("El motivo del rechazo es obligatorio.");
        }

        payment.Reject(resolvedAtUtc, resolvedByUserId, reason.Trim());
    }

    private InvoicePayment PendingDebtTransfer(Guid paymentId)
    {
        if (State != InvoiceState.InDebt || DebtorName is null)
        {
            throw new InvoiceRuleViolationException("Solo se puede resolver una transferencia de una factura en deuda.");
        }

        return _payments.SingleOrDefault(payment => payment.Id == paymentId
                && payment.Method == PaymentMethod.Transfer && payment.Status == PaymentStatus.Registered)
            ?? throw new InvoiceRuleViolationException("El pago indicado no es una transferencia pendiente de esta factura.");
    }

    // PendingVerification -> Paid. Solo si los pagos cubren el total (condicion
    // de la fila). Confirma todas las transferencias.
    public void ConfirmTransfer(DateTime? resolvedAtUtc = null, Guid? resolvedByUserId = null)
    {
        if (State != InvoiceState.PendingVerification)
        {
            throw new InvoiceRuleViolationException(
                "Solo se puede confirmar una transferencia de una factura en verificación pendiente.");
        }

        if (PaidAmount < Total)
        {
            throw new InvoiceConditionNotMetException(
                InvoiceState.PendingVerification,
                InvoiceState.Paid,
                "Los pagos no cubren el total de la factura.");
        }

        var context = new InvoiceTransitionContext
        {
            TotalAmount = Total,
            PaidAmount = PaidAmount,
            DebtorName = DebtorName,
        };

        State = InvoiceStateMachine.Transition(State, InvoiceState.Paid, context);

        foreach (var payment in _payments)
        {
            if (payment.Method == PaymentMethod.Transfer)
            {
                payment.Confirm(resolvedAtUtc, resolvedByUserId);
            }
        }
    }

    // PendingVerification -> InDebt. Las transferencias quedan Rejected y no
    // cuentan; el nombre de la persona que queda debiendo es obligatorio.
    public void RejectTransfer(string debtorName, DateTime? resolvedAtUtc = null, Guid? resolvedByUserId = null, string? reason = null)
    {
        if (State != InvoiceState.PendingVerification)
        {
            throw new InvoiceRuleViolationException(
                "Solo se puede rechazar una transferencia de una factura en verificación pendiente.");
        }

        var name = NormalizeDebtorName(debtorName);
        if (string.IsNullOrWhiteSpace(reason))
            throw new InvoiceRuleViolationException("El motivo del rechazo es obligatorio.");

        // Los pagos que no son transferencia siguen contando; solo se rechazan
        // las transferencias.
        var paidWithoutTransfers = _payments
            .Where(payment => payment.Method != PaymentMethod.Transfer)
            .Where(payment => payment.Status != PaymentStatus.Rejected)
            .Sum(payment => payment.Amount);

        var context = new InvoiceTransitionContext
        {
            TotalAmount = Total,
            PaidAmount = paidWithoutTransfers,
            DebtorName = name,
        };

        State = InvoiceStateMachine.Transition(State, InvoiceState.InDebt, context);

        DebtorName = name;

        foreach (var payment in _payments)
        {
            if (payment.Method == PaymentMethod.Transfer)
            {
                payment.Reject(resolvedAtUtc, resolvedByUserId, reason?.Trim());
            }
        }
    }

    // Issued -> Issued (edicion). Solo se puede editar una factura emitida y no
    // pagada. Agrega, quita o cambia items libremente; registra el historial y
    // avisa al Administrador por el puerto. Fuera de Issued esta congelada.
    public void EditItems(
        IReadOnlyCollection<InvoiceItem> items,
        DateTime editedAtUtc,
        Guid editedByUserId,
        IInvoiceEditedNotifier notifier)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(notifier);

        if (State != InvoiceState.Issued)
        {
            throw new InvoiceRuleViolationException(
                "Solo se puede editar una factura emitida y no pagada.");
        }

        if (items.Count < 1)
        {
            throw new InvoiceRuleViolationException(
                "La factura debe conservar al menos un ítem.");
        }

        _items.Clear();

        foreach (var item in items)
        {
            item.AttachTo(Id);
            _items.Add(item);
        }

        var edit = new InvoiceEdit(Guid.NewGuid(), Id, editedAtUtc, editedByUserId, _items.Count);
        _edits.Add(edit);

        notifier.Notify(this, editedByUserId, editedAtUtc);
    }

    // Issued -> NotDelivered. Solo una factura de delivery puede marcarse como no
    // entregada. En produccion el agregado calcula el contexto (es delivery) y
    // la maquina comprueba la condicion.
    public void MarkAsNotDelivered()
    {
        var context = new InvoiceTransitionContext
        {
            IsDelivery = IsDelivery,
        };

        State = InvoiceStateMachine.Transition(State, InvoiceState.NotDelivered, context);
    }

    // Issued, Paid o InDebt -> Cancelled. El permiso de anulacion no se consulta
    // aqui: depende de la factura concreta y vive en una sola linea del caso de
    // uso, que es justo la que elimina el defecto 4 del enunciado. La maquina
    // solo decide si el par (desde, hacia) existe.
    public void Cancel()
    {
        State = InvoiceStateMachine.Transition(
            State,
            InvoiceState.Cancelled,
            new InvoiceTransitionContext());
    }

    private static string NormalizeDebtorName(string debtorName)
    {
        if (string.IsNullOrWhiteSpace(debtorName))
        {
            throw new InvoiceRuleViolationException("La deuda exige el nombre de la persona.");
        }

        var name = debtorName.Trim();

        if (name.Length > MaximumDebtorNameLength)
        {
            throw new InvoiceRuleViolationException(
                $"El nombre del deudor no puede pasar de {MaximumDebtorNameLength} caracteres.");
        }

        return name;
    }

    // Costura interna: la usan las pruebas de la maquina, que comprueban la
    // tabla fila por fila con un contexto a mano. En produccion no se llama
    // desde fuera del dominio: cada metodo del agregado arma su contexto desde
    // los items y los pagos y delega aqui.
    internal void TransitionTo(InvoiceState newState, InvoiceTransitionContext context)
    {
        State = InvoiceStateMachine.Transition(State, newState, context);
    }
}
