using AutoCar.Web.Services;
using Microsoft.AspNetCore.Mvc;
namespace AutoCar.Web.Controllers;
[Route("gateway")]
public class GatewayController(AutoCarClient api) : Controller
{
    private static readonly HashSet<string> Allowed=["brands","cars","car-models","car-variants","favorites","orders","test-drive-bookings","quote-requests","reviews","dashboard","users","uploads","notifications","public"];
    [HttpGet("{**path}"),HttpPost("{**path}"),HttpPut("{**path}"),HttpDelete("{**path}")]
    public async Task<IActionResult> Forward(string path)
    {
        var root=path.Split('/')[0];if(!Allowed.Contains(root)&&path is not ("auth/me" or "auth/change-password"))return NotFound();
        if(path.Contains(".."))return BadRequest();
        HttpContent? content=null;
        if(Request.Method!="GET")
        {
            // Global AutoValidateAntiforgeryToken validates all non-GET gateway calls.
            if(Request.HasFormContentType)
            {
                // MVC may already have consumed the request body while binding form values.
                // Rebuild multipart from the parsed form instead of forwarding an exhausted stream.
                var form=await Request.ReadFormAsync(Request.HttpContext.RequestAborted);
                var multipart=new MultipartFormDataContent();
                content=multipart;
                foreach(var field in form)
                    foreach(var value in field.Value)
                        multipart.Add(new StringContent(value??""),field.Key);
                foreach(var file in form.Files)
                {
                    var part=new StreamContent(file.OpenReadStream());
                    if(System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(file.ContentType,out var type))
                        part.Headers.ContentType=type;
                    multipart.Add(part,file.Name,file.FileName);
                }
            }
            else
            {
                content=new StreamContent(Request.Body);
                content.Headers.ContentType=System.Net.Http.Headers.MediaTypeHeaderValue.Parse(Request.ContentType??"application/json");
            }
        }
        using var forwardedContent=content;
        try
        {
            using var response=await api.Send(new HttpMethod(Request.Method),path+Request.QueryString,content);
            var bytes=await response.Content.ReadAsByteArrayAsync();
            Response.StatusCode=(int)response.StatusCode;
            if(response.Content.Headers.ContentDisposition!=null)Response.Headers.ContentDisposition=response.Content.Headers.ContentDisposition.ToString();
            return File(bytes,response.Content.Headers.ContentType?.ToString()??"application/json");
        }
        catch(ApiException e){return StatusCode(e.Status,new{title=e.Message});}
        catch(HttpRequestException){return StatusCode(503,new{title="API chưa sẵn sàng. Hãy kiểm tra AutoCar.Api và SQL Server."});}
    }
}
