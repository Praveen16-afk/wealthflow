using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Modules.AISupport.DTOs;

public record TicketDto(
    Guid Id,
    string Subject,
    string? Description,
    TicketCategory Category,
    string CategoryDisplay,
    TicketPriority Priority,
    string PriorityDisplay,
    Sentiment Sentiment,
    string SentimentDisplay,
    TicketStatus Status,
    string StatusDisplay,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    DateTime? ResolvedAt,
    IReadOnlyList<TicketMessageDto> Messages,
    AISummaryDto? AISummary
);

public record TicketListDto(
    Guid Id,
    string Subject,
    TicketCategory Category,
    string CategoryDisplay,
    TicketPriority Priority,
    string PriorityDisplay,
    Sentiment Sentiment,
    string SentimentDisplay,
    TicketStatus Status,
    string StatusDisplay,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

public record CreateTicketRequest(
    string Subject,
    string? Description,
    TicketCategory Category
);

public record UpdateTicketStatusRequest(
    TicketStatus Status
);

public record AddMessageRequest(
    string Content
);

public record TicketMessageDto(
    Guid Id,
    Guid SenderUserId,
    string SenderEmail,
    string Content,
    bool IsAIDraft,
    DateTime SentAt
);

public record AISummaryDto(
    Guid Id,
    string Summary,
    string SentimentLabel,
    string? SentimentExplanation,
    string? SuggestedResponse,
    DateTime GeneratedAt,
    IReadOnlyList<NextBestActionDto> NextBestActions,
    bool IsLocal = false,
    bool IsOutdated = false
);

public record NextBestActionDto(
    Guid Id,
    int SortOrder,
    string Action,
    string? Reason,
    string Priority,
    string Code,
    string Policy,
    string Source
);

public record SentimentAnalysisDto(
    Sentiment Sentiment,
    string SentimentDisplay,
    string Explanation
);
