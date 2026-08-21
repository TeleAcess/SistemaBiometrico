namespace SistemaBiometrico.Api.Entities;

public class RegistrosAcceso
{
    public long Id { get; set; }
    public DateTime FechaHora { get; set; }
    public string ResultadoDecision { get; set; } = string.Empty;
    public float NivelConfianza { get; set; }
    public string CapturaPath { get; set; } = string.Empty;
    public double DuracionMs { get; set; } = 0;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;
    public int IdUsuario { get; set; }

    public UsuariosModeloIA? UsuarioModeloIA { get; set; }
}
