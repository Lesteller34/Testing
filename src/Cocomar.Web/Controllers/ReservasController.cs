using Cocomar.Web.Cloudbeds;
using Cocomar.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Cocomar.Web.Controllers;

/// <summary>Listado, detalle y creación de reservas en Cloudbeds.</summary>
public class ReservasController(ICloudbedsClient cloudbeds, ILogger<ReservasController> log) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ReservasViewModel m, CancellationToken ct)
    {
        try
        {
            var (reservas, total) = await cloudbeds.ObtenerReservasAsync(
                new FiltroReservas(m.Estado, m.LlegadaDesde, m.LlegadaHasta, m.Nombre, m.Pagina), ct);
            m.Reservas = reservas;
            m.Total = total;
        }
        catch (CloudbedsException ex)
        {
            m.Error = ex.Message;
        }
        return View(m);
    }

    [HttpGet]
    public async Task<IActionResult> Detalle(string id, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id)) return RedirectToAction(nameof(Index));
        try
        {
            return View(await cloudbeds.ObtenerReservaAsync(id, ct));
        }
        catch (CloudbedsException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    /// <summary>Formulario de nueva reserva. Puede venir precargado desde la consulta de disponibilidad.</summary>
    [HttpGet]
    public async Task<IActionResult> Nueva(DateOnly? llegada, DateOnly? salida, string? roomTypeId, string? roomRateId,
        string? nombreHabitacion, decimal? tarifa, int adultos = 2, int ninos = 0, CancellationToken ct = default)
    {
        var m = new NuevaReservaViewModel
        {
            Llegada = llegada ?? DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
            Salida = salida ?? DateOnly.FromDateTime(DateTime.Today.AddDays(3)),
            RoomTypeId = roomTypeId ?? "",
            RoomRateId = roomRateId,
            NombreHabitacion = nombreHabitacion,
            TarifaEstimada = tarifa,
            Adultos = adultos,
            Ninos = ninos,
        };
        await CargarTiposAsync(m, ct);
        return View(m);
    }

    [HttpPost]
    public async Task<IActionResult> Nueva(NuevaReservaViewModel m, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await CargarTiposAsync(m, ct);
            return View(m);
        }

        try
        {
            var creada = await cloudbeds.CrearReservaAsync(m.ANuevaReserva(), ct);
            log.LogInformation("Reserva {Id} creada para {Nombre} {Apellido}.", creada.Id, m.Nombre, m.Apellido);
            TempData["Exito"] = $"Reserva {creada.Id} creada ({EstadosReserva.Nombre(creada.Estado)}).";
            return RedirectToAction(nameof(Detalle), new { id = creada.Id });
        }
        catch (CloudbedsException ex)
        {
            m.Error = ex.Message;
            await CargarTiposAsync(m, ct);
            return View(m);
        }
    }

    private async Task CargarTiposAsync(NuevaReservaViewModel m, CancellationToken ct)
    {
        try
        {
            m.Tipos = await cloudbeds.ObtenerTiposHabitacionAsync(ct);
        }
        catch (CloudbedsException ex)
        {
            m.Error ??= ex.Message;
        }
    }
}
