# Cocomar · Gestión de reservas con Cloudbeds

Aplicación web (ASP.NET Core MVC, .NET 8) para trabajar con la **API de Cloudbeds** del Hotel Cocomar:

- **Panel**: datos del hotel, tipos de habitación y llegadas de los próximos 7 días.
- **Disponibilidad**: habitaciones libres y tarifas para unas fechas y ocupación (`getAvailableRoomTypes`).
- **Reservas**: listado con filtros, detalle y creación de reservas (`getReservations`, `getReservation`, `postReservation`).
- **Habitaciones**: catálogo de tipos de habitación (`getRoomTypes`).
- **Modo demo**: sin API key la app funciona con datos de ejemplo, para probarla antes de tener acceso.
- **Acceso protegido** con un usuario y contraseña definidos en la configuración.

La base para el siguiente paso, el **bot de WhatsApp**, ya está en `src/Cocomar.Web/Cloudbeds/ICloudbedsClient.cs`:
el bot usará las mismas operaciones (consultar disponibilidad y crear la reserva).

## Estructura

```
src/Cocomar.Web/
  Cloudbeds/      cliente de la API (CloudbedsClient), cliente demo, modelos y configuración
  Controllers/    Panel, Disponibilidad, Reservas, Habitaciones, Cuenta (login)
  ViewModels/     modelos de las vistas y validaciones
  Views/          vistas Razor (Bootstrap 5 incluido en wwwroot/lib)
```

## Ejecutar en tu PC

```powershell
dotnet run --project src/Cocomar.Web
```

En modo Development entra con **admin / demo1234** (ver `appsettings.Development.json`).

Para conectar con Cloudbeds en tu PC sin guardar la key en el repositorio:

```powershell
cd src/Cocomar.Web
dotnet user-secrets set "Cloudbeds:ApiKey" "TU_API_KEY"
dotnet user-secrets set "Cloudbeds:PropertyId" "ID_DE_LA_PROPIEDAD"
dotnet user-secrets set "Cloudbeds:ModoDemo" "false"
```

## Obtener la API key de Cloudbeds

1. En Cloudbeds: **Apps & Marketplace → API Credentials** (o *Apps and Integrations → Self-service API*).
2. Si aparece **Submit API Access Form**, el plan del hotel no incluye la API: hay que solicitarla a Cloudbeds.
3. Cree la integración, genere la **API key** con los permisos de lectura y escritura de hotel, habitaciones y reservas,
   y cópiela de inmediato (Cloudbeds solo la muestra una vez).
4. La key deja de funcionar si no se usa en 30 días.

## Publicar en SmarterASP.NET

1. Cree un sitio nuevo y conecte este repositorio en **GitHub → Desplegar**.
2. En la carpeta del sitio, cree `appsettings.Production.json` a partir de
   `appsettings.Production.ejemplo.json`, con la API key, el ID de la propiedad y la contraseña de acceso.
   Ese archivo está en `.gitignore`: **nunca lo suba a GitHub**.
3. Recicle el sitio.

El proyecto usa `AspNetCoreHostingModel = OutOfProcess` para poder compartir el pool de IIS
con otras aplicaciones .NET (evita el error 500.35).

## WhatsApp (Cloud API de Meta)

La app recibe los mensajes de WhatsApp en un webhook y los atiende con un **bot de reservas**
(`src/Cocomar.Web/WhatsApp/BotReservas.cs`):

1. Menú: *1* disponibilidad y reserva, *2* información del hotel, *3* hablar con una persona.
2. Entiende fechas escritas de muchas formas (`20/12 al 23/12`, `del 5 al 8 de enero`, `mañana 3 noches`) y personas (`2 adultos y 1 niño`, `somos dos`).
3. Consulta la disponibilidad en Cloudbeds, muestra las opciones con precio y pide nombre y correo.
4. Muestra un resumen y, si el cliente responde *SÍ*, crea la reserva en Cloudbeds y le envía el número.
5. Con *asesor* o la opción *3*, el bot se pausa 12 h para ese cliente y el personal responde desde la página **WhatsApp**.

En cualquier momento el cliente puede escribir *menu* o *cancelar*.

- **URL de devolución de llamada** para Meta: `https://SU-DOMINIO/webhooks/whatsapp`
- **Token de verificación**: una palabra que usted inventa; va igual en Meta y en `WhatsApp:VerifyToken`.
- `WhatsApp:AppSecret`: *Configuración de la app → Básica → Clave secreta* (valida la firma de cada mensaje).
- `WhatsApp:AccessToken` y `WhatsApp:PhoneNumberId`: en *WhatsApp → Configuración de la API* (Paso 1 "Pruébalo").
- La página **WhatsApp** del menú muestra la URL a copiar, qué falta configurar y los últimos mensajes.

El sitio debe tener **HTTPS con certificado válido**; Meta no acepta certificados autofirmados.
