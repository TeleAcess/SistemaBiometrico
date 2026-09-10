using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Entities;

namespace SistemaBiometrico.Api.Endpoints;

public static class DashboardEndpoints
{
    /*
     * Todos los registros biométricos se almacenan en UTC.
     * El Dashboard se presenta en hora de Ecuador continental:
     * America/Guayaquil = UTC-5.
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
                var query = db.RegistrosAcceso.AsNoTracking();

                var total = await query.CountAsync(ct);

                var exitosos = await query.CountAsync(
                    r =>
                        r.ResultadoDecision == "Permitido"
                        || r.ResultadoDecision == "access_granted",
                    ct);

                var denegados = await query.CountAsync(
                    r =>
                        r.ResultadoDecision == "Denegado"
                        || r.ResultadoDecision == "access_denied",
                    ct);

                var desconocidos = await query.CountAsync(
                    r =>
                        r.ResultadoDecision == "Desconocido"
                        || r.ResultadoDecision == "unknown_user",
                    ct);

                var fallidos = await query.CountAsync(
                    r =>
                        r.ResultadoDecision == "Fallido"
                        || r.ResultadoDecision == "spoof_detected",
                    ct);

                var promedioDuracionMs = await query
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
                        Math.Round(promedioDuracionMs, 2)));
            })
            .WithName("GetDashboardStats")
            .WithSummary("Estadísticas agregadas del sistema biométrico")
            .Produces<DashboardStatsDto>(StatusCodes.Status200OK);

        // ========================================================
        // GET /dashboard/history?limit=50
        // Endpoint existente: se conserva por compatibilidad.
        // ========================================================

        group.MapGet(
            "/history",
            async (
                AppDbContext db,
                int limit,
                CancellationToken ct) =>
            {
                limit = limit <= 0
                    ? 50
                    : Math.Clamp(limit, 1, 200);

                IQueryable<RegistrosAcceso> query =
                    db.RegistrosAcceso.AsNoTracking();

                var items = await LoadHistoryItemsAsync(
                    db,
                    query,
                    skip: 0,
                    take: limit,
                    ct);

                return Results.Ok(items);
            })
            .WithName("GetDashboardHistory")
            .WithSummary("Historial reciente convertido a hora de Ecuador")
            .Produces<List<DashboardHistoryItemDto>>(
                StatusCodes.Status200OK);

        // ========================================================
        // GET /dashboard/history/users
        // Lista de usuarios biométricos para el selector del filtro.
        // ========================================================

        group.MapGet(
            "/history/users",
            async (
                AppDbContext db,
                CancellationToken ct) =>
            {
                /*
                 * UsuariosModeloIA.Id = 1 es el registro semilla
                 * "Desconocido" y no representa una identidad biométrica
                 * seleccionable por el usuario del Dashboard.
                 */
                var users = await db.UsuariosModeloIA
                    .AsNoTracking()
                    .Where(u => u.Id != 1)
                    .Select(u => new
                    {
                        u.Id,
                        u.BiometricUserKey,
                        u.Cargo
                    })
                    .ToListAsync(ct);

                var ids = users
                    .Select(u => u.Id)
                    .ToList();

                var personas = await db.Personas
                    .AsNoTracking()
                    .Where(p =>
                        p.IdUsuariosModeloIA.HasValue
                        && ids.Contains(p.IdUsuariosModeloIA.Value))
                    .Select(p => new
                    {
                        UsuarioModeloIAId = p.IdUsuariosModeloIA!.Value,
                        p.Nombre,
                        p.Apellido
                    })
                    .ToListAsync(ct);

                var personasPorUsuario = personas
                    .GroupBy(p => p.UsuarioModeloIAId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.First());

                var result = users
                    .Select(user =>
                    {
                        var nombre = string.Empty;

                        if (personasPorUsuario.TryGetValue(
                            user.Id,
                            out var persona))
                        {
                            nombre = string.Join(
                                " ",
                                new[]
                                {
                                    persona.Nombre,
                                    persona.Apellido
                                }
                                .Where(value =>
                                    !string.IsNullOrWhiteSpace(value)))
                                .Trim();
                        }

                        if (string.IsNullOrWhiteSpace(nombre))
                        {
                            if (!string.IsNullOrWhiteSpace(
                                user.BiometricUserKey))
                            {
                                nombre = user.BiometricUserKey!;
                            }
                            else if (!string.IsNullOrWhiteSpace(user.Cargo))
                            {
                                nombre = user.Cargo;
                            }
                            else
                            {
                                nombre = $"Usuario #{user.Id}";
                            }
                        }

                        return new DashboardHistoryUserFilterDto(
                            user.Id,
                            nombre);
                    })
                    .OrderBy(
                        u => u.Nombre,
                        StringComparer.Create(
                            EcuadorCulture,
                            ignoreCase: true))
                    .ToList();

                return Results.Ok(result);
            })
            .WithName("GetDashboardHistoryUsers")
            .WithSummary(
                "Usuarios biométricos disponibles para filtrar el historial")
            .Produces<List<DashboardHistoryUserFilterDto>>(
                StatusCodes.Status200OK);

        // ========================================================
        // GET /dashboard/history/filter
        //
        // Parámetros opcionales:
        //   usuarioModeloIaId=<id>
        //   desde=yyyy-MM-dd
        //   hasta=yyyy-MM-dd
        //   page=1
        //   pageSize=50
        //
        // Sin desde/hasta => todas las fechas.
        // Las fechas se interpretan en America/Guayaquil y después
        // se convierten a UTC para consultar SQLite.
        // ========================================================

        group.MapGet(
            "/history/filter",
            async (
                AppDbContext db,
                int? usuarioModeloIaId,
                DateOnly? desde,
                DateOnly? hasta,
                int? page,
                int? pageSize,
                CancellationToken ct) =>
            {
                if (usuarioModeloIaId.HasValue
                    && usuarioModeloIaId.Value <= 0)
                {
                    return Results.BadRequest(new
                    {
                        message =
                            "usuarioModeloIaId debe ser mayor que cero."
                    });
                }

                if (desde.HasValue
                    && hasta.HasValue
                    && desde.Value > hasta.Value)
                {
                    return Results.BadRequest(new
                    {
                        message =
                            "La fecha desde no puede ser posterior a la fecha hasta."
                    });
                }

                var resolvedPage = page.GetValueOrDefault(1);
                resolvedPage = resolvedPage <= 0
                    ? 1
                    : Math.Clamp(resolvedPage, 1, 100000);

                var resolvedPageSize = pageSize.GetValueOrDefault(50);
                resolvedPageSize = resolvedPageSize <= 0
                    ? 50
                    : Math.Clamp(resolvedPageSize, 1, 200);

                IQueryable<RegistrosAcceso> query =
                    db.RegistrosAcceso.AsNoTracking();

                if (usuarioModeloIaId.HasValue)
                {
                    var userId = usuarioModeloIaId.Value;

                    query = query.Where(r =>
                        (r.IdUsuarioModeloIA ?? r.IdUsuario) == userId);
                }

                if (desde.HasValue)
                {
                    var startLocal = desde.Value.ToDateTime(
                        TimeOnly.MinValue);

                    var startUtc = ConvertEcuadorBoundaryToUtc(
                        startLocal);

                    query = query.Where(r =>
                        r.FechaHora >= startUtc);
                }

                if (hasta.HasValue)
                {
                    /*
                     * Límite superior exclusivo:
                     * hasta=2026-09-09 incluye todo el día 09
                     * hasta las 23:59:59.999... en Ecuador.
                     */
                    var endLocalExclusive = hasta.Value
                        .AddDays(1)
                        .ToDateTime(TimeOnly.MinValue);

                    var endUtcExclusive =
                        ConvertEcuadorBoundaryToUtc(endLocalExclusive);

                    query = query.Where(r =>
                        r.FechaHora < endUtcExclusive);
                }

                var total = await query.CountAsync(ct);

                var totalPages = total == 0
                    ? 0
                    : (int)Math.Ceiling(
                        total / (double)resolvedPageSize);

                var skip = checked(
                    (resolvedPage - 1) * resolvedPageSize);

                var items = await LoadHistoryItemsAsync(
                    db,
                    query,
                    skip,
                    resolvedPageSize,
                    ct);

                return Results.Ok(
                    new DashboardHistoryFilterResponseDto(
                        Items: items,
                        Total: total,
                        Page: resolvedPage,
                        PageSize: resolvedPageSize,
                        TotalPages: totalPages,
                        UsuarioModeloIAId: usuarioModeloIaId,
                        Desde: desde,
                        Hasta: hasta));
            })
            .WithName("GetDashboardHistoryFiltered")
            .WithSummary(
                "Filtra historial por usuario biométrico y/o rango de fechas")
            .Produces<DashboardHistoryFilterResponseDto>(
                StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);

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
                var normalizedRange = string.IsNullOrWhiteSpace(rango)
                    ? "week"
                    : rango.Trim().ToLowerInvariant();

                var nowUtc = DateTime.UtcNow;

                var result = normalizedRange switch
                {
                    "today" => await GetTodayChartAsync(
                        db,
                        nowUtc,
                        ct),

                    "week" => await GetWeekChartAsync(
                        db,
                        nowUtc,
                        ct),

                    "month" => await GetMonthChartAsync(
                        db,
                        nowUtc,
                        ct),

                    "year" => await GetYearChartAsync(
                        db,
                        nowUtc,
                        ct),

                    _ => await GetWeekChartAsync(
                        db,
                        nowUtc,
                        ct)
                };

                return Results.Ok(result);
            })
            .WithName("GetDashboardChart")
            .WithSummary(
                "Actividad biométrica agrupada usando hora local de Ecuador")
            .Produces<DashboardChartDto>(StatusCodes.Status200OK);

        return app;
    }

    // ============================================================
    // HISTORY HELPERS
    // ============================================================

    private static async Task<List<DashboardHistoryItemDto>>
        LoadHistoryItemsAsync(
            AppDbContext db,
            IQueryable<RegistrosAcceso> query,
            int skip,
            int take,
            CancellationToken ct)
    {
        var rows = await query
            .OrderByDescending(r => r.FechaHora)
            .Skip(skip)
            .Take(take)
            .Select(r => new
            {
                r.FechaHora,
                r.ResultadoDecision,
                r.NivelConfianza,

                UsuarioModeloIAId =
                    r.IdUsuarioModeloIA ?? r.IdUsuario
            })
            .ToListAsync(ct);

        var ids = rows
            .Select(r => r.UsuarioModeloIAId)
            .Distinct()
            .ToList();

        var usuarios = await db.UsuariosModeloIA
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(
                u => u.Id,
                ct);

        var personas = await db.Personas
            .AsNoTracking()
            .Where(p =>
                p.IdUsuariosModeloIA.HasValue
                && ids.Contains(p.IdUsuariosModeloIA.Value))
            .Select(p => new
            {
                UsuarioModeloIAId = p.IdUsuariosModeloIA!.Value,
                p.Nombre,
                p.Apellido
            })
            .ToListAsync(ct);

        var personasPorUsuario = personas
            .GroupBy(p => p.UsuarioModeloIAId)
            .ToDictionary(
                g => g.Key,
                g => g.First());

        return rows
            .Select(row =>
            {
                var local = ConvertUtcToEcuador(row.FechaHora);

                var resultado = NormalizeDecisionForDisplay(
                    row.ResultadoDecision);

                string nombre;

                if (IsUnknownDecision(row.ResultadoDecision))
                {
                    nombre = "Desconocido";
                }
                else if (personasPorUsuario.TryGetValue(
                    row.UsuarioModeloIAId,
                    out var persona))
                {
                    nombre = string.Join(
                        " ",
                        new[]
                        {
                            persona.Nombre,
                            persona.Apellido
                        }
                        .Where(value =>
                            !string.IsNullOrWhiteSpace(value)))
                        .Trim();

                    if (string.IsNullOrWhiteSpace(nombre))
                    {
                        nombre = $"Usuario #{row.UsuarioModeloIAId}";
                    }
                }
                else if (usuarios.TryGetValue(
                    row.UsuarioModeloIAId,
                    out var usuario)
                    && !string.IsNullOrWhiteSpace(usuario.Cargo))
                {
                    /*
                     * Conservamos el mismo fallback del endpoint
                     * /dashboard/history existente.
                     */
                    nombre = usuario.Cargo;
                }
                else
                {
                    nombre = $"Usuario #{row.UsuarioModeloIAId}";
                }

                return new DashboardHistoryItemDto(
                    Fecha: local.ToString(
                        "dd/MM/yyyy",
                        EcuadorCulture),

                    Hora: local.ToString(
                        "HH:mm:ss",
                        EcuadorCulture),

                    Nombre: nombre,

                    Resultado: resultado,

                    NivelConfianza: Math.Clamp(
                        (double)row.NivelConfianza,
                        0.0,
                        1.0));
            })
            .ToList();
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
        var nowLocal = ConvertUtcToEcuador(nowUtc);
        var startLocal = nowLocal.Date;
        var endLocal = startLocal.AddDays(1);

        var rows = await LoadRangeAsync(
            db,
            startLocal,
            endLocal,
            ct);

        var labels = Enumerable
            .Range(0, 24)
            .Select(h => $"{h:00}:00")
            .ToArray();

        var exitosos = new int[24];
        var denegados = new int[24];

        foreach (var row in rows)
        {
            var local = ConvertUtcToEcuador(row.FechaHora);
            var index = local.Hour;

            if (IsSuccessDecision(row.ResultadoDecision))
            {
                exitosos[index]++;
            }
            else if (IsDeniedDecision(row.ResultadoDecision))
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
        var nowLocal = ConvertUtcToEcuador(nowUtc);

        var startLocal = nowLocal
            .Date
            .AddDays(-6);

        var endLocal = nowLocal
            .Date
            .AddDays(1);

        var rows = await LoadRangeAsync(
            db,
            startLocal,
            endLocal,
            ct);

        var days = Enumerable
            .Range(0, 7)
            .Select(i => startLocal.AddDays(i))
            .ToArray();

        var labels = days
            .Select(d => d.ToString(
                "ddd dd",
                EcuadorCulture))
            .ToArray();

        var exitosos = new int[7];
        var denegados = new int[7];

        foreach (var row in rows)
        {
            var local = ConvertUtcToEcuador(row.FechaHora);

            var index =
                (local.Date - startLocal.Date).Days;

            if (index < 0 || index >= 7)
            {
                continue;
            }

            if (IsSuccessDecision(row.ResultadoDecision))
            {
                exitosos[index]++;
            }
            else if (IsDeniedDecision(row.ResultadoDecision))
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
        var nowLocal = ConvertUtcToEcuador(nowUtc);

        var startLocal = new DateTime(
            nowLocal.Year,
            nowLocal.Month,
            1,
            0,
            0,
            0,
            DateTimeKind.Unspecified);

        var endLocal = startLocal.AddMonths(1);

        var rows = await LoadRangeAsync(
            db,
            startLocal,
            endLocal,
            ct);

        var daysInMonth = DateTime.DaysInMonth(
            nowLocal.Year,
            nowLocal.Month);

        var labels = Enumerable
            .Range(1, daysInMonth)
            .Select(d => d.ToString(EcuadorCulture))
            .ToArray();

        var exitosos = new int[daysInMonth];
        var denegados = new int[daysInMonth];

        foreach (var row in rows)
        {
            var local = ConvertUtcToEcuador(row.FechaHora);
            var index = local.Day - 1;

            if (index < 0 || index >= daysInMonth)
            {
                continue;
            }

            if (IsSuccessDecision(row.ResultadoDecision))
            {
                exitosos[index]++;
            }
            else if (IsDeniedDecision(row.ResultadoDecision))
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
        var nowLocal = ConvertUtcToEcuador(nowUtc);

        var startLocal = new DateTime(
            nowLocal.Year,
            1,
            1,
            0,
            0,
            0,
            DateTimeKind.Unspecified);

        var endLocal = startLocal.AddYears(1);

        var rows = await LoadRangeAsync(
            db,
            startLocal,
            endLocal,
            ct);

        var labels = new[]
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

        var exitosos = new int[12];
        var denegados = new int[12];

        foreach (var row in rows)
        {
            var local = ConvertUtcToEcuador(row.FechaHora);
            var index = local.Month - 1;

            if (index < 0 || index >= 12)
            {
                continue;
            }

            if (IsSuccessDecision(row.ResultadoDecision))
            {
                exitosos[index]++;
            }
            else if (IsDeniedDecision(row.ResultadoDecision))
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
        var startUtc = ConvertEcuadorBoundaryToUtc(startLocal);
        var endUtc = ConvertEcuadorBoundaryToUtc(endLocal);

        return await db.RegistrosAcceso
            .AsNoTracking()
            .Where(r =>
                r.FechaHora >= startUtc
                && r.FechaHora < endUtc)
            .Select(r => new ChartRecord
            {
                FechaHora = r.FechaHora,
                ResultadoDecision = r.ResultadoDecision
            })
            .ToListAsync(ct);
    }

    // ============================================================
    // DECISION HELPERS
    // ============================================================

    private static bool IsSuccessDecision(string? value)
    {
        return string.Equals(
                value,
                "Permitido",
                StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                value,
                "access_granted",
                StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDeniedDecision(string? value)
    {
        return string.Equals(
                value,
                "Denegado",
                StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                value,
                "access_denied",
                StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUnknownDecision(string? value)
    {
        return string.Equals(
                value,
                "Desconocido",
                StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                value,
                "unknown_user",
                StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeDecisionForDisplay(string? value)
    {
        var normalized = value?
            .Trim()
            .ToLowerInvariant();

        return normalized switch
        {
            "permitido" or "access_granted" => "Aceptado",
            "denegado" or "access_denied" => "Denegado",
            "desconocido" or "unknown_user" => "Desconocido",
            "fallido" or "spoof_detected" => "Fallido",
            null or "" => "Sin resultado",
            _ => value!.Trim()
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
            return CreateEcuadorFallbackTimeZone();
        }
        catch (InvalidTimeZoneException)
        {
            return CreateEcuadorFallbackTimeZone();
        }
    }

    private static TimeZoneInfo CreateEcuadorFallbackTimeZone()
    {
        return TimeZoneInfo.CreateCustomTimeZone(
            id: "America/Guayaquil-Fallback",
            baseUtcOffset: TimeSpan.FromHours(-5),
            displayName: "Ecuador (UTC-5)",
            standardDisplayName: "Ecuador (UTC-5)");
    }

    private static DateTime ConvertUtcToEcuador(DateTime value)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        return TimeZoneInfo.ConvertTimeFromUtc(
            utc,
            EcuadorTimeZone);
    }

    private static DateTime ConvertEcuadorBoundaryToUtc(
        DateTime localValue)
    {
        var unspecified = DateTime.SpecifyKind(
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
