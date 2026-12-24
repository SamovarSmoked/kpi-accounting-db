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
    private static readonly string[] HeaderNames = ["X-Admin-Pin", "X-Role-Pin", "X-Supervisor-Pin"];

    private readonly byte[] _supervisorPinHash;
    private readonly byte[] _adminPinHash;

    public RoleAuthHelper(string supervisorPin, string adminPin, bool isRequired)
    {
        SupervisorPin = supervisorPin;
        AdminPin = adminPin;
        IsRequired = isRequired;
        _supervisorPinHash = ComputeHash(supervisorPin);
        _adminPinHash = ComputeHash(adminPin);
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

        var suppliedHash = ComputeHash(suppliedPin.Trim());
        if (CryptographicOperations.FixedTimeEquals(suppliedHash, _adminPinHash))
        {
            return SystemRoles.Admin;
        }

        if (CryptographicOperations.FixedTimeEquals(suppliedHash, _supervisorPinHash))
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

        var missingMessage = requiredRole == SystemRoles.Admin
            ? "Потрібен PIN адміністратора (X-Admin-Pin)."
            : "Потрібен PIN майстра або адміністратора (X-Supervisor-Pin).";

        return EvaluatePin(
            httpContext,
            ExtractSuppliedPin(httpContext),
            requiredRole,
            rateLimiter,
            penalizeMissingPin: false,
            missingMessage,
            missingErrorCode: "PIN_REQUIRED",
            forbiddenMessage: "Потрібні права адміністратора.");
    }

    public RoleAuthDecision VerifyPin(
        HttpContext httpContext,
        string? rawPin,
        string requiredRole,
        PinAuthRateLimiter rateLimiter)
    {
        return EvaluatePin(
            httpContext,
            rawPin,
            requiredRole,
            rateLimiter,
            penalizeMissingPin: true,
            missingMessage: "Введіть PIN-код.",
            missingErrorCode: "INVALID_PIN",
            forbiddenMessage: "Цей PIN належить майстру, а не адміністратору.");
    }

    public static string ResolveClientKey(HttpContext httpContext)
    {
        return httpContext.Connection.RemoteIpAddress?.ToString() ?? "local";
    }

    public static string? ExtractSuppliedPin(HttpContext httpContext)
    {
        foreach (var headerName in HeaderNames)
        {
            var value = httpContext.Request.Headers[headerName].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private RoleAuthDecision EvaluatePin(
        HttpContext httpContext,
        string? suppliedPin,
        string requiredRole,
        PinAuthRateLimiter rateLimiter,
        bool penalizeMissingPin,
        string missingMessage,
        string missingErrorCode,
        string forbiddenMessage)
    {
        var clientKey = ResolveClientKey(httpContext);
        var nowUtc = DateTimeOffset.UtcNow;
        if (rateLimiter.IsLockedOut(clientKey, nowUtc, out var retryAfterSeconds))
        {
            return new RoleAuthDecision(false, null, RateLimitedResult(retryAfterSeconds));
        }

        if (string.IsNullOrWhiteSpace(suppliedPin))
        {
            if (penalizeMissingPin)
            {
                rateLimiter.RecordFailure(clientKey, nowUtc);
            }

            return new RoleAuthDecision(
                false,
                null,
                Results.Json(
                    new { error = missingMessage, errorCode = missingErrorCode },
                    statusCode: StatusCodes.Status401Unauthorized));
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
                    new { error = forbiddenMessage, errorCode = "FORBIDDEN_ROLE" },
                    statusCode: StatusCodes.Status403Forbidden));
        }

        return new RoleAuthDecision(true, resolvedRole, null);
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

    private static byte[] ComputeHash(string value)
    {
        return SHA256.HashData(Encoding.UTF8.GetBytes(value));
    }
}
