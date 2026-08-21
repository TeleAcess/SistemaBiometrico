using System.Net.Http.Json;
using Application.Models;
using Microsoft.JSInterop;

namespace Application.Services;

public class ReportService
{
    private readonly HttpClient _http;

    public ReportService(HttpClient http) => _http = http;

    public async Task<List<IncidentDto>> GetIncidentsAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<List<IncidentDto>>("reports/incidents") ?? new();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ReportService] Incidencias: {ex.Message}");
            return new();
        }
    }

    public async Task<List<string>> GetSubjectsAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<List<string>>("reports/subjects") ?? new();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ReportService] Asuntos: {ex.Message}");
            return new() { "Fallo de reconocimiento facial", "Error en la cámara", "Problema con mi cuenta", "Otro" };
        }
    }

    public async Task<bool> CreateIncidentAsync(string documento, string asunto, string mensaje)
    {
        try
        {
            var response = await _http.PostAsJsonAsync("reports/incident", new
            {
                documento,
                asunto,
                mensaje
            });
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ReportService] Crear incidencia: {ex.Message}");
            return false;
        }
    }

    public async Task<byte[]?> DownloadReportAsync(string formato, string rango, string? fechaInicio, string? fechaFin)
    {
        try
        {
            var url = $"reports/export/{formato}?range={Uri.EscapeDataString(rango)}";
            if (rango == "custom" && !string.IsNullOrEmpty(fechaInicio))
            {
                url += $"&start={Uri.EscapeDataString(fechaInicio)}&end={Uri.EscapeDataString(fechaFin ?? fechaInicio)}";
            }

            return await _http.GetByteArrayAsync(url);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ReportService] Descarga {formato}: {ex.Message}");
            return null;
        }
    }
}