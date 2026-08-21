namespace Application.Models
{
    public class DashboardMetricsDto
    {
        public int UsuariosRegistrados { get; set; } = 0;
        public int AccesosHoy { get; set; } = 0;
        public string TasaAcierto { get; set; } = "100%";
        public int AlertasActivas { get; set; } = 0;
    }
}
