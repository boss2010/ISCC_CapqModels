namespace PlantMobile.Models;

public sealed class FumigationReleasePrintVm
{
    public string RequestNumber { get; init; } = string.Empty;
    public string LotNumber { get; init; } = string.Empty;
    public string Item { get; init; } = string.Empty;
    public string Origin { get; init; } = string.Empty;
    public decimal TotalKg { get; init; }
    public decimal ReleasedKg { get; init; }
    public decimal RemainingKg { get; init; }
    public string Stakeholder { get; init; } = string.Empty;
    public string Certificate { get; init; } = string.Empty;
    public DateTime? ReleasedAt { get; init; }
}
