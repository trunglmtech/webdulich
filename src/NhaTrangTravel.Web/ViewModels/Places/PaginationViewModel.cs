namespace NhaTrangTravel.Web.ViewModels.Places;

public sealed class PaginationViewModel
{
    public int Page { get; init; } = 1;

    public int TotalPages { get; init; }

    public bool HasPrevious { get; init; }

    public bool HasNext { get; init; }

    public string? Keyword { get; init; }

    public int? CategoryId { get; init; }

    public string? Region { get; init; }

    public string ControllerName { get; init; } = "Places";

    public string ActionName { get; init; } = "Index";
}
