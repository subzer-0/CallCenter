using CallCenter.Domain.Users;

namespace CallCenter.Domain.Tickets;

public sealed class TicketInteraction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public Guid CreatedByUserId { get; set; }
    public UserAccount CreatedByUser { get; set; } = null!;
    public InteractionType Type { get; set; }
    public string Note { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public int? DurationSeconds { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}