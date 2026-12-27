using CallCenter.Domain.Users;

namespace CallCenter.Domain.Tickets;

public sealed class Ticket
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public UserAccount Customer { get; set; } = null!;
    public Guid? AssignedAgentId { get; set; }
    public UserAccount? AssignedAgent { get; set; }
    public string CustomerReference { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public IssueCategory Category { get; set; }
    public Priority Priority { get; set; }
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime SlaDueAtUtc { get; set; }
    public bool IsOverdue { get; set; }
    public bool IsSlaApproaching { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public ICollection<TicketInteraction> Interactions { get; set; } = new List<TicketInteraction>();
    public ICollection<TicketStatusHistory> StatusHistory { get; set; } = new List<TicketStatusHistory>();
}