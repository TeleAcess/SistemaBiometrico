using Application.Models;

namespace Application.Services;

public class MockDataService
{
    public EstadisticasDto GetEstadisticas()
    {
        return new EstadisticasDto
        {
            Total = 1248,
            Exitosos = 1156,
            Denegados = 42,
            Desconocidos = 31,
            Fallidos = 19,
            TiempoProm = 340
        };
    }

    public List<HistorialItemDto> GetHistorial()
    {
        return new List<HistorialItemDto>
        {
            new() { Fecha = "09/08/2026", Hora = "14:32:15", Nombre = "Juan Pérez", Resultado = "Permitido", TiempoMs = 320 },
            new() { Fecha = "09/08/2026", Hora = "14:28:44", Nombre = "María García", Resultado = "Denegado", TiempoMs = 410 },
            new() { Fecha = "09/08/2026", Hora = "14:15:22", Nombre = "Carlos López", Resultado = "Permitido", TiempoMs = 290 },
            new() { Fecha = "09/08/2026", Hora = "13:58:07", Nombre = "Desconocido", Resultado = "Denegado", TiempoMs = 520 },
            new() { Fecha = "09/08/2026", Hora = "13:45:33", Nombre = "Ana Torres", Resultado = "Permitido", TiempoMs = 310 },
        };
    }

    public ChartDataDto GetEstadisticasChart(string rango)
    {
        return rango switch
        {
            "today" => new ChartDataDto
            {
                Labels = new[] { "08:00", "10:00", "12:00", "14:00", "16:00", "18:00" },
                Exitosos = new[] { 12, 18, 25, 14, 20, 16 },
                Denegados = new[] { 1, 0, 2, 1, 0, 1 }
            },
            "week" => new ChartDataDto
            {
                Labels = new[] { "Lun", "Mar", "Mié", "Jue", "Vie", "Sáb", "Dom" },
                Exitosos = new[] { 120, 135, 128, 142, 150, 80, 60 },
                Denegados = new[] { 5, 3, 8, 4, 6, 2, 1 }
            },
            "month" => new ChartDataDto
            {
                Labels = new[] { "Sem 1", "Sem 2", "Sem 3", "Sem 4" },
                Exitosos = new[] { 450, 520, 480, 510 },
                Denegados = new[] { 20, 15, 25, 18 }
            },
            "year" => new ChartDataDto
            {
                Labels = new[] { "Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago" },
                Exitosos = new[] { 800, 950, 1100, 1050, 1200, 1300, 1250, 1156 },
                Denegados = new[] { 30, 25, 40, 35, 45, 38, 42, 42 }
            },
            _ => new ChartDataDto()
        };
    }
}