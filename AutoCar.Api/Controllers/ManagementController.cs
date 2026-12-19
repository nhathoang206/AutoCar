using System.Security.Claims;
using System.Security.Cryptography;
using AutoCar.Api.Data;
using AutoCar.Api.Models;
using AutoCar.Api.Services;
using AutoCar.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
namespace AutoCar.Api.Controllers;
[ApiController,Route("api/users"),Authorize(Roles="Admin")]
public class UsersController(AppDbContext db,UserManager<AppUser> users) : ControllerBase
{
    [HttpGet]public async Task<IActionResult> Get(string? search=null,int page=1)
    {
        if(page<1)return BadRequest();var q=db.Users.AsNoTracking();if(search!=null){if(db.Database.IsNpgsql()){var pattern=SearchPattern.Contains(search);q=q.Where(x=>EF.Functions.ILike(x.FullName,pattern)||EF.Functions.ILike(x.Email!,pattern));}else q=q.Where(x=>x.FullName.Contains(search)||x.Email!.Contains(search));}
        var rows=await q.OrderBy(x=>x.Email).Skip((page-1)*20).Take(20).ToListAsync();var items=new List<object>();foreach(var u in rows)items.Add(new{u.Id,u.FullName,u.Email,u.PhoneNumber,u.Address,Locked=u.LockoutEnd>DateTimeOffset.UtcNow,Roles=await users.GetRolesAsync(u)});return Ok(new{items,total=await q.CountAsync(),page,pageSize=20});
    }
    [HttpGet("sales")]public async Task<IActionResult> Sales()=>Ok((await users.GetUsersInRoleAsync("Sales")).Select(x=>new{x.Id,x.FullName,x.Email}));
    [HttpPut("{id}")]public async Task<IActionResult> Update(string id,UserAdminInput i)
    {
        if(!new[]{"Admin","Sales","Customer"}.Contains(i.Role))return BadRequest();var u=await users.FindByIdAsync(id);if(u==null)return NotFound();
        if(await users.IsInRoleAsync(u,"Admin"))throw new BusinessException(409,"Không thay đổi tài khoản Admin qua API này.");
        await using var tx=await db.Database.BeginTransactionAsync();await users.RemoveFromRolesAsync(u,await users.GetRolesAsync(u));await users.AddToRoleAsync(u,i.Role);await users.SetLockoutEndDateAsync(u,i.Locked?DateTimeOffset.UtcNow.AddYears(50):null);
        await db.RefreshSessions.Where(x=>x.UserId==id).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Revoked,true));db.AuditLogs.Add(new(){ActorId=User.FindFirstValue(ClaimTypes.NameIdentifier)!,Action="UserRoleLock",Resource=$"User/{id}/{i.Role}/{i.Locked}"});await db.SaveChangesAsync();await tx.CommitAsync();return NoContent();
    }
}
[ApiController,Route("api/uploads"),Authorize(Roles="Admin")]
public class UploadsController(ImageStorage storage,AppDbContext db) : ControllerBase
{
    [HttpPost,RequestSizeLimit(5*1024*1024)]
    public async Task<IActionResult> Upload(IFormFile file,CancellationToken cancellationToken)
    {
        var url=await storage.Save(file,cancellationToken);
        return Created(url,new{url});
    }

    [HttpDelete("{name}")]
    public async Task<IActionResult> Delete(string name,CancellationToken cancellationToken)
    {
        ImageStorage.ValidateName(name);
        var url="/uploads/"+name;
        if(await db.CarImages.AnyAsync(x=>x.Url==url,cancellationToken)||await db.Brands.AnyAsync(x=>x.LogoUrl==url,cancellationToken))
            throw new BusinessException(409,"Ảnh đang được sử dụng. Hãy gỡ ảnh khỏi xe hoặc hãng trước khi xóa.");
        await storage.Delete(name,cancellationToken);
        return NoContent();
    }
}

// Public read access is intentional. Upload/delete remain on the Admin-only controller above.
[ApiController]
public class StoredImagesController(ImageStorage storage) : ControllerBase
{
    [HttpGet("/uploads/{name}")]
    public IActionResult Get(string name)
    {
        ImageStorage.ValidateName(name);
        if(storage.IsCloud)return Redirect(storage.PublicUrl(name));
        var path=storage.LocalPath(name);
        if(!System.IO.File.Exists(path))return NotFound();
        // Runtime uploads need not be present in the build-time static asset manifest.
        return PhysicalFile(path,name.EndsWith(".jpg",StringComparison.Ordinal)?"image/jpeg":name.EndsWith(".png",StringComparison.Ordinal)?"image/png":"image/webp");
    }
}
[ApiController,Route("api/notifications"),Authorize]
public class NotificationsController(AppDbContext db) : ControllerBase
{
    private string Uid=>User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    [HttpGet("staff-orders"),Authorize(Roles="Admin,Sales")]
    public async Task<IActionResult> StaffOrders()=>Ok(await db.Notifications.AsNoTracking()
        .Where(x=>x.UserId==Uid&&!x.IsRead&&(x.Message.StartsWith(StaffOrderNotifications.NewOrderPrefix)||x.Message.StartsWith(StaffOrderNotifications.AssignedOrderPrefix)))
        .OrderBy(x=>x.Id).Select(x=>new{x.Id,x.Message,x.CreatedAt}).Take(20).ToListAsync());
    [HttpGet]public async Task<IActionResult> Get()=>Ok(await db.Notifications.AsNoTracking().Where(x=>x.UserId==Uid).OrderByDescending(x=>x.Id).Select(x=>new{x.Id,x.Message,x.IsRead,x.CreatedAt}).Take(50).ToListAsync());
    [HttpPut("{id:int}/read")]public async Task<IActionResult> Read(int id){var n=await db.Notifications.SingleOrDefaultAsync(x=>x.Id==id&&x.UserId==Uid);if(n==null)return NotFound();n.IsRead=true;await db.SaveChangesAsync();return NoContent();}
}
[ApiController,Route("api/public")]
public class PublicController(AppDbContext db) : ControllerBase
{
    [HttpPost("contacts"),EnableRateLimiting("auth")]public async Task<IActionResult> Contact(ContactInput i){db.Contacts.Add(new(){Name=i.Name,Email=i.Email,Message=i.Message});await db.SaveChangesAsync();return StatusCode(201);}
    [HttpGet("promotions")]public async Task<IActionResult> Promotions()=>Ok(await db.Promotions.AsNoTracking().Where(x=>x.StartsAt<=DateTimeOffset.UtcNow&&x.EndsAt>=DateTimeOffset.UtcNow).Select(x=>new{x.Id,x.Title,x.Description,x.StartsAt,x.EndsAt}).ToListAsync());
    [HttpGet("contacts"),Authorize(Roles="Admin")]public Task<List<Contact>> Contacts()=>db.Contacts.OrderByDescending(x=>x.Id).Take(100).ToListAsync();
    [HttpGet("audit"),Authorize(Roles="Admin")]public async Task<IActionResult> Audit()=>Ok(await db.AuditLogs.OrderByDescending(x=>x.Id).Select(x=>new{x.Id,x.Action,x.Resource,x.At,Actor=x.Actor.FullName}).Take(100).ToListAsync());
}
