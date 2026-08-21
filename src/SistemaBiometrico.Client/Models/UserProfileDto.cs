namespace Application.Models;

public class UserProfileDto
{
    public string Nombre { get; set; } = string.Empty;
    public string? Correo { get; set; }
    public string? Telefono { get; set; }
    public string Cargo { get; set; } = string.Empty;
    public string? FechaCreacion { get; set; }
    public string? AdminTelefono { get; set; }
}