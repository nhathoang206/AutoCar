using AutoCar.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace AutoCar.Api.Data;

public static class LocalImageTransfer
{
    public static async Task Run(IServiceProvider services, IConfiguration config, PostgresDbContext db, IHostEnvironment environment, bool apply)
    {
        var configured = config["Cloud:LocalUploadDirectory"];
        var directory = Path.GetFullPath(string.IsNullOrWhiteSpace(configured) ? Path.Combine(environment.ContentRootPath, "wwwroot", "uploads") : configured);
        var cloud = services.GetRequiredService<SupabaseStorage>();
        var paths = (await db.CarImages.Select(x => x.Url).ToListAsync())
            .Concat(await db.Brands.Where(x => x.LogoUrl != null).Select(x => x.LogoUrl!).ToListAsync())
            .Where(x => x.StartsWith("/uploads/", StringComparison.Ordinal)).Distinct().OrderBy(x => x).ToArray();
        var missing = 0; var existing = 0; var copied = 0;
        foreach (var url in paths)
        {
            var name = url["/uploads/".Length..];
            ImageStorage.ValidateName(name);
            if (await cloud.Exists(name)) { existing++; continue; }
            if (!Directory.Exists(directory))
                throw new CloudOperationException("Configure Cloud:LocalUploadDirectory pointing to the original wwwroot/uploads directory or its backup.");
            var file = Path.Combine(directory, name);
            if (!File.Exists(file)) { missing++; Console.WriteLine($"Missing local file {name}. Restore it from its original machine/backup."); continue; }
            await using var content = File.OpenRead(file);
            var type = await ImageStorage.ValidateContent(content, name, content.Length);
            if (apply)
            {
                content.Position = 0;
                // No upsert. A concurrent/existing object is never overwritten.
                await cloud.Upload(name, content, type.Mime);
                copied++;
            }
        }
        Console.WriteLine($"Referenced images={paths.Length}; already in Storage={existing}; copied={copied}; missing locally={missing}. Local files and database URLs were preserved.");
        if (!apply) Console.WriteLine("Read-only image plan. No objects were uploaded.");
        if (missing > 0) throw new CloudOperationException("Some original images are missing. Preserve backups and re-run after restoring the files. Successfully copied objects are safe to resume.");
    }
}
