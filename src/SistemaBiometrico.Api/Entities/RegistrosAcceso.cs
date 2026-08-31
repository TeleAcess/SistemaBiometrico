namespace SistemaBiometrico.Api.Entities;

public class RegistrosAcceso
{
    public long Id { get; set; }

    public DateTime FechaHora { get; set; }

    public string ResultadoDecision { get; set; } = string.Empty;

    public float NivelConfianza { get; set; }

    public string CapturaPath { get; set; } = string.Empty;

    public double DuracionMs { get; set; }

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;

    // Se conserva por compatibilidad con los registros históricos.
    // No se declara como FK hasta definir formalmente su semántica.
    public int IdUsuario { get; set; }

    // FK explícita hacia UsuariosModeloIA.
    // En SQLite seguirá utilizando la columna existente
    // "UsuarioModeloIAId" para evitar destruir datos históricos.
    public int? IdUsuarioModeloIA { get; set; }

    public UsuariosModeloIA? UsuarioModeloIA { get; set; }
}
