using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PirryLedger.Core.Audit.Application;
using PirryLedger.Core.Contracts.Auth;

namespace PirryLedger.Core.Audit.Api;

public static class EndpointRegistration
{
    public static IEndpointRouteBuilder MapAudit(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/audit", async (
            string? actorId,
            string? entity,
            string? from,
            string? to,
            string? offset,
            string? pageSize,
            QueryAudit query,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await query.ExecuteAsync(
                    actorId,
                    entity,
                    from,
                    to,
                    offset,
                    pageSize,
                    cancellationToken);
                return Results.Ok(result);
            }
            catch (AuditQueryRejectedException error)
            {
                return Results.Json(new { message = error.Message }, statusCode: StatusCodes.Status400BadRequest);
            }
        })
        .WithMetadata(new OperationMetadata(Operation.QueryAudit));

        return endpoints;
    }
}
