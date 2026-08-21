using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.DTOs;

namespace SistemaBiometrico.Api.Endpoints;

public static class DashboardEndpoints
{
    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/dashboard")
            .WithTags("Dashboard")
            .RequireAuthorization();

        // GET /dashboard/stats
        group.MapGet("/stats", async (AppDbContext db) =>
        {
            var total = await db.RegistrosAcceso.CountAsync();
            var exitosos = await db.RegistrosAcceso.CountAsync(r => r.ResultadoDecision == "Permitido");
            var denegados = await db.RegistrosAcceso.CountAsync(r => r.ResultadoDecision == "Denegado");
            var desconocidos = await db.RegistrosAcceso.CountAsync(r => r.ResultadoDecision == "Desconocido");
            var fallidos = await db.RegistrosAcceso.CountAsync(r => r.ResultadoDecision == "Fallido");

            // Si la tabla está vacía retorna 0, de lo contrario calcula el promedio
            var promedioDuracionMs = total > 0
                ? await db.RegistrosAcceso.AverageAsync(r => (double)r.DuracionMs)
                : 0;

            return Results.Ok(new DashboardStatsDto(
                total,
                exitosos,
                denegados,
                desconocidos,
                fallidos,
                Math.Round(promedioDuracionMs, 2)
            ));
        })
        .WithName("GetDashboardStats")
        .WithSummary("Estadísticas agregadas de reconocimientos")
        .Produces<DashboardStatsDto>(StatusCodes.Status200OK);

        // GET /dashboard/history?limit=50
        //group.MapGet("/history", async (AppDbContext db, int limit = 50) =>
        //{
        //    var items = await db.RegistrosAcceso
        //        .AsNoTracking()
        //        .Include(r => r.UsuarioModeloIA)
        //        .OrderByDescending(r => r.FechaHora)
        //        .Take(limit)
        //        .Select(r => new DashboardHistoryItemDto(
        //            r.FechaHora.ToString("dd/MM/yyyy"),
        //            r.FechaHora.ToString("HH:mm:ss"),
        //            r.UsuarioModeloIA != null ? r.UsuarioModeloIA.Cargo : $"Usuario #{r.IdUsuario}",
        //            r.ResultadoDecision,
        //            (int)(r.DuracionMs) 
        //        ))
        //        .ToListAsync();

        //    return Results.Ok(items);
        //})
        //.WithName("GetDashboardHistory")
        //.WithSummary("Historial reciente de accesos")
        //.Produces<List<DashboardHistoryItemDto>>(StatusCodes.Status200OK);
        group.MapGet("/history", async (AppDbContext db, int limit = 50) =>
        {
            var query = from r in db.RegistrosAcceso.AsNoTracking()
                        join u in db.UsuariosModeloIA on r.IdUsuario equals u.Id into uGroup
                        from u in uGroup.DefaultIfEmpty()
                        join p in db.Personas on u.Id equals p.IdUsuariosModeloIA into pGroup
                        from p in pGroup.DefaultIfEmpty()
                        orderby r.FechaHora descending
                        select new
                        {
                            r.FechaHora,
                            r.ResultadoDecision,
                            r.DuracionMs,
                            NombrePersona = p != null ? $"{p.Nombre} {p.Apellido}" : null,
                            CargoUsuario = u != null ? u.Cargo : null,
                            IdUsuario = r.IdUsuario
                        };

            var items = await query.Take(limit).ToListAsync();

            var result = items.Select(r => new DashboardHistoryItemDto(
                r.FechaHora.ToString("dd/MM/yyyy"),
                r.FechaHora.ToString("HH:mm:ss"),
                r.NombrePersona ?? r.CargoUsuario ?? $"Usuario #{r.IdUsuario}",
                r.ResultadoDecision,
                r.DuracionMs
            )).ToList();

            return Results.Ok(result);
        })
        .WithName("GetDashboardHistory")
        .WithSummary("Historial reciente de accesos con nombre real del usuario")
        .Produces<List<DashboardHistoryItemDto>>(StatusCodes.Status200OK);

        // GET /dashboard/chart?rango=week
        group.MapGet("/chart", async (AppDbContext db, string rango = "week") =>
        {
            var now = DateTime.UtcNow;
            DashboardChartDto result;

            switch (rango.ToLowerInvariant())
            {
                case "today":
                    result = await GetTodayChartAsync(db, now);
                    break;
                case "week":
                    result = await GetWeekChartAsync(db, now);
                    break;
                case "month":
                    result = await GetMonthChartAsync(db, now);
                    break;
                case "year":
                    result = await GetYearChartAsync(db, now);
                    break;
                default:
                    result = new DashboardChartDto(Array.Empty<string>(), Array.Empty<int>(), Array.Empty<int>());
                    break;
            }

            return Results.Ok(result);
        })
        .WithName("GetDashboardChart")
        .WithSummary("Datos para el gráfico de actividad")
        .Produces<DashboardChartDto>(StatusCodes.Status200OK);

        return app;
    }

    //private static async Task<DashboardChartDto> GetTodayChartAsync(AppDbContext db, DateTime now)
    //{
    //    var hoy = now.Date;

    //    var horas = Enumerable.Range(0, 24).Select(h => hoy.AddHours(h)).ToList();
    //    var labels = horas.Select(h => $"{h.Hour:00}:00").ToArray();
    //    var exitosos = new int[24];
    //    var denegados = new int[24];

    //    var datosAgrupados = await db.RegistrosAcceso
    //.AsNoTracking()
    //.Where(r => r.FechaHora >= hoy)
    //.GroupBy(r => new { Hora = r.FechaHora.Hour, r.ResultadoDecision })
    //.Select(g => new {
    //    Hora = g.Key.Hora,
    //    Resultado = g.Key.ResultadoDecision,
    //    Total = g.Count()
    //})
    //.ToListAsync();

    //    for (int i = 0; i < 24; i++)
    //    {
    //        exitosos[i] = datosAgrupados.FirstOrDefault(d => d.Hora == i && d.Resultado == "Permitido")?.Total ?? 0;
    //        denegados[i] = datosAgrupados.FirstOrDefault(d => d.Hora == i && d.Resultado == "Denegado")?.Total ?? 0;
    //    }

    //    return new DashboardChartDto(labels, exitosos, denegados);
    //}

    private static async Task<DashboardChartDto> GetTodayChartAsync(AppDbContext db, DateTime now)
    {
        var inicioHoy = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc);
        var finHoy = inicioHoy.AddDays(1);

        var regs = await db.RegistrosAcceso
            .AsNoTracking()
            .Where(r => r.FechaHora >= inicioHoy && r.FechaHora < finHoy)
            .ToListAsync();

        var labels = Enumerable.Range(0, 24).Select(h => $"{h:00}:00").ToArray();
        var exitosos = new int[24];
        var denegados = new int[24];

        for (int i = 0; i < 24; i++)
        {
            var hora = i;
            var chunk = regs.Where(r => r.FechaHora.Hour == hora).ToList();
            exitosos[i] = chunk.Count(r => r.ResultadoDecision == "Permitido");
            denegados[i] = chunk.Count(r => r.ResultadoDecision == "Denegado");
        }

        return new DashboardChartDto(labels, exitosos, denegados);
    }
    private static async Task<DashboardChartDto> GetWeekChartAsync(AppDbContext db, DateTime now)
    {
        var hace6Dias = now.Date.AddDays(-6);
        var regs = await db.RegistrosAcceso
            .AsNoTracking()
            .Where(r => r.FechaHora >= hace6Dias)
            .ToListAsync();

        var dias = Enumerable.Range(0, 7).Select(i => hace6Dias.AddDays(i)).ToList();
        var labels = dias.Select(d => d.ToString("ddd", new System.Globalization.CultureInfo("es-ES"))).ToArray();
        var exitosos = new int[7];
        var denegados = new int[7];

        for (int i = 0; i < 7; i++)
        {
            var dia = dias[i];
            var chunk = regs.Where(r => r.FechaHora.Date == dia.Date).ToList();
            exitosos[i] = chunk.Count(r => r.ResultadoDecision == "Permitido");
            denegados[i] = chunk.Count(r => r.ResultadoDecision == "Denegado");
        }

        return new DashboardChartDto(labels, exitosos, denegados);
    }

    private static async Task<DashboardChartDto> GetMonthChartAsync(AppDbContext db, DateTime now)
    {
        var inicioMes = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var regs = await db.RegistrosAcceso
            .AsNoTracking()
            .Where(r => r.FechaHora >= inicioMes)
            .ToListAsync();

        var diasEnMes = DateTime.DaysInMonth(now.Year, now.Month);
        var labels = Enumerable.Range(1, diasEnMes).Select(d => d.ToString()).ToArray();
        var exitosos = new int[diasEnMes];
        var denegados = new int[diasEnMes];

        for (int i = 0; i < diasEnMes; i++)
        {
            var dia = i + 1;
            var chunk = regs.Where(r => r.FechaHora.Day == dia).ToList();
            exitosos[i] = chunk.Count(r => r.ResultadoDecision == "Permitido");
            denegados[i] = chunk.Count(r => r.ResultadoDecision == "Denegado");
        }

        return new DashboardChartDto(labels, exitosos, denegados);
    }

    private static async Task<DashboardChartDto> GetYearChartAsync(AppDbContext db, DateTime now)
    {
        var inicioAño = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var regs = await db.RegistrosAcceso
            .AsNoTracking()
            .Where(r => r.FechaHora >= inicioAño)
            .ToListAsync();

        var meses = new[] { "Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic" };
        var exitosos = new int[12];
        var denegados = new int[12];

        for (int i = 0; i < 12; i++)
        {
            var mes = i + 1;
            var chunk = regs.Where(r => r.FechaHora.Month == mes).ToList();
            exitosos[i] = chunk.Count(r => r.ResultadoDecision == "Permitido");
            denegados[i] = chunk.Count(r => r.ResultadoDecision == "Denegado");
        }

        return new DashboardChartDto(meses, exitosos, denegados);
    }
}