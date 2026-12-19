using AutoCar.Api.Controllers;
using AutoCar.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace AutoCar.Tests;

public class LocalImageDownloadTests
{
    [Theory]
    [InlineData("png", "image/png")]
    [InlineData("jpg", "image/jpeg")]
    [InlineData("webp", "image/webp")]
    public async Task NewLocalUploadCanBeReadWithoutStaticFileProviderRefresh(string extension, string mime)
    {
        var root = Path.Combine(Path.GetTempPath(), "autocar-upload-test-" + Guid.NewGuid().ToString("N"));
        using var client = new HttpClient();
        var storage = Storage(root, client);
        var bytes = extension switch
        {
            "png" => Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a24kAAAAASUVORK5CYII="),
            "jpg" => new byte[] { 255, 216, 255, 224, 0, 16, 74, 70, 73, 70, 0, 1 },
            _ => System.Text.Encoding.ASCII.GetBytes("RIFF0000WEBP")
        };
        try
        {
            using var content = new MemoryStream(bytes);
            var url = await storage.Save(new FormFile(content, 0, bytes.Length, "file", "new-image." + extension), default);
            var controller = new StoredImagesController(storage);
            var result = Assert.IsType<PhysicalFileResult>(controller.Get(url[9..]));
            Assert.Equal(mime, result.ContentType);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(result.FileName));
            await storage.Delete(url[9..], default);
            Assert.IsType<NotFoundResult>(controller.Get(url[9..]));
        }
        finally
        {
            Assert.StartsWith(Path.Combine(Path.GetFullPath(Path.GetTempPath()), "autocar-upload-test-"), Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase);
            Assert.Matches("^autocar-upload-test-[a-f0-9]{32}$", Path.GetFileName(root));
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData("../secret.png")]
    [InlineData("not-an-upload.png")]
    public void LocalDownloadRejectsUnrecognizedFileNames(string name)
    {
        using var client = new HttpClient();
        var controller = new StoredImagesController(Storage(Path.GetTempPath(), client));
        Assert.Equal(400, Assert.Throws<BusinessException>(() => controller.Get(name)).Status);
    }

    private static ImageStorage Storage(string root, HttpClient client)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:Provider"] = "Local" }).Build();
        var settings = new SupabaseStorageSettings();
        return new ImageStorage(new TestEnvironment { ContentRootPath = root, WebRootPath = Path.Combine(root, "wwwroot") }, config, new SupabaseStorage(client, settings), settings);
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "AutoCar.Tests";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
