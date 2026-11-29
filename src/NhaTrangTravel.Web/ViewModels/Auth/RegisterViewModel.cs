using System.ComponentModel.DataAnnotations;
using System.Text;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Web.ViewModels.Auth;

/// <summary>
/// Input model for user registration. Intentionally omits Role, IsActive, and Id
/// to prevent overposting / mass assignment attacks.
/// </summary>
public class RegisterViewModel : IValidatableObject
{
    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập.")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "Tên đăng nhập phải từ 3 đến 50 ký tự.")]
    [RegularExpression(
        @"^[a-zA-Z0-9_.]+$",
        ErrorMessage = "Tên đăng nhập chỉ được chứa chữ cái không dấu, chữ số, dấu gạch dưới (_) và dấu chấm (.).")]
    [Display(Name = "Tên đăng nhập")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ email.")]
    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
    [StringLength(100, ErrorMessage = "Địa chỉ email không được vượt quá 100 ký tự.")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [MaxLength(100, ErrorMessage = "Họ và tên không được vượt quá 100 ký tự.")]
    [Display(Name = "Họ và tên")]
    public string? FullName { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [StringLength(64, MinimumLength = 6, ErrorMessage = "Mật khẩu phải từ 6 đến 64 ký tự.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mật khẩu")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu.")]
    [Compare(nameof(Password), ErrorMessage = "Mật khẩu xác nhận không khớp.")]
    [DataType(DataType.Password)]
    [Display(Name = "Xác nhận mật khẩu")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(Password) &&
            Encoding.UTF8.GetByteCount(Password) > BcryptPasswordHashService.MaxPasswordUtf8Bytes)
        {
            yield return new ValidationResult(
                $"Mật khẩu không được vượt quá {BcryptPasswordHashService.MaxPasswordUtf8Bytes} byte UTF-8.",
                new[] { nameof(Password) });
        }
    }
}
