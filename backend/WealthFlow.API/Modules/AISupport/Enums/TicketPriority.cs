namespace WealthFlow.API.Modules.AISupport.Enums;

public enum TicketPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public static class TicketPriorityExtensions
{
    public static string ToDisplayString(this TicketPriority priority) => priority switch
    {
        TicketPriority.Low => "Low",
        TicketPriority.Medium => "Medium",
        TicketPriority.High => "High",
        TicketPriority.Critical => "Critical",
        _ => priority.ToString()
    };
}