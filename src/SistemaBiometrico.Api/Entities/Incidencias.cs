namespace SistemaBiometrico.Api.Entities;

public class Incidencias
{
    public int Id { get; set; }
    public string Asunto { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;
    public int IdTipoAsunto { get; set; }

    public ICollection<UsuariosSistema> Usuarios { get; set; } = new List<UsuariosSistema>();
}