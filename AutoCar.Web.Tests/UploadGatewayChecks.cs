using System.Net;
using System.Net.Http.Headers;
using System.Text;
using AutoCar.Web.Controllers;
using AutoCar.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

internal static class UploadGatewayChecks
{
    public static async Task<int> Run()
    {
        var failed = 0;
        var image = Encoding.ASCII.GetBytes("RIFF0000WEBPupload-regression");
        using var multipart = new MultipartFormDataContent();
        var file = new ByteArrayContent(image);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/webp");
        multipart.Add(file, "file", "toyota-vios.webp");
        var body = await multipart.ReadAsByteArrayAsync();
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.ContentType = multipart.Headers.ContentType!.ToString();
        context.Request.ContentLength = body.Length;
        context.Request.Body = new NonSeekableStream(new MemoryStream(body));
        // MVC's form value providers can parse multipart before the gateway action runs.
        await context.Request.ReadFormAsync();
        var forwarded = false;
        var gateway = Create(context, new Handler(async request =>
        {
            var upstream = new DefaultHttpContext();
            upstream.Request.ContentType = request.Content!.Headers.ContentType!.ToString();
            upstream.Request.Body = new MemoryStream(await request.Content.ReadAsByteArrayAsync());
            var form = await upstream.Request.ReadFormAsync();
            var uploaded = form.Files.GetFile("file");
            using var bytes = new MemoryStream();
            if (uploaded != null) await uploaded.CopyToAsync(bytes);
            forwarded = uploaded?.FileName == "toyota-vios.webp" &&
                uploaded.ContentType == "image/webp" && bytes.ToArray().SequenceEqual(image);
            return new HttpResponseMessage(HttpStatusCode.Created)
                { Content = new StringContent("{\"url\":\"/uploads/test.webp\"}") };
        }));
        try
        {
            await gateway.Forward("uploads");
            Report("Multipart file survives MVC form parsing", forwarded && context.Response.StatusCode == 201);
        }
        catch (Exception error)
        {
            Report("Multipart file survives MVC form parsing", false, error.GetType().Name);
        }

        var json = "{\"name\":\"Xe thử\"}";
        var jsonContext = new DefaultHttpContext();
        jsonContext.Request.Method = "PUT";
        jsonContext.Request.ContentType = "application/json";
        jsonContext.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var jsonForwarded = false;
        var jsonGateway = Create(jsonContext, new Handler(async request =>
        {
            jsonForwarded = await request.Content!.ReadAsStringAsync() == json;
            return new HttpResponseMessage(HttpStatusCode.NoContent) { Content = new StringContent("") };
        }));
        await jsonGateway.Forward("cars/1");
        Report("JSON updates still pass through the gateway", jsonForwarded && jsonContext.Response.StatusCode == 204);
        return failed;

        void Report(string name, bool pass, string? detail = null)
        {
            Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}{(detail == null ? "" : $" ({detail})")}");
            if (!pass) failed++;
        }
    }

    private static GatewayController Create(HttpContext context, HttpMessageHandler handler) =>
        new(new AutoCarClient(new HttpClient(handler) { BaseAddress = new Uri("http://upload.test/") },
            new HttpContextAccessor(), new SessionVault()))
        { ControllerContext = new ControllerContext { HttpContext = context } };

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => send(request);
    }

    private sealed class NonSeekableStream(Stream inner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default) => inner.ReadAsync(buffer, token);
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }
}
