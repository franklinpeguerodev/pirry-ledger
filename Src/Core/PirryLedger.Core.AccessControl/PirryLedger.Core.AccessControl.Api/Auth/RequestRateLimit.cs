using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PirryLedger.Core.Contracts.Auth;

namespace PirryLedger.Core.AccessControl.Api;

public static class RequestRateLimitExtensions
{
    // La ruta declara su límite para que el middleware pueda aplicarlo (RF-CA-09).
    public static RouteHandlerBuilder RequireRequestRateLimit(
        this RouteHandlerBuilder builder,
        RequestRateLimitMetadata limit) => builder.WithMetadata(limit);
}
