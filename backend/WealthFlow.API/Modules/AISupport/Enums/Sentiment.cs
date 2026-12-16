namespace WealthFlow.API.Modules.AISupport.Enums;

public enum Sentiment
{
    Unavailable = 0,
    Positive = 1,
    Neutral = 2,
    Negative = 3,
    Urgent = 4,
    Mixed = 5
}

public static class SentimentExtensions
{
    public static string ToDisplayString(this Sentiment sentiment) => sentiment switch
    {
        Sentiment.Unavailable => "Unavailable",
        Sentiment.Positive => "Positive",
        Sentiment.Neutral => "Neutral",
        Sentiment.Negative => "Negative",
        Sentiment.Urgent => "Urgent",
        _ => sentiment.ToString()
    };
}
