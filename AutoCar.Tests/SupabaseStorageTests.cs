using System.Net;
using AutoCar.Api.Services;
using Xunit;

namespace AutoCar.Tests;

public class SupabaseStorageTests
{
    private static readonly string Name = new string('A', 40) + ".png";

    [Theory]
    [InlineData(200, true)]
    [InlineData(404, false)]
    public async Task ExistsHandlesHeadWithoutAnotherRequest(int status, bool expected)
    {
        var calls = 0;
        using var client = new HttpClient(new Handler(request => {
            calls++;
            Assert.Equal(HttpMethod.Head, request.Method);
            return new((HttpStatusCode)status);
        }));

        Assert.Equal(expected, await Storage(client).Exists(Name));
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(400, "{\"code\":\"NoSuchKey\",\"error\":\"not_found\",\"statusCode\":\"404\"}")]
    [InlineData(404, "{\"code\":\"NoSuchKey\"}")]
    [InlineData(400, "{\"error\":\"not_found\",\"statusCode\":404}")]
    public async Task ExistsRecognizesMissingObjectAfterLegacyHead400(int status, string body)
    {
        var calls = 0;
        using var client = LegacyHeadClient(request => {
            calls++;
            return new((HttpStatusCode)status) { Content = new StringContent(body) };
        });

        Assert.False(await Storage(client).Exists(Name));
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(429)]
    [InlineData(500)]
    public async Task ExistsPreservesHeadErrors(int status)
    {
        var calls = 0;
        using var client = new HttpClient(new Handler(_ => {
            calls++;
            return new((HttpStatusCode)status);
        }));

        var exception = await Assert.ThrowsAsync<BusinessException>(() => Storage(client).Exists(Name));
        Assert.Equal(503, exception.Status);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(400, "{\"code\":\"NoSuchBucket\"}")]
    [InlineData(400, "{\"code\":\"InvalidRequest\"}")]
    [InlineData(400, "{\"code\":\"InvalidJWT\",\"error\":\"not_found\",\"statusCode\":404}")]
    [InlineData(400, "{\"error\":\"not_found\"}")]
    [InlineData(400, "<html>sb_secret_do_not_expose</html>")]
    [InlineData(400, "[]")]
    [InlineData(401, "{\"code\":\"NoSuchKey\"}")]
    [InlineData(403, "{\"code\":\"NoSuchKey\"}")]
    [InlineData(500, "{\"code\":\"NoSuchKey\"}")]
    public async Task ExistsDoesNotTreatOtherErrorsAsMissing(int status, string body)
    {
        using var client = LegacyHeadClient(_ => new((HttpStatusCode)status) { Content = new StringContent(body) });

        var exception = await Assert.ThrowsAsync<BusinessException>(() => Storage(client).Exists(Name));
        Assert.Equal(503, exception.Status);
        Assert.DoesNotContain("sb_secret", exception.Message);
        Assert.DoesNotContain(body, exception.Message);
    }

    [Fact]
    public async Task ExistsCanFindObjectOnFallbackWithoutReadingItsContents()
    {
        using var client = LegacyHeadClient(_ => new(HttpStatusCode.PartialContent) { Content = new UnreadableContent() });
        Assert.True(await Storage(client).Exists(Name));
    }

    private static SupabaseStorage Storage(HttpClient client) => new(client, new() { SecretKey = "sb_secret_test_only" });

    private static HttpClient LegacyHeadClient(Func<HttpRequestMessage, HttpResponseMessage> fallback) =>
        new(new Handler(request => {
            Assert.Equal("sb_secret_test_only", request.Headers.GetValues("apikey").Single());
            Assert.Null(request.Headers.Authorization);
            if (request.Method == HttpMethod.Head) return new(HttpStatusCode.BadRequest);
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal($"/storage/v1/object/car-images/{Name}", request.RequestUri!.AbsolutePath);
            Assert.Equal("bytes=0-0", request.Headers.Range!.ToString());
            return fallback(request);
        }));

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(send(request));
    }

    private sealed class UnreadableContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) => throw new InvalidOperationException("Exists must not download image data.");
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
    }
}
