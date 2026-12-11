namespace Cocomar.Web.WhatsApp;

/// <summary>Configuración de WhatsApp Cloud API (sección "WhatsApp" de appsettings).</summary>
public class WhatsAppOptions
{
    /// <summary>Texto libre que usted inventa y escribe igual en Meta ("Token de verificación") y aquí.</summary>
    public string VerifyToken { get; set; } = "";

    /// <summary>Clave secreta de la app de Meta (Configuración de la app → Básica). Sirve para validar la firma de cada webhook.</summary>
    public string AppSecret { get; set; } = "";

    /// <summary>Token de acceso para enviar mensajes (temporal de prueba o de usuario del sistema).</summary>
    public string AccessToken { get; set; } = "";

    /// <summary>Identificador del número de teléfono (Paso 1 "Pruébalo" en Meta).</summary>
    public string PhoneNumberId { get; set; } = "";

    public string GraphVersion { get; set; } = "v25.0";

    /// <summary>Si es true, responde automáticamente a cada mensaje con el mensaje de bienvenida.</summary>
    public bool RespuestaAutomatica { get; set; } = true;

    public string MensajeBienvenida { get; set; } =
        "¡Hola! 👋 Gracias por escribir al Hotel Cocomar. Para consultar disponibilidad, envíenos las fechas de llegada y salida " +
        "y cuántas personas viajan. Por ejemplo: 20/12 al 23/12, 2 adultos.";
}
