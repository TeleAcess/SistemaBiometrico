using System.Net.Http.Json;
using Application.Models;

namespace Application.Services;

public class DashboardService
{
    private readonly HttpClient _http;


    public DashboardService(
        HttpClient http)
    {
        _http = http;
    }


    // ============================================================
    // STATS
    // ============================================================

    public async Task<EstadisticasDto>
        GetEstadisticasAsync(
            CancellationToken ct = default)
    {
        try
        {
            var dto =
                await _http.GetFromJsonAsync<StatsResponse>(
                    "dashboard/stats",
                    ct);

            return new EstadisticasDto
            {
                Total =
                    dto?.Total ?? 0,

                Exitosos =
                    dto?.Exitosos ?? 0,

                Denegados =
                    dto?.Denegados ?? 0,

                Desconocidos =
                    dto?.Desconocidos ?? 0,

                Fallidos =
                    dto?.Fallidos ?? 0,

                TiempoProm =
                    dto?.TiempoProm ?? 0
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[DashboardService] Error stats: {ex.Message}");

            return new EstadisticasDto();
        }
    }


    // ============================================================
    // HISTORY
    // ============================================================

    public async Task<List<HistorialItemDto>>
        GetHistorialAsync(
            CancellationToken ct = default)
    {
        try
        {
            var items =
                await _http.GetFromJsonAsync<
                    List<HistoryResponse>>(
                    "dashboard/history?limit=50",
                    ct);

            return items?
                .Select(
                    i => new HistorialItemDto
                    {
                        Fecha =
                            i.Fecha,

                        Hora =
                            i.Hora,

                        Nombre =
                            i.Nombre,

                        Resultado =
                            i.Resultado,

                        NivelConfianza =
                            i.NivelConfianza
                    })
                .ToList()
                ?? new List<HistorialItemDto>();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[DashboardService] Error history: {ex.Message}");

            return new List<HistorialItemDto>();
        }
    }


    // ============================================================
    // CHART
    // ============================================================

    public async Task<ChartDataDto>
        GetEstadisticasChartAsync(
            string rango,
            CancellationToken ct = default)
    {
        try
        {
            var safeRange =
                string.IsNullOrWhiteSpace(rango)
                    ? "week"
                    : rango.Trim();

            var dto =
                await _http.GetFromJsonAsync<ChartResponse>(
                    $"dashboard/chart?rango={Uri.EscapeDataString(safeRange)}",
                    ct);

            return new ChartDataDto
            {
                Labels =
                    dto?.Labels
                    ?? Array.Empty<string>(),

                Exitosos =
                    dto?.Exitosos
                    ?? Array.Empty<int>(),

                Denegados =
                    dto?.Denegados
                    ?? Array.Empty<int>()
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[DashboardService] Error chart: {ex.Message}");

            return new ChartDataDto();
        }
    }


    // ============================================================
    // RESPONSE DTOs
    // ============================================================

    private sealed record StatsResponse(
        int Total,
        int Exitosos,
        int Denegados,
        int Desconocidos,
        int Fallidos,
        double TiempoProm);


    private sealed record HistoryResponse(
        string Fecha,
        string Hora,
        string Nombre,
        string Resultado,
        double NivelConfianza);


    private sealed record ChartResponse(
        string[] Labels,
        int[] Exitosos,
        int[] Denegados);
}
