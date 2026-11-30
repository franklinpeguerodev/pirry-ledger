using PirryLedger.Core.Contracts.Reports;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Business.Application;
using PirryLedger.Business.Application.Ports;
using PirryLedger.Business.Application.UseCases;
using PirryLedger.Business.Domain.Ports;
using PirryLedger.Business.Infrastructure.Persistence;
using PirryLedger.Business.Infrastructure.Storage;

namespace PirryLedger.Business.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBusiness(
        this IServiceCollection services,
        string connectionString,
        ImageStorageConfiguration imageStorage,
        BusinessDayCalendar calendar,
        TransferVerificationWindow transferWindow)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(imageStorage);
        services.AddSingleton(calendar);
        services.AddSingleton(transferWindow);

        services.AddDbContext<BusinessDbContext>((provider, options) =>
        {
            var shared = provider.GetService<IModuleDatabaseConnection>();
            if (shared is null) options.UseNpgsql(connectionString);
            else options.UseNpgsql(shared.Connection);
        });
        services.AddScoped<IModuleTransactionParticipant>(provider => provider.GetRequiredService<BusinessDbContext>());

        // ADR 018: el paso de migracion de la pieza.
        services.AddScoped<PirryLedger.Core.Contracts.Persistence.IModuleMigration, Persistence.BusinessMigration>();

        services.AddScoped<IBusinessReportRepository, BusinessReportRepository>();
        services.AddScoped<IBusinessReportSource, BillingReportSource>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IDebtRepository, DebtRepository>();
        services.AddScoped<IOverdueBillingRepository, OverdueBillingRepository>();
        services.AddScoped<IOverdueNotificationSource, BillingOverdueNotificationSource>();
        services.AddScoped<ManageDebtPayments>();
        services.AddScoped<IBusinessDayRepository, BusinessDayRepository>();
        services.AddScoped<ManageBusinessDays>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IProductImageRepository, ProductImageRepository>();

        // El bucket de imagenes (ADR 015). El cliente del SDK es seguro para
        // usar entre varios hilos, asi que hay una sola instancia.
        services.AddSingleton<IImageStore>(_ => new R2ImageStore(imageStorage));

        // Las reglas de la imagen que vienen de la configuracion.
        services.AddSingleton(new ProductImageOptions(
            imageStorage.MaxBytes,
            imageStorage.SignatureMinutes));

        // Hoy la notificacion al Administrador es vacia: se encola y un proceso
        // aparte la manda (regla de seguridad). La implementacion real llega en
        // la semana 10 (RF-NEG-07).
        services.AddSingleton<IInvoiceEditedNotifier, NoOpInvoiceEditedNotifier>();

        // RF-NEG-02: cada capacidad del negocio es un caso de uso que el API
        // resuelve por su tipo. La factura se busca y se guarda por el mismo
        // repositorio; el reloj, la autoridad de permisos y el gateway de
        // solicitudes (ADR 012) los aportan sus propias piezas.
        services.AddScoped<IssueInvoice>();
        services.AddScoped<CreateProduct>();
        services.AddScoped<UpdateProduct>();
        services.AddScoped<SetProductActive>();
        services.AddScoped<ListProducts>();
        services.AddScoped<ManageClassification>();
        services.AddScoped<IClassificationRepository, ClassificationRepository>();
        services.AddScoped<CollectInvoicePayment>();
        services.AddScoped<RecoverUndeliveredInvoice>();
        services.AddScoped<LeaveInvoiceAsDebt>();
        services.AddScoped<EditInvoiceItems>();
        services.AddScoped<MarkInvoiceAsNotDelivered>();
        services.AddScoped<CancelInvoice>();
        services.AddScoped<PirryLedger.Core.Contracts.Permissions.IApprovedInvoiceCancellation>(
            provider => provider.GetRequiredService<CancelInvoice>());
        services.AddScoped<ConfirmInvoiceTransfer>();
        services.AddScoped<RejectInvoiceTransfer>();
        services.AddScoped<RegisterDebtPayment>();
        services.AddScoped<ListInvoices>();
        services.AddScoped<GetInvoice>();
        services.AddScoped<ListInvoiceEdits>();
        services.AddScoped<SetProductImage>();
        services.AddScoped<RemoveProductImage>();
        services.AddScoped<SyncProductImages>();

        return services;
    }
}

internal sealed class NoOpInvoiceEditedNotifier : IInvoiceEditedNotifier
{
    public void Notify(PirryLedger.Business.Domain.Entities.Invoice invoice, Guid editedByUserId, DateTime editedAtUtc)
    {
    }
}
