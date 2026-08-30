using Microsoft.AspNetCore.Authorization;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Services;

namespace SistemaBiometrico.Api.Endpoints;

public static class BiometricEndpoints
{
    public static IEndpointRouteBuilder MapBiometricEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/biometric")
            .WithTags("Biométrico — Motor IA")
            .RequireAuthorization();


        // ========================================================
        // HEALTH
        // ========================================================

        group.MapGet(
            "/health",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var health = await client
                    .GetHealthAsync(ct);

                if (health is null)
                {
                    return Results.Problem(
                        title: "Motor biométrico no disponible",
                        detail:
                            "El backend no pudo comunicarse con " +
                            "TeleAccess FastAPI.",
                        statusCode:
                            StatusCodes.Status503ServiceUnavailable);
                }

                return Results.Ok(health);
            })
            .WithName("GetBiometricHealth")
            .WithSummary(
                "Estado de salud del motor biométrico")
            .Produces<BiometricHealthDto>(
                StatusCodes.Status200OK)
            .ProducesProblem(
                StatusCodes.Status503ServiceUnavailable);


        // ========================================================
        // STATUS
        // ========================================================

        group.MapGet(
            "/status",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var status = await client
                    .GetStatusAsync(ct);

                if (status is null)
                {
                    return Results.Problem(
                        title: "Motor biométrico no disponible",
                        statusCode:
                            StatusCodes.Status503ServiceUnavailable);
                }

                return Results.Ok(status);
            })
            .WithName("GetBiometricStatus")
            .WithSummary(
                "Estado operativo del motor biométrico")
            .Produces<BiometricStatusDto>(
                StatusCodes.Status200OK)
            .ProducesProblem(
                StatusCodes.Status503ServiceUnavailable);


        // ========================================================
        // RECOGNITION
        // ========================================================

        group.MapGet(
            "/recognition",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var recognition = await client
                    .GetCurrentRecognitionAsync(ct);

                return Results.Ok(
                    new RecognitionApiResponse(
                        recognition is not null,
                        recognition));
            })
            .WithName("GetBiometricRecognition")
            .WithSummary(
                "Último reconocimiento facial procesado")
            .Produces<RecognitionApiResponse>(
                StatusCodes.Status200OK);


        // ========================================================
        // ACCESS
        // ========================================================

        /*
         * Este endpoint es READ-ONLY.
         *
         * Consultarlo desde Blazor NO genera registros
         * en SQLite.
         *
         * La persistencia queda exclusivamente a cargo del
         * CameraHostedService / AccessAuditService.
         */

        group.MapGet(
            "/access",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var access = await client
                    .GetCurrentAccessAsync(ct);

                if (access is null)
                {
                    return Results.Ok(
                        new AccessApiResponse(
                            false,
                            null));
                }

                return Results.Ok(
                    new AccessApiResponse(
                        true,
                        access));
            })
            .WithName("GetBiometricAccess")
            .WithSummary(
                "Decisión de acceso biométrica actual")
            .Produces<AccessApiResponse>(
                StatusCodes.Status200OK);


        // ========================================================
        // USERS
        // ========================================================

        group.MapGet(
            "/users",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var users = await client
                    .GetUsersAsync(ct);

                if (users is null)
                {
                    return Results.Problem(
                        title: "Usuarios biométricos no disponibles",
                        statusCode:
                            StatusCodes.Status503ServiceUnavailable);
                }

                return Results.Ok(
                    new
                    {
                        count = users.Count,
                        users
                    });
            })
            .WithName("GetBiometricUsers")
            .WithSummary(
                "Lista de usuarios cargados en el motor biométrico");


        group.MapGet(
            "/users/{userKey}",
            async (
                string userKey,
                BiometricClient client,
                CancellationToken ct) =>
            {
                var user = await client
                    .GetUserAsync(
                        userKey,
                        ct);

                return user is null
                    ? Results.NotFound()
                    : Results.Ok(user);
            })
            .WithName("GetBiometricUser");


        group.MapPost(
            "/users/{userKey}/enable",
            async (
                string userKey,
                BiometricClient client,
                CancellationToken ct) =>
            {
                var success = await client
                    .EnableUserAsync(
                        userKey,
                        ct);

                return success
                    ? Results.Ok(
                        new
                        {
                            success = true,
                            userKey
                        })
                    : Results.Problem(
                        title:
                            "No fue posible habilitar el usuario biométrico",
                        statusCode:
                            StatusCodes.Status502BadGateway);
            })
            .WithName("EnableBiometricUser");


        group.MapPost(
            "/users/{userKey}/disable",
            async (
                string userKey,
                BiometricClient client,
                CancellationToken ct) =>
            {
                var success = await client
                    .DisableUserAsync(
                        userKey,
                        ct);

                return success
                    ? Results.Ok(
                        new
                        {
                            success = true,
                            userKey
                        })
                    : Results.Problem(
                        title:
                            "No fue posible deshabilitar el usuario biométrico",
                        statusCode:
                            StatusCodes.Status502BadGateway);
            })
            .WithName("DisableBiometricUser");


        group.MapDelete(
            "/users/{userKey}",
            async (
                string userKey,
                BiometricClient client,
                CancellationToken ct) =>
            {
                var success = await client
                    .DeleteUserAsync(
                        userKey,
                        ct);

                return success
                    ? Results.NoContent()
                    : Results.Problem(
                        title:
                            "No fue posible eliminar el usuario biométrico",
                        statusCode:
                            StatusCodes.Status502BadGateway);
            })
            .WithName("DeleteBiometricUser");


        group.MapPost(
            "/users/reload",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var success = await client
                    .ReloadUsersAsync(ct);

                return success
                    ? Results.Ok(
                        new
                        {
                            success = true
                        })
                    : Results.Problem(
                        title:
                            "No fue posible recargar usuarios biométricos",
                        statusCode:
                            StatusCodes.Status502BadGateway);
            })
            .WithName("ReloadBiometricUsers");


        // ========================================================
        // ENROLLMENT
        // ========================================================

        group.MapPost(
            "/enrollment/start",
            async (
                EnrollmentStartRequestDto request,
                BiometricClient client,
                CancellationToken ct) =>
            {
                if (string.IsNullOrWhiteSpace(
                    request.UserKey))
                {
                    return Results.ValidationProblem(
                        new Dictionary<string, string[]>
                        {
                            ["userKey"] =
                            [
                                "El userKey es obligatorio."
                            ]
                        });
                }

                var result = await client
                    .StartEnrollmentAsync(
                        request,
                        ct);

                if (result is null)
                {
                    return Results.Problem(
                        title:
                            "No fue posible iniciar el enrolamiento",
                        statusCode:
                            StatusCodes.Status502BadGateway);
                }

                return Results.Ok(result);
            })
            .WithName("StartBiometricEnrollment")
            .WithSummary(
                "Inicia enrolamiento de un usuario");


        group.MapGet(
            "/enrollment/status",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var status = await client
                    .GetEnrollmentStatusAsync(ct);

                return status is null
                    ? Results.Problem(
                        title:
                            "Estado de enrolamiento no disponible",
                        statusCode:
                            StatusCodes.Status503ServiceUnavailable)
                    : Results.Ok(status);
            })
            .WithName("GetBiometricEnrollmentStatus");


        group.MapPost(
            "/enrollment/capture",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var success = await client
                    .CaptureEnrollmentAsync(ct);

                return success
                    ? Results.Ok(
                        new
                        {
                            success = true
                        })
                    : Results.Problem(
                        title:
                            "No fue posible capturar la muestra",
                        statusCode:
                            StatusCodes.Status502BadGateway);
            })
            .WithName("CaptureBiometricEnrollment");


        group.MapPost(
            "/enrollment/next",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var success = await client
                    .NextEnrollmentAsync(ct);

                return success
                    ? Results.Ok(
                        new
                        {
                            success = true
                        })
                    : Results.Problem(
                        title:
                            "No fue posible avanzar el enrolamiento",
                        statusCode:
                            StatusCodes.Status502BadGateway);
            })
            .WithName("NextBiometricEnrollment");


        group.MapPost(
            "/enrollment/previous",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var success = await client
                    .PreviousEnrollmentAsync(ct);

                return success
                    ? Results.Ok(
                        new
                        {
                            success = true
                        })
                    : Results.Problem(
                        title:
                            "No fue posible retroceder el enrolamiento",
                        statusCode:
                            StatusCodes.Status502BadGateway);
            })
            .WithName("PreviousBiometricEnrollment");


        group.MapPost(
            "/enrollment/finish",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var result = await client
                    .FinishEnrollmentAsync(ct);

                return result is null
                    ? Results.Problem(
                        title:
                            "No fue posible finalizar el enrolamiento",
                        statusCode:
                            StatusCodes.Status502BadGateway)
                    : Results.Ok(result);
            })
            .WithName("FinishBiometricEnrollment");


        group.MapPost(
            "/enrollment/cancel",
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var success = await client
                    .CancelEnrollmentAsync(ct);

                return success
                    ? Results.Ok(
                        new
                        {
                            success = true
                        })
                    : Results.Problem(
                        title:
                            "No fue posible cancelar el enrolamiento",
                        statusCode:
                            StatusCodes.Status502BadGateway);
            })
            .WithName("CancelBiometricEnrollment");


        // ========================================================
        // CAMERA JPEG PROXY
        // ========================================================

        app.MapGet(
            "/camera/annotated",
            [Authorize]
            async (
                BiometricClient client,
                CancellationToken ct) =>
            {
                var bytes = await client
                    .GetAnnotatedFrameAsync(ct);

                if (bytes is null ||
                    bytes.Length == 0)
                {
                    return Results.StatusCode(
                        StatusCodes
                            .Status503ServiceUnavailable);
                }

                return Results.File(
                    bytes,
                    "image/jpeg");
            })
            .WithName("GetCameraAnnotated")
            .WithTags("Cámara")
            .WithSummary(
                "Frame anotado proveniente del motor biométrico")
            .Produces(
                StatusCodes.Status200OK,
                contentType: "image/jpeg")
            .ProducesProblem(
                StatusCodes.Status503ServiceUnavailable);


        return app;
    }
}


// ============================================================
// RESPUESTAS DEL BACKEND HACIA BLAZOR
// ============================================================

public sealed record RecognitionApiResponse(
    bool Available,
    RecognitionResultDto? Recognition);


public sealed record AccessApiResponse(
    bool Available,
    AccessDecisionDto? Access);