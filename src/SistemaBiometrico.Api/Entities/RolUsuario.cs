namespace SistemaBiometrico.Api.Entities;

public class RolUsuario
{
    public int Id { get; set; }
    public string Rol { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;

    public ICollection<UsuariosSistema> Usuarios { get; set; } = new List<UsuariosSistema>();
}