using System.ComponentModel.DataAnnotations;

namespace SistemaBiometrico.Api.Entities;

public class Persona
{
    public int Id { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string Apellido { get; set; } = string.Empty;

    /*
     * Una cédula es un identificador, no una cantidad.
     *
     * Se almacena como texto para:
     * - evitar overflow de Int32;
     * - preservar ceros iniciales;
     * - no realizar operaciones aritméticas sobre ella.
     */
    [Required]
    [MaxLength(20)]
    public string Cedula { get; set; } = string.Empty;

    public DateTime FechaCreacion { get; set; } =
        DateTime.UtcNow;

    public DateTime FechaModificacion { get; set; } =
        DateTime.UtcNow;

    public int? IdUsuariosSistema { get; set; }

    // FK explícita hacia UsuariosModeloIA.
    // Esta será la única FK de Persona hacia la identidad biométrica.
    public int? IdUsuariosModeloIA { get; set; }

    public UsuariosSistema? UsuarioSistema { get; set; }

    public UsuariosModeloIA? UsuarioModeloIA { get; set; }
}
