namespace HRManagement.Application.Common;

/// <summary>
/// Page inputs arrive from query strings, so they are clamped rather than trusted: a page size of
/// 100000 would otherwise let an unauthenticated-sized request pull the whole table.
/// </summary>
public record PageRequest(int Page = 1, int PageSize = 20)
{
    public const int MaxPageSize = 100;

    public int SafePage => Page < 1 ? 1 : Page;
    public int SafePageSize => PageSize switch
    {
        < 1 => 20,
        > MaxPageSize => MaxPageSize,
        _ => PageSize
    };

    public int Skip => (SafePage - 1) * SafePageSize;
}
