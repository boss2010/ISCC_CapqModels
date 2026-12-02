using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PlantMobile.Models;

namespace PlantMobile.Controllers;

public sealed partial class Im_FumigationController
{
    [HttpGet("ReleaseSupervisorTasks")]
    public async Task<IActionResult> ReleaseSupervisorTasks(string? searchText,CancellationToken ct)
    {
        if(!TryReadUser(out var userId))return RedirectToAction("Index","Login");var outlet=await ReadOutletIdAsync(userId,ct);var tasks=await ReadSupervisorTasksAsync(userId,outlet,4,searchText,ct);return View("ReleaseTasks",tasks);
    }

    [HttpPost("SaveRelease")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRelease(FumigationReleaseInputVm input,CancellationToken ct)
    {
        if(!TryReadUser(out var userId))return RedirectToAction("Index","Login");var outlet=await ReadOutletIdAsync(userId,ct);
        try
        {
            var context=await ReadReleaseContextAsync(input.DistributionId,userId,outlet,ct);if(context is null)throw new InvalidOperationException("اللوط غير متاح للصرف.");
            if(input.ReleasedQuantity<=0||input.ReleasedQuantity>context.Value.RemainingKg)throw new InvalidOperationException("الكمية المنصرفة يجب ألا تتجاوز المتبقي.");
            await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand("dbo.Save_Im_Fumigation_Release_Request",connection){CommandType=CommandType.StoredProcedure,CommandTimeout=90};
            Add(command,"@ID",SqlDbType.BigInt,null);Add(command,"@Fumigation_ID",SqlDbType.Int,context.Value.FumigationId);Add(command,"@ReleaseRequestNumber",SqlDbType.NVarChar,$"SR-{context.Value.FumigationId}-{Guid.NewGuid():N}",100);Add(command,"@TotalQuantity",SqlDbType.Decimal,context.Value.TotalKg);Add(command,"@PreviouslyReleasedQuantity",SqlDbType.Decimal,context.Value.PreviousKg);Add(command,"@RemainingQuantity",SqlDbType.Decimal,context.Value.RemainingKg);Add(command,"@ReleasedQuantity",SqlDbType.Decimal,input.ReleasedQuantity);Add(command,"@RejectedQuantity",SqlDbType.Decimal,0m);Add(command,"@QuantityUnit",SqlDbType.NVarChar,"كجم",50);Add(command,"@StakeholderName",SqlDbType.NVarChar,input.StakeholderName,250);Add(command,"@ReleaseLocation",SqlDbType.NVarChar,null,250);Add(command,"@AttachmentNumber",SqlDbType.NVarChar,null,100);Add(command,"@Attachments",SqlDbType.NVarChar,await SaveFumigationAttachmentAsync(input.Attachment,"release",ct),1000);Add(command,"@UserId",SqlDbType.Int,userId);Add(command,"@OutletId",SqlDbType.BigInt,outlet);Add(command,"@CustomsCertificateNumber",SqlDbType.NVarChar,input.CustomsCertificateNumber,100);Add(command,"@SubmissionToken",SqlDbType.UniqueIdentifier,Guid.NewGuid());await command.ExecuteNonQueryAsync(ct);TempData["WorkflowSuccess"]="تم حفظ الصرف.";
        }catch(Exception ex)when(ex is InvalidOperationException or SqlException){TempData["WorkflowError"]=ex is SqlException sql&&sql.Number!=50001?"تعذر حفظ الصرف.":ex.Message;}
        return RedirectToAction(nameof(ReleaseSupervisorTasks));
    }

    private async Task<(int FumigationId,decimal TotalKg,decimal PreviousKg,decimal RemainingKg)?> ReadReleaseContextAsync(long id,short userId,long outlet,CancellationToken ct)
    {
        const string sql="""SELECT f.ID,f.Weight*CASE WHEN f.WeightUnit LIKE N'%طن%' THEN 1000.0 WHEN f.WeightUnit LIKE N'%جرام%' THEN .001 ELSE 1 END TotalKg,ISNULL(q.Released,0) PreviousKg FROM dbo.Im_Fumigation_Distribution d JOIN dbo.Im_Fumigation f ON f.ID=d.Fumigation_ID JOIN dbo.Im_CheckRequest cr ON cr.ID=f.Request_Id OUTER APPLY(SELECT SUM(ReleasedQuantity*CASE WHEN QuantityUnit LIKE N'%طن%' THEN 1000.0 WHEN QuantityUnit LIKE N'%جرام%' THEN .001 ELSE 1 END) Released FROM dbo.Im_Fumigation_Release_Request r WHERE r.Fumigation_ID=f.ID AND r.User_Deletion_Id IS NULL)q WHERE d.ID=@Id AND d.Supervisor_User_ID=@UserId AND d.User_Deletion_Id IS NULL AND f.Source_ResultStatus=4 AND EXISTS(SELECT 1 FROM dbo.Im_Fumigation_Distribution_Inspection i WHERE i.Distribution_ID=d.ID AND i.User_Deletion_Id IS NULL AND i.IsFinalInspection=1 AND i.InspectionStatus=1);""";
        await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand(sql,connection);Add(command,"@Id",SqlDbType.BigInt,id);Add(command,"@UserId",SqlDbType.SmallInt,userId);await using var reader=await command.ExecuteReaderAsync(ct);if(!await reader.ReadAsync(ct))return null;var total=Decimal(reader,"TotalKg");var previous=Decimal(reader,"PreviousKg");return(Int(reader,"ID"),total,previous,Math.Max(0,total-previous));
    }
}
