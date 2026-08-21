namespace SistemaBiometrico.Api.DTOs;

public record DashboardStatsDto(
    int Total,
    int Exitosos,
    int Denegados,
    int Desconocidos,
    int Fallidos,
    double TiempoProm
);

public record DashboardHistoryItemDto(
    string Fecha,
    string Hora,
    string Nombre,
    string Resultado,
    double TiempoMs
);

public record DashboardChartDto(
    string[] Labels,
    int[] Exitosos,
    int[] Denegados
);