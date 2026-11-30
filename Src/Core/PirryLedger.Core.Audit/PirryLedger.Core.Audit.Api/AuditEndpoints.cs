using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PirryLedger.Core.Audit.Application;
using PirryLedger.Core.Contracts.Auth;

namespace PirryLedger.Core.Audit.Api;

public static class AuditEndpoints
{
    public static void MapAudit(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/audit", HandleAsync).WithMetadata(new OperationMetadata(Operation.ViewAudit));
    }

    private static async Task<IResult> HandleAsync(
        Guid? actorId, string? entity, DateOnly? from, DateOnly? to, int? offset,
        QueryAudit query, CancellationToken cancellationToken)
    {
        try
        {
            return Results.Ok(await query.ExecuteAsync(actorId, entity, from, to, offset ?? 0, cancellationToken));
        }
        catch (AuditFilterException error)
        {
            return Results.BadRequest(new { message = error.Message });
        }
    }
}
