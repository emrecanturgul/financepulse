namespace FinPulse.Application.Exceptions;

// Expected business failures. The message is written for the end user (Turkish) and is safe to return as-is.
public abstract class AppException(string message) : Exception(message);

// The request conflicts with existing data, e.g. an email that is already registered. → 409
public sealed class ConflictException(string message) : AppException(message);

// Credentials or session are not valid. → 401
public sealed class UnauthorizedException(string message) : AppException(message);

// An outside service (e.g. TCMB EVDS) failed or answered with unusable data. -> 502
public sealed class ExternalServiceException(string message) : AppException(message);
