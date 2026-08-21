namespace SistemaBiometrico.Client.Models;

public class IncidenciaDto
{
    public string UsuarioNombre { get; set; } = string.Empty;
    public string Documento { get; set; } = string.Empty;
    public string Asunto { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public DateTime Fecha { get; set; } = DateTime.MinValue;
}
