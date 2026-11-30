using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using PirryLedger.Core.AccessControl.Application;
using PirryLedger.Core.Contracts.Auth;

namespace PirryLedger.Core.AccessControl.Api;

public static class OperationAuthorizationRegistration
{
    public static void AddOperationRevalidation(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentOperationAuthorization, CurrentOperationAuthorization>();
    }
}

internal sealed class CurrentOperationAuthorization(IHttpContextAccessor context, Authenticate authenticate)
    : ICurrentOperationAuthorization
{
    internal static void Capture(HttpContext context, Operation operation, string token, Guid userId) =>
        context.Features.Set(new AuthorizedRequest(operation, token, userId));

    public async Task<OperationCaller> RevalidateAsync(Operation operation, CancellationToken cancellationToken = default)
    {
        var request = context.HttpContext?.Features.Get<AuthorizedRequest>()
            ?? throw new OperationRevalidationDeniedException(new InvalidSessionException());
        if (request.Operation != operation)
            throw new OperationRevalidationDeniedException(new InsufficientRoleException());

        try
        {
            var caller = await authenticate.RevalidateOperationAsync(request.Token, operation, cancellationToken);
            if (caller.Id != request.UserId)
                throw new InvalidSessionException();

            return caller;
        }
        catch (Exception error) when (error is InvalidSessionException or InsufficientRoleException or InsufficientPermissionException)
        {
            throw new OperationRevalidationDeniedException(error);
        }
    }

    private sealed class AuthorizedRequest(Operation operation, string token, Guid userId)
    {
        public Operation Operation { get; } = operation;
        public string Token { get; } = token;
        public Guid UserId { get; } = userId;
    }
}

internal sealed class OperationRevalidationDeniedException(Exception reason) : Exception(reason.Message)
{
    public int StatusCode { get; } = reason is InvalidSessionException
        ? StatusCodes.Status401Unauthorized
        : StatusCodes.Status403Forbidden;
}
