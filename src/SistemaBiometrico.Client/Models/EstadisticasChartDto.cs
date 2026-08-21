namespace Application.Models
{
    public class EstadisticasChartDto
    {
        public List<string> Labels { get; set; } = new();
        public List<int> Exitosos { get; set; } = new();
        public List<int> Denegados { get; set; } = new();
    }
}
