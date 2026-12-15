using Microsoft.AspNetCore.Mvc;
using SMS.Application.Common;

namespace SMS.API.Common;

public static class PagedResponse
{
    /// <summary>Returns the page as a plain JSON array and the full match count in X-Total-Count.</summary>
    public static ActionResult<List<T>> OkPaged<T>(this ControllerBase c, Paged<T> result)
    {
        c.Response.Headers["X-Total-Count"] = result.Total.ToString();
        c.Response.Headers["Access-Control-Expose-Headers"] = "X-Total-Count";
        return c.Ok(result.Items);
    }
}
