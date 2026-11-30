using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Web.ViewModels.Articles;

public sealed class ArticleCreateViewModel : ArticleFormModel
{
    public IReadOnlyList<Category> Categories { get; set; } = Array.Empty<Category>();
    public IReadOnlyList<RegionLabels.RegionOption> Regions { get; set; } = RegionLabels.All;
}
