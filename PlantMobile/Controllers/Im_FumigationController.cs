using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PlantMobile.Models;

namespace PlantMobile.Controllers;

/// <summary>
/// Mobile entry points for the five import follow-up workflows.  The database
/// procedures are shared with the legacy web application; no workflow data is
/// duplicated in PlantMobile.
/// </summary>
[Route("Im_CheckRequests/Im_Fumigation")]
public sealed partial class Im_FumigationController : Controller
{
    private readonly string _connectionString;
    private readonly ILogger<Im_FumigationController> _logger;
    private readonly IWebHostEnvironment _environment;

    public Im_FumigationController(IConfiguration configuration, ILogger<Im_FumigationController> logger, IWebHostEnvironment environment)
    {
        _connectionString = configuration.GetConnectionString("DBConnection")
            ?? throw new InvalidOperationException("DBConnection is not configured.");
        _logger = logger;
        _environment = environment;
    }

    [HttpGet("")]
    [HttpGet("Index")]
    public Task<IActionResult> Index(string? searchText, CancellationToken ct) =>
        ListAsync(-1, "طلبات التطهير", "طلبات التطهير الأصلية حسب المستخدم والمنفذ الحالي.", searchText, ct);

    [HttpGet("HoldCommitteeRequests")]
    public Task<IActionResult> HoldCommitteeRequests(string? searchText, CancellationToken ct) =>
        ListAsync(2, "طلبات تحت التحفظ", "طلبات اللوطات التي حُولت إلى التحفظ فقط.", searchText, ct);

    [HttpGet("DestructionCommitteeRequests")]
    public Task<IActionResult> DestructionCommitteeRequests(string? searchText, CancellationToken ct) =>
        ListAsync(3, "طلبات الإعدام", "طلبات اللوطات التي حُولت إلى الإعدام فقط.", searchText, ct);

    [HttpGet("ReexportCommitteeRequests")]
    public Task<IActionResult> ReexportCommitteeRequests(string? searchText, CancellationToken ct) =>
        ListAsync(10, "طلبات إعادة التصدير", "طلبات اللوطات التي حُولت إلى إعادة التصدير فقط.", searchText, ct);

    [HttpGet("ReleaseCommitteeRequests")]
    public Task<IActionResult> ReleaseCommitteeRequests(string? searchText, CancellationToken ct) =>
        ListAsync(4, "طلبات الصرف", "طلبات اللوطات التي حُولت إلى الصرف فقط.", searchText, ct);

    [HttpGet("CreateRequest")]
    public Task<IActionResult> CreateRequest(string? searchText, CancellationToken ct) =>
        CreatePageAsync(-1, "إنشاء طلب تطهير", "اللوطات التي نتيجتها معالجة بالتطهير.", searchText, ct);

    [HttpGet("CreateHoldCommitteeRequests")]
    public Task<IActionResult> CreateHoldCommitteeRequests(string? searchText, CancellationToken ct) =>
        CreatePageAsync(2, "إنشاء طلب تحت التحفظ", "اللوطات التي نتيجتها نقل وتخزين تحت التحفظ.", searchText, ct);

    [HttpGet("CreateDestructionCommitteeRequests")]
    public Task<IActionResult> CreateDestructionCommitteeRequests(string? searchText, CancellationToken ct) =>
        CreatePageAsync(3, "إنشاء طلب إعدام", "اللوطات التي نتيجتها إعدام.", searchText, ct);

    [HttpGet("CreateReexportRequests")]
    public Task<IActionResult> CreateReexportRequests(string? searchText, CancellationToken ct) =>
        CreatePageAsync(10, "إنشاء طلب إعادة تصدير", "اللوطات التي نتيجتها إعادة تصدير.", searchText, ct);

    [HttpGet("CreateReleaseCommitteeRequests")]
    public Task<IActionResult> CreateReleaseCommitteeRequests(string? searchText, CancellationToken ct) =>
        CreatePageAsync(4, "إنشاء طلب صرف", "اللوطات التي نتيجتها انتظار الصرف.", searchText, ct);

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(FumigationCreateInputVm input, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index", "Login");
        if (input.RequestId <= 0 || input.Weight <= 0)
        {
            TempData["WorkflowError"] = "بيانات الطلب أو الكمية غير صحيحة.";
            return RedirectToCreate(input.SourceResultStatus);
        }

        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(ct);
            await using var command = new SqlCommand("dbo.Save_Im_Fumigation_Request", connection)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 90
            };
            Add(command, "@Request_Id", SqlDbType.BigInt, input.RequestId);
            Add(command, "@Lot_Category_ID", SqlDbType.BigInt, input.LotCategoryId);
            Add(command, "@Lot_Result_ID", SqlDbType.BigInt, input.LotResultId);
            Add(command, "@Lot_Result_IDs", SqlDbType.NVarChar, input.LotResultIds, 4000);
            Add(command, "@Customs_Message_Id", SqlDbType.Int, input.CustomsMessageId);
            Add(command, "@Committee_Id", SqlDbType.BigInt, input.CommitteeId);
            Add(command, "@Weight", SqlDbType.Decimal, input.Weight);
            Add(command, "@Port_Id", SqlDbType.Int, input.PortId);
            Add(command, "@Source_Distribution_Result_ID", SqlDbType.BigInt, input.SourceDistributionResultId);
            Add(command, "@Source_ResultStatus", SqlDbType.SmallInt, input.SourceResultStatus);
            Add(command, "@Source_Supervisor_User_ID", SqlDbType.Int, input.SourceSupervisorUserId);
            Add(command, "@UserId", SqlDbType.Int, userId);
            Add(command, "@InspectionRequestHoldReason", SqlDbType.NVarChar, input.HoldReason, 1000);
            Add(command, "@InspectionRequestAction", SqlDbType.NVarChar, input.Action, 1000);
            Add(command, "@Notes", SqlDbType.NVarChar, input.Notes, 1000);
            Add(command, "@Attachments", SqlDbType.NVarChar, await SaveFumigationAttachmentAsync(input.Attachment, "create", ct), 1000);
            await command.ExecuteNonQueryAsync(ct);
            TempData["WorkflowSuccess"] = "تم إنشاء الطلب بنجاح.";
        }
        catch (SqlException ex)
        {
            _logger.LogWarning(ex, "Unable to create mobile fumigation request {RequestId}", input.RequestId);
            TempData["WorkflowError"] = ex.Message;
        }
        return RedirectToCreate(input.SourceResultStatus);
    }

    private IActionResult RedirectToCreate(short? status) => status switch
    {
        2 => RedirectToAction(nameof(CreateHoldCommitteeRequests)),
        3 => RedirectToAction(nameof(CreateDestructionCommitteeRequests)),
        4 => RedirectToAction(nameof(CreateReleaseCommitteeRequests)),
        10 => RedirectToAction(nameof(CreateReexportRequests)),
        _ => RedirectToAction(nameof(CreateRequest))
    };

    private async Task<IActionResult> CreatePageAsync(int actionFilter, string title, string description, string? searchText, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index", "Login");
        try
        {
            var outletId = await ReadOutletIdAsync(userId, ct).ConfigureAwait(false);
            var candidates = await ReadCandidatesAsync(userId, outletId, actionFilter, searchText, ct).ConfigureAwait(false);
            return View("Create", new FumigationCreatePageVm { Title = title, Description = description, ActionFilter = actionFilter, SearchText = searchText?.Trim() ?? string.Empty, Candidates = candidates });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to load mobile fumigation candidates {ActionFilter}", actionFilter);
            TempData["WorkflowError"] = "تعذر تحميل الطلبات المؤهلة.";
            return View("Create", new FumigationCreatePageVm { Title = title, Description = description, ActionFilter = actionFilter, SearchText = searchText?.Trim() ?? string.Empty });
        }
    }

    private async Task<IActionResult> ListAsync(int actionFilter, string title, string description, string? searchText, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index", "Login");

        try
        {
            var outletId = await ReadOutletIdAsync(userId, ct).ConfigureAwait(false);
            var source = await ReadRowsAsync(userId, outletId, actionFilter, searchText, ct).ConfigureAwait(false);

            // A request may have several lots.  The key intentionally includes
            // the source workflow so lots routed to a different cycle never mix.
            var rows = source
                .GroupBy(x => new { x.RequestId, x.SourceResultStatus, x.SourceDistributionResultId })
                .OrderByDescending(x => x.Max(y => y.CreatedAt))
                .Select(x => new FumigationWorkflowRowVm
                {
                    RequestId = x.Key.RequestId,
                    RequestNumber = x.First().RequestNumber,
                    Lots = string.Join(" - ", x.Select(y => y.LotNumber).Where(y => !string.IsNullOrWhiteSpace(y)).Distinct()),
                    WeightKg = x.Sum(y => y.WeightKg),
                    DistributedKg = x.Sum(y => y.DistributedKg),
                    Status = string.Join(" - ", x.Select(y => y.Status).Where(y => !string.IsNullOrWhiteSpace(y)).Distinct()),
                    PortName = string.Join(" - ", x.Select(y => y.PortName).Where(y => !string.IsNullOrWhiteSpace(y)).Distinct()),
                    CreatedAt = x.Max(y => y.CreatedAt),
                    FumigationIds = x.Select(y => y.FumigationId).Distinct().ToArray(),
                    WorkflowLots = x.Select(y => new FumigationLotLinkVm { FumigationId = y.FumigationId, LotNumber = y.LotNumber }).ToArray()
                })
                .ToArray();

            return View("Index", new FumigationWorkflowPageVm
            {
                Title = title,
                Description = description,
                ActionFilter = actionFilter,
                SearchText = searchText?.Trim() ?? string.Empty,
                Rows = rows
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to load mobile fumigation workflow {ActionFilter}; TraceId={TraceId}", actionFilter, HttpContext.TraceIdentifier);
            return View("Index", new FumigationWorkflowPageVm
            {
                Title = title,
                Description = description,
                ActionFilter = actionFilter,
                SearchText = searchText?.Trim() ?? string.Empty
            });
        }
    }

    private async Task<long> ReadOutletIdAsync(short userId, CancellationToken ct)
    {
        const string sql = """
            SELECT COALESCE(o.ID, 0)
            FROM dbPrivilage.dbo.PR_User u
            LEFT JOIN dbo.Outlet o ON o.ID_HR = u.Outlet_ID
            WHERE u.Id = @UserId;
            """;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@UserId", SqlDbType.SmallInt).Value = userId;
        var value = await command.ExecuteScalarAsync(ct);
        return value is null or DBNull ? 0 : Convert.ToInt64(value);
    }

    private async Task<List<FumigationSourceRow>> ReadRowsAsync(short userId, long outletId, int actionFilter, string? searchText, CancellationToken ct)
    {
        var rows = new List<FumigationSourceRow>();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand("dbo.Get_Im_Fumigation_List", connection)
        {
            CommandType = CommandType.StoredProcedure,
            CommandTimeout = 60
        };
        command.Parameters.Add("@UserId", SqlDbType.SmallInt).Value = userId;
        command.Parameters.Add("@OutletId", SqlDbType.BigInt).Value = outletId;
        command.Parameters.Add("@CurrentPage", SqlDbType.Int).Value = 1;
        command.Parameters.Add("@pageSize", SqlDbType.Int).Value = 500;
        command.Parameters.Add("@SearchText", SqlDbType.NVarChar, 100).Value = searchText?.Trim() ?? string.Empty;
        command.Parameters.Add("@ActionFilter", SqlDbType.SmallInt).Value = actionFilter;

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            rows.Add(new FumigationSourceRow(
                Int(reader, "ID"), Long(reader, "Request_Id"), Text(reader, "CheckRequest_Number"), Text(reader, "Lot_Number"),
                ToKg(Decimal(reader, "Weight"), Text(reader, "WeightUnit")), Decimal(reader, "DistributedQuantity"),
                Text(reader, "LastResultStatusName", Text(reader, "WorkflowStatusName")), Text(reader, "PortName"),
                Date(reader, "User_Creation_Date"), NullableShort(reader, "Source_ResultStatus"), NullableLong(reader, "Source_Distribution_Result_ID")));
        }
        return rows;
    }

    private async Task<IReadOnlyList<FumigationCreateCandidateVm>> ReadCandidatesAsync(short userId, long outletId, int actionFilter, string? searchText, CancellationToken ct)
    {
        var rows = new List<FumigationCreateCandidateVm>();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand("dbo.Get_Im_Fumigation_CreateCandidates", connection)
        {
            CommandType = CommandType.StoredProcedure,
            CommandTimeout = 90
        };
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        command.Parameters.Add("@OutletId", SqlDbType.BigInt).Value = outletId;
        command.Parameters.Add("@SearchText", SqlDbType.NVarChar, 100).Value = searchText?.Trim() ?? string.Empty;
        command.Parameters.Add("@ActionFilter", SqlDbType.SmallInt).Value = actionFilter;
        command.Parameters.Add("@CurrentPage", SqlDbType.Int).Value = 1;
        command.Parameters.Add("@pageSize", SqlDbType.Int).Value = 100;

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var lotDetails = Text(reader, "LotDetails");
            var lotResultIds = string.Join(",", lotDetails.Split("||", StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Split('~')).Where(x => x.Length > 1 && long.TryParse(x[1], out _)).Select(x => x[1]).Distinct());
            rows.Add(new FumigationCreateCandidateVm
            {
                RequestId = Long(reader, "Request_Id"),
                LotCategoryId = NullableLong(reader, "Lot_Category_ID"),
                LotResultId = NullableLong(reader, "Lot_Result_ID"),
                LotResultIds = lotResultIds,
                RequestNumber = Text(reader, "CheckRequest_Number"),
                Lots = Text(reader, "Lot_Number"),
                ItemName = Text(reader, "ItemName"),
                OriginName = Text(reader, "OriginName"),
                Weight = Decimal(reader, "SuggestedWeight"),
                WeightUnit = Text(reader, "SuggestedWeightUnit", "كجم"),
                CustomsMessageId = NullableInt(reader, "Customs_Message_Id"),
                CommitteeId = NullableLong(reader, "Committee_Id"),
                PortId = NullableInt(reader, "Port_Id"),
                PortName = Text(reader, "PortName"),
                SourceDistributionResultId = NullableLong(reader, "Source_Distribution_Result_ID"),
                SourceResultStatus = NullableShort(reader, "Source_ResultStatus"),
                SourceSupervisorUserId = NullableInt(reader, "Source_Supervisor_User_ID")
            });
        }
        return rows;
    }

    private bool TryReadUser(out short userId)
    {
        userId = 0;
        return HttpContext.Session.GetString("UserSession") == "Authenticated"
            && short.TryParse(HttpContext.Session.GetString("UserId"), out userId);
    }

    private static string Text(SqlDataReader reader, string name, string fallback = "") => reader[name] is DBNull ? fallback : Convert.ToString(reader[name]) ?? fallback;
    private static int Int(SqlDataReader reader, string name) => reader[name] is DBNull ? 0 : Convert.ToInt32(reader[name]);
    private static long Long(SqlDataReader reader, string name) => reader[name] is DBNull ? 0 : Convert.ToInt64(reader[name]);
    private static int? NullableInt(SqlDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToInt32(reader[name]);
    private static long? NullableLong(SqlDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToInt64(reader[name]);
    private static short? NullableShort(SqlDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToInt16(reader[name]);
    private static decimal Decimal(SqlDataReader reader, string name) => reader[name] is DBNull ? 0 : Convert.ToDecimal(reader[name]);
    private static DateTime? Date(SqlDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToDateTime(reader[name]);
    private static decimal ToKg(decimal value, string unit) => unit.Contains("طن") ? value * 1000m : unit.Contains("جرام") ? value / 1000m : value;

    private static void Add(SqlCommand command, string name, SqlDbType type, object? value, int? size = null)
    {
        var parameter = size.HasValue ? command.Parameters.Add(name, type, size.Value) : command.Parameters.Add(name, type);
        parameter.Value = value ?? DBNull.Value;
        if (type == SqlDbType.Decimal)
        {
            parameter.Precision = 18;
            parameter.Scale = 3;
        }
    }

    private sealed record FumigationSourceRow(int FumigationId, long RequestId, string RequestNumber, string LotNumber,
        decimal WeightKg, decimal DistributedKg, string Status, string PortName, DateTime? CreatedAt,
        short? SourceResultStatus, long? SourceDistributionResultId);
}
