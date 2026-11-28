using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PirryLedger.Core.AccessControl.Api;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Reports.Application;

namespace PirryLedger.Core.Reports.Api;

public static class EndpointRegistration
{
    public static IEndpointRouteBuilder MapReports(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/reports/permission-requests", async (string from, string to,
            Guid[]? branchIds, GetPermissionRequestReport report, CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await report.ExecuteAsync(ParseDate(from), ParseDate(to), branchIds ?? [], cancellationToken);
                return Results.Ok(result);
            }
            catch (ArgumentException error)
            {
                return Results.BadRequest(new { message = error.Message });
            }
            catch (ReportAccessDeniedException error)
            {
                return Results.Json(new { message = error.Message }, statusCode: 403);
            }
        }).WithAccess(Operation.ViewPermissionRequestReport);
        endpoints.MapBusinessReports();
        return endpoints;
    }

    internal static DateOnly ParseDate(string value)
    {
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
            throw new ArgumentException("Las fechas de los reportes deben usar el formato yyyy-MM-dd.");
        return date;
    }
}
