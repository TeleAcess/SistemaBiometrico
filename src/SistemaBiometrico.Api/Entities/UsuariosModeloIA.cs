namespace SistemaBiometrico.Api.Entities;

public class UsuariosModeloIA
{
    public int Id { get; set; }

    // Clave estable que identifica al usuario dentro del motor FastAPI.
    // Ejemplo futuro: bio_000007
    public string? BiometricUserKey { get; set; }

    // Identificador externo utilizado para vincular la identidad
    // biométrica con el dominio .NET.
    public string? ExternalId { get; set; }

    public string Observacion { get; set; } = string.Empty;
    public string Cargo { get; set; } = string.Empty;
    public string FotoUrl { get; set; } = string.Empty;

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;

    // Una identidad biométrica corresponde como máximo a una persona.
    public Persona? Persona { get; set; }

    public ICollection<RegistrosAcceso> RegistrosAcceso { get; set; }
        = new List<RegistrosAcceso>();
}
