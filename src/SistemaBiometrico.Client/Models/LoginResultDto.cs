namespace Application.Models;

public class LoginResultDto
{
    public bool Exitoso { get; set; }
    //--Texto descriptivo del resultado--
    public string Mensaje { get; set; } = string.Empty; 
    public string Token { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;  
    public string Usuario { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;          
    public bool EstaActivo { get; set; }
    //--Para mostrar el username técnico. Ej: "Bienvenido, Decano" 
    public string NombreCompleto { get; set; } = string.Empty;  // De Persona.Nombre + Apellido

    //Blazor puede usarlo para saber si aún tiene sentido intentar refrescar o si directamente debe mandar al login.
    public DateTime RefreshTokenExpire { get; set; }            // Para saber cuándo expira el refresh
}

