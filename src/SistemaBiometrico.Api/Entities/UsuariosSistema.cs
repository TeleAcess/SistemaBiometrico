namespace SistemaBiometrico.Api.Entities;

public class UsuariosSistema
{
    public int Id { get; set; }
    public string Usuario { get; set; } = string.Empty;
    public string HashPassword { get; set; } = string.Empty;
    public bool EstaActivo { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;

    //---JWT Refresh Token---
    public string? RefreshToken { get; set; }
    public DateTime? RefreshTokenExpire { get; set; }

    //---FKs---
    public int? IdIncidencias { get; set; }
    public int IdRolUsuario { get; set; }

    //---Navegación---
    public RolUsuario? RolUsuario { get; set; }
    public Incidencias? Incidencias { get; set; }
    public ICollection<Persona> Personas { get; set; } = new List<Persona>();
}