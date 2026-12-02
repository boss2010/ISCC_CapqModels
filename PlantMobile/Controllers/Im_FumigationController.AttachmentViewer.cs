using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PlantMobile.Models;

namespace PlantMobile.Controllers;

public sealed partial class Im_FumigationController
{
    [HttpGet("Attachments")]
    public async Task<IActionResult> Attachments(int fumigationId, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return RedirectToAction("Index", "Login");
        var outletId = await ReadOutletIdAsync(userId, ct);
        var header = await ReadDistributionHeaderAsync(fumigationId, userId, outletId, ct);
        if (header is null) return NotFound();
        return View(new FumigationAttachmentsPageVm
        {
            FumigationId = fumigationId, RequestNumber = header.Value.RequestNumber, LotNumber = header.Value.LotNumber,
            Attachments = await ReadFumigationAttachmentsAsync(fumigationId, ct)
        });
    }

    [HttpGet("OpenAttachment")]
    public async Task<IActionResult> OpenAttachment(int fumigationId, string path, CancellationToken ct)
    {
        if (!TryReadUser(out var userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(path) || path.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(path)) return BadRequest();
        var outletId = await ReadOutletIdAsync(userId, ct);
        if (await ReadDistributionHeaderAsync(fumigationId, userId, outletId, ct) is null) return NotFound();
        var allowed = (await ReadFumigationAttachmentsAsync(fumigationId, ct)).Any(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase));
        if (!allowed) return NotFound();
        var root = string.IsNullOrWhiteSpace(_environment.WebRootPath) ? Path.Combine(_environment.ContentRootPath,"wwwroot") : _environment.WebRootPath;
        var resolved = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(resolved)) return NotFound("المرفق غير موجود على خادم التطبيق.");
        return PhysicalFile(resolved, PlantMobile.Infrastructure.ImportAttachmentFiles.ContentType(resolved, null));
    }

    private async Task<IReadOnlyList<FumigationAttachmentVm>> ReadFumigationAttachmentsAsync(int fumigationId, CancellationToken ct)
    {
        const string sql = """
            SELECT AttachmentPath,SourceName,UserId,CreatedAt FROM (
              SELECT f.Attachments AttachmentPath,N'إنشاء الطلب' SourceName,f.User_Creation_Id UserId,f.User_Creation_Date CreatedAt FROM dbo.Im_Fumigation f WHERE f.ID=@Id
              UNION ALL SELECT d.Attachments,N'شاشة التوزيع',d.User_Creation_Id,d.User_Creation_Date FROM dbo.Im_Fumigation_Distribution d WHERE d.Fumigation_ID=@Id AND d.User_Deletion_Id IS NULL
              UNION ALL SELECT i.Attachments,N'شاشة المعاينة',i.User_Creation_Id,i.User_Creation_Date FROM dbo.Im_Fumigation_Distribution_Inspection i JOIN dbo.Im_Fumigation_Distribution d ON d.ID=i.Distribution_ID WHERE d.Fumigation_ID=@Id AND i.User_Deletion_Id IS NULL
              UNION ALL SELECT r.Attachments,N'تسجيل النتيجة',r.User_Creation_Id,r.User_Creation_Date FROM dbo.Im_Fumigation_Distribution_Result r JOIN dbo.Im_Fumigation_Distribution d ON d.ID=r.Distribution_ID WHERE d.Fumigation_ID=@Id AND r.User_Deletion_Id IS NULL
              UNION ALL SELECT e.Attachments,CASE WHEN f.Source_ResultStatus=3 THEN N'تسجيل الإعدام' ELSE N'تسجيل إعادة التصدير' END,e.UserId,e.CreatedAt FROM dbo.Im_Fumigation_Execution e JOIN dbo.Im_Fumigation_Distribution d ON d.ID=e.Distribution_ID JOIN dbo.Im_Fumigation f ON f.ID=d.Fumigation_ID WHERE f.ID=@Id
              UNION ALL SELECT a.AttachmentPath,N'ملاحظات الموزع',m.UserId,m.CreatedAt FROM dbo.Im_Fumigation_Distribution_Message_Attachment a JOIN dbo.Im_Fumigation_Distribution_Message m ON m.ID=a.Message_ID JOIN dbo.Im_Fumigation_Distribution d ON d.ID=m.Distribution_ID WHERE d.Fumigation_ID=@Id
            ) a WHERE NULLIF(LTRIM(RTRIM(AttachmentPath)),N'') IS NOT NULL ORDER BY CreatedAt DESC;
            """;
        var raw=new List<(string Path,string Source,int? User,DateTime? At)>();
        await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);await using var command=new SqlCommand(sql,connection);Add(command,"@Id",SqlDbType.Int,fumigationId);
        await using var reader=await command.ExecuteReaderAsync(ct);while(await reader.ReadAsync(ct)) raw.Add((Text(reader,"AttachmentPath"),Text(reader,"SourceName"),NullableInt(reader,"UserId"),Date(reader,"CreatedAt")));
        var names=await ReadUserNamesAsync(raw.Where(x=>x.User.HasValue).Select(x=>x.User!.Value),ct);
        return raw.Select(x=>new FumigationAttachmentVm{Path=x.Path,Source=x.Source,Uploader=x.User.HasValue && names.TryGetValue(x.User.Value,out var name)?name:"غير مسجل",UploadedAt=x.At}).ToArray();
    }

    private async Task<Dictionary<int,string>> ReadUserNamesAsync(IEnumerable<int> ids,CancellationToken ct)
    {
        var values=ids.Distinct().ToArray();var result=new Dictionary<int,string>();if(values.Length==0)return result;
        await using var connection=new SqlConnection(_connectionString);await connection.OpenAsync(ct);var parameters=values.Select((_,i)=>"@p"+i).ToArray();await using var command=new SqlCommand($"SELECT Id,FullName FROM dbPrivilage.dbo.PR_User WHERE Id IN ({string.Join(',',parameters)})",connection);for(var i=0;i<values.Length;i++)Add(command,parameters[i],SqlDbType.Int,values[i]);await using var reader=await command.ExecuteReaderAsync(ct);while(await reader.ReadAsync(ct))result[Int(reader,"Id")]=Text(reader,"FullName");return result;
    }
}
