namespace SistemaBiometrico.Api.Entities;

public class TipoAsuntoIncidencias
{
    public int Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;

    public ICollection<Incidencias> Incidencias { get; set; } = new List<Incidencias>();
}