namespace Application.Models
{
    public class PersonaDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Documento { get; set; } = string.Empty;
        public string Estado { get; set; } = "Activo"; // Activo / Inactivo
        public DateTime FechaRegistro { get; set; }
        public DateTime? UltimoAcceso { get; set; }
        public int CantidadAccesos { get; set; }
        public string Observacion { get; set; } = string.Empty;

        // Campo para enviar la imagen codificada en Base64 al backend / modelo de IA
        public string? FotoBase64 { get; set; }
    }

}


