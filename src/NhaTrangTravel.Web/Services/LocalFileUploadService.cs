using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Phiên bản tối giản cho PR #12 với đủ 4 lớp kiểm tra bảo mật ảnh tải lên
/// (dung lượng ≤ 5MB, whitelist phần mở rộng, MIME khớp đuôi, magic bytes khớp đuôi)
/// và lưu tên tệp GUID vào <c>wwwroot/uploads/places/</c>.
/// Ghi chú: PR #14 (và luồng quản trị ảnh) sẽ mở rộng thêm thao tác xóa ảnh cũ/mồ côi.
/// </summary>
public sealed class LocalFileUploadService : IFileUploadService
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024;
    private const int MagicHeaderByteCount = 12;

    private static readonly IReadOnlyDictionary<string, string> AllowedMimeByExtension =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".webp"] = "image/webp"
        };

    private static readonly byte[] PngMagic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly string _webRootPath;
    private readonly ILogger<LocalFileUploadService> _logger;

    [ActivatorUtilitiesConstructor]
    public LocalFileUploadService(IWebHostEnvironment env, ILogger<LocalFileUploadService> logger)
        : this(
            !string.IsNullOrWhiteSpace(env?.WebRootPath)
                ? env.WebRootPath
                : Path.Combine(env?.ContentRootPath ?? throw new ArgumentNullException(nameof(env)), "wwwroot"),
            logger)
    {
    }

    public LocalFileUploadService(string webRootPath, ILogger<LocalFileUploadService> logger)
    {
        if (string.IsNullOrWhiteSpace(webRootPath))
        {
            throw new ArgumentException("Đường dẫn webRootPath không được rỗng.", nameof(webRootPath));
        }

        _webRootPath = webRootPath;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<FileUploadResult> SavePlaceImageAsync(IFormFile file, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var safeLogName = SanitizeFileNameForLog(file.FileName);

        // Lớp 1: Kiểm tra dung lượng (> 0 và <= 5MB).
        if (file.Length <= 0)
        {
            _logger.LogWarning("Rejected image upload '{FileName}': empty file.", safeLogName);
            return FileUploadResult.Failure("Tệp ảnh trống, vui lòng chọn tệp khác.");
        }

        if (file.Length > MaxFileSizeBytes)
        {
            _logger.LogWarning(
                "Rejected image upload '{FileName}': size {SizeBytes} exceeds {MaxBytes} bytes.",
                safeLogName,
                file.Length,
                MaxFileSizeBytes);
            return FileUploadResult.Failure("Dung lượng ảnh không được vượt quá 5 MB.");
        }

        // Lớp 2: Kiểm tra whitelist phần mở rộng.
        var extension = Path.GetExtension(file.FileName)?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(extension) || !AllowedMimeByExtension.TryGetValue(extension, out var expectedMime))
        {
            _logger.LogWarning("Rejected image upload '{FileName}': disallowed extension.", safeLogName);
            return FileUploadResult.Failure("Chỉ chấp nhận tệp ảnh định dạng JPG, JPEG, PNG hoặc WebP.");
        }

        // Lớp 3: Kiểm tra MIME ContentType khớp chính xác với phần mở rộng.
        var contentType = file.ContentType?.Trim();
        if (!string.Equals(contentType, expectedMime, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "Rejected image upload '{FileName}': MIME '{ContentType}' does not match expected '{ExpectedMime}'.",
                safeLogName,
                contentType ?? string.Empty,
                expectedMime);
            return FileUploadResult.Failure("Loại tệp (MIME) không khớp với định dạng ảnh cho phép.");
        }

        // Lớp 4: Kiểm tra magic bytes đầu tệp khớp đúng định dạng của phần mở rộng.
        await using var sourceStream = file.OpenReadStream();
        var header = new byte[MagicHeaderByteCount];
        var bytesRead = await ReadHeaderBytesAsync(sourceStream, header, ct);
        if (!MatchesMagicBytes(extension, header, bytesRead))
        {
            _logger.LogWarning(
                "Rejected image upload '{FileName}': magic bytes do not match extension '{Extension}'.",
                safeLogName,
                extension);
            return FileUploadResult.Failure("Nội dung tệp không phải ảnh hợp lệ hoặc không khớp với phần mở rộng.");
        }

        // Lớp 5: Bỏ hoàn toàn tên gốc, sinh tên GUID an toàn và kiểm tra đường dẫn đích chống path traversal.
        var uploadsRoot = Path.GetFullPath(Path.Combine(_webRootPath, "uploads", "places"));
        Directory.CreateDirectory(uploadsRoot);

        var fileName = Path.GetFileName($"{Guid.NewGuid():N}{extension}");
        var destinationPath = Path.GetFullPath(Path.Combine(uploadsRoot, fileName));
        var normalizedRoot = uploadsRoot.EndsWith(Path.DirectorySeparatorChar)
            ? uploadsRoot
            : uploadsRoot + Path.DirectorySeparatorChar;

        if (!destinationPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Rejected image upload '{FileName}': resolved path escaped upload root.", safeLogName);
            return FileUploadResult.Failure("Đường dẫn lưu ảnh không hợp lệ.");
        }

        try
        {
            await using (var targetStream = new FileStream(
                destinationPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true))
            {
                await targetStream.WriteAsync(header.AsMemory(0, bytesRead), ct);
                await sourceStream.CopyToAsync(targetStream, ct);
            }
        }
        catch
        {
            // Tự dọn tệp ghi dở nếu xảy ra IOException hoặc bị hủy giữa chừng.
            TryDeletePhysicalFile(destinationPath);
            throw;
        }

        return FileUploadResult.Success($"/uploads/places/{fileName}");
    }

    public bool TryDeleteUploadedFile(string? relativeUrl)
    {
        if (string.IsNullOrWhiteSpace(relativeUrl))
        {
            return false;
        }

        var trimmed = relativeUrl.Trim();

        // Chỉ cho phép xóa tệp thuộc /uploads/places/ — tuyệt đối bỏ qua /uploads/seed/ hoặc đường dẫn ngoài.
        const string allowedPrefix = "/uploads/places/";
        if (!trimmed.StartsWith(allowedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var fileNamePart = trimmed[allowedPrefix.Length..];
        if (string.IsNullOrWhiteSpace(fileNamePart)
            || fileNamePart.Contains('/')
            || fileNamePart.Contains('\\')
            || fileNamePart.Contains("..", StringComparison.Ordinal)
            || !string.Equals(fileNamePart, Path.GetFileName(fileNamePart), StringComparison.Ordinal))
        {
            _logger.LogWarning("Rejected cleanup for unsafe relative image path '{Path}'.", SanitizeFileNameForLog(trimmed));
            return false;
        }

        var uploadsRoot = Path.GetFullPath(Path.Combine(_webRootPath, "uploads", "places"));
        var normalizedRoot = uploadsRoot.EndsWith(Path.DirectorySeparatorChar)
            ? uploadsRoot
            : uploadsRoot + Path.DirectorySeparatorChar;
        var candidatePath = Path.GetFullPath(Path.Combine(uploadsRoot, fileNamePart));

        if (!candidatePath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Rejected cleanup: resolved path escaped uploads/places root.");
            return false;
        }

        return TryDeletePhysicalFile(candidatePath);
    }

    private bool TryDeletePhysicalFile(string fullPath)
    {
        try
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
                return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not delete uploaded image file at '{FileName}'.", SanitizeFileNameForLog(fullPath));
        }

        return false;
    }

    private static async Task<int> ReadHeaderBytesAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(totalRead, buffer.Length - totalRead), ct);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
        }

        return totalRead;
    }

    private static bool MatchesMagicBytes(string extension, byte[] header, int bytesRead)
    {
        return extension switch
        {
            ".jpg" or ".jpeg" => bytesRead >= 3
                && header[0] == 0xFF
                && header[1] == 0xD8
                && header[2] == 0xFF,

            ".png" => bytesRead >= PngMagic.Length
                && header.AsSpan(0, PngMagic.Length).SequenceEqual(PngMagic),

            ".webp" => bytesRead >= 12
                && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 // RIFF
                && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50, // WEBP

            _ => false
        };
    }

    private static string SanitizeFileNameForLog(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return "(empty)";
        }

        var leaf = Path.GetFileName(rawName)
            .Replace("\r", string.Empty)
            .Replace("\n", string.Empty);

        return leaf.Length > 64 ? leaf[..64] : leaf;
    }
}
