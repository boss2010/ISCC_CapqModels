using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PlantMobile.Models;

namespace PlantMobile.Controllers;

public sealed partial class Im_FumigationController
{
    [HttpGet("ReleasePrint")]
    public async Task<IActionResult> ReleasePrint(long distributionId,CancellationToken ct)
    {
        if(!TryReadUser(out var userId))return RedirectToAction("Index","Login");var outlet=await ReadOutletIdAsync(userId,ct);var context=await ReadReleaseContextAsync(distributionId,userId,outlet,ct);if(context is null)return NotFound();
        const string sql="""SELECT TOP(1) cr.CheckRequest_Number,lot.Lot_Number,COALESCE(d.InspectionRequestItem,N'') Item,COALESCE(d.InspectionRequestOrigin,N'') Origin,r.StakeholderName,r.CustomsCertificateNumber,r.User_Creation_Date,r.ReleasedQuantity*CASE WHEN r.QuantityUnit LIKE N'%طن%' THEN 1000.0 WHEN r.QuantityUnit LIKE N'%جرام%' THEN .001 ELSE 1 END ReleasedKg FROM dbo.Im_Fumigation_Distribution d JOIN dbo.Im_Fumigation f ON f.ID=d.Fumigation_ID JOIN dbo.Im_CheckRequest cr ON cr.ID=f.Request_Id LEFT JOIN dbo.Im_CheckRequest_Items_Lot_Category lot ON lot.ID=f.Lot_Category_ID LEFT JOIN dbo.Im_Fumigation_Release_Request r ON r.Fumigation_ID=f.ID AND r.User_Deletion_Id IS NULL WHERE d.ID=@Id ORDER BY r.ID DESC;""";
        await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand(sql,connection);Add(command,"@Id",SqlDbType.BigInt,distributionId);await using var reader=await command.ExecuteReaderAsync(ct);if(!await reader.ReadAsync(ct))return NotFound();
        return View(new FumigationReleasePrintVm{RequestNumber=Text(reader,"CheckRequest_Number"),LotNumber=Text(reader,"Lot_Number"),Item=Text(reader,"Item"),Origin=Text(reader,"Origin"),TotalKg=context.Value.TotalKg,ReleasedKg=context.Value.PreviousKg,RemainingKg=context.Value.RemainingKg,Stakeholder=Text(reader,"StakeholderName"),Certificate=Text(reader,"CustomsCertificateNumber"),ReleasedAt=Date(reader,"User_Creation_Date")});
    }
}
