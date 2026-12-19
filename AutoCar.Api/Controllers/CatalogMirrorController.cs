using AutoCar.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoCar.Api.Controllers;

[ApiController, Route("api/catalog-mirror"), Authorize(Roles = "Admin")]
public sealed class CatalogMirrorController(CatalogMirrorStatus status) : ControllerBase
{
    [HttpGet("status")]
    public CatalogMirrorState Get() => status.Current;
}
