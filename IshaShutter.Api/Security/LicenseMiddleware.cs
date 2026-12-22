using IshaShutter.Api.Services;

namespace IshaShutter.Api.Security;

public class LicenseMiddleware
{
    private readonly RequestDelegate _next;

    public LicenseMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ILicenseService licenseService)
    {
        if (!context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) ||
            context.Request.Path.Equals("/api/health", StringComparison.OrdinalIgnoreCase) ||
            context.Request.Path.Equals("/api/keepalive", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        var isExpired = await licenseService.IsExpiredAsync();

        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-License-Status"] = isExpired ? "EXPIRED" : "ACTIVE";
            context.Response.Headers["X-License-Expired"] = isExpired ? "true" : "false";
            return Task.CompletedTask;
        });

        if (isExpired && !IsAllowedWhenExpired(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                expired = true,
                licenseStatus = "EXPIRED",
                message = "Application license expired. Only view access is allowed; print, edit, add, and delete are disabled."
            });
            return;
        }

        await _next(context);
    }

    private static bool IsAllowedWhenExpired(HttpRequest request)
    {
        if (HttpMethods.IsGet(request.Method) ||
            HttpMethods.IsHead(request.Method) ||
            HttpMethods.IsOptions(request.Method))
        {
            return true;
        }

        var path = request.Path.Value ?? string.Empty;
        return path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase)
               || path.Equals("/api/auth/refresh", StringComparison.OrdinalIgnoreCase)
               || path.Equals("/api/auth/logout", StringComparison.OrdinalIgnoreCase);
    }
}
