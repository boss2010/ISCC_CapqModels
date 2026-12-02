namespace PlantMobile.Models;

public sealed class FumigationWorkflowPageVm
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public int ActionFilter { get; init; }
    public string SearchText { get; init; } = string.Empty;
    public IReadOnlyList<FumigationWorkflowRowVm> Rows { get; init; } = Array.Empty<FumigationWorkflowRowVm>();
}

public sealed class FumigationWorkflowRowVm
{
    public long RequestId { get; init; }
    public string RequestNumber { get; init; } = string.Empty;
    public string Lots { get; init; } = string.Empty;
    public decimal WeightKg { get; init; }
    public decimal DistributedKg { get; init; }
    public string Status { get; init; } = string.Empty;
    public string PortName { get; init; } = string.Empty;
    public DateTime? CreatedAt { get; init; }
    public IReadOnlyList<int> FumigationIds { get; init; } = Array.Empty<int>();
    public IReadOnlyList<FumigationLotLinkVm> WorkflowLots { get; init; } = Array.Empty<FumigationLotLinkVm>();
}

public sealed class FumigationLotLinkVm
{
    public int FumigationId { get; init; }
    public string LotNumber { get; init; } = string.Empty;
}

public sealed class FumigationCreatePageVm
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public int ActionFilter { get; init; }
    public string SearchText { get; init; } = string.Empty;
    public IReadOnlyList<FumigationCreateCandidateVm> Candidates { get; init; } = Array.Empty<FumigationCreateCandidateVm>();
}

public sealed class FumigationCreateCandidateVm
{
    public long RequestId { get; init; }
    public long? LotCategoryId { get; init; }
    public long? LotResultId { get; init; }
    public string LotResultIds { get; init; } = string.Empty;
    public string RequestNumber { get; init; } = string.Empty;
    public string Lots { get; init; } = string.Empty;
    public string ItemName { get; init; } = string.Empty;
    public string OriginName { get; init; } = string.Empty;
    public decimal Weight { get; init; }
    public string WeightUnit { get; init; } = "كجم";
    public int? CustomsMessageId { get; init; }
    public long? CommitteeId { get; init; }
    public int? PortId { get; init; }
    public string PortName { get; init; } = string.Empty;
    public long? SourceDistributionResultId { get; init; }
    public short? SourceResultStatus { get; init; }
    public int? SourceSupervisorUserId { get; init; }
}

public sealed class FumigationCreateInputVm
{
    public long RequestId { get; set; }
    public long? LotCategoryId { get; set; }
    public long? LotResultId { get; set; }
    public string? LotResultIds { get; set; }
    public int? CustomsMessageId { get; set; }
    public long? CommitteeId { get; set; }
    public decimal Weight { get; set; }
    public int? PortId { get; set; }
    public long? SourceDistributionResultId { get; set; }
    public short? SourceResultStatus { get; set; }
    public int? SourceSupervisorUserId { get; set; }
    public string? HoldReason { get; set; }
    public string? Action { get; set; }
    public string? Notes { get; set; }
    public IFormFile? Attachment { get; set; }
}
