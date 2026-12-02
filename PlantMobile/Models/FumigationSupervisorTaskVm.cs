namespace PlantMobile.Models;

public sealed class FumigationSupervisorTasksPageVm
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public int ActionFilter { get; init; }
    public string SearchText { get; init; } = string.Empty;
    public IReadOnlyList<FumigationSupervisorTaskVm> Tasks { get; init; } = Array.Empty<FumigationSupervisorTaskVm>();
    public IReadOnlyList<FumigationOptionVm> Countries { get; init; } = Array.Empty<FumigationOptionVm>();
    public IReadOnlyList<FumigationLookupVm> Outlets { get; init; } = Array.Empty<FumigationLookupVm>();
    public IReadOnlyList<FumigationLookupVm> Ports { get; init; } = Array.Empty<FumigationLookupVm>();
    public IReadOnlyList<FumigationLookupVm> Supervisors { get; init; } = Array.Empty<FumigationLookupVm>();
}

public sealed class FumigationSupervisorTaskVm
{
    public long DistributionId { get; init; }
    public int FumigationId { get; init; }
    public long RequestId { get; init; }
    public string RequestNumber { get; init; } = string.Empty;
    public string LotNumber { get; init; } = string.Empty;
    public decimal AssignedKg { get; init; }
    public decimal CompletedKg { get; init; }
    public decimal RemainingKg => Math.Max(0, AssignedKg - CompletedKg);
    public string Status { get; init; } = string.Empty;
    public string PortName { get; init; } = string.Empty;
    public string ImporterName { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
    public string Procedures { get; init; } = string.Empty;
    public string Vessel { get; init; } = string.Empty;
    public string Certificate { get; init; } = string.Empty;
    public short? InspectionStatus { get; init; }
    public bool CanRecord { get; init; }
}

public sealed class FumigationOptionVm
{
    public short Id { get; init; }
    public string Name { get; init; } = string.Empty;
}

public sealed class FumigationExecutionInputVm
{
    public int WorkflowKind { get; set; }
    public long DistributionId { get; set; }
    public Guid SubmissionToken { get; set; }
    public decimal QuantityKg { get; set; }
    public string? ResultText { get; set; }
    public string? ExecutionMethod { get; set; }
    public short? ExportCountryId { get; set; }
    public DateTime? ShippingDate { get; set; }
    public string? ShippingMeans { get; set; }
    public string? ExportCustomsCertificate { get; set; }
    public string? Reason { get; set; }
    public string? Procedures { get; set; }
    public IFormFile? Attachment { get; set; }
}

public sealed class FumigationInspectionInputVm
{
    public int WorkflowKind { get; set; }
    public long DistributionId { get; set; }
    public short InspectionStatus { get; set; }
    public string? RejectionReason { get; set; }
    public string? InspectionNotes { get; set; }
    public IFormFile? Attachment { get; set; }
}

public sealed class FumigationResultInputVm
{
    public int WorkflowKind { get; set; }
    public long DistributionId { get; set; }
    public short ResultStatus { get; set; }
    public string? ResultNotes { get; set; }
    public string? ReservationReason { get; set; }
    public int? PoliciesCount { get; set; }
    public decimal? ReceivedQuantity { get; set; }
    public decimal? WasteQuantity { get; set; }
    public int? TargetPortId { get; set; }
    public long? TargetOutletId { get; set; }
    public int? TargetSupervisorId { get; set; }
    public IFormFile? Attachment { get; set; }
}

public sealed class FumigationReleaseInputVm
{
    public long DistributionId { get; set; }
    public decimal ReleasedQuantity { get; set; }
    public string? StakeholderName { get; set; }
    public string? CustomsCertificateNumber { get; set; }
    public IFormFile? Attachment { get; set; }
}
