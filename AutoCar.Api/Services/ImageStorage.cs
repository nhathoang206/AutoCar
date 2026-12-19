using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using AutoCar.Api.Data;

namespace AutoCar.Api.Services;

public sealed class SupabaseStorageSettings
{
    public string Url { get; set; } = "https://ilcvnxjlyigzucllvakq.supabase.co";
    public string Bucket { get; set; } = "car-images";
    public string SecretKey { get; set; } = "";

    public void Validate(bool requireSecret)
    {
        if (!Uri.TryCreate(Url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            throw new CloudOperationException("Supabase:Url must be an HTTPS project origin.");
        if (!Regex.IsMatch(Bucket, "^[a-z0-9][a-z0-9-]{0,62}$"))
            throw new CloudOperationException("Configure a valid Supabase:Bucket.");
        if (requireSecret && (!SecretKey.StartsWith("sb_secret_", StringComparison.Ordinal) || SecretKey.Contains("YOUR_", StringComparison.Ordinal)))
            throw new CloudOperationException("Configure Supabase:SecretKey with the backend sb_secret_ key using local settings or User Secrets.");
    }

    public string PublicUrl(string name)
    {
        ImageStorage.ValidateName(name);
        return $"{Url.TrimEnd('/')}/storage/v1/object/public/{Bucket}/{Uri.EscapeDataString(name)}";
    }
}

public sealed class SupabaseStorage(HttpClient client, SupabaseStorageSettings settings)
{
    public async Task Upload(string name, Stream content, string mime, CancellationToken cancellationToken = default)
    {
        ImageStorage.ValidateName(name);
        settings.Validate(requireSecret: true);
        using var request = Request(HttpMethod.Post, $"object/{settings.Bucket}/{Uri.EscapeDataString(name)}");
        request.Content = new StreamContent(content);
        request.Content.Headers.ContentType = new(mime);
        request.Headers.TryAddWithoutValidation("x-upsert", "false");
        using var response = await client.SendAsync(request, cancellationToken);
        await EnsureSuccess(response);
    }

    public async Task<bool> Exists(string name, CancellationToken cancellationToken = default)
    {
        ImageStorage.ValidateName(name);
        settings.Validate(requireSecret: true);
        using var request = Request(HttpMethod.Head, $"object/{settings.Bucket}/{Uri.EscapeDataString(name)}");
        using var response = await client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            // Some Storage versions return 400 for a missing object on HEAD, without an error body.
            // A ranged GET exposes the error code and avoids downloading the image if it exists.
            using var probe = Request(HttpMethod.Get, $"object/{settings.Bucket}/{Uri.EscapeDataString(name)}");
            probe.Headers.Range = new RangeHeaderValue(0, 0);
            using var result = await client.SendAsync(probe, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (await IsMissingObject(result, cancellationToken)) return false;
            await EnsureSuccess(result);
            return true;
        }
        await EnsureSuccess(response);
        return true;
    }

    private static async Task<bool> IsMissingObject(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode is not (HttpStatusCode.BadRequest or HttpStatusCode.NotFound)) return false;
        try
        {
            var error = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            if (error.ValueKind != JsonValueKind.Object) return false;
            if (error.TryGetProperty("code", out var code))
                return code.ValueKind == JsonValueKind.String && code.GetString() == "NoSuchKey";
            return error.TryGetProperty("error", out var legacy) && legacy.ValueKind == JsonValueKind.String &&
                legacy.GetString() == "not_found" && error.TryGetProperty("statusCode", out var status) && status.ToString() == "404";
        }
        catch (JsonException) { return false; }
    }

    public async Task Delete(string name, CancellationToken cancellationToken = default)
    {
        ImageStorage.ValidateName(name);
        settings.Validate(requireSecret: true);
        using var request = Request(HttpMethod.Delete, $"object/{settings.Bucket}");
        request.Content = JsonContent.Create(new { prefixes = new[] { name } });
        using var response = await client.SendAsync(request, cancellationToken);
        await EnsureSuccess(response);
    }

    private HttpRequestMessage Request(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, $"{settings.Url.TrimEnd('/')}/storage/v1/{path}");
        // New secret keys are opaque API keys. Sending them as Bearer JWT produces Invalid JWT.
        request.Headers.Add("apikey", settings.SecretKey);
        return request;
    }

    private static Task EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            // Never copy provider bodies, headers, credentials or exception messages into API responses/logs.
            throw new BusinessException(503, $"Supabase Storage chưa sẵn sàng (HTTP {(int)response.StatusCode}). Kiểm tra cấu hình bucket và khóa backend.");
        return Task.CompletedTask;
    }
}

public sealed class ImageStorage(IWebHostEnvironment environment, IConfiguration config, SupabaseStorage cloud, SupabaseStorageSettings settings)
{
    public const long MaximumUploadBytes = 4 * 1024 * 1024;
    public bool IsCloud => UsesCloud(config);
    public static bool UsesCloud(IConfiguration config)
    {
        var provider = config["Storage:Provider"] ?? (DatabaseConfiguration.IsPostgres(config) ? "Supabase" : "Local");
        if (provider is not ("Supabase" or "Local")) throw new CloudOperationException("Storage:Provider must be Local or Supabase.");
        if (DatabaseConfiguration.IsPostgres(config) && provider == "Local")
            throw new CloudOperationException("PostgreSQL Cloud requires Storage:Provider=Supabase so images are shared.");
        return provider == "Supabase";
    }

    public static void ValidateName(string name)
    {
        if (!Regex.IsMatch(name, "\\A[A-F0-9]{40}\\.(jpg|png|webp)\\z"))
            throw new BusinessException(400, "Tên ảnh không hợp lệ.");
    }

    public static bool IsImagePath(string? value, bool allowCatalog = true) => value != null &&
        (Regex.IsMatch(value, "\\A/uploads/[A-F0-9]{40}\\.(jpg|png|webp)\\z") ||
         (allowCatalog && Regex.IsMatch(value, "\\A/catalog/[a-z0-9-]+\\.webp\\z")));

    public static async Task<(string Extension, string Mime)> ValidateContent(Stream stream, string fileName, long length)
    {
        if (length is < 12 or > MaximumUploadBytes) throw new BusinessException(400, "Ảnh phải nhỏ hơn hoặc bằng 4 MB.");
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext == ".jpeg") ext = ".jpg";
        var header = new byte[12];
        try { await stream.ReadExactlyAsync(header); }
        catch (EndOfStreamException) { throw new BusinessException(400, "Nội dung ảnh không đúng định dạng."); }
        var valid = ext switch {
            ".jpg" => header[0] == 255 && header[1] == 216 && header[2] == 255,
            ".png" => header.AsSpan(0, 8).SequenceEqual(new byte[] { 137,80,78,71,13,10,26,10 }),
            ".webp" => System.Text.Encoding.ASCII.GetString(header, 0, 4) == "RIFF" && System.Text.Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
            _ => false
        };
        if (!valid) throw new BusinessException(400, "Chỉ nhận ảnh JPG, PNG, WebP có nội dung đúng định dạng.");
        return (ext, ext == ".jpg" ? "image/jpeg" : ext == ".png" ? "image/png" : "image/webp");
    }

    public async Task<string> Save(IFormFile file, CancellationToken cancellationToken)
    {
        (string Extension, string Mime) type;
        await using (var check = file.OpenReadStream()) type = await ValidateContent(check, file.FileName, file.Length);
        var name = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)) + type.Extension;
        await using var content = file.OpenReadStream();
        if (IsCloud) await cloud.Upload(name, content, type.Mime, cancellationToken);
        else
        {
            var path = LocalPath(name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var target = File.Create(path);
            await content.CopyToAsync(target, cancellationToken);
        }
        // Stable logical path preserves all existing DTOs, views, CSS and Web media proxy routes.
        return "/uploads/" + name;
    }

    public string PublicUrl(string name) => settings.PublicUrl(name);
    public string LocalPath(string name)
    {
        ValidateName(name);
        return Path.Combine(environment.ContentRootPath, "wwwroot", "uploads", name);
    }
    public async Task Delete(string name, CancellationToken cancellationToken)
    {
        ValidateName(name);
        if (IsCloud) await cloud.Delete(name, cancellationToken);
        else File.Delete(LocalPath(name));
    }
}
