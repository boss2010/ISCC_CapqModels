using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PlantMobile.Models;

namespace PlantMobile.Controllers;

public sealed partial class Im_FumigationController
{
    [HttpGet("Distribution")]
    public async Task<IActionResult> Distribution(int fumigationId, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index", "Login");
        try
        {
            var outletId = await ReadOutletIdAsync(userId, ct);
            var header = await ReadDistributionHeaderAsync(fumigationId, userId, outletId, ct);
            if (header is null) return NotFound();
            var distributions = await ReadDistributionsAsync(fumigationId, ct);
            var supervisors = await ReadSupervisorsAsync(ct);
            return View(new FumigationDistributionPageVm
            {
                FumigationId = header.Value.Id, WorkflowKind = header.Value.Kind, RequestNumber = header.Value.RequestNumber,
                LotNumber = header.Value.LotNumber, TotalKg = header.Value.TotalKg,
                DistributedKg = distributions.Sum(x => x.AssignedKg), Distributions = distributions,
                Outlets = await ReadLookupsAsync("SELECT ID,Ar_Name FROM dbo.Outlet WHERE User_Deletion_Id IS NULL AND ISNULL(IsActive,1)=1 ORDER BY Ar_Name", ct),
                Ports = await ReadLookupsAsync("SELECT ID,Name_Ar FROM dbo.PortNational WHERE User_Deletion_Id IS NULL AND ISNULL(IsActive,1)=1 ORDER BY Name_Ar", ct),
                Supervisors = supervisors
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to load fumigation distribution {FumigationId}", fumigationId);
            TempData["WorkflowError"] = "تعذر تحميل بيانات التوزيع.";
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost("SaveDistribution")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDistribution(FumigationDistributionInputVm input, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index", "Login");
        try
        {
            var outletId = await ReadOutletIdAsync(userId, ct);
            var header = await ReadDistributionHeaderAsync(input.FumigationId, userId, outletId, ct);
            if (header is null) return NotFound();
            if (input.AssignedQuantity <= 0) throw new InvalidOperationException("أدخل كمية توزيع صحيحة أكبر من صفر.");
            if (!await IsOutletPortValidAsync(input.OutletId, input.PortId, ct)) throw new InvalidOperationException("الميناء المختار لا يتبع المنفذ المحدد.");
            if (!await IsSupervisorValidAsync(input.SupervisorId, input.OutletId, ct)) throw new InvalidOperationException("المشرف المختار لا يتبع المنفذ المحدد.");

            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(ct);
            await using var command = new SqlCommand("dbo.Save_Im_Fumigation_Distribution", connection) { CommandType = CommandType.StoredProcedure, CommandTimeout = 90 };
            Add(command,"@ID",SqlDbType.BigInt,null); Add(command,"@Fumigation_ID",SqlDbType.Int,input.FumigationId);
            Add(command,"@Outlet_ID",SqlDbType.BigInt,input.OutletId); Add(command,"@Port_ID",SqlDbType.Int,input.PortId);
            Add(command,"@Supervisor_User_ID",SqlDbType.Int,input.SupervisorId); Add(command,"@AssignedQuantity",SqlDbType.Decimal,input.AssignedQuantity);
            Add(command,"@QuantityUnit",SqlDbType.NVarChar,"كجم",50); Add(command,"@TreatmentLocation",SqlDbType.NVarChar,input.TreatmentLocation,250);
            Add(command,"@TreatmentAddress",SqlDbType.NVarChar,input.TreatmentAddress,500); Add(command,"@Attachments",SqlDbType.NVarChar,await SaveFumigationAttachmentAsync(input.Attachment,"distribution",ct),1000); Add(command,"@Notes",SqlDbType.NVarChar,input.Notes,1000);
            Add(command,"@InspectionRequestFacilityName",SqlDbType.NVarChar,input.FacilityName,250); Add(command,"@InspectionRequestFacilityAddress",SqlDbType.NVarChar,input.FacilityAddress,500);
            Add(command,"@InspectionRequestImporterName",SqlDbType.NVarChar,input.ImporterName,250); Add(command,"@InspectionRequestHoldReason",SqlDbType.NVarChar,input.HoldReason,1000);
            Add(command,"@InspectionRequestCouponNumber",SqlDbType.NVarChar,input.CouponNumber,100); Add(command,"@InspectionRequestAction",SqlDbType.NVarChar,input.Action,1000);
            Add(command,"@InspectionRequestVesselTrip",SqlDbType.NVarChar,input.VesselTrip,250); Add(command,"@InspectionRequestCustomsCertificate",SqlDbType.NVarChar,input.CustomsCertificate,100);
            Add(command,"@InspectionRequestItem",SqlDbType.NVarChar,input.Item,250); Add(command,"@InspectionRequestOrigin",SqlDbType.NVarChar,input.Origin,250);
            Add(command,"@InspectionRequestCount",SqlDbType.NVarChar,input.Count,100); Add(command,"@InspectionRequestWeight",SqlDbType.NVarChar,$"{input.AssignedQuantity:0.###} كجم",100);
            Add(command,"@InspectionRequestPoliciesCount",SqlDbType.NVarChar,input.PoliciesCount,100); Add(command,"@InspectionRequestPolicyNumbers",SqlDbType.NVarChar,input.PolicyNumbers,1000);
            Add(command,"@InspectionRequestNotes",SqlDbType.NVarChar,input.InspectionNotes,1000); Add(command,"@UserId",SqlDbType.Int,userId);
            await command.ExecuteNonQueryAsync(ct);
            TempData["WorkflowSuccess"] = "تم حفظ التوزيع بنجاح.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or SqlException)
        { TempData["WorkflowError"] = ex is SqlException sql && sql.Number != 50001 ? "تعذر حفظ التوزيع." : ex.Message; }
        return RedirectToAction(nameof(Distribution), new { fumigationId = input.FumigationId });
    }

    private async Task<(int Id,int Kind,string RequestNumber,string LotNumber,decimal TotalKg)?> ReadDistributionHeaderAsync(int fumigationId, short userId, long outletId, CancellationToken ct)
    {
        const string sql = """
            SELECT f.ID,f.Source_ResultStatus,cr.CheckRequest_Number,lot.Lot_Number,
              f.Weight*CASE WHEN f.WeightUnit LIKE N'%طن%' THEN 1000.0 WHEN f.WeightUnit LIKE N'%جرام%' THEN .001 ELSE 1 END TotalKg
            FROM dbo.Im_Fumigation f JOIN dbo.Im_CheckRequest cr ON cr.ID=f.Request_Id
            LEFT JOIN dbo.Im_CheckRequest_Items_Lot_Category lot ON lot.ID=f.Lot_Category_ID
            WHERE f.ID=@Id AND f.User_Deletion_Id IS NULL AND (@OutletId=0 OR cr.Outlet_ID=@OutletId OR f.User_Creation_Id=@UserId);
            """;
        await using var connection=new SqlConnection(_connectionString); await connection.OpenAsync(ct); await using var command=new SqlCommand(sql,connection);
        Add(command,"@Id",SqlDbType.Int,fumigationId); Add(command,"@UserId",SqlDbType.SmallInt,userId); Add(command,"@OutletId",SqlDbType.BigInt,outletId);
        await using var reader=await command.ExecuteReaderAsync(ct); if(!await reader.ReadAsync(ct)) return null;
        return (Int(reader,"ID"),Int(reader,"Source_ResultStatus"),Text(reader,"CheckRequest_Number"),Text(reader,"Lot_Number"),Decimal(reader,"TotalKg"));
    }

    private async Task<IReadOnlyList<FumigationDistributionRowVm>> ReadDistributionsAsync(int fumigationId, CancellationToken ct)
    {
        var rows=new List<FumigationDistributionRowVm>(); await using var connection=new SqlConnection(_connectionString); await connection.OpenAsync(ct);
        await using var command=new SqlCommand("dbo.Get_Im_Fumigation_Distributions",connection){CommandType=CommandType.StoredProcedure}; Add(command,"@Fumigation_ID",SqlDbType.Int,fumigationId);
        await using var reader=await command.ExecuteReaderAsync(ct); while(await reader.ReadAsync(ct)) rows.Add(new FumigationDistributionRowVm { Id=Long(reader,"ID"), AssignedKg=ToKg(Decimal(reader,"AssignedQuantity"),Text(reader,"QuantityUnit")), Outlet=Text(reader,"OutletName"),Port=Text(reader,"PortName"),Status=Text(reader,"LastResultStatusName",Text(reader,"StatusName")),Notes=Text(reader,"Notes") });
        return rows;
    }

    private async Task<IReadOnlyList<FumigationLookupVm>> ReadLookupsAsync(string sql, CancellationToken ct)
    {
        var rows=new List<FumigationLookupVm>(); await using var connection=new SqlConnection(_connectionString); await connection.OpenAsync(ct); await using var command=new SqlCommand(sql,connection); await using var reader=await command.ExecuteReaderAsync(ct);
        while(await reader.ReadAsync(ct)) rows.Add(new FumigationLookupVm{Id=Long(reader,"ID"),Name=Text(reader,reader.GetName(1))}); return rows;
    }

    private async Task<IReadOnlyList<FumigationLookupVm>> ReadSupervisorsAsync(CancellationToken ct) => await ReadLookupsAsync("SELECT TOP(500) Id,FullName FROM dbPrivilage.dbo.PR_User WHERE Active=1 AND NULLIF(LTRIM(RTRIM(FullName)),N'') IS NOT NULL ORDER BY FullName",ct);
    private async Task<bool> IsSupervisorValidAsync(int supervisorId,long outletId,CancellationToken ct)
    {
        const string sql="SELECT COUNT(*) FROM dbPrivilage.dbo.PR_User u JOIN dbo.Outlet o ON o.ID_HR=u.Outlet_ID WHERE u.Id=@SupervisorId AND u.Active=1 AND o.ID=@OutletId AND o.User_Deletion_Id IS NULL";
        await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand(sql,connection);Add(command,"@SupervisorId",SqlDbType.Int,supervisorId);Add(command,"@OutletId",SqlDbType.BigInt,outletId);return Convert.ToInt32(await command.ExecuteScalarAsync(ct))>0;
    }

    private async Task<bool> IsOutletPortValidAsync(long outletId, int portId, CancellationToken ct)
    {
        const string sql="SELECT COUNT(*) FROM dbo.Outlet WHERE ID=@OutletId AND PortNational_ID=@PortId AND User_Deletion_Id IS NULL AND ISNULL(IsActive,1)=1";
        await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand(sql,connection);Add(command,"@OutletId",SqlDbType.BigInt,outletId);Add(command,"@PortId",SqlDbType.Int,portId);return Convert.ToInt32(await command.ExecuteScalarAsync(ct))>0;
    }
}
