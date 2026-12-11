using System.Globalization;
using Cocomar.Web.Cloudbeds;
using Cocomar.Web.WhatsApp;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// ---------- Cloudbeds ----------
// Con ModoDemo = true (o sin API key) se usan datos de ejemplo; así se puede probar la app sin acceso a la API.
builder.Services.Configure<CloudbedsOptions>(builder.Configuration.GetSection("Cloudbeds"));
var cloudbeds = builder.Configuration.GetSection("Cloudbeds").Get<CloudbedsOptions>() ?? new CloudbedsOptions();
if (cloudbeds.ModoDemo || string.IsNullOrWhiteSpace(cloudbeds.ApiKey))
{
    builder.Services.AddSingleton<ICloudbedsClient, CloudbedsDemoClient>();
}
else
{
    builder.Services.AddHttpClient<ICloudbedsClient, CloudbedsClient>(c => c.Timeout = TimeSpan.FromSeconds(30));
}

// ---------- WhatsApp Cloud API (webhook en /webhooks/whatsapp) ----------
builder.Services.Configure<WhatsAppOptions>(builder.Configuration.GetSection("WhatsApp"));
builder.Services.AddSingleton<WhatsAppServicio>();
builder.Services.AddSingleton<WhatsAppEnviador>();
builder.Services.AddScoped<BotReservas>();
builder.Services.AddHostedService<WhatsAppEnvioWorker>();
builder.Services.AddHttpClient("whatsapp", c => c.Timeout = TimeSpan.FromSeconds(20));

// ---------- Acceso: un usuario administrador definido en la configuración ----------
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = ".Cocomar.Sesion";
        o.Cookie.HttpOnly = true;
        o.LoginPath = "/Cuenta/Login";
        o.LogoutPath = "/Cuenta/Logout";
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
    });
builder.Services.AddAuthorization(o =>
{
    // Todo requiere sesión, salvo lo marcado con [AllowAnonymous].
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();

// ---------- Cultura: Costa Rica ----------
var cultura = new CultureInfo("es-CR");
cultura.NumberFormat.NumberDecimalSeparator = ".";
cultura.NumberFormat.NumberGroupSeparator = ",";
CultureInfo.DefaultThreadCurrentCulture = cultura;
CultureInfo.DefaultThreadCurrentUICulture = cultura;

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Panel/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(cultura),
    SupportedCultures = [cultura],
    SupportedUICultures = [cultura],
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Panel}/{action=Index}/{id?}");

app.Run();
