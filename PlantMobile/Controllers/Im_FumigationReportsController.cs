using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PlantMobile.Models;

namespace PlantMobile.Controllers;

[Route("Im_CheckRequests/Im_Fumigation")]
public sealed class Im_FumigationReportsController : Controller
{
    private readonly string _dataConnection;
    private readonly string _privilegeConnection;
    private readonly ILogger<Im_FumigationReportsController> _logger;

    public Im_FumigationReportsController(IConfiguration configuration, ILogger<Im_FumigationReportsController> logger)
    {
        _dataConnection = configuration.GetConnectionString("DBConnection") ?? throw new InvalidOperationException("DBConnection is not configured.");
        _privilegeConnection = configuration.GetConnectionString("PrivilegeDBConnection") ?? throw new InvalidOperationException("PrivilegeDBConnection is not configured.");
        _logger = logger;
    }

    [HttpGet("FumigationReport")] public Task<IActionResult> FumigationReport(DateTime? from, DateTime? to, string? dateField, string? requestNumber, string? lot, string? importer, string? status, string? port, CancellationToken ct) => ReportAsync(-1, "FumigationReport", "تقرير التطهير", from, to, dateField, requestNumber, lot, importer, status, port, ct);
    [HttpGet("HoldReport")] public Task<IActionResult> HoldReport(DateTime? from, DateTime? to, string? dateField, string? requestNumber, string? lot, string? importer, string? status, string? port, CancellationToken ct) => ReportAsync(2, "HoldReport", "تقرير تحت التحفظ", from, to, dateField, requestNumber, lot, importer, status, port, ct);
    [HttpGet("DestructionReport")] public Task<IActionResult> DestructionReport(DateTime? from, DateTime? to, string? dateField, string? requestNumber, string? lot, string? importer, string? status, string? port, CancellationToken ct) => ReportAsync(3, "DestructionReport", "تقرير الإعدام", from, to, dateField, requestNumber, lot, importer, status, port, ct);
    [HttpGet("ReexportReport")] public Task<IActionResult> ReexportReport(DateTime? from, DateTime? to, string? dateField, string? requestNumber, string? lot, string? importer, string? status, string? port, CancellationToken ct) => ReportAsync(10, "ReexportReport", "تقرير إعادة التصدير", from, to, dateField, requestNumber, lot, importer, status, port, ct);
    [HttpGet("ReleaseReport")] public Task<IActionResult> ReleaseReport(DateTime? from, DateTime? to, string? dateField, string? requestNumber, string? lot, string? importer, string? status, string? port, CancellationToken ct) => ReportAsync(4, "ReleaseReport", "تقرير الصرف", from, to, dateField, requestNumber, lot, importer, status, port, ct);

    private async Task<IActionResult> ReportAsync(int kind, string action, string title, DateTime? from, DateTime? to, string? dateField, string? requestNumber, string? lot, string? importer, string? status, string? port, CancellationToken ct)
    {
        if (!TryUser(out var userId)) return RedirectToAction("Index", "Login");
        if (!await CanViewAsync(userId, action, ct)) return Forbid();
        var start = (from ?? DateTime.Today.AddDays(-30)).Date;
        var end = (to ?? DateTime.Today).Date;
        var field = new[] { "created", "distributed", "result" }.Contains(dateField) ? dateField! : "created";
        var model = new FumigationReportVm { Title = title, Action = action, From = start, To = end, DateField = field, RequestNumber = requestNumber, Lot = lot, Importer = importer, Status = status, Port = port };
        if (start > end) return View("Report", model with { Error = "تاريخ البداية يجب أن يسبق تاريخ النهاية." });
        try
        {
            var outlet = await OutletAsync(userId, ct);
            var rows = await ReadAsync(kind, userId, outlet, start, end, field, requestNumber, lot, importer, status, port, ct);
            return View("Report", model with { Rows = rows, TotalKg = rows.Sum(x => x.TotalKg), DoneKg = rows.Sum(x => x.DoneKg), RemainingKg = rows.Sum(x => x.RemainingKg) });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to load fumigation report {Action}", action);
            return View("Report", model with { Error = "تعذر تحميل التقرير. تأكد من وجود إجراء التقارير في قاعدة البيانات." });
        }
    }

    private async Task<IReadOnlyList<FumigationReportRowVm>> ReadAsync(int kind, short userId, long outlet, DateTime from, DateTime to, string field, string? request, string? lot, string? importer, string? status, string? port, CancellationToken ct)
    {
        var rows = new List<FumigationReportRowVm>();
        await using var connection = new SqlConnection(_dataConnection); await connection.OpenAsync(ct);
        await using var command = new SqlCommand("dbo.Get_Im_Fumigation_Report", connection) { CommandType = CommandType.StoredProcedure, CommandTimeout = 120 };
        Add(command, "@Kind", SqlDbType.SmallInt, kind); Add(command, "@UserId", SqlDbType.Int, userId); Add(command, "@OutletId", SqlDbType.BigInt, outlet);
        Add(command, "@From", SqlDbType.Date, from); Add(command, "@To", SqlDbType.Date, to); Add(command, "@DateField", SqlDbType.VarChar, field, 20);
        Add(command, "@Request", SqlDbType.NVarChar, request, 100); Add(command, "@Lot", SqlDbType.NVarChar, lot, 100); Add(command, "@Importer", SqlDbType.NVarChar, importer, 250); Add(command, "@Status", SqlDbType.NVarChar, status, 250); Add(command, "@Port", SqlDbType.NVarChar, port, 250); Add(command, "@Supervisor", SqlDbType.Int, null); Add(command, "@FilterOutlet", SqlDbType.BigInt, null);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) rows.Add(new FumigationReportRowVm { RequestNumber = Text(reader,"RequestNumber"), LotNumber = Text(reader,"LotNumber"), LastStatus = Text(reader,"LastStatus"), LastStatusAt = Time(reader,"LastStatusAt"), WorkflowStatus = Text(reader,"WorkflowStatus"), ImporterName = Text(reader,"ImporterName"), ItemName = Text(reader,"ItemName"), Origin = Text(reader,"Origin"), PortName = Text(reader,"PortName"), TotalKg = Number(reader,"TotalKg"), DistributedKg = Number(reader,"DistributedKg"), DoneKg = Number(reader,"DoneKg"), RemainingKg = Number(reader,"RemainingKg"), SupervisorName = Text(reader,"SupervisorId"), CustomsCertificate = Text(reader,"CustomsCertificate"), Reason = Text(reader,"Reason"), Procedures = Text(reader,"Procedures"), ResultNotes = Text(reader,"ResultNotes"), QuarantineStatus = Text(reader,"QuarantineStatus") });
        return rows;
    }

    private async Task<bool> CanViewAsync(short userId, string action, CancellationToken ct)
    {
        await using var connection = new SqlConnection(_privilegeConnection); await connection.OpenAsync(ct);
        await using var command = new SqlCommand("SELECT CASE WHEN EXISTS(SELECT 1 FROM dbo.PR_GroupModuleMenuPrivilage p JOIN dbo.PR_Menu m ON m.Id=p.PR_MenuId WHERE p.PR_User_id=@UserId AND p.IS_Active=1 AND m.Active=1 AND p.CanView=1 AND m.MenuURL=@Url) THEN 1 ELSE 0 END", connection);
        Add(command,"@UserId",SqlDbType.SmallInt,userId); Add(command,"@Url",SqlDbType.NVarChar,"Im_CheckRequests/Im_Fumigation/"+action,250);
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct)) == 1;
    }
    private async Task<long> OutletAsync(short userId, CancellationToken ct)
    {
        await using var connection = new SqlConnection(_dataConnection); await connection.OpenAsync(ct);
        await using var command = new SqlCommand("SELECT COALESCE(o.ID,0) FROM dbPrivilage.dbo.PR_User u LEFT JOIN dbo.Outlet o ON o.ID_HR=u.Outlet_ID WHERE u.Id=@UserId", connection);
        Add(command,"@UserId",SqlDbType.SmallInt,userId); var value=await command.ExecuteScalarAsync(ct); return value is null or DBNull ? 0 : Convert.ToInt64(value);
    }
    private bool TryUser(out short id){ id=0; return HttpContext.Session.GetString("UserSession")=="Authenticated" && short.TryParse(HttpContext.Session.GetString("UserId"),out id); }
    private static string Text(SqlDataReader r,string n)=>r[n] is DBNull?string.Empty:Convert.ToString(r[n])??string.Empty;
    private static decimal Number(SqlDataReader r,string n)=>r[n] is DBNull?0:Convert.ToDecimal(r[n]);
    private static DateTime? Time(SqlDataReader r,string n)=>r[n] is DBNull?null:Convert.ToDateTime(r[n]);
    private static void Add(SqlCommand command,string name,SqlDbType type,object? value,int? size=null){var p=size.HasValue?command.Parameters.Add(name,type,size.Value):command.Parameters.Add(name,type);p.Value=value??DBNull.Value;}
}
