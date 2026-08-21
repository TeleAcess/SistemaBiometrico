using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Entities;

namespace SistemaBiometrico.Api.Endpoints;

public static class ReportEndpoints
{
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/reports")
            .WithTags("Reportes");

        // ─── ADMIN: Listar incidencias ─────────────────────────────
        group.MapGet("/incidents", [Authorize(Roles = "Administrador")] async (AppDbContext db) =>
        {
            var query = from u in db.UsuariosSistema.AsNoTracking()
                        where u.IdIncidencias != null
                        join i in db.Incidencias on u.IdIncidencias equals i.Id
                        join p in db.Personas on u.Id equals p.IdUsuariosSistema into pGroup
                        from p in pGroup.DefaultIfEmpty()
                        join t in db.TipoAsuntoIncidencias on i.IdTipoAsunto equals t.Id
                        orderby i.Fecha descending
                        select new IncidentDto(
                            i.Fecha.ToString("dd/MM/yyyy HH:mm"),
                            p != null ? $"{p.Nombre} {p.Apellido}".Trim() : u.Usuario,
                            p != null ? p.Cedula.ToString() : "—",
                            t.Titulo,
                            i.Mensaje
                        );

            return Results.Ok(await query.ToListAsync());
        })
        .WithName("GetIncidents")
        .WithSummary("Incidencias reportadas por usuarios (solo admin)")
        .Produces<List<IncidentDto>>(StatusCodes.Status200OK);

        // ─── ADMIN: Exportar reporte ───────────────────────────────
        group.MapGet("/export/{format}", [Authorize(Roles = "Administrador")] async (
            string format,
            string range,
            string? start,
            string? end,
            AppDbContext db) =>
        {
            var (desde, hasta) = ParseRange(range, start, end);

            var registros = await (
                from r in db.RegistrosAcceso.AsNoTracking()
                where r.FechaHora >= desde && r.FechaHora <= hasta
                join u in db.UsuariosModeloIA on r.IdUsuario equals u.Id into uGroup
                from u in uGroup.DefaultIfEmpty()
                join p in db.Personas on u.Id equals p.IdUsuariosModeloIA into pGroup
                from p in pGroup.DefaultIfEmpty()
                orderby r.FechaHora descending
                select new ReportRecord(
                    r.FechaHora.ToString("dd/MM/yyyy HH:mm"),
                    p != null ? $"{p.Nombre} {p.Apellido}".Trim() : (u != null ? u.Cargo : $"Usuario #{r.IdUsuario}"),
                    r.ResultadoDecision,
                    r.NivelConfianza,
                    (int)r.DuracionMs
                )
            ).ToListAsync();

            var safeDesde = desde.ToString("yyyyMMdd");
            var safeHasta = hasta.ToString("yyyyMMdd");

            return format.ToLowerInvariant() switch
            {
                "pdf" => GeneratePdf(registros, desde, hasta, safeDesde, safeHasta),
                "csv" => GenerateCsv(registros, safeDesde, safeHasta),
                "excel" => GenerateExcel(registros, safeDesde, safeHasta),
                _ => Results.BadRequest(new { error = "Formato no soportado. Use: pdf, csv, excel" })
            };
        })
        .WithName("ExportReport")
        .WithSummary("Exporta reporte de accesos (PDF, CSV, Excel)")
        .Produces<byte[]>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        // ─── USUARIO: Crear incidencia ───────────────────────────
        group.MapPost("/incident", [Authorize] async (
            CreateIncidentRequest dto,
            AppDbContext db) =>
        {
            // 1. Buscar persona por cédula
            var persona = await db.Personas
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Cedula.ToString() == dto.Documento);

            if (persona == null || persona.IdUsuariosSistema == null)
                return Results.BadRequest(new { error = "El número de identificación no está registrado en TeleAccess." });

            // 2. Buscar usuario
            var usuario = await db.UsuariosSistema
                .FirstOrDefaultAsync(u => u.Id == persona.IdUsuariosSistema);

            if (usuario == null)
                return Results.BadRequest(new { error = "Usuario no encontrado." });

            // 3. Buscar tipo de asunto
            var tipoAsunto = await db.TipoAsuntoIncidencias
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Titulo == dto.Asunto);

            if (tipoAsunto == null)
                return Results.BadRequest(new { error = "Asunto no válido." });

            // 4. Crear incidencia
            var incidencia = new Incidencias
            {
                Asunto = dto.Asunto,
                Mensaje = dto.Mensaje,
                Fecha = DateTime.Now,
                FechaCreacion = DateTime.UtcNow,
                FechaModificacion = DateTime.UtcNow,
                IdTipoAsunto = tipoAsunto.Id
            };

            db.Incidencias.Add(incidencia);
            await db.SaveChangesAsync();

            // 5. Asignar al usuario (limitación del ER actual: 1 incidencia por usuario)
            usuario.IdIncidencias = incidencia.Id;
            usuario.FechaModificacion = DateTime.UtcNow;
            await db.SaveChangesAsync();

            return Results.Ok(new { message = "Reporte enviado correctamente." });
        })
        .WithName("CreateIncident")
        .WithSummary("Envía una incidencia (usuarios estándar)")
        .Produces<object>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        // ─── ASUNTOS disponibles ─────────────────────────────────
        group.MapGet("/subjects", [AllowAnonymous] async (AppDbContext db) =>
        {
            var asuntos = await db.TipoAsuntoIncidencias
                .AsNoTracking()
                .Select(t => t.Titulo)
                .ToListAsync();

            return Results.Ok(asuntos);
        })
        .WithName("GetIncidentSubjects")
        .WithSummary("Lista de asuntos para el select de incidencias")
        .Produces<List<string>>(StatusCodes.Status200OK);

        return app;
    }

    // ─── Helpers ───────────────────────────────────────────────

    private static (DateTime desde, DateTime hasta) ParseRange(string range, string? start, string? end)
    {
        var now = DateTime.Now;
        return range.ToLowerInvariant() switch
        {
            "today" => (now.Date, now.Date.AddDays(1).AddTicks(-1)),
            "week" => (now.Date.AddDays(-6), now.Date.AddDays(1).AddTicks(-1)),
            "month" => (new DateTime(now.Year, now.Month, 1), new DateTime(now.Year, now.Month, 1).AddMonths(1).AddTicks(-1)),
            "year" => (new DateTime(now.Year, 1, 1), new DateTime(now.Year, 1, 1).AddYears(1).AddTicks(-1)),
            "custom" when DateTime.TryParse(start, out var s) && DateTime.TryParse(end, out var e)
                => (s, e.Date.AddDays(1).AddTicks(-1)),
            _ => (now.Date.AddDays(-30), now)
        };
    }

    private static IResult GeneratePdf(List<ReportRecord> data, DateTime desde, DateTime hasta, string d1, string d2)
    {
        var stream = new MemoryStream();

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(30);

                page.Header().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("TeleAccess").Bold().FontSize(24).FontColor("#1a1a2e");
                        col.Item().Text("Reporte de Control de Acceso").FontSize(14).FontColor("#6b7280");
                    });
                    row.RelativeItem().AlignRight().Column(col =>
                    {
                        col.Item().Text($"Período: {desde:dd/MM/yyyy} - {hasta:dd/MM/yyyy}").FontSize(10);
                        col.Item().Text($"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(10);
                    });
                });

                page.Content().PaddingVertical(20).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(3);
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(2);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Background("#1a1a2e").Padding(5).Text("Fecha/Hora").FontColor("#ffffff").Bold();
                        header.Cell().Background("#1a1a2e").Padding(5).Text("Usuario").FontColor("#ffffff").Bold();
                        header.Cell().Background("#1a1a2e").Padding(5).Text("Resultado").FontColor("#ffffff").Bold();
                        header.Cell().Background("#1a1a2e").Padding(5).Text("Confianza").FontColor("#ffffff").Bold();
                        header.Cell().Background("#1a1a2e").Padding(5).Text("Duración (ms)").FontColor("#ffffff").Bold();
                    });

                    foreach (var r in data)
                    {
                        var color = r.Resultado == "Permitido" ? "#10b981" : "#ef4444";
                        table.Cell().BorderBottom(1).BorderColor("#e5e7eb").Padding(5).Text(r.Fecha);
                        table.Cell().BorderBottom(1).BorderColor("#e5e7eb").Padding(5).Text(r.Usuario);
                        table.Cell().BorderBottom(1).BorderColor("#e5e7eb").Padding(5).Text(r.Resultado).FontColor(color).Bold();
                        table.Cell().BorderBottom(1).BorderColor("#e5e7eb").Padding(5).Text($"{r.Confianza:P1}");
                        table.Cell().BorderBottom(1).BorderColor("#e5e7eb").Padding(5).Text(r.DuracionMs.ToString());
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Página ").FontSize(10);
                    text.CurrentPageNumber().FontSize(10);
                    text.Span(" de ").FontSize(10);
                    text.TotalPages().FontSize(10);
                });
            });
        }).GeneratePdf(stream);

        stream.Position = 0;
        return Results.File(stream.ToArray(), "application/pdf", $"reporte_accesos_{d1}_{d2}.pdf");
    }

    private static IResult GenerateCsv(List<ReportRecord> data, string d1, string d2)
    {
        var stream = new MemoryStream();
        using (var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true))
        using (var csv = new CsvWriter(writer, new CsvConfiguration(CultureInfo.InvariantCulture) { Encoding = Encoding.UTF8 }))
        {
            csv.WriteRecords(data);
        }
        stream.Position = 0;
        return Results.File(stream.ToArray(), "text/csv; charset=utf-8", $"reporte_accesos_{d1}_{d2}.csv");
    }

    private static IResult GenerateExcel(List<ReportRecord> data, string d1, string d2)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Accesos");

        // Encabezados
        ws.Cell("A1").Value = "Fecha/Hora";
        ws.Cell("B1").Value = "Usuario";
        ws.Cell("C1").Value = "Resultado";
        ws.Cell("D1").Value = "Confianza";
        ws.Cell("E1").Value = "Duración (ms)";

        var headerRange = ws.Range("A1:E1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#1a1a2e");
        headerRange.Style.Font.FontColor = XLColor.White;

        // Datos
        for (int i = 0; i < data.Count; i++)
        {
            var r = data[i];
            var row = i + 2;
            ws.Cell(row, 1).Value = r.Fecha;
            ws.Cell(row, 2).Value = r.Usuario;
            ws.Cell(row, 3).Value = r.Resultado;
            ws.Cell(row, 4).Value = r.Confianza;
            ws.Cell(row, 5).Value = r.DuracionMs;

            if (r.Resultado == "Permitido")
                ws.Cell(row, 3).Style.Font.FontColor = XLColor.Green;
            else
                ws.Cell(row, 3).Style.Font.FontColor = XLColor.Red;
        }

        ws.Columns().AdjustToContents();

        var stream = new MemoryStream();
        wb.SaveAs(stream);
        stream.Position = 0;
        return Results.File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"reporte_accesos_{d1}_{d2}.xlsx");
    }

    // ─── DTOs internos ─────────────────────────────────────────
    private record ReportRecord(string Fecha, string Usuario, string Resultado, float Confianza, int DuracionMs);
}

// DTOs públicos
public record IncidentDto(string Fecha, string UsuarioNombre, string Documento, string Asunto, string Mensaje);
public record CreateIncidentRequest(string Documento, string Asunto, string Mensaje);