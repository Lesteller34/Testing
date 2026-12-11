using Cocomar.Web.Cloudbeds;
using Microsoft.AspNetCore.Mvc;

namespace Cocomar.Web.Controllers;

/// <summary>Catálogo de tipos de habitación configurados en Cloudbeds (getRoomTypes).</summary>
public class HabitacionesController(ICloudbedsClient cloudbeds) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try
        {
            return View(await cloudbeds.ObtenerTiposHabitacionAsync(ct));
        }
        catch (CloudbedsException ex)
        {
            ViewBag.Error = ex.Message;
            return View(new List<TipoHabitacion>());
        }
    }
}
