namespace PlantMobile.Models;

public sealed record FumigationReportVm
{
    public string Title { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public DateTime From { get; init; }
    public DateTime To { get; init; }
    public string DateField { get; init; } = "created";
    public string? RequestNumber { get; init; }
    public string? Lot { get; init; }
    public string? Importer { get; init; }
    public string? Status { get; init; }
    public string? Port { get; init; }
    public IReadOnlyList<FumigationReportRowVm> Rows { get; init; } = Array.Empty<FumigationReportRowVm>();
    public decimal TotalKg { get; init; }
    public decimal DoneKg { get; init; }
    public decimal RemainingKg { get; init; }
    public string? Error { get; init; }
}

public sealed class FumigationReportRowVm
{
    public string RequestNumber { get; init; } = string.Empty;
    public string LotNumber { get; init; } = string.Empty;
    public string LastStatus { get; init; } = string.Empty;
    public DateTime? LastStatusAt { get; init; }
    public string WorkflowStatus { get; init; } = string.Empty;
    public string ImporterName { get; init; } = string.Empty;
    public string ItemName { get; init; } = string.Empty;
    public string Origin { get; init; } = string.Empty;
    public string PortName { get; init; } = string.Empty;
    public decimal TotalKg { get; init; }
    public decimal DistributedKg { get; init; }
    public decimal DoneKg { get; init; }
    public decimal RemainingKg { get; init; }
    public string SupervisorName { get; init; } = string.Empty;
    public string CustomsCertificate { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
    public string Procedures { get; init; } = string.Empty;
    public string ResultNotes { get; init; } = string.Empty;
    public string QuarantineStatus { get; init; } = string.Empty;
}
