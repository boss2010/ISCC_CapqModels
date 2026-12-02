using System.Data;
using System.Security;
using System.Xml.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PlantMobile.Models;

namespace PlantMobile.Controllers;

public sealed partial class Im_FumigationController
{
    [HttpGet("Messages")]
    public async Task<IActionResult> Messages(long distributionId, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index","Login");
        var outletId=await ReadOutletIdAsync(userId,ct);var header=await ReadMessageHeaderAsync(distributionId,userId,outletId,ct);if(header is null)return NotFound();
        var messages=await ReadMessagesAsync(distributionId,ct);await MarkMessagesReadAsync(distributionId,messages.LastOrDefault()?.Id??0,userId,outletId,ct);
        return View(new FumigationMessagesPageVm{FumigationId=header.Value.FumigationId,DistributionId=distributionId,RequestNumber=header.Value.RequestNumber,LotNumber=header.Value.LotNumber,Messages=messages});
    }

    [HttpPost("SendMessage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendMessage(FumigationMessageInputVm input,CancellationToken ct)
    {
        if(!TryReadUser(out var userId))return RedirectToAction("Index","Login");
        var outletId=await ReadOutletIdAsync(userId,ct);
        try
        {
            if(await ReadMessageHeaderAsync(input.DistributionId,userId,outletId,ct) is null) return NotFound();
            if(string.IsNullOrWhiteSpace(input.MessageText) && (input.Attachment is null || input.Attachment.Length==0))throw new InvalidOperationException("أدخل ملاحظة أو أرفق ملفًا.");
            var path=await SaveFumigationAttachmentAsync(input.Attachment,"message",ct);
            var xml=path is null ? new XDocument(new XElement("files")) : new XDocument(new XElement("files",new XElement("file",path)));
            await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand("dbo.Save_Im_Fumigation_Distribution_Message",connection){CommandType=CommandType.StoredProcedure};
            Add(command,"@Distribution_ID",SqlDbType.BigInt,input.DistributionId);Add(command,"@MessageText",SqlDbType.NVarChar,input.MessageText?.Trim(),2000);Add(command,"@UserId",SqlDbType.Int,userId);Add(command,"@OutletId",SqlDbType.BigInt,outletId);Add(command,"@AttachmentPaths",SqlDbType.Xml,xml.ToString(SaveOptions.DisableFormatting));await command.ExecuteNonQueryAsync(ct);
            TempData["WorkflowSuccess"]="تم إرسال الملاحظة.";
        }
        catch(Exception ex) when(ex is InvalidOperationException or SqlException){TempData["WorkflowError"]=ex is SqlException ? "تعذر إرسال الملاحظة." : ex.Message;}
        return RedirectToAction(nameof(Messages),new{distributionId=input.DistributionId});
    }

    [HttpGet("UnreadMessages")]
    public async Task<IActionResult> UnreadMessages(long distributionId,CancellationToken ct)
    {
        if(!TryReadUser(out var userId))return Unauthorized();var outletId=await ReadOutletIdAsync(userId,ct);if(await ReadMessageHeaderAsync(distributionId,userId,outletId,ct) is null)return NotFound();
        const string sql="""SELECT COUNT(*) FROM dbo.Im_Fumigation_Distribution_Message m LEFT JOIN dbo.Im_Fumigation_Distribution_Message_Read r ON r.Distribution_ID=m.Distribution_ID AND r.UserId=@UserId WHERE m.Distribution_ID=@Id AND m.UserId<>@UserId AND m.ID>ISNULL(r.LastReadMessageId,0);""";
        await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand(sql,connection);Add(command,"@Id",SqlDbType.BigInt,distributionId);Add(command,"@UserId",SqlDbType.SmallInt,userId);return Json(new{count=Convert.ToInt32(await command.ExecuteScalarAsync(ct))});
    }

    private async Task<(int FumigationId,string RequestNumber,string LotNumber)?> ReadMessageHeaderAsync(long id,short userId,long outletId,CancellationToken ct)
    {
        const string sql="""SELECT f.ID,cr.CheckRequest_Number,lot.Lot_Number FROM dbo.Im_Fumigation_Distribution d JOIN dbo.Im_Fumigation f ON f.ID=d.Fumigation_ID JOIN dbo.Im_CheckRequest cr ON cr.ID=f.Request_Id LEFT JOIN dbo.Im_CheckRequest_Items_Lot_Category lot ON lot.ID=f.Lot_Category_ID WHERE d.ID=@Id AND d.User_Deletion_Id IS NULL AND f.User_Deletion_Id IS NULL AND (d.Supervisor_User_ID=@UserId OR f.User_Creation_Id=@UserId OR cr.Outlet_ID=@OutletId OR @OutletId=0);""";
        await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand(sql,connection);Add(command,"@Id",SqlDbType.BigInt,id);Add(command,"@UserId",SqlDbType.SmallInt,userId);Add(command,"@OutletId",SqlDbType.BigInt,outletId);await using var reader=await command.ExecuteReaderAsync(ct);return await reader.ReadAsync(ct)?(Int(reader,"ID"),Text(reader,"CheckRequest_Number"),Text(reader,"Lot_Number")):null;
    }

    private async Task<IReadOnlyList<FumigationMessageVm>> ReadMessagesAsync(long id,CancellationToken ct)
    {
        const string sql="""SELECT m.ID,m.MessageText,m.UserId,m.CreatedAt,a.AttachmentPath FROM dbo.Im_Fumigation_Distribution_Message m LEFT JOIN dbo.Im_Fumigation_Distribution_Message_Attachment a ON a.Message_ID=m.ID WHERE m.Distribution_ID=@Id ORDER BY m.ID;""";
        var rows=new Dictionary<long,(string Text,int User,DateTime? At,List<string> Attachments)>();await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand(sql,connection);Add(command,"@Id",SqlDbType.BigInt,id);await using var reader=await command.ExecuteReaderAsync(ct);while(await reader.ReadAsync(ct)){var key=Long(reader,"ID");if(!rows.TryGetValue(key,out var x))x=(Text(reader,"MessageText"),Int(reader,"UserId"),Date(reader,"CreatedAt"),new());if(!reader.IsDBNull(reader.GetOrdinal("AttachmentPath")))x.Attachments.Add(Text(reader,"AttachmentPath"));rows[key]=x;}var names=await ReadUserNamesAsync(rows.Values.Select(x=>x.User),ct);return rows.Select(x=>new FumigationMessageVm{Id=x.Key,Text=x.Value.Text,Sender=names.GetValueOrDefault(x.Value.User,"غير مسجل"),CreatedAt=x.Value.At,Attachments=x.Value.Attachments}).ToArray();
    }

    private async Task MarkMessagesReadAsync(long id,long last,short userId,long outletId,CancellationToken ct)
    { if(last<=0)return;await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand("dbo.Mark_Im_Fumigation_Messages_Read",connection){CommandType=CommandType.StoredProcedure};Add(command,"@DistributionId",SqlDbType.BigInt,id);Add(command,"@LastMessageId",SqlDbType.BigInt,last);Add(command,"@UserId",SqlDbType.Int,userId);Add(command,"@OutletId",SqlDbType.BigInt,outletId);await command.ExecuteNonQueryAsync(ct); }
}
