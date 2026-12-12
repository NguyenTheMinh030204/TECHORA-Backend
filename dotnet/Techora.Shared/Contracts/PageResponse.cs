namespace Techora.Shared.Contracts;

public class PageResponse<T>
{
    public List<T> Content { get; init; } = [];
    public int Page { get; init; }
    public int Size { get; init; }
    public long TotalElements { get; init; }
    public int TotalPages { get; init; }
    public bool HasNext { get; init; }

    public static PageResponse<T> Of(List<T> content, int page, int size, long totalElements)
    {
        var totalPages = size > 0 ? (int)Math.Ceiling(totalElements / (double)size) : 0;
        return new PageResponse<T>
        {
            Content = content,
            Page = page,
            Size = size,
            TotalElements = totalElements,
            TotalPages = totalPages,
            HasNext = page < totalPages
        };
    }
}
