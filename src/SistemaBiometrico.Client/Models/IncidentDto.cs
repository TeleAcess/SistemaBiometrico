namespace Application.Models;

public class IncidentDto
{
    public string Fecha { get; set; } = string.Empty;
    public string UsuarioNombre { get; set; } = string.Empty;
    public string Documento { get; set; } = string.Empty;
    public string Asunto { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
}