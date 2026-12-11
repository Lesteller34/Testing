using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Cocomar.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cocomar.Web.Controllers;

/// <summary>Inicio y cierre de sesión con el usuario definido en "Acceso" (appsettings).</summary>
[AllowAnonymous]
public class CuentaController(IConfiguration config, ILogger<CuentaController> log) : Controller
{
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.SinContrasena = string.IsNullOrWhiteSpace(config["Acceso:Contrasena"]);
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel m)
    {
        var usuario = config["Acceso:Usuario"] ?? "admin";
        var contrasena = config["Acceso:Contrasena"];
        ViewBag.SinContrasena = string.IsNullOrWhiteSpace(contrasena);

        if (string.IsNullOrWhiteSpace(contrasena))
        {
            ModelState.AddModelError("", "El acceso no está configurado. Defina Acceso:Contrasena en la configuración del servidor.");
            return View(m);
        }

        if (!Iguales(m.Usuario, usuario) || !Iguales(m.Contrasena, contrasena))
        {
            log.LogWarning("Intento de acceso fallido para el usuario {Usuario}.", m.Usuario);
            await Task.Delay(800); // frena intentos repetidos
            ModelState.AddModelError("", "Usuario o contraseña incorrectos.");
            return View(m);
        }

        var identidad = new ClaimsIdentity([new Claim(ClaimTypes.Name, usuario)], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identidad));
        return LocalRedirect(Url.IsLocalUrl(m.ReturnUrl) ? m.ReturnUrl! : "/");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    /// <summary>Comparación en tiempo constante para no filtrar información por el tiempo de respuesta.</summary>
    private static bool Iguales(string? a, string b) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(a ?? "")),
            SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}
