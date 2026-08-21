namespace Application.Models
{
    public class HistorialItemDto
    {
        public string Fecha { get; set; } = "";
        public string Hora { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string Resultado { get; set; } = ""; // "Permitido" | "Denegado"
        public double TiempoMs { get; set; }
    }
}
