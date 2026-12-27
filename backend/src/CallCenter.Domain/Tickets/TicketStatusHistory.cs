namespace CallCenter.Domain.Tickets;

public sealed class TicketStatusHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public TicketStatus? OldStatus { get; set; }
    public TicketStatus NewStatus { get; set; }
    public Guid? ChangedByUserId { get; set; }
    public string ChangedByRole { get; set; } = string.Empty;
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
}