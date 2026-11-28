namespace FamilyOrganizer.Application.Common;

/// <summary>An expected failure that maps to an HTTP status code and a user-facing message.</summary>
public class AppException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public class ValidationException(string message) : AppException(400, message);

public class UnauthorizedException(string message = "Please log in.") : AppException(401, message);

public class ForbiddenException(string message = "You don't have permission to do that.") : AppException(403, message);

public class NotFoundException(string message = "Not found.") : AppException(404, message);

public class ConflictException(string message) : AppException(409, message);

/// <summary>Too many failed attempts; the client should wait before retrying.</summary>
public class LockedOutException(string message) : AppException(429, message);
