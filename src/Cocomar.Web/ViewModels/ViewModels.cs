using System.ComponentModel.DataAnnotations;
using Cocomar.Web.Cloudbeds;

namespace Cocomar.Web.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Ingrese el usuario.")]
    public string Usuario { get; set; } = "";

    [Required(ErrorMessage = "Ingrese la contraseña.")]
    [DataType(DataType.Password)]
    public string Contrasena { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class PanelViewModel
{
    public Hotel? Hotel { get; set; }
    public List<TipoHabitacion> Tipos { get; set; } = [];
    public List<ReservaResumen> Llegadas { get; set; } = [];
    public string? Error { get; set; }
}

public class DisponibilidadViewModel : IValidatableObject
{
    [Display(Name = "Llegada")]
    public DateOnly Llegada { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(1));

    [Display(Name = "Salida")]
    public DateOnly Salida { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(3));

    [Range(1, 20, ErrorMessage = "Entre 1 y 20 adultos.")]
    public int Adultos { get; set; } = 2;

    [Range(0, 20, ErrorMessage = "Entre 0 y 20 niños.")]
    public int Ninos { get; set; }

    public bool Buscado { get; set; }
    public List<HabitacionDisponible> Resultados { get; set; } = [];
    public string? Moneda { get; set; }
    public string? Error { get; set; }

    public int Noches => Math.Max(0, Salida.DayNumber - Llegada.DayNumber);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Salida <= Llegada)
            yield return new ValidationResult("La salida debe ser después de la llegada.", [nameof(Salida)]);
        if (Llegada < DateOnly.FromDateTime(DateTime.Today))
            yield return new ValidationResult("La llegada no puede ser en el pasado.", [nameof(Llegada)]);
    }
}

public class ReservasViewModel
{
    public string? Estado { get; set; }
    public DateOnly? LlegadaDesde { get; set; }
    public DateOnly? LlegadaHasta { get; set; }
    public string? Nombre { get; set; }
    public int Pagina { get; set; } = 1;

    public List<ReservaResumen> Reservas { get; set; } = [];
    public int Total { get; set; }
    public string? Error { get; set; }
}

public class NuevaReservaViewModel : IValidatableObject
{
    [Required] public DateOnly Llegada { get; set; }
    [Required] public DateOnly Salida { get; set; }

    [Required(ErrorMessage = "Elija el tipo de habitación.")]
    [Display(Name = "Tipo de habitación")]
    public string RoomTypeId { get; set; } = "";
    public string? RoomRateId { get; set; }
    public string? NombreHabitacion { get; set; }
    public decimal? TarifaEstimada { get; set; }

    [Range(1, 20)] public int Adultos { get; set; } = 2;
    [Range(0, 20)] public int Ninos { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(60)]
    public string Nombre { get; set; } = "";

    [Required(ErrorMessage = "El apellido es obligatorio.")]
    [StringLength(60)]
    public string Apellido { get; set; } = "";

    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "Correo no válido.")]
    public string Correo { get; set; } = "";

    [Phone(ErrorMessage = "Teléfono no válido.")]
    [Display(Name = "Teléfono / WhatsApp")]
    public string? Telefono { get; set; }

    [Required, StringLength(2, MinimumLength = 2, ErrorMessage = "Use el código de 2 letras (CR, US…).")]
    [Display(Name = "País (código ISO)")]
    public string Pais { get; set; } = "CR";

    [Display(Name = "Forma de pago")]
    public string MetodoPago { get; set; } = "cash";

    [Display(Name = "Enviar correo de confirmación al huésped")]
    public bool EnviarConfirmacion { get; set; } = true;

    public List<TipoHabitacion> Tipos { get; set; } = [];
    public string? Error { get; set; }

    public static readonly Dictionary<string, string> MetodosPago = new()
    {
        ["cash"] = "Efectivo / en el hotel",
        ["ebanking"] = "Transferencia / SINPE",
        ["credit"] = "Tarjeta",
        ["pay_pal"] = "PayPal",
    };

    public NuevaReserva ANuevaReserva() => new()
    {
        Llegada = Llegada, Salida = Salida, RoomTypeId = RoomTypeId, RoomRateId = RoomRateId,
        Adultos = Adultos, Ninos = Ninos, Nombre = Nombre.Trim(), Apellido = Apellido.Trim(),
        Correo = Correo.Trim(), Telefono = Telefono?.Trim(), Pais = Pais.Trim().ToUpperInvariant(),
        MetodoPago = MetodosPago.ContainsKey(MetodoPago) ? MetodoPago : "cash",
        EnviarConfirmacion = EnviarConfirmacion,
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Salida <= Llegada)
            yield return new ValidationResult("La salida debe ser después de la llegada.", [nameof(Salida)]);
    }
}
