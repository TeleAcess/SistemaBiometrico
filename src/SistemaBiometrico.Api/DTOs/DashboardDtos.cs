using System;
using System.Collections.Generic;

namespace SistemaBiometrico.Api.DTOs;


//
// ============================================================
// DASHBOARD STATS
// ============================================================
//

public record DashboardStatsDto(
    int Total,
    int Exitosos,
    int Denegados,
    int Desconocidos,
    int Fallidos,
    double TiempoProm
);


//
// ============================================================
// DASHBOARD HISTORY ITEM
// ============================================================
//

public record DashboardHistoryItemDto(
    string Fecha,
    string Hora,
    string Nombre,
    string Resultado,
    double NivelConfianza
);


//
// ============================================================
// DASHBOARD HISTORY USER FILTER
// ============================================================
//
// Este DTO representa una opción del selector:
//
//     Usuario biométrico
//     [ Sebastian Briones ▼ ]
//
// UsuarioModeloIAId es la clave interna que utilizaremos
// para filtrar RegistrosAcceso.
//
// Nombre es exclusivamente el texto mostrado al usuario.
//

public record DashboardHistoryUserFilterDto(
    int UsuarioModeloIAId,
    string Nombre
);


//
// ============================================================
// DASHBOARD HISTORY FILTER RESPONSE
// ============================================================
//
// Respuesta del nuevo endpoint:
//
// GET /dashboard/history/filter
//
// Contiene:
//
// - registros encontrados;
// - total de coincidencias;
// - página actual;
// - tamaño de página;
// - total de páginas;
// - filtros que fueron aplicados.
//
// Las fechas Desde/Hasta representan fechas LOCALES de
// Ecuador continental.
//
// En DashboardEndpoints las convertiremos a límites UTC
// antes de consultar SQLite.
//

public record DashboardHistoryFilterResponseDto(
    IReadOnlyList<DashboardHistoryItemDto> Items,
    int Total,
    int Page,
    int PageSize,
    int TotalPages,
    int? UsuarioModeloIAId,
    DateOnly? Desde,
    DateOnly? Hasta
);


//
// ============================================================
// DASHBOARD CHART
// ============================================================
//

public record DashboardChartDto(
    string[] Labels,
    int[] Exitosos,
    int[] Denegados
);
