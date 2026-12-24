using System.Security.Cryptography;
using System.Text;
using KpiSystem.Domain;

namespace KpiSystem.Api;

public sealed record RoleAuthDecision(
    bool Allowed,
    string? ResolvedRole,
    IResult? ErrorResult);

public sealed class RoleAuthHelper
{
    public RoleAuthHelper(string supervisorPin, string adminPin, bool isRequired)
    {
        SupervisorPin = supervisorPin;
        AdminPin = adminPin;
        IsRequired = isRequired;
    }

    public string SupervisorPin { get; }
    public string AdminPin { get; }
    public bool IsRequired { get; }

    public string? ResolvePinRole(string? suppliedPin)
    {
        if (string.IsNullOrWhiteSpace(suppliedPin))
        {
            return null;
        }

        var trimmed = suppliedPin.Trim();
        if (PinsEqual(trimmed, AdminPin))
        {
            return SystemRoles.Admin;
        }

        if (PinsEqual(trimmed, SupervisorPin))
        {
            return SystemRoles.Supervisor;
        }

        return null;
    }

    public RoleAuthDecision Authorize(
        HttpContext httpContext,
        string requiredRole,
        PinAuthRateLimiter rateLimiter)
    {
        if (!IsRequired)
        {
            return new RoleAuthDecision(true, SystemRoles.Admin, null);
        }

        var clientKey = ResolveClientKey(httpContext);
        var nowUtc = DateTimeOffset.UtcNow;
        if (rateLimiter.IsLockedOut(clientKey, nowUtc, out var retryAfterSeconds))
        {
            return new RoleAuthDecision(false, null, RateLimitedResult(retryAfterSeconds));
        }

        var suppliedPin = ExtractSuppliedPin(httpContext);
        if (string.IsNullOrWhiteSpace(suppliedPin))
        {
            var message = requiredRole == SystemRoles.Admin
                ? "Потрібен PIN адміністратора (X-Admin-Pin)."
                : "Потрібен PIN майстра або адміністратора (X-Supervisor-Pin).";
            return new RoleAuthDecision(
                false,
                null,
                Results.Json(new { error = message, errorCode = "PIN_REQUIRED" }, statusCode: StatusCodes.Status401Unauthorized));
        }

        var resolvedRole = ResolvePinRole(suppliedPin);
        if (resolvedRole is null)
        {
            rateLimiter.RecordFailure(clientKey, nowUtc);
            return new RoleAuthDecision(
                false,
                null,
                Results.Json(
                    new { error = "Невірний PIN-код.", errorCode = "INVALID_PIN" },
                    statusCode: StatusCodes.Status401Unauthorized));
        }

        rateLimiter.Reset(clientKey);
        if (requiredRole == SystemRoles.Admin && resolvedRole != SystemRoles.Admin)
        {
            return new RoleAuthDecision(
                false,
                resolvedRole,
                Results.Json(
                    new { error = "Потрібні права адміністратора.", errorCode = "FORBIDDEN_ROLE" },
                    statusCode: StatusCodes.Status403Forbidden));
        }

        return new RoleAuthDecision(true, resolvedRole, null);
    }

    public RoleAuthDecision VerifyPin(
        HttpContext httpContext,
        string? rawPin,
        string requiredRole,
        PinAuthRateLimiter rateLimiter)
    {
        var clientKey = ResolveClientKey(httpContext);
        var nowUtc = DateTimeOffset.UtcNow;
        if (rateLimiter.IsLockedOut(clientKey, nowUtc, out var retryAfterSeconds))
        {
            return new RoleAuthDecision(false, null, RateLimitedResult(retryAfterSeconds));
        }

        if (string.IsNullOrWhiteSpace(rawPin))
        {
            rateLimiter.RecordFailure(clientKey, nowUtc);
            return new RoleAuthDecision(
                false,
                null,
                Results.Json(
                    new { error = "Введіть PIN-код.", errorCode = "INVALID_PIN" },
                    statusCode: StatusCodes.Status401Unauthorized));
        }

        var resolvedRole = ResolvePinRole(rawPin);
        if (resolvedRole is null)
        {
            rateLimiter.RecordFailure(clientKey, nowUtc);
            return new RoleAuthDecision(
                false,
                null,
                Results.Json(
                    new { error = "Невірний PIN-код.", errorCode = "INVALID_PIN" },
                    statusCode: StatusCodes.Status401Unauthorized));
        }

        rateLimiter.Reset(clientKey);
        if (requiredRole == SystemRoles.Admin && resolvedRole != SystemRoles.Admin)
        {
            return new RoleAuthDecision(
                false,
                resolvedRole,
                Results.Json(
                    new { error = "Цей PIN належить майстру, а не адміністратору.", errorCode = "FORBIDDEN_ROLE" },
                    statusCode: StatusCodes.Status403Forbidden));
        }

        return new RoleAuthDecision(true, resolvedRole, null);
    }

    public static string ResolveClientKey(HttpContext httpContext)
    {
        return httpContext.Connection.RemoteIpAddress?.ToString() ?? "local";
    }

    public static string? ExtractSuppliedPin(HttpContext httpContext)
    {
        string[] headerNames = ["X-Admin-Pin", "X-Role-Pin", "X-Supervisor-Pin"];
        foreach (var headerName in headerNames)
        {
            var value = httpContext.Request.Headers[headerName].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static IResult RateLimitedResult(int retryAfterSeconds)
    {
        return Results.Json(
            new
            {
                error = $"Забагато невірних спроб PIN. Спробуйте через {retryAfterSeconds} с.",
                errorCode = "PIN_RATE_LIMITED",
                retryAfterSeconds
            },
            statusCode: StatusCodes.Status429TooManyRequests);
    }

    private static bool PinsEqual(string suppliedPin, string expectedPin)
    {
        var suppliedHash = SHA256.HashData(Encoding.UTF8.GetBytes(suppliedPin));
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expectedPin));
        return CryptographicOperations.FixedTimeEquals(suppliedHash, expectedHash);
    }
}
