namespace Application.Models
{
    public class EstadoCamaraDto
    {
        public bool EnVivo { get; set; }
        public string EstadoConexion { get; set; } = "Desconectado";
        public string Resolucion { get; set; } = "1920x1080";
        public int Fps { get; set; } = 30;
        public string Dispositivo { get; set; } = "Jetson Orin Nano";
        public string UltimoResultado { get; set; } = "Esperando captura...";
        public bool AccesoPermitido { get; set; }
    }
}
