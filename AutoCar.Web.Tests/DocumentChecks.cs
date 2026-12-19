using System.Net;
using System.Security.Claims;
using System.Text.Json;
using AutoCar.Shared.Contracts;
using AutoCar.Web.Controllers;
using AutoCar.Web.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

internal static class DocumentChecks
{
    public static async Task<int> Run()
    {
        var failed=0;
        void Report(string name,bool pass) { Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");if(!pass)failed++; }
        var document=new OrderDocumentDto {
            Id=42,Status="Pending",PaymentStatus="Partial",Total=200,Customer="<script>alert('buyer')</script>",
            CreatedAt=new DateTimeOffset(2026,12,20,18,0,0,TimeSpan.Zero),
            PaymentDueAt=new DateTimeOffset(2026,12,28,18,0,0,TimeSpan.Zero),
            DeliveryDueAt=new DateTimeOffset(2026,12,30,18,0,0,TimeSpan.Zero),WarrantyMonths=36,
            Items=[new("TEST","Xe <img src=x>",2026,2,100)],Payments=[new(50,"REF-42",DateTimeOffset.UtcNow)]
        };
        var context=new DefaultHttpContext();
        var vault=new SessionVault();
        var api=new AutoCarClient(new HttpClient(new Handler(request=> {
            if(request.RequestUri!.AbsolutePath is not ("/api/orders/42/invoice" or "/api/orders/42/contract"))throw new Exception("Wrong document API path");
            return new(HttpStatusCode.OK) { Content=new StringContent(JsonSerializer.Serialize(document,AutoCarClient.Json)) };
        })) { BaseAddress=new Uri("http://documents.test/") },new HttpContextAccessor { HttpContext=context },vault);
        var controller=new DocumentsController(api) { ControllerContext=new() { HttpContext=context } };
        Report("Unknown document types are rejected",await controller.Print(42,"unknown") is NotFoundResult);
        var result=(ViewResult)await controller.Print(42,"hoa-don");
        Report("Invoice uses authorized order API and typed model",result.Model is OrderDocumentDto { Id:42,Total:200 });
        var denied=new AutoCarClient(new HttpClient(new Handler(_=>new(HttpStatusCode.NotFound) { Content=new StringContent("{}") }))
            { BaseAddress=new Uri("http://documents.test/") },new HttpContextAccessor(),vault);
        Report("Inaccessible documents return 404",await new DocumentsController(denied).Print(42,"hop-dong") is NotFoundResult);

        var builder=WebApplication.CreateBuilder(new WebApplicationOptions {
            ApplicationName=typeof(DocumentsController).Assembly.FullName,
            ContentRootPath=Path.Combine(Directory.GetCurrentDirectory(),"AutoCar.Web"),EnvironmentName="Development"
        });
        builder.WebHost.UseWebRoot("wwwroot");
        builder.Services.AddControllersWithViews();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        await using var app=builder.Build();
        using var scope=app.Services.CreateScope();
        var services=scope.ServiceProvider;
        var http=new DefaultHttpContext { RequestServices=services,
            User=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role,"Customer")],"test")) };
        var action=new ActionContext(http,new RouteData(),new ActionDescriptor());
        var engine=services.GetRequiredService<ICompositeViewEngine>();
        var view=engine.GetView(null,"/Views/Documents/Print.cshtml",true);
        if(!view.Success)throw new Exception("Print view unavailable: "+string.Join(",",view.SearchedLocations));
        async Task<string> Render(bool contract)
        {
            var data=new ViewDataDictionary<OrderDocumentDto>(new EmptyModelMetadataProvider(),new ModelStateDictionary()) { Model=document };
            data["IsContract"]=contract;
            using var writer=new StringWriter();
            await view.View.RenderAsync(new ViewContext(action,view.View,data,
                new TempDataDictionary(http,services.GetRequiredService<ITempDataProvider>()),writer,new HtmlHelperOptions()));
            return WebUtility.HtmlDecode(writer.ToString());
        }
        var invoice=await Render(false);
        var contract=await Render(true);
        Report("Invoice and contract render with stable document numbers",invoice.Contains("HD-000042")&&contract.Contains("HDMX-000042"));
        Report("Print view shows all three terms in Vietnam time",contract.Contains("29/12/2026")&&contract.Contains("31/12/2026")&&contract.Contains("36 tháng"));
        Report("Print view includes payment details and marks a pending draft",invoice.Contains("REF-42")&&invoice.Contains("150 VNĐ")&&contract.Contains("BẢN DỰ THẢO"));
        Report("Print view exposes browser print and customer navigation",invoice.Contains("id=\"print-document\"")&&invoice.Contains("/tai-khoan#documents")&&invoice.Contains("Không thay thế hóa đơn điện tử"));
        // Inspect raw encoded output: decoding above is only for Vietnamese assertions.
        var encodedData=new ViewDataDictionary<OrderDocumentDto>(new EmptyModelMetadataProvider(),new ModelStateDictionary()) { Model=document };
        encodedData["IsContract"]=false;
        using var raw=new StringWriter();
        await view.View.RenderAsync(new ViewContext(action,view.View,encodedData,
            new TempDataDictionary(http,services.GetRequiredService<ITempDataProvider>()),raw,new HtmlHelperOptions()));
        Report("Buyer and vehicle text is HTML escaped in printable documents",!raw.ToString().Contains("<script>alert")&&!raw.ToString().Contains("<img src=x>"));
        return failed;
    }

    private sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)=>Task.FromResult(send(request));
    }
}
