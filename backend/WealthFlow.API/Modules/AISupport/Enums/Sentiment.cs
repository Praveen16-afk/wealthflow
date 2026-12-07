namespace WealthFlow.API.Modules.AISupport.Enums;

public enum Sentiment
{
    Positive = 1,
    Neutral = 2,
    Negative = 3,
    Urgent = 4
}

public static class SentimentExtensions
{
    public static string ToDisplayString(this Sentiment sentiment) => sentiment switch
    {
        Sentiment.Positive => "Positive",
        Sentiment.Neutral => "Neutral",
        Sentiment.Negative => "Negative",
        Sentiment.Urgent => "Urgent",
        _ => sentiment.ToString()
    };
}