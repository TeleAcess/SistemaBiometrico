namespace Application.Models
{
    public class UserProfileDto
    {
        public string Nombre { get; set; } = string.Empty;
        public string Correo { get; set; } = string.Empty;
        public string Cargo { get; set; } = "Usuario";
        public string Telefono { get; set; } = "+593 99 999 9999";
        public string FechaCreacion { get; set; } = string.Empty;
        public string AdminNombre { get; set; } = "Administrador del Sistema";
        public string AdminCorreo { get; set; } = "admin@teleaccess.com";
        public string AdminTelefono { get; set; } = "+593 99 999 9999";
    }
}
