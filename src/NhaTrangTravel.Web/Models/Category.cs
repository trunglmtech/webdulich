namespace NhaTrangTravel.Web.Models;

public class Category
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int DisplayOrder { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public ICollection<Place> Places { get; set; } = new List<Place>();

    public ICollection<Article> Articles { get; set; } = new List<Article>();
}
