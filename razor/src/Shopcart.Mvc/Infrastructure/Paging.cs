namespace Shopcart.Mvc.Infrastructure;

public static class Paging
{
    /// <summary>Marks a gap in <see cref="PageItems"/>.</summary>
    public const int Ellipsis = 0;

    /// <summary>
    /// Page buttons to render. Up to 5 pages: all of them. More than 5: the first and last page, the current page
    /// with one neighbour on each side, and an ellipsis for the gaps. A gap of a single page shows that page instead.
    ///   (1, 10) -> 1 2 3 4 … 10;  (6, 10) -> 1 … 5 6 7 … 10;  (9, 10) -> 1 … 7 8 9 10
    /// </summary>
    public static List<int> PageItems(int current, int totalPages)
    {
        if (totalPages <= 0) return [];
        if (totalPages <= 5) return Enumerable.Range(1, totalPages).ToList();

        int page = Math.Clamp(current, 1, totalPages);
        // Near an edge, show the first or last four pages so the row keeps a steady width.
        int start = page <= 3 ? 2 : page >= totalPages - 2 ? totalPages - 3 : page - 1;
        int end = page <= 3 ? 4 : page >= totalPages - 2 ? totalPages - 1 : page + 1;

        List<int> items = [1];
        if (start == 3) items.Add(2);
        else if (start > 3) items.Add(Ellipsis);
        for (int number = start; number <= end; number++) items.Add(number);
        if (end == totalPages - 2) items.Add(totalPages - 1);
        else if (end < totalPages - 2) items.Add(Ellipsis);
        items.Add(totalPages);
        return items;
    }

    public static int TotalPages(int total, int pageSize) => pageSize > 0 ? (int)Math.Ceiling(total / (double)pageSize) : 0;
}
