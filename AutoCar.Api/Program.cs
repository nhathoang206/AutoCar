using System.Security.Cryptography;
using System.Threading.RateLimiting;
using AutoCar.Api.Data;
using AutoCar.Api.Middleware;
using AutoCar.Api.Models;
using AutoCar.Api.Repositories;
using AutoCar.Api.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
var builder=WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();builder.Logging.AddConsole();
builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
builder.Services.Configure<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>(o=>{o.XmlRepository=new MemoryKeyRepository();o.XmlEncryptor=new Microsoft.AspNetCore.DataProtection.XmlEncryption.NullXmlEncryptor();});
if (builder.Environment.IsDevelopment())
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false)
        .AddUserSecrets<Program>(optional: true).AddEnvironmentVariables().AddCommandLine(args);
var cloudDatabase=DatabaseConfiguration.IsPostgres(builder.Configuration);
builder.Services.AddAutoCarDatabase(builder.Configuration);
builder.Services.AddSingleton(CatalogMirrorSettings.Read(builder.Configuration));
builder.Services.AddSingleton<CatalogMirrorStatus>();
builder.Services.AddHostedService<CatalogMirrorWorker>();
var storageSettings=builder.Configuration.GetSection("Supabase").Get<SupabaseStorageSettings>()??new();
if(ImageStorage.UsesCloud(builder.Configuration))storageSettings.Validate(requireSecret:true);
builder.Services.AddSingleton(storageSettings);
builder.Services.AddHttpClient<SupabaseStorage>(c=>c.Timeout=TimeSpan.FromSeconds(60))
    .RedactLoggedHeaders(new[]{"apikey","Authorization"}).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
builder.Services.AddScoped<ImageStorage>();
// Database exceptions can contain user data. Cloud diagnostics use safe status codes instead.
if(cloudDatabase)builder.Logging.AddFilter("Microsoft.EntityFrameworkCore",LogLevel.None);
builder.Services.AddScoped(typeof(IRepository<>),typeof(Repository<>));builder.Services.AddScoped<CarService>();builder.Services.AddScoped<OrderService>();builder.Services.AddScoped<TokenService>();
builder.Services.AddSingleton<DatabaseStatus>();
builder.Services.AddIdentityCore<AppUser>(o=>{o.User.RequireUniqueEmail=true;o.Password.RequiredLength=10;o.Lockout.MaxFailedAccessAttempts=5;o.Lockout.DefaultLockoutTimeSpan=TimeSpan.FromMinutes(15);}).AddRoles<IdentityRole>().AddUserStore<UserStore>().AddRoleStore<RoleStore>();
var jwt=builder.Configuration.GetSection("Jwt").Get<JwtSettings>()??new();
if(jwt.Key.Length<32||jwt.Key.Contains("YOUR_",StringComparison.Ordinal)){if(cloudDatabase||!builder.Environment.IsDevelopment())throw new InvalidOperationException("Configure a shared Jwt:Key using secrets (at least 32 characters) for Cloud API instances.");jwt.Key=Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));}
builder.Services.AddSingleton(jwt);builder.Services.AddAuthentication("Bearer").AddScheme<AuthenticationSchemeOptions,JwtAuthenticationHandler>("Bearer",_=>{});
builder.Services.AddAuthorization();builder.Services.AddControllers();builder.Services.AddProblemDetails();
builder.Services.AddCors(o=>o.AddDefaultPolicy(p=>p.WithOrigins(builder.Configuration["WebOrigin"]??"http://localhost:5080").AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.AddPolicy("auth",context=>RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new(){PermitLimit=10,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));});
builder.Services.AddEndpointsApiExplorer();builder.Services.AddSwaggerGen(o=>{o.SwaggerDoc("v1",new(){Title="AutoCar RESTful API",Version="v1",Description="SQL Server / PostgreSQL · EF Core · Repository · Identity · JWT. Showroom minh họa."});o.AddSecurityDefinition("Bearer",new(){Type=SecuritySchemeType.Http,Scheme="bearer",BearerFormat="JWT"});o.AddSecurityRequirement(new(){[new OpenApiSecurityScheme{Reference=new(){Type=ReferenceType.SecurityScheme,Id="Bearer"}}]=Array.Empty<string>()});});
var app=builder.Build();
if(args.Any(x=>x.StartsWith("--cloud-",StringComparison.Ordinal)))
{
    try { await CloudMaintenance.Run(app.Services,builder.Configuration,args,app.Environment); }
    catch(Exception ex) { app.Logger.LogError("Cloud maintenance stopped. {Hint}",DatabaseStatus.Explain(ex));Environment.ExitCode=1; }
    return;
}
app.UseMiddleware<ErrorMiddleware>();app.Use(async(ctx,next)=>{ctx.Response.Headers["X-Content-Type-Options"]="nosniff";await next();});
if(app.Environment.IsDevelopment()){app.UseSwagger();app.UseSwaggerUI();}else app.UseHttpsRedirection();
Directory.CreateDirectory(Path.Combine(app.Environment.ContentRootPath,"wwwroot"));app.UseStaticFiles();app.UseCors();app.UseRateLimiter();app.UseAuthentication();app.UseAuthorization();app.MapControllers();
app.MapGet("/health",()=>Results.Ok(new{status="running",service="AutoCar.Api"}));
app.MapGet("/health/database",(AppDbContext db,DatabaseStatus status,IWebHostEnvironment environment)=>status.Check(db,environment));
if(!cloudDatabase&&app.Environment.IsDevelopment()&&builder.Configuration.GetValue<bool>("Database:Initialize"))
{
    using var scope = app.Services.CreateScope();
    try
    {
        await DevelopmentDatabase.Initialize(scope.ServiceProvider, builder.Configuration, app.Environment,
            Path.Combine(app.Environment.ContentRootPath, "wwwroot"));
    }
    catch (Exception ex) when (ex is Microsoft.Data.SqlClient.SqlException or InvalidOperationException or
                               DbUpdateException or ArgumentException or IOException or System.Text.Json.JsonException)
    {
        app.Services.GetRequiredService<DatabaseStatus>().InitializationError=DatabaseStatus.Explain(ex);
        app.Logger.LogError(ex,"Database initialization failed. Open /health/database for diagnosis. {Hint}",DatabaseStatus.Explain(ex));
    }
}
app.Run();
public partial class Program { }
