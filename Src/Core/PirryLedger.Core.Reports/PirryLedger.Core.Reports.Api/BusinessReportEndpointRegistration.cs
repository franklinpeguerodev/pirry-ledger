using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Reports;
using PirryLedger.Core.Reports.Api.Binding;
using PirryLedger.Core.Reports.Application;

namespace PirryLedger.Core.Reports.Api;

public static class BusinessReportEndpointRegistration
{
    public static IEndpointRouteBuilder MapBusinessReports(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/reports/business/sales", (IsoDate from, IsoDate to,
            Guid[]? branchIds, string[]? productNames, SalesReportGrouping grouping, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.SalesAsync(from.Value, to.Value, branchIds ?? [], productNames ?? [], grouping, ct)))
            .WithMetadata(new OperationMetadata(Operation.ViewSalesReport));
        endpoints.MapGet("/api/reports/business/collections", (IsoDate from, IsoDate to,
            Guid[]? branchIds, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.MethodsAsync(from.Value, to.Value, branchIds ?? [], ct)))
            .WithMetadata(new OperationMetadata(Operation.ViewCollectionReport));
        endpoints.MapGet("/api/reports/business/products", (IsoDate from, IsoDate to,
            Guid[]? branchIds, string[]? productNames, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.ProductsAsync(from.Value, to.Value, branchIds ?? [], productNames ?? [], ct)))
            .WithMetadata(new OperationMetadata(Operation.ViewProductReport));
        endpoints.MapGet("/api/reports/business/exclusions", (IsoDate from, IsoDate to,
            Guid[]? branchIds, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.ExclusionsAsync(from.Value, to.Value, branchIds ?? [], ct)))
            .WithMetadata(new OperationMetadata(Operation.ViewExclusionReport));
        endpoints.MapGet("/api/reports/business/employees", (IsoDate from, IsoDate to,
            Guid[]? branchIds, string[]? productNames, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.EmployeesAsync(from.Value, to.Value, branchIds ?? [], productNames ?? [], ct)))
            .WithMetadata(new OperationMetadata(Operation.ViewEmployeeReport));
        endpoints.MapGet("/api/reports/business/debts/pending", (IsoDate from, IsoDate to,
            Guid[]? branchIds, int? offset, int? limit, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.DebtsAsync(from.Value, to.Value, branchIds ?? [], false, new(offset ?? 0, limit ?? 50), ct)))
            .WithMetadata(new OperationMetadata(Operation.ViewPendingDebtReport));
        endpoints.MapGet("/api/reports/business/debts/settled", (IsoDate from, IsoDate to,
            Guid[]? branchIds, int? offset, int? limit, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.DebtsAsync(from.Value, to.Value, branchIds ?? [], true, new(offset ?? 0, limit ?? 50), ct)))
            .WithMetadata(new OperationMetadata(Operation.ViewSettledDebtReport));
        endpoints.MapGet("/api/reports/business/closings", (IsoDate from, IsoDate to,
            Guid[]? branchIds, int? offset, int? limit, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.ClosingsAsync(from.Value, to.Value, branchIds ?? [], new(offset ?? 0, limit ?? 50), ct)))
            .WithMetadata(new OperationMetadata(Operation.ViewClosingReport));
        endpoints.MapGet("/api/reports/business/open-sales", (Guid[]? branchIds, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.OpenSalesAsync(branchIds ?? [], ct))).WithMetadata(new OperationMetadata(Operation.ViewOpenSalesReport));
        return endpoints;
    }

    private static async Task<IResult> HandleAsync<T>(Func<Task<T>> query)
    {
        try
        {
            return Results.Ok(await query());
        }
        catch (ReportAccessDeniedException error)
        {
            return Results.Json(new { message = error.Message }, statusCode: 403);
        }
        catch (BusinessReportsUnavailableException error)
        {
            return Results.NotFound(new { message = error.Message });
        }
        catch (ArgumentException error)
        {
            return Results.BadRequest(new { message = error.Message });
        }
    }
}
