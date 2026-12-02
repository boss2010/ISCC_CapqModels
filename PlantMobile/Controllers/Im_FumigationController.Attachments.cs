using Microsoft.AspNetCore.Http;

namespace PlantMobile.Controllers;

public sealed partial class Im_FumigationController
{
    private const long MaxFumigationAttachmentBytes = 2 * 1024 * 1024;
    private static readonly HashSet<string> AllowedFumigationExtensions = new(StringComparer.OrdinalIgnoreCase)
    { ".pdf", ".jpg", ".jpeg", ".png", ".doc", ".docx", ".xls", ".xlsx" };

    private async Task<string?> SaveFumigationAttachmentAsync(IFormFile? file, string kind, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return null;
        if (file.Length > MaxFumigationAttachmentBytes) throw new InvalidOperationException("حجم المرفق لا يجب أن يزيد عن 2 ميجابايت.");
        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedFumigationExtensions.Contains(extension))
            throw new InvalidOperationException("نوع المرفق غير مسموح. الملفات المسموحة: PDF أو صور أو Word أو Excel.");

        var root = _environment.WebRootPath;
        if (string.IsNullOrWhiteSpace(root)) root = Path.Combine(_environment.ContentRootPath, "wwwroot");
        var folder = Path.Combine(root, "Upload", "Fumigation");
        Directory.CreateDirectory(folder);
        var safeKind = string.Concat((kind ?? "attachment").Where(char.IsLetterOrDigit));
        var fileName = $"{safeKind}_{DateTime.UtcNow:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        await using var stream = new FileStream(Path.Combine(folder, fileName), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await file.CopyToAsync(stream, ct);
        return $"Upload/Fumigation/{fileName}";
    }
}
