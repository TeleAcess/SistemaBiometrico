using Microsoft.AspNetCore.Authorization;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Services;

namespace SistemaBiometrico.Api.Endpoints;

public static class TunnelEndpoints
{
    public static IEndpointRouteBuilder
        MapTunnelEndpoints(
            this IEndpointRouteBuilder app)
    {
        var group =
            app.MapGroup(
                    "/system/tunnel")
                .WithTags(
                    "Sistema");


        // ========================================================
        // INFORMACIÓN DEL TÚNEL
        // SOLO ADMINISTRADOR
        // ========================================================

        group.MapGet(
            "/info",
            [Authorize(Roles = "Administrador")]
            async (
                TunnelService tunnel,
                CancellationToken ct) =>
            {
                var info =
                    await tunnel
                        .GetInfoAsync(ct);

                return Results.Ok(
                    info);
            })
            .WithName(
                "GetCloudflareTunnelInfo")
            .WithSummary(
                "Obtiene la URL pública actual de Cloudflare Tunnel")
            .Produces<TunnelInfoDto>(
                StatusCodes.Status200OK)
            .ProducesProblem(
                StatusCodes.Status401Unauthorized)
            .ProducesProblem(
                StatusCodes.Status403Forbidden);


        // ========================================================
        // QR DEL TÚNEL
        // SOLO ADMINISTRADOR
        // ========================================================

        group.MapGet(
            "/qr",
            [Authorize(Roles = "Administrador")]
            async (
                HttpContext http,
                TunnelService tunnel,
                CancellationToken ct) =>
            {
                var png =
                    await tunnel
                        .GetQrPngAsync(ct);

                if (png is null ||
                    png.Length == 0)
                {
                    return Results.NotFound(
                        new
                        {
                            error =
                                "El túnel todavía no está disponible."
                        });
                }


                /*
                 * Nunca almacenar un QR de Quick Tunnel
                 * en cache porque la URL cambia.
                 */
                http.Response.Headers[
                    "Cache-Control"] =
                    "no-store, no-cache, must-revalidate";

                http.Response.Headers[
                    "Pragma"] =
                    "no-cache";

                http.Response.Headers[
                    "Expires"] =
                    "0";


                return Results.File(
                    png,
                    "image/png");
            })
            .WithName(
                "GetCloudflareTunnelQr")
            .WithSummary(
                "Genera localmente el QR de acceso remoto");


        return app;
    }
}
