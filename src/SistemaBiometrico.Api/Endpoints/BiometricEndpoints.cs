using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.Services;

namespace SistemaBiometrico.Api.Endpoints;

public static class BiometricEndpoints
{
    public static IEndpointRouteBuilder MapBiometricEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/biometric")
            .WithTags("Biométrico — Motor IA")
            .RequireAuthorization();

        // GET /biometric/health
        group.MapGet("/health", async (BiometricClient client, CancellationToken ct) =>
        {
            var health = await client.GetHealthAsync(ct);
            return health != null ? Results.Ok(health) : Results.StatusCode(503);
        })
        .WithName("GetBiometricHealth")
        .WithSummary("Estado de salud del motor IA")
        .Produces<BiometricHealthDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        // GET /biometric/status
        group.MapGet("/status", async (BiometricClient client, CancellationToken ct) =>
        {
            var status = await client.GetStatusAsync(ct);
            return status != null ? Results.Ok(status) : Results.StatusCode(503);
        })
        .WithName("GetBiometricStatus")
        .Produces<BiometricStatusDto>(StatusCodes.Status200OK);

        // GET /biometric/recognition
        group.MapGet("/recognition", async (BiometricClient client, CancellationToken ct) =>
        {
            var rec = await client.GetCurrentRecognitionAsync(ct);
            return rec != null ? Results.Ok(rec) : Results.NoContent();
        })
        .WithName("GetBiometricRecognition")
        .Produces<RecognitionResultDto>(StatusCodes.Status200OK);

        // GET /biometric/access
        group.MapGet("/access", async (
            BiometricClient client,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var decision = await client.GetCurrentAccessAsync(ct);
            if (decision == null) return Results.NoContent();

            // Si fue concedido, guardar en SQLite
            if (decision.Granted && !string.IsNullOrEmpty(decision.Identity))
            {
                // Obtener confianza real desde /recognition/current (opcional pero recomendado)
                var recognition = await client.GetCurrentRecognitionAsync(ct);
                float confianza = recognition?.Confidence ?? 0.0f;

                var usuarioModelo = await db.UsuariosModeloIA
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Cargo == decision.Identity, ct);

                db.RegistrosAcceso.Add(new Entities.RegistrosAcceso
                {
                    FechaHora = DateTime.Now,
                    ResultadoDecision = "Permitido",
                    NivelConfianza = confianza,  // ← AHORA SÍ: viene de /recognition/current
                    CapturaPath = "/dev/shm/teleaccess_frame.jpg",
                    FechaCreacion = DateTime.UtcNow,
                    FechaModificacion = DateTime.UtcNow,
                    IdUsuario = usuarioModelo?.Id ?? 1,
                    DuracionMs = 0
                });
                await db.SaveChangesAsync(ct);
            }

            return Results.Ok(decision);
        })
        .WithName("GetBiometricAccess")
        .WithSummary("Decisión de acceso actual y auto-registro en BD")
        .Produces<AccessDecisionDto>(StatusCodes.Status200OK);

        // GET /camera/annotated → proxy a FastAPI /frame/annotated (con bounding boxes)
        app.MapGet("/camera/annotated", [Authorize] async (BiometricClient client, CancellationToken ct) =>
        {
            var bytes = await client.GetAnnotatedFrameAsync(ct);
            if (bytes == null || bytes.Length == 0)
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

            return Results.File(bytes, "image/jpeg");
        })
        .WithName("GetCameraAnnotated")
        .WithTags("Cámara")
        .WithSummary("Frame con bounding boxes y nombre (proxy a IA)")
        .Produces(StatusCodes.Status200OK, contentType: "image/jpeg")
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return app;
    }
}