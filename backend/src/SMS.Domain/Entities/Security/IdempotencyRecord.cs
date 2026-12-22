namespace SMS.Domain.Entities.Security;

/// <summary>
/// One use of an idempotency key. A record is written as <b>pending</b> (status 0) before the request runs, so a
/// concurrent duplicate is refused instead of executing twice, and is completed with the response once it succeeds.
/// </summary>
public class IdempotencyRecord
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Key { get; private set; } = string.Empty;
    public string Endpoint { get; private set; } = string.Empty;
    public string RequestHash { get; private set; } = string.Empty;
    public int ResponseStatusCode { get; private set; }
    public string ResponseBody { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; private set; }

    public bool IsPending => ResponseStatusCode == 0;
    public bool IsExpired(DateTime utcNow) => ExpiresAtUtc <= utcNow;

    private IdempotencyRecord() { }

    public IdempotencyRecord(
        string key,
        string endpoint,
        string requestHash,
        int responseStatusCode,
        string responseBody,
        TimeSpan lifetime)
    {
        Key = key.Trim();
        Endpoint = endpoint.Trim().ToLowerInvariant();
        RequestHash = requestHash;
        ResponseStatusCode = responseStatusCode;
        ResponseBody = responseBody;
        CreatedAtUtc = DateTime.UtcNow;
        ExpiresAtUtc = DateTime.UtcNow.Add(lifetime);
    }

    /// <summary>A reservation taken before the request runs.</summary>
    public static IdempotencyRecord Pending(string key, string endpoint, string requestHash, TimeSpan lifetime) =>
        new(key, endpoint, requestHash, 0, string.Empty, lifetime);

    public void Complete(int responseStatusCode, string responseBody)
    {
        ResponseStatusCode = responseStatusCode;
        ResponseBody = responseBody;
    }
}
