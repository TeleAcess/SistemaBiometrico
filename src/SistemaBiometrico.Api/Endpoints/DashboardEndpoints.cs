using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.DTOs;

namespace SistemaBiometrico.Api.Endpoints;

public static class DashboardEndpoints
{
    /*
     * Todos los registros biométricos actuales se almacenan en UTC.
     *
     * El Dashboard se presenta en hora de Ecuador continental:
     *
     * America/Guayaquil = UTC-5
     *
     * SQLite continúa almacenando UTC.
     */
    private static readonly TimeZoneInfo EcuadorTimeZone =
        ResolveEcuadorTimeZone();

    private static readonly CultureInfo EcuadorCulture =
        CultureInfo.GetCultureInfo("es-EC");


    public static IEndpointRouteBuilder MapDashboardEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/dashboard")
            .WithTags("Dashboard")
            .RequireAuthorization();


        // ========================================================
        // GET /dashboard/stats
        // ========================================================

        group.MapGet(
            "/stats",
            async (
                AppDbContext db,
                CancellationToken ct) =>
            {
                var query =
                    db.RegistrosAcceso
                        .AsNoTracking();

                var total =
                    await query.CountAsync(ct);

                /*
                 * Compatibilidad:
                 *
                 * registros históricos:
                 *   Permitido
                 *   Denegado
                 *   Desconocido
                 *   Fallido
                 *
                 * pipeline biométrico actual:
                 *   access_granted
                 *   access_denied
                 *   unknown_user
                 *   spoof_detected
                 */
                var exitosos =
                    await query.CountAsync(
                        r =>
                            r.ResultadoDecision == "Permitido"
                            ||
                            r.ResultadoDecision == "access_granted",
                        ct);

                var denegados =
                    await query.CountAsync(
                        r =>
                            r.ResultadoDecision == "Denegado"
                            ||
                            r.ResultadoDecision == "access_denied",
                        ct);

                var desconocidos =
                    await query.CountAsync(
                        r =>
                            r.ResultadoDecision == "Desconocido"
                            ||
                            r.ResultadoDecision == "unknown_user",
                        ct);

                var fallidos =
                    await query.CountAsync(
                        r =>
                            r.ResultadoDecision == "Fallido"
                            ||
                            r.ResultadoDecision == "spoof_detected",
                        ct);

                /*
                 * No incluimos DuracionMs=0 porque significa
                 * "todavía no medido", no una operación de 0 ms.
                 */
                var promedioDuracionMs =
                    await query
                        .Where(r => r.DuracionMs > 0)
                        .Select(r => (double?)r.DuracionMs)
                        .AverageAsync(ct)
                    ?? 0.0;

                return Results.Ok(
                    new DashboardStatsDto(
                        total,
                        exitosos,
                        denegados,
                        desconocidos,
                        fallidos,
                        Math.Round(
                            promedioDuracionMs,
                            2)));
            })
            .WithName("GetDashboardStats")
            .WithSummary(
                "Estadísticas agregadas del sistema biométrico")
            .Produces<DashboardStatsDto>(
                StatusCodes.Status200OK);


        // ========================================================
        // GET /dashboard/history?limit=50
        // ========================================================

        group.MapGet(
            "/history",
            async (
                AppDbContext db,
                int limit,
                CancellationToken ct) =>
            {
                limit =
                    limit <= 0
                        ? 50
                        : Math.Clamp(
                            limit,
                            1,
                            200);

                /*
                 * Primero obtenemos los registros.
                 *
                 * Los registros nuevos usan IdUsuarioModeloIA.
                 *
                 * Los históricos pueden depender todavía
                 * de IdUsuario, por lo que conservamos fallback.
                 */
                var rows =
                    await db.RegistrosAcceso
                        .AsNoTracking()
                        .OrderByDescending(
                            r => r.FechaHora)
                        .Take(limit)
                        .Select(
                            r => new
                            {
                                r.FechaHora,
                                r.ResultadoDecision,
                                r.NivelConfianza,

                                UsuarioModeloIAId =
                                    r.IdUsuarioModeloIA
                                    ?? r.IdUsuario
                            })
                        .ToListAsync(ct);

                var ids =
                    rows
                        .Select(
                            r => r.UsuarioModeloIAId)
                        .Distinct()
                        .ToList();

                var usuarios =
                    await db.UsuariosModeloIA
                        .AsNoTracking()
                        .Where(
                            u => ids.Contains(u.Id))
                        .ToDictionaryAsync(
                            u => u.Id,
                            ct);

                var personas =
                    await db.Personas
                        .AsNoTracking()
                        .Where(
                            p =>
                                p.IdUsuariosModeloIA.HasValue
                                &&
                                ids.Contains(
                                    p.IdUsuariosModeloIA.Value))
                        .Select(
                            p => new
                            {
                                UsuarioModeloIAId =
                                    p.IdUsuariosModeloIA!.Value,

                                p.Nombre,
                                p.Apellido
                            })
                        .ToListAsync(ct);

                var personasPorUsuario =
                    personas
                        .GroupBy(
                            p => p.UsuarioModeloIAId)
                        .ToDictionary(
                            g => g.Key,
                            g => g.First());

                var result =
                    rows
                        .Select(
                            row =>
                            {
                                var local =
                                    ConvertUtcToEcuador(
                                        row.FechaHora);

                                var resultado =
                                    NormalizeDecisionForDisplay(
                                        row.ResultadoDecision);

                                string nombre;

                                if (IsUnknownDecision(
                                    row.ResultadoDecision))
                                {
                                    nombre =
                                        "Desconocido";
                                }
                                else if (
                                    personasPorUsuario.TryGetValue(
                                        row.UsuarioModeloIAId,
                                        out var persona))
                                {
                                    nombre =
                                        string.Join(
                                            " ",
                                            new[]
                                            {
                                                persona.Nombre,
                                                persona.Apellido
                                            }
                                            .Where(
                                                x =>
                                                    !string.IsNullOrWhiteSpace(
                                                        x)))
                                        .Trim();

                                    if (string.IsNullOrWhiteSpace(
                                        nombre))
                                    {
                                        nombre =
                                            $"Usuario #{row.UsuarioModeloIAId}";
                                    }
                                }
                                else if (
                                    usuarios.TryGetValue(
                                        row.UsuarioModeloIAId,
                                        out var usuario)
                                    &&
                                    !string.IsNullOrWhiteSpace(
                                        usuario.Cargo))
                                {
                                    nombre =
                                        usuario.Cargo;
                                }
                                else
                                {
                                    nombre =
                                        $"Usuario #{row.UsuarioModeloIAId}";
                                }

                                return new DashboardHistoryItemDto(
                                    Fecha:
                                        local.ToString(
                                            "dd/MM/yyyy",
                                            EcuadorCulture),

                                    Hora:
                                        local.ToString(
                                            "HH:mm:ss",
                                            EcuadorCulture),

                                    Nombre:
                                        nombre,

                                    Resultado:
                                        resultado,

                                    NivelConfianza:
                                        Math.Clamp(
                                            (double)row.NivelConfianza,
                                            0.0,
                                            1.0)
                                );
                            })
                        .ToList();

                return Results.Ok(result);
            })
            .WithName("GetDashboardHistory")
            .WithSummary(
                "Historial reciente convertido a hora de Ecuador")
            .Produces<List<DashboardHistoryItemDto>>(
                StatusCodes.Status200OK);


        // ========================================================
        // GET /dashboard/chart?rango=week
        // ========================================================

        group.MapGet(
            "/chart",
            async (
                AppDbContext db,
                string? rango,
                CancellationToken ct) =>
            {
                var normalizedRange =
                    string.IsNullOrWhiteSpace(rango)
                        ? "week"
                        : rango
                            .Trim()
                            .ToLowerInvariant();

                var nowUtc =
                    DateTime.UtcNow;

                var result =
                    normalizedRange switch
                    {
                        "today" =>
                            await GetTodayChartAsync(
                                db,
                                nowUtc,
                                ct),

                        "week" =>
                            await GetWeekChartAsync(
                                db,
                                nowUtc,
                                ct),

                        "month" =>
                            await GetMonthChartAsync(
                                db,
                                nowUtc,
                                ct),

                        "year" =>
                            await GetYearChartAsync(
                                db,
                                nowUtc,
                                ct),

                        _ =>
                            await GetWeekChartAsync(
                                db,
                                nowUtc,
                                ct)
                    };

                return Results.Ok(result);
            })
            .WithName("GetDashboardChart")
            .WithSummary(
                "Actividad biométrica agrupada usando hora local de Ecuador")
            .Produces<DashboardChartDto>(
                StatusCodes.Status200OK);


        return app;
    }


    // ============================================================
    // TODAY
    // ============================================================

    private static async Task<DashboardChartDto>
        GetTodayChartAsync(
            AppDbContext db,
            DateTime nowUtc,
            CancellationToken ct)
    {
        var nowLocal =
            ConvertUtcToEcuador(
                nowUtc);

        var startLocal =
            nowLocal.Date;

        var endLocal =
            startLocal.AddDays(1);

        var rows =
            await LoadRangeAsync(
                db,
                startLocal,
                endLocal,
                ct);

        var labels =
            Enumerable
                .Range(0, 24)
                .Select(
                    h => $"{h:00}:00")
                .ToArray();

        var exitosos =
            new int[24];

        var denegados =
            new int[24];

        foreach (var row in rows)
        {
            var local =
                ConvertUtcToEcuador(
                    row.FechaHora);

            var index =
                local.Hour;

            if (IsSuccessDecision(
                row.ResultadoDecision))
            {
                exitosos[index]++;
            }
            else if (IsDeniedDecision(
                row.ResultadoDecision))
            {
                denegados[index]++;
            }
        }

        return new DashboardChartDto(
            labels,
            exitosos,
            denegados);
    }


    // ============================================================
    // WEEK - últimos 7 días incluyendo hoy
    // ============================================================

    private static async Task<DashboardChartDto>
        GetWeekChartAsync(
            AppDbContext db,
            DateTime nowUtc,
            CancellationToken ct)
    {
        var nowLocal =
            ConvertUtcToEcuador(
                nowUtc);

        var startLocal =
            nowLocal
                .Date
                .AddDays(-6);

        var endLocal =
            nowLocal
                .Date
                .AddDays(1);

        var rows =
            await LoadRangeAsync(
                db,
                startLocal,
                endLocal,
                ct);

        var days =
            Enumerable
                .Range(0, 7)
                .Select(
                    i =>
                        startLocal
                            .AddDays(i))
                .ToArray();

        var labels =
            days
                .Select(
                    d =>
                        d.ToString(
                            "ddd dd",
                            EcuadorCulture))
                .ToArray();

        var exitosos =
            new int[7];

        var denegados =
            new int[7];

        foreach (var row in rows)
        {
            var local =
                ConvertUtcToEcuador(
                    row.FechaHora);

            var index =
                (local.Date - startLocal.Date)
                    .Days;

            if (index < 0 ||
                index >= 7)
            {
                continue;
            }

            if (IsSuccessDecision(
                row.ResultadoDecision))
            {
                exitosos[index]++;
            }
            else if (IsDeniedDecision(
                row.ResultadoDecision))
            {
                denegados[index]++;
            }
        }

        return new DashboardChartDto(
            labels,
            exitosos,
            denegados);
    }


    // ============================================================
    // MONTH
    // ============================================================

    private static async Task<DashboardChartDto>
        GetMonthChartAsync(
            AppDbContext db,
            DateTime nowUtc,
            CancellationToken ct)
    {
        var nowLocal =
            ConvertUtcToEcuador(
                nowUtc);

        var startLocal =
            new DateTime(
                nowLocal.Year,
                nowLocal.Month,
                1,
                0,
                0,
                0,
                DateTimeKind.Unspecified);

        var endLocal =
            startLocal.AddMonths(1);

        var rows =
            await LoadRangeAsync(
                db,
                startLocal,
                endLocal,
                ct);

        var daysInMonth =
            DateTime.DaysInMonth(
                nowLocal.Year,
                nowLocal.Month);

        var labels =
            Enumerable
                .Range(
                    1,
                    daysInMonth)
                .Select(
                    d => d.ToString(
                        EcuadorCulture))
                .ToArray();

        var exitosos =
            new int[daysInMonth];

        var denegados =
            new int[daysInMonth];

        foreach (var row in rows)
        {
            var local =
                ConvertUtcToEcuador(
                    row.FechaHora);

            var index =
                local.Day - 1;

            if (index < 0 ||
                index >= daysInMonth)
            {
                continue;
            }

            if (IsSuccessDecision(
                row.ResultadoDecision))
            {
                exitosos[index]++;
            }
            else if (IsDeniedDecision(
                row.ResultadoDecision))
            {
                denegados[index]++;
            }
        }

        return new DashboardChartDto(
            labels,
            exitosos,
            denegados);
    }


    // ============================================================
    // YEAR
    // ============================================================

    private static async Task<DashboardChartDto>
        GetYearChartAsync(
            AppDbContext db,
            DateTime nowUtc,
            CancellationToken ct)
    {
        var nowLocal =
            ConvertUtcToEcuador(
                nowUtc);

        var startLocal =
            new DateTime(
                nowLocal.Year,
                1,
                1,
                0,
                0,
                0,
                DateTimeKind.Unspecified);

        var endLocal =
            startLocal.AddYears(1);

        var rows =
            await LoadRangeAsync(
                db,
                startLocal,
                endLocal,
                ct);

        var labels =
            new[]
            {
                "Ene",
                "Feb",
                "Mar",
                "Abr",
                "May",
                "Jun",
                "Jul",
                "Ago",
                "Sep",
                "Oct",
                "Nov",
                "Dic"
            };

        var exitosos =
            new int[12];

        var denegados =
            new int[12];

        foreach (var row in rows)
        {
            var local =
                ConvertUtcToEcuador(
                    row.FechaHora);

            var index =
                local.Month - 1;

            if (index < 0 ||
                index >= 12)
            {
                continue;
            }

            if (IsSuccessDecision(
                row.ResultadoDecision))
            {
                exitosos[index]++;
            }
            else if (IsDeniedDecision(
                row.ResultadoDecision))
            {
                denegados[index]++;
            }
        }

        return new DashboardChartDto(
            labels,
            exitosos,
            denegados);
    }


    // ============================================================
    // RANGE
    // ============================================================

    private static async Task<List<ChartRecord>>
        LoadRangeAsync(
            AppDbContext db,
            DateTime startLocal,
            DateTime endLocal,
            CancellationToken ct)
    {
        var startUtc =
            ConvertEcuadorBoundaryToUtc(
                startLocal);

        var endUtc =
            ConvertEcuadorBoundaryToUtc(
                endLocal);

        return await db.RegistrosAcceso
            .AsNoTracking()
            .Where(
                r =>
                    r.FechaHora >= startUtc
                    &&
                    r.FechaHora < endUtc)
            .Select(
                r => new ChartRecord
                {
                    FechaHora =
                        r.FechaHora,

                    ResultadoDecision =
                        r.ResultadoDecision
                })
            .ToListAsync(ct);
    }


    // ============================================================
    // DECISION HELPERS
    // ============================================================

    private static bool IsSuccessDecision(
        string? value)
    {
        return string.Equals(
                   value,
                   "Permitido",
                   StringComparison.OrdinalIgnoreCase)
               ||
               string.Equals(
                   value,
                   "access_granted",
                   StringComparison.OrdinalIgnoreCase);
    }


    private static bool IsDeniedDecision(
        string? value)
    {
        return string.Equals(
                   value,
                   "Denegado",
                   StringComparison.OrdinalIgnoreCase)
               ||
               string.Equals(
                   value,
                   "access_denied",
                   StringComparison.OrdinalIgnoreCase);
    }


    private static bool IsUnknownDecision(
        string? value)
    {
        return string.Equals(
                   value,
                   "Desconocido",
                   StringComparison.OrdinalIgnoreCase)
               ||
               string.Equals(
                   value,
                   "unknown_user",
                   StringComparison.OrdinalIgnoreCase);
    }


    private static string NormalizeDecisionForDisplay(
        string? value)
    {
        var normalized =
            value?
                .Trim()
                .ToLowerInvariant();

        return normalized switch
        {
            "permitido"
                or "access_granted"
                => "Aceptado",

            "denegado"
                or "access_denied"
                => "Denegado",

            "desconocido"
                or "unknown_user"
                => "Desconocido",

            "fallido"
                or "spoof_detected"
                => "Fallido",

            null
                or ""
                => "Sin resultado",

            _ =>
                value!.Trim()
        };
    }


    // ============================================================
    // TIMEZONE HELPERS
    // ============================================================

    private static TimeZoneInfo ResolveEcuadorTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(
                "America/Guayaquil");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.CreateCustomTimeZone(
                id:
                    "America/Guayaquil-Fallback",

                baseUtcOffset:
                    TimeSpan.FromHours(-5),

                displayName:
                    "Ecuador (UTC-5)",

                standardDisplayName:
                    "Ecuador (UTC-5)");
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.CreateCustomTimeZone(
                id:
                    "America/Guayaquil-Fallback",

                baseUtcOffset:
                    TimeSpan.FromHours(-5),

                displayName:
                    "Ecuador (UTC-5)",

                standardDisplayName:
                    "Ecuador (UTC-5)");
        }
    }


    private static DateTime ConvertUtcToEcuador(
        DateTime value)
    {
        var utc =
            value.Kind switch
            {
                DateTimeKind.Utc =>
                    value,

                DateTimeKind.Local =>
                    value.ToUniversalTime(),

                _ =>
                    DateTime.SpecifyKind(
                        value,
                        DateTimeKind.Utc)
            };

        return TimeZoneInfo.ConvertTimeFromUtc(
            utc,
            EcuadorTimeZone);
    }


    private static DateTime ConvertEcuadorBoundaryToUtc(
        DateTime localValue)
    {
        var unspecified =
            DateTime.SpecifyKind(
                localValue,
                DateTimeKind.Unspecified);

        return TimeZoneInfo.ConvertTimeToUtc(
            unspecified,
            EcuadorTimeZone);
    }


    private sealed class ChartRecord
    {
        public DateTime FechaHora { get; init; }

        public string ResultadoDecision { get; init; }
            = string.Empty;
    }
}
