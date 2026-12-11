using Cocomar.Web.Cloudbeds;
using Cocomar.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Cocomar.Web.Controllers;

/// <summary>Consulta de habitaciones disponibles y tarifas para unas fechas (getAvailableRoomTypes).</summary>
public class DisponibilidadController(ICloudbedsClient cloudbeds) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] DisponibilidadViewModel m, bool buscar = false, CancellationToken ct = default)
    {
        if (!buscar)
        {
            ModelState.Clear();
            return View(new DisponibilidadViewModel());
        }

        m.Buscado = true;
        if (!ModelState.IsValid) return View(m);

        try
        {
            m.Resultados = await cloudbeds.ConsultarDisponibilidadAsync(new ConsultaDisponibilidad(m.Llegada, m.Salida, m.Adultos, m.Ninos), ct);
            var hotel = await cloudbeds.ObtenerHotelAsync(ct);
            m.Moneda = hotel.Moneda?.Simbolo ?? hotel.Moneda?.Codigo;
        }
        catch (CloudbedsException ex)
        {
            m.Error = ex.Message;
        }
        return View(m);
    }
}
