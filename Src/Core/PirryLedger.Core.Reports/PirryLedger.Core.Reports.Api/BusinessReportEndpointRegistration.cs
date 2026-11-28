using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PirryLedger.Core.AccessControl.Api;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Reports;
using PirryLedger.Core.Reports.Application;
using static PirryLedger.Core.Reports.Api.EndpointRegistration;

namespace PirryLedger.Core.Reports.Api;

public static class BusinessReportEndpointRegistration
{
    public static IEndpointRouteBuilder MapBusinessReports(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/reports/business/sales", (string from, string to,
            Guid[]? branchIds, string[]? productNames, SalesReportGrouping grouping, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.SalesAsync(ParseDate(from), ParseDate(to), branchIds ?? [], productNames ?? [], grouping, ct)))
            .WithAccess(Operation.ViewSalesReport);
        endpoints.MapGet("/api/reports/business/collections", (string from, string to,
            Guid[]? branchIds, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.MethodsAsync(ParseDate(from), ParseDate(to), branchIds ?? [], ct)))
            .WithAccess(Operation.ViewCollectionReport);
        endpoints.MapGet("/api/reports/business/products", (string from, string to,
            Guid[]? branchIds, string[]? productNames, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.ProductsAsync(ParseDate(from), ParseDate(to), branchIds ?? [], productNames ?? [], ct)))
            .WithAccess(Operation.ViewProductReport);
        endpoints.MapGet("/api/reports/business/exclusions", (string from, string to,
            Guid[]? branchIds, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.ExclusionsAsync(ParseDate(from), ParseDate(to), branchIds ?? [], ct)))
            .WithAccess(Operation.ViewExclusionReport);
        endpoints.MapGet("/api/reports/business/employees", (string from, string to,
            Guid[]? branchIds, string[]? productNames, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.EmployeesAsync(ParseDate(from), ParseDate(to), branchIds ?? [], productNames ?? [], ct)))
            .WithAccess(Operation.ViewEmployeeReport);
        endpoints.MapGet("/api/reports/business/debts/pending", (string from, string to,
            Guid[]? branchIds, int? offset, int? limit, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.DebtsAsync(ParseDate(from), ParseDate(to), branchIds ?? [], false, new(offset ?? 0, limit ?? 50), ct)))
            .WithAccess(Operation.ViewPendingDebtReport);
        endpoints.MapGet("/api/reports/business/debts/settled", (string from, string to,
            Guid[]? branchIds, int? offset, int? limit, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.DebtsAsync(ParseDate(from), ParseDate(to), branchIds ?? [], true, new(offset ?? 0, limit ?? 50), ct)))
            .WithAccess(Operation.ViewSettledDebtReport);
        endpoints.MapGet("/api/reports/business/closings", (string from, string to,
            Guid[]? branchIds, int? offset, int? limit, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.ClosingsAsync(ParseDate(from), ParseDate(to), branchIds ?? [], new(offset ?? 0, limit ?? 50), ct)))
            .WithAccess(Operation.ViewClosingReport);
        endpoints.MapGet("/api/reports/business/open-sales", (Guid[]? branchIds, GetBusinessReports reports, CancellationToken ct) =>
            HandleAsync(() => reports.OpenSalesAsync(branchIds ?? [], ct))).WithAccess(Operation.ViewOpenSalesReport);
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
