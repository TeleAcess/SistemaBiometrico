namespace SistemaBiometrico.Api.Entities;

public class UsuariosModeloIA
{
    public int Id { get; set; }
    public string Observacion { get; set; } = string.Empty;
    public string Cargo { get; set; } = string.Empty;
    public string FotoUrl { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;

    public ICollection<Persona> Personas { get; set; } = new List<Persona>();
    public ICollection<RegistrosAcceso> RegistrosAcceso { get; set; } = new List<RegistrosAcceso>();
}
