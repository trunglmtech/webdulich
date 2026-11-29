namespace NhaTrangTravel.Web.ViewModels.Places;

public sealed record CategoryOption(int Id, string Name, string Slug);

public sealed record RegionOption(string Key, string Label);

public sealed record RegionCardViewModel(string Key, string Label, string Tagline, string Description, int PlaceCount);
