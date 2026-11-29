namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Thrown when registration attempts to reuse an existing username or email address.
/// </summary>
public class DuplicateAccountException : Exception
{
    public string FieldName { get; }

    public DuplicateAccountException(string fieldName, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        FieldName = fieldName;
    }
}
