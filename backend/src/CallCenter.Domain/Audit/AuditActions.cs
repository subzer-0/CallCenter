namespace CallCenter.Domain.Audit;

public static class AuditActions
{
    public const string Created = "Created";
    public const string StatusChanged = "StatusChanged";
    public const string Reopened = "Reopened";
    public const string Assigned = "Assigned";
    public const string Reassigned = "Reassigned";
    public const string Unassigned = "Unassigned";
    public const string PriorityEscalated = "PriorityEscalated";
    public const string PriorityLowered = "PriorityLowered";
    public const string InteractionAdded = "InteractionAdded";
    public const string SlaApproaching = "SlaApproaching";
    public const string SlaBreached = "SlaBreached";
    public const string AgentCreated = "AgentCreated";
    public const string AgentDeactivated = "AgentDeactivated";
    public const string AgentReactivated = "AgentReactivated";
}
