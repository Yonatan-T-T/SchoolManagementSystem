using Microsoft.EntityFrameworkCore;

namespace SMS.Application.Common;

/// <summary>1-based page request. Out-of-range values are clamped rather than rejected.</summary>
public record PageRequest(int Page = 1, int PageSize = PageRequest.DefaultSize)
{
    public const int DefaultSize = 50;
    public const int MaxSize = 200;

    public static readonly PageRequest First = new();
    public int SafePage => Math.Max(1, Page);
    public int SafeSize => Math.Clamp(PageSize, 1, MaxSize);
    public int Skip => (SafePage - 1) * SafeSize;
}

public record Paged<T>(List<T> Items, int Total)
{
    public Paged<TOut> Map<TOut>(Func<T, TOut> f) => new(Items.Select(f).ToList(), Total);
}

public static class PagingExtensions
{
    /// <summary>The query must already have a deterministic ORDER BY, or pages can overlap.</summary>
    public static async Task<Paged<T>> ToPagedAsync<T>(this IQueryable<T> query, PageRequest? page, CancellationToken ct)
    {
        page ??= PageRequest.First;
        int total = await query.CountAsync(ct);
        var items = await query.Skip(page.Skip).Take(page.SafeSize).ToListAsync(ct);
        return new Paged<T>(items, total);
    }
}
