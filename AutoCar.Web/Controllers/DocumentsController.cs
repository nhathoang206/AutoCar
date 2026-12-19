using AutoCar.Shared.Contracts;
using AutoCar.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoCar.Web.Controllers;

[Authorize(Roles="Admin,Sales,Customer"),Route("chung-tu")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public class DocumentsController(AutoCarClient api) : Controller
{
    [HttpGet("{id:int}/{kind}")]
    public async Task<IActionResult> Print(int id,string kind)
    {
        if(kind is not ("hoa-don" or "hop-dong"))return NotFound();
        try
        {
            var resource=kind=="hop-dong"?"contract":"invoice";
            var document=await api.Get<OrderDocumentDto>($"orders/{id}/{resource}");
            ViewBag.IsContract=kind=="hop-dong";
            return View(document);
        }
        catch(ApiException e) when(e.Status==404) { return NotFound(); }
        catch(ApiException e) when(e.Status==403) { return Forbid(); }
        catch(ApiException e) when(e.Status==401) { return Challenge(); }
    }
}
