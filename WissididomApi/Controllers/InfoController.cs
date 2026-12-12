using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public class InfoController : ControllerBase
{
    /// <summary>The API's assembly, file and product version.</summary>
    [HttpGet]
    public string Get() => AppVersion.Describe();
}
