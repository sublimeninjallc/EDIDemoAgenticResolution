namespace TrueCommerce.Api.Application.DTOs;

/// <summary>
/// Generic paginated result wrapper.
/// </summary>
public sealed class PagedResult<T>
{
    public int TotalCount { get; set; }
    public int PageSize { get; set; }
    public int PageNumber { get; set; }
    public List<T> Items { get; set; } = [];
    public int TotalPages => (TotalCount + PageSize - 1) / PageSize;
    public bool HasNextPage => PageNumber < TotalPages;
    public bool HasPreviousPage => PageNumber > 1;
}
