namespace CallCenter.Application.Common;

public enum TicketErrorKind
{
    NotFound,
    Forbidden,
    Conflict,
    BadRequest
}

public sealed class TicketOperationException(TicketErrorKind kind, string message) : Exception(message)
{
    public TicketErrorKind Kind { get; } = kind;
}