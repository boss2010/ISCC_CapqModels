namespace PlantMobile.Models;

public sealed class FumigationDistributionPageVm
{
    public int FumigationId { get; init; }
    public int WorkflowKind { get; init; }
    public string RequestNumber { get; init; } = string.Empty;
    public string LotNumber { get; init; } = string.Empty;
    public decimal TotalKg { get; init; }
    public decimal DistributedKg { get; init; }
    public decimal RemainingKg => Math.Max(0, TotalKg - DistributedKg);
    public IReadOnlyList<FumigationDistributionRowVm> Distributions { get; init; } = Array.Empty<FumigationDistributionRowVm>();
    public IReadOnlyList<FumigationLookupVm> Outlets { get; init; } = Array.Empty<FumigationLookupVm>();
    public IReadOnlyList<FumigationLookupVm> Ports { get; init; } = Array.Empty<FumigationLookupVm>();
    public IReadOnlyList<FumigationLookupVm> Supervisors { get; init; } = Array.Empty<FumigationLookupVm>();
}

public sealed class FumigationDistributionRowVm
{
    public long Id { get; init; }
    public decimal AssignedKg { get; init; }
    public string Outlet { get; init; } = string.Empty;
    public string Port { get; init; } = string.Empty;
    public string Supervisor { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
}

public sealed class FumigationLookupVm
{
    public long Id { get; init; }
    public string Name { get; init; } = string.Empty;
}

public sealed class FumigationDistributionInputVm
{
    public int FumigationId { get; set; }
    public long OutletId { get; set; }
    public int PortId { get; set; }
    public int SupervisorId { get; set; }
    public decimal AssignedQuantity { get; set; }
    public string? TreatmentLocation { get; set; }
    public string? TreatmentAddress { get; set; }
    public string? Notes { get; set; }
    public string? FacilityName { get; set; }
    public string? FacilityAddress { get; set; }
    public string? ImporterName { get; set; }
    public string? HoldReason { get; set; }
    public string? CouponNumber { get; set; }
    public string? Action { get; set; }
    public string? VesselTrip { get; set; }
    public string? CustomsCertificate { get; set; }
    public string? Item { get; set; }
    public string? Origin { get; set; }
    public string? Count { get; set; }
    public string? PoliciesCount { get; set; }
    public string? PolicyNumbers { get; set; }
    public string? InspectionNotes { get; set; }
    public IFormFile? Attachment { get; set; }
}
