using Cocomar.Web.Cloudbeds;
using Cocomar.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cocomar.Web.Controllers;

/// <summary>Panel principal: datos del hotel, tipos de habitación y próximas llegadas.</summary>
public class PanelController(ICloudbedsClient cloudbeds) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var m = new PanelViewModel();
        try
        {
            m.Hotel = await cloudbeds.ObtenerHotelAsync(ct);
            m.Tipos = await cloudbeds.ObtenerTiposHabitacionAsync(ct);

            var hoy = DateOnly.FromDateTime(DateTime.Today);
            var (llegadas, _) = await cloudbeds.ObtenerReservasAsync(new FiltroReservas(null, hoy, hoy.AddDays(7), null), ct);
            m.Llegadas = llegadas
                .Where(r => r.Estado is "confirmed" or "not_confirmed")
                .OrderBy(r => r.Llegada)
                .ToList();
        }
        catch (CloudbedsException ex)
        {
            m.Error = ex.Message;
        }
        return View(m);
    }

    [AllowAnonymous]
    public IActionResult Error() => View();
}
