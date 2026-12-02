namespace PlantMobile.Models;

public sealed class FumigationMessagesPageVm
{
    public int FumigationId { get; init; }
    public long DistributionId { get; init; }
    public string RequestNumber { get; init; } = string.Empty;
    public string LotNumber { get; init; } = string.Empty;
    public IReadOnlyList<FumigationMessageVm> Messages { get; init; } = Array.Empty<FumigationMessageVm>();
}

public sealed class FumigationMessageVm
{
    public long Id { get; init; }
    public string Text { get; init; } = string.Empty;
    public string Sender { get; init; } = string.Empty;
    public DateTime? CreatedAt { get; init; }
    public IReadOnlyList<string> Attachments { get; init; } = Array.Empty<string>();
}

public sealed class FumigationMessageInputVm
{
    public long DistributionId { get; set; }
    public string? MessageText { get; set; }
    public IFormFile? Attachment { get; set; }
}
