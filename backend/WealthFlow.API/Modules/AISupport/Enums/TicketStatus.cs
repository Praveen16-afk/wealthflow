namespace WealthFlow.API.Modules.AISupport.Enums;

public enum TicketStatus
{
    Open = 1,
    InProgress = 2,
    Closed = 4
}

public static class TicketStatusExtensions
{
    public static string ToDisplayString(this TicketStatus status) => status switch
    {
        TicketStatus.Open => "Open",
        TicketStatus.InProgress => "In Progress",
        TicketStatus.Closed => "Closed",
        _ => status.ToString()
    };
}
