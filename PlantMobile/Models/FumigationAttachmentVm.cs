namespace PlantMobile.Models;

public sealed class FumigationAttachmentsPageVm
{
    public int FumigationId { get; init; }
    public string RequestNumber { get; init; } = string.Empty;
    public string LotNumber { get; init; } = string.Empty;
    public IReadOnlyList<FumigationAttachmentVm> Attachments { get; init; } = Array.Empty<FumigationAttachmentVm>();
}

public sealed class FumigationAttachmentVm
{
    public string Path { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string Uploader { get; init; } = string.Empty;
    public DateTime? UploadedAt { get; init; }
}
