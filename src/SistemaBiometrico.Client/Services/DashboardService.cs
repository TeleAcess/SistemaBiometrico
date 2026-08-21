using System.Net.Http.Json;
using Application.Models;

namespace Application.Services;

public class DashboardService
{
    private readonly HttpClient _http;

    public DashboardService(HttpClient http) => _http = http;

    public async Task<EstadisticasDto> GetEstadisticasAsync()
    {
        try
        {
            var dto = await _http.GetFromJsonAsync<StatsResponse>("dashboard/stats");
            return new EstadisticasDto
            {
                Total = dto?.Total ?? 0,
                Exitosos = dto?.Exitosos ?? 0,
                Denegados = dto?.Denegados ?? 0,
                Desconocidos = dto?.Desconocidos ?? 0,
                Fallidos = dto?.Fallidos ?? 0,
                TiempoProm = dto?.TiempoProm ?? 0
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[DashboardService] Error stats: {ex.Message}");
            return new EstadisticasDto();
        }
    }

    // Método síncrono para compatibilidad con tu @code anterior (llama al async internamente)
    public EstadisticasDto GetEstadisticas() =>
        GetEstadisticasAsync().GetAwaiter().GetResult();

    public async Task<List<HistorialItemDto>> GetHistorialAsync()
    {
        try
        {
            var items = await _http.GetFromJsonAsync<List<HistoryResponse>>("dashboard/history?limit=50");
            return items?.Select(i => new HistorialItemDto
            {
                Fecha = i.Fecha,
                Hora = i.Hora,
                Nombre = i.Nombre,
                Resultado = i.Resultado,
                TiempoMs = i.TiempoMs
            }).ToList() ?? new List<HistorialItemDto>();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[DashboardService] Error history: {ex.Message}");
            return new List<HistorialItemDto>();
        }
    }

    public List<HistorialItemDto> GetHistorial() =>
        GetHistorialAsync().GetAwaiter().GetResult();

    public async Task<ChartDataDto> GetEstadisticasChartAsync(string rango)
    {
        try
        {
            var dto = await _http.GetFromJsonAsync<ChartResponse>($"dashboard/chart?rango={rango}");
            return new ChartDataDto
            {
                Labels = dto?.Labels ?? Array.Empty<string>(),
                Exitosos = dto?.Exitosos ?? Array.Empty<int>(),
                Denegados = dto?.Denegados ?? Array.Empty<int>()
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[DashboardService] Error chart: {ex.Message}");
            return new ChartDataDto();
        }
    }

    // DTOs internos de respuesta (mapean 1:1 con el backend)
    private record StatsResponse(int Total, int Exitosos, int Denegados, int Desconocidos, int Fallidos, double TiempoProm);
    private record HistoryResponse(string Fecha, string Hora, string Nombre, string Resultado, int TiempoMs);
    private record ChartResponse(string[] Labels, int[] Exitosos, int[] Denegados);
}