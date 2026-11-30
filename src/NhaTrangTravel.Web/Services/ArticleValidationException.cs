namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Lỗi nghiệp vụ hoặc xác thực đầu vào khi khách gửi bài viết cộng đồng.
/// </summary>
public sealed class ArticleValidationException : Exception
{
    public ArticleValidationException(string fieldName, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        FieldName = fieldName ?? string.Empty;
    }

    public string FieldName { get; }
}
