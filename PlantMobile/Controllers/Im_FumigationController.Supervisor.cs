using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PlantMobile.Models;

namespace PlantMobile.Controllers;

public sealed partial class Im_FumigationController
{
    [HttpGet("SupervisorTasks")]
    public Task<IActionResult> SupervisorTasks(string? searchText, CancellationToken ct) =>
        SupervisorTasksAsync(-1, "مهام مشرف التطهير", "التوزيعات المسندة إليك في دورة التطهير.", searchText, ct);

    [HttpGet("HoldSupervisorTasks")]
    public Task<IActionResult> HoldSupervisorTasks(string? searchText, CancellationToken ct) =>
        SupervisorTasksAsync(2, "مهام مشرف تحت التحفظ", "التوزيعات المسندة إليك في دورة تحت التحفظ.", searchText, ct);

    [HttpGet("DestructionSupervisorTasks")]
    public Task<IActionResult> DestructionSupervisorTasks(string? searchText, CancellationToken ct) =>
        SupervisorTasksAsync(3, "مهام مشرف الإعدام", "سجل تنفيذ الإعدام للكميات المسندة إليك.", searchText, ct);

    [HttpGet("ReexportSupervisorTasks")]
    public Task<IActionResult> ReexportSupervisorTasks(string? searchText, CancellationToken ct) =>
        SupervisorTasksAsync(10, "مهام مشرف إعادة التصدير", "سجل تنفيذ إعادة التصدير للكميات المسندة إليك.", searchText, ct);

    private async Task<IActionResult> SupervisorTasksAsync(int actionFilter, string title, string description, string? searchText, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index", "Login");
        try
        {
            var outletId = await ReadOutletIdAsync(userId, ct);
            var tasks = await ReadSupervisorTasksAsync(userId, outletId, actionFilter, searchText, ct);
            if (actionFilter is 3 or 10) tasks = await ApplyExecutionProgressAsync(tasks, ct);
            var countries = actionFilter == 10 ? await ReadCountriesAsync(ct) : Array.Empty<FumigationOptionVm>();
            var needsRedistribution = actionFilter is -1 or 2;
            return View("SupervisorTasks", new FumigationSupervisorTasksPageVm
            {
                Title = title, Description = description, ActionFilter = actionFilter,
                SearchText = searchText?.Trim() ?? string.Empty, Tasks = tasks, Countries = countries,
                Outlets = needsRedistribution ? await ReadLookupsAsync("SELECT ID,Ar_Name FROM dbo.Outlet WHERE User_Deletion_Id IS NULL AND ISNULL(IsActive,1)=1 ORDER BY Ar_Name",ct) : Array.Empty<FumigationLookupVm>(),
                Ports = needsRedistribution ? await ReadLookupsAsync("SELECT ID,Name_Ar FROM dbo.PortNational WHERE User_Deletion_Id IS NULL AND ISNULL(IsActive,1)=1 ORDER BY Name_Ar",ct) : Array.Empty<FumigationLookupVm>(),
                Supervisors = needsRedistribution ? await ReadSupervisorsAsync(ct) : Array.Empty<FumigationLookupVm>()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to load supervisor tasks for workflow {Workflow}", actionFilter);
            TempData["WorkflowError"] = "تعذر تحميل مهام المشرف.";
            return View("SupervisorTasks", new FumigationSupervisorTasksPageVm { Title = title, Description = description, ActionFilter = actionFilter });
        }
    }

    [HttpPost("SaveExecution")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveExecution(FumigationExecutionInputVm input, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index", "Login");
        try
        {
            var outletId = await ReadOutletIdAsync(userId, ct);
            var context = await ReadExecutionContextAsync(input.DistributionId, userId, outletId, ct);
            if (!context.CanRecord || input.QuantityKg <= 0 || input.QuantityKg > context.RemainingKg || decimal.Round(input.QuantityKg, 3) != input.QuantityKg)
                throw new InvalidOperationException("الكمية المنفذة غير صحيحة أو أن التوزيع انتهى.");
            if (context.Kind == 3 && (string.IsNullOrWhiteSpace(input.ResultText) || string.IsNullOrWhiteSpace(input.ExecutionMethod)))
                throw new InvalidOperationException("أدخل نتيجة الإعدام وطريقة التنفيذ.");
            if (context.Kind == 10 && (!input.ExportCountryId.HasValue || !input.ShippingDate.HasValue || string.IsNullOrWhiteSpace(input.ShippingMeans) || string.IsNullOrWhiteSpace(input.ExportCustomsCertificate) || string.IsNullOrWhiteSpace(input.Reason) || string.IsNullOrWhiteSpace(input.Procedures)))
                throw new InvalidOperationException("أكمل بيانات إعادة التصدير.");

            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(ct);
            await using var command = new SqlCommand("dbo.Save_Im_Fumigation_Execution", connection) { CommandType = CommandType.StoredProcedure, CommandTimeout = 90 };
            Add(command, "@Distribution_ID", SqlDbType.BigInt, input.DistributionId);
            Add(command, "@SubmissionToken", SqlDbType.UniqueIdentifier, input.SubmissionToken == Guid.Empty ? Guid.NewGuid() : input.SubmissionToken);
            Add(command, "@QuantityKg", SqlDbType.Decimal, input.QuantityKg);
            command.Parameters["@QuantityKg"].Precision = 18; command.Parameters["@QuantityKg"].Scale = 3;
            Add(command, "@UserId", SqlDbType.Int, userId);
            Add(command, "@ResultText", SqlDbType.NVarChar, input.ResultText, 2000);
            Add(command, "@ExecutionMethod", SqlDbType.NVarChar, input.ExecutionMethod, 2000);
            Add(command, "@ExportCountryId", SqlDbType.SmallInt, input.ExportCountryId);
            Add(command, "@ShippingDate", SqlDbType.Date, input.ShippingDate);
            Add(command, "@ShippingMeans", SqlDbType.NVarChar, input.ShippingMeans, 250);
            Add(command, "@ExportCustomsCertificate", SqlDbType.NVarChar, input.ExportCustomsCertificate, 100);
            Add(command, "@Reason", SqlDbType.NVarChar, input.Reason, 1000);
            Add(command, "@Procedures", SqlDbType.NVarChar, input.Procedures, 2000);
            Add(command, "@Attachments", SqlDbType.NVarChar, await SaveFumigationAttachmentAsync(input.Attachment, context.Kind == 3 ? "destruction" : "reexport", ct), 1000);
            await command.ExecuteNonQueryAsync(ct);
            TempData["WorkflowSuccess"] = "تم حفظ التنفيذ بنجاح.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or SqlException)
        {
            TempData["WorkflowError"] = ex is SqlException sql && sql.Number != 50001 ? "تعذر حفظ التنفيذ." : ex.Message;
        }
        return RedirectToAction(input.WorkflowKind == 10 ? "ReexportSupervisorTasks" : "DestructionSupervisorTasks");
    }

    [HttpPost("SaveInspection")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveInspection(FumigationInspectionInputVm input, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index", "Login");
        try
        {
            if (input.InspectionStatus is not (1 or 2)) throw new InvalidOperationException("اختر نتيجة معاينة صحيحة.");
            if (input.InspectionStatus == 2 && string.IsNullOrWhiteSpace(input.RejectionReason)) throw new InvalidOperationException("سبب رفض المعاينة مطلوب.");
            if (!await CanSaveInspectionAsync(input.DistributionId, userId, input.WorkflowKind, ct)) throw new InvalidOperationException("التوزيع غير متاح لتسجيل المعاينة.");
            await using var connection = new SqlConnection(_connectionString); await connection.OpenAsync(ct);
            await using var command = new SqlCommand("dbo.Save_Im_Fumigation_Distribution_Inspection", connection) { CommandType = CommandType.StoredProcedure, CommandTimeout = 90 };
            Add(command,"@ID",SqlDbType.BigInt,null); Add(command,"@Distribution_ID",SqlDbType.BigInt,input.DistributionId);
            Add(command,"@InspectionStatus",SqlDbType.SmallInt,input.InspectionStatus); Add(command,"@RejectionReason",SqlDbType.NVarChar,input.InspectionStatus == 2 ? input.RejectionReason : null,1000);
            Add(command,"@InspectionNotes",SqlDbType.NVarChar,input.InspectionNotes,1000); Add(command,"@Attachments",SqlDbType.NVarChar,await SaveFumigationAttachmentAsync(input.Attachment,"inspection",ct),1000);
            Add(command,"@IsFinalInspection",SqlDbType.Bit,true); Add(command,"@UserId",SqlDbType.Int,userId); await command.ExecuteNonQueryAsync(ct);
            TempData["WorkflowSuccess"] = "تم حفظ نتيجة المعاينة.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or SqlException)
        { TempData["WorkflowError"] = ex is SqlException sql && sql.Number != 50001 ? "تعذر حفظ المعاينة." : ex.Message; }
        return RedirectToAction(input.WorkflowKind == 2 ? "HoldSupervisorTasks" : "SupervisorTasks");
    }

    [HttpPost("SaveResult")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveResult(FumigationResultInputVm input, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index", "Login");
        try
        {
            var valid = input.WorkflowKind == 2 ? input.ResultStatus is 1 or 7 or 8 : input.ResultStatus is 1 or 5 or 7 or 8;
            if (!valid) throw new InvalidOperationException("النتيجة المختارة غير متاحة لهذه الدورة.");
            if (input.ResultStatus == 5 && string.IsNullOrWhiteSpace(input.ResultNotes)) throw new InvalidOperationException("النتيجة النهائية مطلوبة عند رفض المعالجة.");
            if (input.ResultStatus == 7)
            {
                if (!input.TargetPortId.HasValue || !input.TargetOutletId.HasValue || !input.TargetSupervisorId.HasValue)
                    throw new InvalidOperationException("اختر الميناء والمنفذ والمشرف لإعادة التوزيع.");
                if (!await IsOutletPortValidAsync(input.TargetOutletId.Value,input.TargetPortId.Value,ct) || !await IsSupervisorValidAsync(input.TargetSupervisorId.Value,input.TargetOutletId.Value,ct))
                    throw new InvalidOperationException("بيانات إعادة التوزيع غير صحيحة.");
            }
            if (!await CanSaveResultAsync(input.DistributionId,userId,input.WorkflowKind,ct)) throw new InvalidOperationException("التوزيع غير متاح لتسجيل النتيجة.");
            await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);
            await using var command=new SqlCommand("dbo.Save_Im_Fumigation_Distribution_Result",connection){CommandType=CommandType.StoredProcedure,CommandTimeout=90};
            Add(command,"@ID",SqlDbType.BigInt,null);Add(command,"@Distribution_ID",SqlDbType.BigInt,input.DistributionId);Add(command,"@ResultStatus",SqlDbType.SmallInt,input.ResultStatus);
            Add(command,"@ReservationReason",SqlDbType.NVarChar,input.ReservationReason,1000);Add(command,"@PoliciesCount",SqlDbType.Int,input.PoliciesCount);Add(command,"@WasteQuantity",SqlDbType.Decimal,input.WasteQuantity);Add(command,"@ReceivedQuantity",SqlDbType.Decimal,input.ReceivedQuantity);
            Add(command,"@ResultNotes",SqlDbType.NVarChar,input.ResultNotes,1000);Add(command,"@Attachments",SqlDbType.NVarChar,await SaveFumigationAttachmentAsync(input.Attachment,"result",ct),1000);Add(command,"@IsFinalResult",SqlDbType.Bit,true);Add(command,"@UserId",SqlDbType.Int,userId);
            Add(command,"@TargetPortId",SqlDbType.Int,input.TargetPortId);Add(command,"@TargetOutletId",SqlDbType.BigInt,input.TargetOutletId);Add(command,"@TargetSupervisorId",SqlDbType.Int,input.TargetSupervisorId);await command.ExecuteNonQueryAsync(ct);
            TempData["WorkflowSuccess"]="تم حفظ النتيجة النهائية.";
        }
        catch(Exception ex) when(ex is InvalidOperationException or SqlException){TempData["WorkflowError"]=ex is SqlException sql && sql.Number!=50001 ? "تعذر حفظ النتيجة." : ex.Message;}
        return RedirectToAction(input.WorkflowKind==2?"HoldSupervisorTasks":"SupervisorTasks");
    }

    private async Task<IReadOnlyList<FumigationSupervisorTaskVm>> ReadSupervisorTasksAsync(short userId, long outletId, int actionFilter, string? searchText, CancellationToken ct)
    {
        var result = new List<FumigationSupervisorTaskVm>();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand("dbo.Get_Im_Fumigation_Distribution_BySupervisor", connection) { CommandType = CommandType.StoredProcedure, CommandTimeout = 90 };
        Add(command, "@Supervisor_User_ID", SqlDbType.Int, userId);
        Add(command, "@Outlet_ID", SqlDbType.BigInt, outletId);
        Add(command, "@SearchText", SqlDbType.NVarChar, searchText?.Trim(), 100);
        Add(command, "@ActionFilter", SqlDbType.SmallInt, actionFilter);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var assigned = ToKg(Decimal(reader, "AssignedQuantity"), Text(reader, "QuantityUnit"));
            result.Add(new FumigationSupervisorTaskVm
            {
                DistributionId = Long(reader, "ID"), FumigationId = Int(reader, "Fumigation_ID"), RequestId = Long(reader, "Request_Id"),
                RequestNumber = Text(reader, "CheckRequest_Number"), LotNumber = Text(reader, "Lot_Number"), AssignedKg = assigned,
                Status = Text(reader, "LastResultStatusName", Text(reader, "StatusName")), PortName = Text(reader, "PortName"),
                ImporterName = Text(reader, "InspectionRequestImporterName"), Reason = Text(reader, "InspectionRequestHoldReason"),
                Procedures = Text(reader, "InspectionRequestAction"), Vessel = Text(reader, "InspectionRequestVesselTrip"),
                Certificate = Text(reader, "InspectionRequestCustomsCertificate"), InspectionStatus = NullableShort(reader,"InspectionStatus"), CanRecord = reader.GetBoolean(reader.GetOrdinal("CanRecordResult"))
            });
        }
        return result;
    }

    private async Task<IReadOnlyList<FumigationOptionVm>> ReadCountriesAsync(CancellationToken ct)
    {
        var rows = new List<FumigationOptionVm>();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand("SELECT ID, Ar_Name FROM dbo.Country WHERE IsActive=1 AND User_Deletion_Id IS NULL ORDER BY Ar_Name", connection);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) rows.Add(new FumigationOptionVm { Id = Convert.ToInt16(reader.GetValue(0)), Name = Text(reader, "Ar_Name") });
        return rows;
    }

    private async Task<IReadOnlyList<FumigationSupervisorTaskVm>> ApplyExecutionProgressAsync(IReadOnlyList<FumigationSupervisorTaskVm> tasks, CancellationToken ct)
    {
        var ids = tasks.Select(x => x.DistributionId).Where(x => x > 0).Distinct().ToArray();
        if (ids.Length == 0) return tasks;
        var completed = new Dictionary<long, decimal>();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        var parameters = ids.Select((_, index) => "@p" + index).ToArray();
        await using var command = new SqlCommand($"SELECT Distribution_ID, SUM(QuantityKg) CompletedKg FROM dbo.Im_Fumigation_Execution WHERE Distribution_ID IN ({string.Join(',', parameters)}) GROUP BY Distribution_ID", connection);
        for (var i = 0; i < ids.Length; i++) Add(command, parameters[i], SqlDbType.BigInt, ids[i]);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) completed[Long(reader, "Distribution_ID")] = Decimal(reader, "CompletedKg");
        return tasks.Select(task => new FumigationSupervisorTaskVm
        {
            DistributionId = task.DistributionId, FumigationId = task.FumigationId, RequestId = task.RequestId,
            RequestNumber = task.RequestNumber, LotNumber = task.LotNumber, AssignedKg = task.AssignedKg,
            CompletedKg = completed.GetValueOrDefault(task.DistributionId), Status = task.Status, PortName = task.PortName,
            ImporterName = task.ImporterName, Reason = task.Reason, Procedures = task.Procedures,
            Vessel = task.Vessel, Certificate = task.Certificate, InspectionStatus = task.InspectionStatus, CanRecord = task.CanRecord
        }).ToArray();
    }

    private async Task<ExecutionContext> ReadExecutionContextAsync(long distributionId, short userId, long outletId, CancellationToken ct)
    {
        const string sql = """
            SELECT f.Source_ResultStatus,
              d.AssignedQuantity * CASE WHEN d.QuantityUnit LIKE N'%طن%' THEN 1000.0 WHEN d.QuantityUnit LIKE N'%جرام%' THEN 0.001 ELSE 1 END AssignedKg,
              ISNULL(e.CompletedKg,0) CompletedKg,
              CASE WHEN d.Supervisor_User_ID=@UserId AND d.Status NOT IN(4,6,7,8)
                AND NOT EXISTS(SELECT 1 FROM dbo.Im_Fumigation_Distribution_Result r WHERE r.Distribution_ID=d.ID AND r.User_Deletion_Id IS NULL AND r.IsFinalResult=1) THEN 1 ELSE 0 END CanSave
            FROM dbo.Im_Fumigation_Distribution d JOIN dbo.Im_Fumigation f ON f.ID=d.Fumigation_ID
            JOIN dbo.Im_CheckRequest cr ON cr.ID=f.Request_Id
            OUTER APPLY(SELECT SUM(QuantityKg) CompletedKg FROM dbo.Im_Fumigation_Execution WHERE Distribution_ID=d.ID) e
            WHERE d.ID=@Id AND d.User_Deletion_Id IS NULL AND f.User_Deletion_Id IS NULL AND f.Source_ResultStatus IN(3,10)
             AND (d.Supervisor_User_ID=@UserId OR f.User_Creation_Id=@UserId OR cr.Outlet_ID=@OutletId OR @OutletId=0);
            """;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand(sql, connection);
        Add(command, "@Id", SqlDbType.BigInt, distributionId); Add(command, "@UserId", SqlDbType.SmallInt, userId); Add(command, "@OutletId", SqlDbType.BigInt, outletId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("التوزيع غير متاح للمستخدم الحالي.");
        return new ExecutionContext(Int(reader, "Source_ResultStatus"), Decimal(reader, "AssignedKg"), Decimal(reader, "CompletedKg"), Convert.ToBoolean(reader["CanSave"]));
    }

    private sealed record ExecutionContext(int Kind, decimal AssignedKg, decimal CompletedKg, bool CanSave)
    {
        public decimal RemainingKg => Math.Max(0, AssignedKg - CompletedKg);
        public bool CanRecord => CanSave && RemainingKg > 0;
    }

    private async Task<bool> CanSaveInspectionAsync(long distributionId, short userId, int workflowKind, CancellationToken ct)
    {
        if (workflowKind is not (-1 or 2)) return false;
        const string sql = """
            SELECT COUNT(*) FROM dbo.Im_Fumigation_Distribution d
            JOIN dbo.Im_Fumigation f ON f.ID=d.Fumigation_ID
            WHERE d.ID=@DistributionId AND d.Supervisor_User_ID=@UserId
              AND d.User_Deletion_Id IS NULL AND f.User_Deletion_Id IS NULL
              AND f.Source_ResultStatus=@WorkflowKind AND d.Status NOT IN (4,6,7,8)
              AND NOT EXISTS(SELECT 1 FROM dbo.Im_Fumigation_Distribution_Inspection i WHERE i.Distribution_ID=d.ID AND i.User_Deletion_Id IS NULL AND i.IsFinalInspection=1);
            """;
        await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand(sql,connection);
        Add(command,"@DistributionId",SqlDbType.BigInt,distributionId);Add(command,"@UserId",SqlDbType.SmallInt,userId);Add(command,"@WorkflowKind",SqlDbType.SmallInt,workflowKind);
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct)) > 0;
    }

    private async Task<bool> CanSaveResultAsync(long distributionId,short userId,int workflowKind,CancellationToken ct)
    {
        if(workflowKind is not (-1 or 2)) return false;
        const string sql="""
            SELECT COUNT(*) FROM dbo.Im_Fumigation_Distribution d JOIN dbo.Im_Fumigation f ON f.ID=d.Fumigation_ID
            WHERE d.ID=@Id AND d.Supervisor_User_ID=@UserId AND d.User_Deletion_Id IS NULL AND f.User_Deletion_Id IS NULL
              AND f.Source_ResultStatus=@Kind AND d.Status NOT IN (4,6,7,8)
              AND EXISTS(SELECT 1 FROM dbo.Im_Fumigation_Distribution_Inspection i WHERE i.Distribution_ID=d.ID AND i.User_Deletion_Id IS NULL AND i.IsFinalInspection=1 AND i.InspectionStatus=1)
              AND NOT EXISTS(SELECT 1 FROM dbo.Im_Fumigation_Distribution_Result r WHERE r.Distribution_ID=d.ID AND r.User_Deletion_Id IS NULL AND r.IsFinalResult=1);
            """;
        await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand(sql,connection);Add(command,"@Id",SqlDbType.BigInt,distributionId);Add(command,"@UserId",SqlDbType.SmallInt,userId);Add(command,"@Kind",SqlDbType.SmallInt,workflowKind);return Convert.ToInt32(await command.ExecuteScalarAsync(ct))>0;
    }
}
