namespace FinPulse.Application.Exceptions;

// Expected business failures. The message is written for the end user (Turkish) and is safe to return as-is.
public abstract class AppException(string message) : Exception(message);

// The request conflicts with existing data, e.g. an email that is already registered. → 409
public sealed class ConflictException(string message) : AppException(message);

// Credentials or session are not valid. → 401
public sealed class UnauthorizedException(string message) : AppException(message);

// Too many attempts in a short time (brute-force protection). → 429 with Retry-After
public sealed class TooManyRequestsException(string message, TimeSpan retryAfter) : AppException(message)
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}

// An outside service (e.g. TCMB EVDS) failed or answered with unusable data. -> 502
public sealed class ExternalServiceException(string message) : AppException(message);

// The record does not exist in the caller's company. Also used for other companies' ids, so they cannot be probed. → 404
public sealed class NotFoundException(string message) : AppException(message);
