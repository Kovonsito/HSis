#nullable enable
using HSis.Contracts.Errors;

namespace HSis.Logic.Exceptions;

public abstract class DomainException(
    string code,
    string userMessage,
    string? technicalDetails = null,
    Exception? innerException = null) : Exception(technicalDetails ?? userMessage, innerException)
{
    public string Code { get; } = code;

    public string UserMessage { get; } = userMessage;

    public string? TechnicalDetails { get; } = technicalDetails;
}

public class NotFoundDomainException(
    string userMessage,
    string? technicalDetails = null,
    string code = ApiErrorCodes.ResourceNotFound,
    Exception? innerException = null) : DomainException(code, userMessage, technicalDetails, innerException);

public class ConflictDomainException(
    string userMessage,
    string? technicalDetails = null,
    string code = ApiErrorCodes.Conflict,
    Exception? innerException = null) : DomainException(code, userMessage, technicalDetails, innerException);

public class ForbiddenDomainException(
    string userMessage,
    string? technicalDetails = null,
    string code = ApiErrorCodes.Forbidden,
    Exception? innerException = null) : DomainException(code, userMessage, technicalDetails, innerException);

public class BusinessRuleDomainException(
    string userMessage,
    string? technicalDetails = null,
    string code = ApiErrorCodes.BadRequest,
    Exception? innerException = null) : DomainException(code, userMessage, technicalDetails, innerException);
