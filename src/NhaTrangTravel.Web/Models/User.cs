namespace NhaTrangTravel.Web.Models;

public class User
{
    public int Id { get; set; }

    public string Username { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Role { get; set; } = "User";

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public ICollection<Place> Places { get; set; } = new List<Place>();

    public ICollection<Article> Articles { get; set; } = new List<Article>();

    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}
