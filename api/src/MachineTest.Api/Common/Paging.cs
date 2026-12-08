namespace MachineTest.Api.Common;

public sealed record PagedRequest(int Page = 1, int PageSize = 20, string Sort = "createdAt", string Direction = "desc", Guid? AfterId = null)
{
    public int SafePage => Math.Max(Page, 1);
    public int SafePageSize => Math.Clamp(PageSize, 1, 100);
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int? TotalCount, Guid? NextCursor);
