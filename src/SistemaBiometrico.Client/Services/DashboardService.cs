using System.Globalization;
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
    // HISTORY - COMPATIBILIDAD
    // ============================================================
    //
    // Conservamos este método porque ya existe en el Dashboard
    // actual y puede ser utilizado por otras partes del cliente.
    //
    // GET /dashboard/history?limit=50
    //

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
    // HISTORY USERS
    // ============================================================
    //
    // Obtiene los usuarios biométricos disponibles para el
    // selector:
    //
    //     Todos los usuarios
    //     Sebastian ...
    //     Kevin ...
    //
    // GET /dashboard/history/users
    //

    public async Task<List<HistorialUsuarioFiltroDto>>
        GetUsuariosHistorialAsync(
            CancellationToken ct = default)
    {
        try
        {
            var usuarios =
                await _http.GetFromJsonAsync<
                    List<HistorialUsuarioFiltroDto>>(
                    "dashboard/history/users",
                    ct);

            return usuarios
                ?? new List<HistorialUsuarioFiltroDto>();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[DashboardService] Error history users: {ex.Message}");

            return new List<HistorialUsuarioFiltroDto>();
        }
    }


    // ============================================================
    // FILTERED HISTORY
    // ============================================================
    //
    // Ejemplos:
    //
    // Todos los usuarios + todas las fechas:
    //
    // /dashboard/history/filter?page=1&pageSize=50
    //
    //
    // Usuario específico:
    //
    // /dashboard/history/filter
    //     ?usuarioModeloIaId=2
    //     &page=1
    //     &pageSize=50
    //
    //
    // Rango:
    //
    // /dashboard/history/filter
    //     ?desde=2026-09-01
    //     &hasta=2026-09-09
    //     &page=1
    //     &pageSize=50
    //
    //
    // Usuario + rango:
    //
    // /dashboard/history/filter
    //     ?usuarioModeloIaId=2
    //     &desde=2026-09-01
    //     &hasta=2026-09-09
    //     &page=1
    //     &pageSize=50
    //

    public async Task<HistorialFiltroResponseDto>
        GetHistorialFiltradoAsync(
            int? usuarioModeloIaId,
            DateOnly? desde,
            DateOnly? hasta,
            int page = 1,
            int pageSize = 50,
            CancellationToken ct = default)
    {
        try
        {
            page =
                Math.Max(
                    page,
                    1);

            pageSize =
                Math.Clamp(
                    pageSize,
                    1,
                    200);


            var query =
                new List<string>();


            if (usuarioModeloIaId.HasValue)
            {
                query.Add(
                    "usuarioModeloIaId="
                    + usuarioModeloIaId.Value
                        .ToString(
                            CultureInfo.InvariantCulture));
            }


            if (desde.HasValue)
            {
                query.Add(
                    "desde="
                    + Uri.EscapeDataString(
                        desde.Value.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture)));
            }


            if (hasta.HasValue)
            {
                query.Add(
                    "hasta="
                    + Uri.EscapeDataString(
                        hasta.Value.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture)));
            }


            query.Add(
                "page="
                + page.ToString(
                    CultureInfo.InvariantCulture));


            query.Add(
                "pageSize="
                + pageSize.ToString(
                    CultureInfo.InvariantCulture));


            var url =
                "dashboard/history/filter?"
                + string.Join(
                    "&",
                    query);


            var response =
                await _http.GetFromJsonAsync<
                    HistorialFiltroResponseDto>(
                    url,
                    ct);


            if (response is null)
            {
                return new HistorialFiltroResponseDto
                {
                    Page =
                        page,

                    PageSize =
                        pageSize,

                    UsuarioModeloIAId =
                        usuarioModeloIaId,

                    Desde =
                        desde,

                    Hasta =
                        hasta
                };
            }


            response.Items ??=
                new List<HistorialItemDto>();


            return response;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[DashboardService] Error filtered history: {ex.Message}");

            return new HistorialFiltroResponseDto
            {
                Page =
                    Math.Max(
                        page,
                        1),

                PageSize =
                    Math.Clamp(
                        pageSize,
                        1,
                        200),

                UsuarioModeloIAId =
                    usuarioModeloIaId,

                Desde =
                    desde,

                Hasta =
                    hasta
            };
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
