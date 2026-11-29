namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Lỗi nghiệp vụ hoặc xác thực đầu vào khi khách gửi bài đánh giá địa điểm.
/// </summary>
public sealed class TouristPostValidationException : Exception
{
    public TouristPostValidationException(string fieldName, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        FieldName = fieldName ?? string.Empty;
    }

    public string FieldName { get; }
}
