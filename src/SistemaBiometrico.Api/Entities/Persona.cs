namespace SistemaBiometrico.Api.Entities;

public class Persona
{
    public int Id { get; set; }

    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public int Cedula { get; set; }

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;

    public int? IdUsuariosSistema { get; set; }

    // FK explícita hacia UsuariosModeloIA.
    // Esta será la única FK de Persona hacia la identidad biométrica.
    public int? IdUsuariosModeloIA { get; set; }

    public UsuariosSistema? UsuarioSistema { get; set; }

    public UsuariosModeloIA? UsuarioModeloIA { get; set; }
}
