using Card_Game_Engine.Engine;
using Microsoft.AspNetCore.Mvc;

namespace Card_Game_Engine.Controllers;

/// <summary>Serves the engine catalog (every trigger and action with its parameters) to the builder.</summary>
[ApiController]
[Route("api/[controller]")]
public class CatalogController : ControllerBase
{
    // Never cached by the browser: the catalog changes whenever the engine does.
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public EngineCatalog Get() => EngineRegistry.Catalog;
}
