namespace Application.Models
{
    public class EstadisticasDto
    {
        public int Total { get; set; }
        public int Exitosos { get; set; }
        public int Denegados { get; set; }
        public int Desconocidos { get; set; }
        public int Fallidos { get; set; }
        public double TiempoProm { get; set; }
    }
}
