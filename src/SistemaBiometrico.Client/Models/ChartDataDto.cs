namespace Application.Models
{
    public class ChartDataDto
    {
        public string[] Labels { get; set; } = Array.Empty<string>();
        public int[] Exitosos { get; set; } = Array.Empty<int>();
        public int[] Denegados { get; set; } = Array.Empty<int>();
    }
}
