namespace LouisAgent.SiteNow.Reading.Notion;

/// <summary>A Notion query exhausted the bounded retries and supplied a time to retry.</summary>
public sealed class NotionLimitedException(DateTimeOffset retryAt)
    : Exception("Notion throttled the Tasks data source query.")
{
    public DateTimeOffset RetryAt { get; } = retryAt;
}
