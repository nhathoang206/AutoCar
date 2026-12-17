using AutoCar.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace AutoCar.Api.Data;

internal static class SeedData
{
    private static readonly (string Brand, string[] Models)[] Catalog =
    [
        ("Audi", ["A4", "A6", "Q5", "Q7"]),
        ("Toyota", ["Vios", "Corolla Cross", "Camry", "Fortuner"]),
        ("Honda", ["City", "Civic", "CR-V"]),
        ("Hyundai", ["Accent", "Tucson", "Santa Fe"]),
        ("Volvo", ["XC60", "XC90"]),
        ("Mercedes-Benz", ["C-Class", "E-Class", "GLC"]),
        ("BMW", ["3 Series", "5 Series", "X5"]),
        ("Kia", ["K3", "Sportage", "Sorento"]),
        ("Ford", ["Everest", "Ranger"]),
        ("Mazda", ["Mazda3", "CX-5"]),
        ("Lexus", ["ES", "RX"]),
        ("Porsche", ["Macan", "Cayenne"]),
        ("Volkswagen", ["Tiguan", "Teramont"]),
        ("Mitsubishi", ["Xpander", "Outlander"]),
        ("VinFast", ["VF 7", "VF 8"])
    ];

    public static async Task Run(IServiceProvider services, IConfiguration config)
    {
        var db = services.GetRequiredService<AppDbContext>();
        if (db.Database.IsNpgsql())
            throw new CloudOperationException("Cloud never runs demo seed. Use --cloud-seed to create missing roles and the optional initial Admin.");
        var (admin, sales, customer) = await DevelopmentAdminDefaults.SeedAccounts(services, config, db);
        var cars = await SeedCatalog(db);
        await DemoBusinessData.Seed(db, cars[0], cars[1], admin, sales, customer);
        await db.SaveChangesAsync();
    }

    private static async Task<List<CarVariant>> SeedCatalog(AppDbContext db)
    {
        var seeded = new List<CarVariant>();
        var sequence = 0;
        foreach (var (brand, models) in Catalog)
        {
            var entry = await db.Brands.AsSplitQuery().Include(b => b.Models).ThenInclude(m => m.Variants)
                .ThenInclude(v => v.Inventory).SingleOrDefaultAsync(b => b.Name == brand);
            if (entry == null)
            {
                entry = new Brand { Name = brand };
                db.Brands.Add(entry);
            }

            foreach (var model in models)
            {
                var carModel = entry.Models.SingleOrDefault(m => string.Equals(m.Name, model, StringComparison.OrdinalIgnoreCase));
                if (carModel == null)
                {
                    carModel = new CarModel { Name = model };
                    entry.Models.Add(carModel);
                }

                for (var trim = 0; trim < 2; trim++)
                {
                    sequence++;
                    var code = $"DEMO-{Slug(brand)}-{Slug(model)}-{trim}";
                    var legacyCode = FormattableString.Invariant($"DEMO-{entry.Id:D2}-{carModel.Id:D3}-{trim}");
                    var car = carModel.Variants.FirstOrDefault(v =>
                        string.Equals(v.Code, code, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(v.Code, legacyCode, StringComparison.OrdinalIgnoreCase));
                    if (car == null)
                    {
                        car = CreateVariant(brand, code, trim, sequence);
                        carModel.Variants.Add(car);
                    }

                    car.Inventory ??= new CarInventory { Stock = sequence % 9 == 0 ? 0 : sequence % 5 + 1 };
                    seeded.Add(car);
                }
            }
        }

        await db.SaveChangesAsync();

        const string title = "Khởi đầu hành trình mới";
        if (!await db.Promotions.AnyAsync(promotion => promotion.Title == title))
            db.Promotions.Add(new Promotion
            {
                Title = title,
                Description = "Đăng ký tư vấn và trải nghiệm lái thử. Chương trình minh họa dành cho đồ án AutoCar.",
                StartsAt = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
                EndsAt = new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero)
            });

        return seeded;
    }

    private static string Slug(string name) => name.ToUpperInvariant().Replace(' ', '-');

    private static CarVariant CreateVariant(string brand, string code, int trim, int sequence) => new()
    {
        Code = code,
        Name = trim == 0 ? "Standard (minh họa)" : "Premium (minh họa)",
        Year = 2025,
        Price = 450000000m + sequence * 47000000m + trim * 120000000m,
        Seats = sequence % 3 == 0 ? 7 : 5,
        Fuel = brand == "VinFast" ? "Điện" : sequence % 4 == 0 ? "Hybrid" : "Xăng",
        Transmission = sequence % 7 == 0 ? "Số sàn" : "Tự động",
        BodyStyle = sequence % 3 == 0 ? "SUV" : sequence % 3 == 1 ? "Sedan" : "Crossover",
        Origin = "Minh họa",
        Engine = "Thông số minh họa",
        Power = "Chưa xác minh",
        Torque = "Chưa xác minh",
        Drivetrain = "Minh họa",
        Colors = "Trắng, Đen, Bạc",
        Dimensions = "Chưa xác minh",
        Consumption = "Chưa xác minh",
        Description = "Sản phẩm phục vụ đồ án. Giá, phiên bản và thông số là dữ liệu minh họa; không phải báo giá thị trường.",
        IsFeatured = sequence % 5 == 0
    };
}
