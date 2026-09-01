using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Entities;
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
                        title:
                            "Usuarios biométricos no disponibles",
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
                var normalizedUserKey =
                    NormalizeUserKey(userKey);

                if (normalizedUserKey is null)
                {
                    return Results.BadRequest();
                }

                var user = await client
                    .GetUserAsync(
                        normalizedUserKey,
                        ct);

                return user is null
                    ? Results.NotFound()
                    : Results.Ok(user);
            })
            .WithName("GetBiometricUser");


        // ========================================================
        // ADOPT EXISTING BIOMETRIC USER
        // ========================================================

        group.MapPost(
            "/users/adopt",
            async (
                AdoptBiometricUserRequest request,
                BiometricClient client,
                AppDbContext db,
                CancellationToken ct) =>
            {
                var userKey =
                    NormalizeUserKey(
                        request.UserKey);

                var nombre =
                    NormalizeText(
                        request.Nombre);

                var apellido =
                    NormalizeText(
                        request.Apellido);

                /*
                 * La cédula se maneja como identificador textual.
                 *
                 * Esto evita:
                 * - overflow de Int32;
                 * - pérdida de ceros iniciales;
                 * - tratamiento aritmético de un identificador.
                 */
                var cedula =
                    NormalizeCedula(
                        request.Cedula);

                var cargo =
                    NormalizeOptionalText(
                        request.Cargo);

                var observacion =
                    NormalizeOptionalText(
                        request.Observacion);

                var validationErrors =
                    new Dictionary<string, string[]>();


                if (userKey is null)
                {
                    validationErrors["userKey"] =
                    [
                        "El userKey es obligatorio."
                    ];
                }


                if (nombre is null)
                {
                    validationErrors["nombre"] =
                    [
                        "El nombre es obligatorio."
                    ];
                }


                if (apellido is null)
                {
                    validationErrors["apellido"] =
                    [
                        "El apellido es obligatorio."
                    ];
                }


                if (cedula is null)
                {
                    validationErrors["cedula"] =
                    [
                        "La cédula debe contener únicamente números " +
                        "y tener entre 6 y 20 dígitos."
                    ];
                }


                if (validationErrors.Count > 0)
                {
                    return Results.ValidationProblem(
                        validationErrors);
                }


                // ------------------------------------------------
                // 1. Comprobar existencia real en FastAPI.
                // ------------------------------------------------

                var fastApiUser =
                    await client.GetUserAsync(
                        userKey!,
                        ct);

                if (fastApiUser is null)
                {
                    return Results.Problem(
                        title:
                            "Usuario biométrico inexistente",
                        detail:
                            $"FastAPI no contiene el usuario '{userKey}'.",
                        statusCode:
                            StatusCodes.Status404NotFound);
                }


                // ------------------------------------------------
                // 2. Evitar adoptar dos veces el mismo user_key.
                // ------------------------------------------------

                var existingBiometricUser =
                    await db.UsuariosModeloIA
                        .AsNoTracking()
                        .FirstOrDefaultAsync(
                            u =>
                                u.BiometricUserKey ==
                                userKey,
                            ct);

                if (existingBiometricUser is not null)
                {
                    return Results.Conflict(
                        new
                        {
                            title =
                                "Usuario biométrico ya vinculado",

                            userKey,

                            usuarioModeloIAId =
                                existingBiometricUser.Id
                        });
                }


                // ------------------------------------------------
                // 3. Evitar duplicidad de persona por cédula.
                // ------------------------------------------------

                var existingPersona =
                    await db.Personas
                        .AsNoTracking()
                        .FirstOrDefaultAsync(
                            p =>
                                p.Cedula ==
                                cedula,
                            ct);

                if (existingPersona is not null)
                {
                    return Results.Conflict(
                        new
                        {
                            title =
                                "La persona ya existe",

                            personaId =
                                existingPersona.Id,

                            cedula =
                                existingPersona.Cedula
                        });
                }


                // ------------------------------------------------
                // 4. Crear vínculo DB de forma transaccional.
                // ------------------------------------------------

                await using var transaction =
                    await db.Database
                        .BeginTransactionAsync(ct);

                try
                {
                    var now =
                        DateTime.UtcNow;


                    var usuarioModeloIA =
                        new UsuariosModeloIA
                        {
                            BiometricUserKey =
                                userKey,

                            ExternalId =
                                null,

                            Cargo =
                                cargo
                                ?? "Sin especificar",

                            Observacion =
                                observacion
                                ?? "Usuario biométrico existente adoptado",

                            FotoUrl =
                                string.Empty,

                            FechaCreacion =
                                now,

                            FechaModificacion =
                                now
                        };


                    db.UsuariosModeloIA.Add(
                        usuarioModeloIA);

                    await db.SaveChangesAsync(ct);


                    var persona =
                        new Persona
                        {
                            Nombre =
                                nombre!,

                            Apellido =
                                apellido!,

                            Cedula =
                                cedula!,

                            FechaCreacion =
                                now,

                            FechaModificacion =
                                now,

                            IdUsuariosSistema =
                                null,

                            IdUsuariosModeloIA =
                                usuarioModeloIA.Id
                        };


                    db.Personas.Add(
                        persona);

                    await db.SaveChangesAsync(ct);


                    /*
                     * ExternalId técnico generado únicamente
                     * después de tener Persona.Id estable.
                     *
                     * No contiene nombre ni cédula.
                     */
                    usuarioModeloIA.ExternalId =
                        $"person:{persona.Id}";

                    usuarioModeloIA.FechaModificacion =
                        DateTime.UtcNow;


                    await db.SaveChangesAsync(ct);

                    await transaction.CommitAsync(ct);


                    return Results.Ok(
                        new AdoptBiometricUserResponse(
                            persona.Id,
                            usuarioModeloIA.Id,
                            usuarioModeloIA
                                .BiometricUserKey!,
                            usuarioModeloIA
                                .ExternalId,
                            persona.Nombre,
                            persona.Apellido,
                            persona.Cedula));
                }
                catch (DbUpdateException)
                {
                    await transaction.RollbackAsync(ct);

                    return Results.Problem(
                        title:
                            "No fue posible crear el vínculo biométrico",
                        detail:
                            "La base de datos rechazó la operación. " +
                            "Comprueba que el usuario biométrico y la " +
                            "persona no estén duplicados.",
                        statusCode:
                            StatusCodes.Status409Conflict);
                }
                catch
                {
                    await transaction.RollbackAsync(ct);

                    throw;
                }
            })
            .WithName("AdoptBiometricUser")
            .WithSummary(
                "Vincula un usuario ya existente en FastAPI " +
                "con una persona .NET")
            .Produces<AdoptBiometricUserResponse>(
                StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(
                StatusCodes.Status404NotFound)
            .ProducesProblem(
                StatusCodes.Status409Conflict);


        // ========================================================
        // ENABLE USER
        // ========================================================

        group.MapPost(
            "/users/{userKey}/enable",
            async (
                string userKey,
                BiometricClient client,
                CancellationToken ct) =>
            {
                var normalizedUserKey =
                    NormalizeUserKey(userKey);

                if (normalizedUserKey is null)
                {
                    return Results.BadRequest();
                }

                var success = await client
                    .EnableUserAsync(
                        normalizedUserKey,
                        ct);

                return success
                    ? Results.Ok(
                        new
                        {
                            success = true,
                            userKey =
                                normalizedUserKey
                        })
                    : Results.Problem(
                        title:
                            "No fue posible habilitar el usuario biométrico",
                        statusCode:
                            StatusCodes.Status502BadGateway);
            })
            .WithName("EnableBiometricUser");


        // ========================================================
        // DISABLE USER
        // ========================================================

        group.MapPost(
            "/users/{userKey}/disable",
            async (
                string userKey,
                BiometricClient client,
                CancellationToken ct) =>
            {
                var normalizedUserKey =
                    NormalizeUserKey(userKey);

                if (normalizedUserKey is null)
                {
                    return Results.BadRequest();
                }

                var success = await client
                    .DisableUserAsync(
                        normalizedUserKey,
                        ct);

                return success
                    ? Results.Ok(
                        new
                        {
                            success = true,
                            userKey =
                                normalizedUserKey
                        })
                    : Results.Problem(
                        title:
                            "No fue posible deshabilitar el usuario biométrico",
                        statusCode:
                            StatusCodes.Status502BadGateway);
            })
            .WithName("DisableBiometricUser");


        // ========================================================
        // DELETE USER
        // ========================================================

        group.MapDelete(
            "/users/{userKey}",
            async (
                string userKey,
                BiometricClient client,
                CancellationToken ct) =>
            {
                var normalizedUserKey =
                    NormalizeUserKey(userKey);

                if (normalizedUserKey is null)
                {
                    return Results.BadRequest();
                }

                var success = await client
                    .DeleteUserAsync(
                        normalizedUserKey,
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


        // ========================================================
        // RELOAD USERS
        // ========================================================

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
        // LINKED ENROLLMENT - ALTA OFICIAL DESDE TELEACCESS
        // ========================================================

        group.MapPost(
            "/enrollment/start-linked",
            async (
                AdoptBiometricUserRequest request,
                BiometricClient client,
                AppDbContext db,
                CancellationToken ct) =>
            {
                var userKey =
                    NormalizeUserKey(
                        request.UserKey);

                var nombre =
                    NormalizeText(
                        request.Nombre);

                var apellido =
                    NormalizeText(
                        request.Apellido);

                var cedula =
                    NormalizeCedula(
                        request.Cedula);

                var cargo =
                    NormalizeOptionalText(
                        request.Cargo);

                var observacion =
                    NormalizeOptionalText(
                        request.Observacion);


                var validationErrors =
                    new Dictionary<string, string[]>();


                if (userKey is null)
                {
                    validationErrors["userKey"] =
                    [
                        "El user key es obligatorio."
                    ];
                }


                if (nombre is null)
                {
                    validationErrors["nombre"] =
                    [
                        "El nombre es obligatorio."
                    ];
                }


                if (apellido is null)
                {
                    validationErrors["apellido"] =
                    [
                        "El apellido es obligatorio."
                    ];
                }


                if (cedula is null)
                {
                    validationErrors["cedula"] =
                    [
                        "La cédula debe contener únicamente números y tener entre 6 y 20 dígitos."
                    ];
                }


                if (validationErrors.Count > 0)
                {
                    return Results.ValidationProblem(
                        validationErrors);
                }


                // ------------------------------------------------
                // 1. No sobrescribir biometrías existentes.
                // ------------------------------------------------

                var fastApiExisting =
                    await client.GetUserAsync(
                        userKey!,
                        ct);

                if (fastApiExisting is not null)
                {
                    return Results.Conflict(
                        new
                        {
                            title =
                                "El usuario biométrico ya existe",

                            detail =
                                $"FastAPI ya contiene '{userKey}'.",

                            userKey
                        });
                }


                /*
                 * createdUsuarioModeloIA:
                 * usuario IA creado en esta llamada.
                 *
                 * createdPersona:
                 * Persona completamente nueva en esta llamada.
                 *
                 * attachedExistingPersona:
                 * una Persona existente recibió una nueva FK
                 * IdUsuariosModeloIA.
                 *
                 * Estos flags se usan para compensación si FastAPI
                 * no logra iniciar.
                 */
                var createdUsuarioModeloIA =
                    false;

                var createdPersona =
                    false;

                var attachedExistingPersona =
                    false;


                UsuariosModeloIA? usuarioModeloIA =
                    await db.UsuariosModeloIA
                        .FirstOrDefaultAsync(
                            u =>
                                u.BiometricUserKey ==
                                userKey,
                            ct);

                Persona? persona =
                    null;


                // ------------------------------------------------
                // 2. Reutilizar intento local pendiente.
                // ------------------------------------------------

                if (usuarioModeloIA is not null)
                {
                    persona =
                        await db.Personas
                            .FirstOrDefaultAsync(
                                p =>
                                    p.IdUsuariosModeloIA ==
                                    usuarioModeloIA.Id,
                                ct);

                    if (persona is null)
                    {
                        return Results.Conflict(
                            new
                            {
                                title =
                                    "Identidad local inconsistente",

                                detail =
                                    "Existe UsuariosModeloIA pero no existe Persona vinculada.",

                                userKey
                            });
                    }


                    if (!string.Equals(
                            persona.Cedula,
                            cedula,
                            StringComparison.Ordinal))
                    {
                        return Results.Conflict(
                            new
                            {
                                title =
                                    "El user key local pertenece a otra persona",

                                userKey
                            });
                    }


                    persona.Nombre =
                        nombre!;

                    persona.Apellido =
                        apellido!;

                    persona.FechaModificacion =
                        DateTime.UtcNow;


                    usuarioModeloIA.Cargo =
                        cargo
                        ?? usuarioModeloIA.Cargo;

                    usuarioModeloIA.Observacion =
                        observacion
                        ?? usuarioModeloIA.Observacion;


                    if (string.IsNullOrWhiteSpace(
                            usuarioModeloIA.ExternalId))
                    {
                        usuarioModeloIA.ExternalId =
                            $"person:{persona.Id}";
                    }


                    usuarioModeloIA.FechaModificacion =
                        DateTime.UtcNow;

                    await db.SaveChangesAsync(ct);
                }
                else
                {
                    // ------------------------------------------------
                    // 3. Buscar Persona por cédula.
                    // ------------------------------------------------

                    persona =
                        await db.Personas
                            .FirstOrDefaultAsync(
                                p =>
                                    p.Cedula ==
                                    cedula,
                                ct);


                    if (
                        persona is not null
                        &&
                        persona.IdUsuariosModeloIA.HasValue)
                    {
                        return Results.Conflict(
                            new
                            {
                                title =
                                    "La persona ya tiene una identidad biométrica",

                                personaId =
                                    persona.Id,

                                usuarioModeloIAId =
                                    persona.IdUsuariosModeloIA
                            });
                    }


                    await using var transaction =
                        await db.Database
                            .BeginTransactionAsync(ct);

                    try
                    {
                        var now =
                            DateTime.UtcNow;


                        usuarioModeloIA =
                            new UsuariosModeloIA
                            {
                                BiometricUserKey =
                                    userKey,

                                ExternalId =
                                    null,

                                Cargo =
                                    cargo
                                    ?? "Sin especificar",

                                Observacion =
                                    observacion
                                    ?? "Enrollment creado automáticamente desde TeleAccess",

                                FotoUrl =
                                    string.Empty,

                                FechaCreacion =
                                    now,

                                FechaModificacion =
                                    now
                            };


                        db.UsuariosModeloIA.Add(
                            usuarioModeloIA);

                        await db.SaveChangesAsync(ct);

                        createdUsuarioModeloIA =
                            true;


                        if (persona is null)
                        {
                            persona =
                                new Persona
                                {
                                    Nombre =
                                        nombre!,

                                    Apellido =
                                        apellido!,

                                    Cedula =
                                        cedula!,

                                    FechaCreacion =
                                        now,

                                    FechaModificacion =
                                        now,

                                    IdUsuariosSistema =
                                        null,

                                    IdUsuariosModeloIA =
                                        usuarioModeloIA.Id
                                };


                            db.Personas.Add(
                                persona);

                            await db.SaveChangesAsync(ct);

                            createdPersona =
                                true;
                        }
                        else
                        {
                            persona.Nombre =
                                nombre!;

                            persona.Apellido =
                                apellido!;

                            persona.IdUsuariosModeloIA =
                                usuarioModeloIA.Id;

                            persona.FechaModificacion =
                                now;

                            attachedExistingPersona =
                                true;

                            await db.SaveChangesAsync(ct);
                        }


                        usuarioModeloIA.ExternalId =
                            $"person:{persona.Id}";

                        usuarioModeloIA.FechaModificacion =
                            DateTime.UtcNow;

                        await db.SaveChangesAsync(ct);

                        await transaction.CommitAsync(ct);
                    }
                    catch
                    {
                        await transaction.RollbackAsync(ct);

                        throw;
                    }
                }


                if (
                    persona is null
                    ||
                    usuarioModeloIA is null
                    ||
                    string.IsNullOrWhiteSpace(
                        usuarioModeloIA.ExternalId))
                {
                    return Results.Problem(
                        title:
                            "No fue posible preparar la identidad biométrica local",

                        statusCode:
                            StatusCodes.Status500InternalServerError);
                }


                // ------------------------------------------------
                // 4. Solo AHORA se inicia FastAPI.
                // ------------------------------------------------

                var enrollmentRequest =
                    new EnrollmentStartRequestDto
                    {
                        UserKey =
                            userKey!,

                        ExternalId =
                            usuarioModeloIA.ExternalId,

                        Overwrite =
                            false
                    };


                var enrollment =
                    await client.StartEnrollmentAsync(
                        enrollmentRequest,
                        ct);


                if (
                    enrollment is null
                    ||
                    enrollment.Active == false)
                {
                    /*
                     * Compensación Saga:
                     *
                     * FastAPI no empezó.
                     * Revertimos únicamente lo creado por ESTA
                     * llamada.
                     */
                    try
                    {
                        await using var compensation =
                            await db.Database
                                .BeginTransactionAsync(ct);


                        if (
                            attachedExistingPersona
                            &&
                            !createdPersona)
                        {
                            persona.IdUsuariosModeloIA =
                                null;

                            persona.FechaModificacion =
                                DateTime.UtcNow;
                        }


                        if (createdPersona)
                        {
                            db.Personas.Remove(
                                persona);
                        }


                        if (createdUsuarioModeloIA)
                        {
                            db.UsuariosModeloIA.Remove(
                                usuarioModeloIA);
                        }


                        await db.SaveChangesAsync(ct);

                        await compensation.CommitAsync(ct);
                    }
                    catch
                    {
                        /*
                         * No ocultamos el fallo original de FastAPI.
                         * Las restricciones FK siguen protegiendo la
                         * integridad.
                         */
                    }


                    return Results.Problem(
                        title:
                            "No fue posible iniciar el enrollment biométrico",

                        detail:
                            enrollment?.Message
                            ?? "FastAPI no inició una sesión activa.",

                        statusCode:
                            StatusCodes.Status502BadGateway);
                }


                return Results.Ok(
                    enrollment);
            })
            .WithName(
                "StartLinkedBiometricEnrollment")
            .WithSummary(
                "Prepara automáticamente Persona + identidad IA e inicia el enrollment facial")
            .ProducesValidationProblem()
            .ProducesProblem(
                StatusCodes.Status409Conflict)
            .ProducesProblem(
                StatusCodes.Status502BadGateway);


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
            "/enrollment/cancel-linked/{userKey}",
            async (
                string userKey,
                BiometricClient client,
                AppDbContext db,
                CancellationToken ct) =>
            {
                var normalizedUserKey =
                    NormalizeUserKey(
                        userKey);

                if (normalizedUserKey is null)
                {
                    return Results.BadRequest();
                }


                /*
                 * Primero se cancela FastAPI.
                 *
                 * Si esto falla, NO tocamos SQLite.
                 */
                var cancelled =
                    await client.CancelEnrollmentAsync(
                        ct);

                if (!cancelled)
                {
                    return Results.Problem(
                        title:
                            "No fue posible cancelar el enrollment biométrico",

                        statusCode:
                            StatusCodes.Status502BadGateway);
                }


                /*
                 * Protección contra carrera:
                 *
                 * si el usuario ya fue finalizado en FastAPI,
                 * NO eliminamos el vínculo local.
                 */
                var finalizedFastApiUser =
                    await client.GetUserAsync(
                        normalizedUserKey,
                        ct);

                if (finalizedFastApiUser is not null)
                {
                    return Results.Conflict(
                        new
                        {
                            title =
                                "El usuario ya está finalizado",

                            detail =
                                "FastAPI ya contiene esta identidad. " +
                                "No se eliminó su vínculo local.",

                            userKey =
                                normalizedUserKey
                        });
                }


                var usuarioModeloIA =
                    await db.UsuariosModeloIA
                        .FirstOrDefaultAsync(
                            u =>
                                u.BiometricUserKey ==
                                normalizedUserKey,
                            ct);


                if (usuarioModeloIA is null)
                {
                    return Results.Ok(
                        new
                        {
                            success =
                                true,

                            cleaned =
                                false,

                            userKey =
                                normalizedUserKey
                        });
                }


                var persona =
                    await db.Personas
                        .FirstOrDefaultAsync(
                            p =>
                                p.IdUsuariosModeloIA ==
                                usuarioModeloIA.Id,
                            ct);


                await using var transaction =
                    await db.Database
                        .BeginTransactionAsync(ct);

                try
                {
                    /*
                     * Conservamos Persona.
                     *
                     * Puede pertenecer también al dominio de
                     * usuarios del sistema y además permite
                     * reintentar el enrollment usando la misma
                     * cédula.
                     */
                    if (persona is not null)
                    {
                        persona.IdUsuariosModeloIA =
                            null;

                        persona.FechaModificacion =
                            DateTime.UtcNow;
                    }


                    db.UsuariosModeloIA.Remove(
                        usuarioModeloIA);


                    await db.SaveChangesAsync(ct);

                    await transaction.CommitAsync(ct);
                }
                catch
                {
                    await transaction.RollbackAsync(ct);

                    throw;
                }


                return Results.Ok(
                    new
                    {
                        success =
                            true,

                        cleaned =
                            true,

                        userKey =
                            normalizedUserKey,

                        personaPreservada =
                            persona?.Id
                    });
            })
            .WithName(
                "CancelLinkedBiometricEnrollment")
            .WithSummary(
                "Cancela el enrollment y revierte automáticamente la identidad biométrica local pendiente");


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


    // ============================================================
    // NORMALIZATION HELPERS
    // ============================================================

    private static string? NormalizeUserKey(
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized =
            value.Trim();

        if (normalized.Length > 128)
        {
            return null;
        }

        return normalized;
    }


    private static string? NormalizeText(
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }


    private static string? NormalizeCedula(
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized =
            value.Trim();

        /*
         * Aceptamos entre 6 y 20 dígitos.
         *
         * La validación es deliberadamente textual:
         * una cédula no se convierte a int ni long.
         */
        if (normalized.Length < 6 ||
            normalized.Length > 20)
        {
            return null;
        }

        if (!normalized.All(char.IsDigit))
        {
            return null;
        }

        return normalized;
    }


    private static string? NormalizeOptionalText(
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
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
