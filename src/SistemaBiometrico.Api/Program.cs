using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using QuestPDF.Infrastructure;
using Scalar.AspNetCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Endpoints;
using SistemaBiometrico.Api.Services;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

QuestPDF.Settings.License =
    LicenseType.Community;


// ============================================================
// OPENAPI
// ============================================================

builder.Services.AddOpenApi();


// ============================================================
// SQLITE
// ============================================================

builder.Services.AddDbContext<AppDbContext>(
    options =>
    {
        var connectionString =
            builder.Configuration
                .GetConnectionString(
                    "DefaultConnection")
            ?? "Data Source=sistema.db";

        options.UseSqlite(
            connectionString);
    });


// ============================================================
// CORS - BLAZOR WASM
// ============================================================

builder.Services.AddCors(
    options =>
    {
        options.AddPolicy(
            "WasmPolicy",
            policy =>
            {
                policy
                    .WithOrigins(
                        "http://localhost:5261",
                        "https://localhost:7244")
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    .AllowCredentials();
            });
    });


// ============================================================
// SERVICIOS DE DOMINIO
// ============================================================

builder.Services.AddScoped<
    IPasswordService,
    PasswordService>();

builder.Services.AddScoped<
    IJwtService,
    JwtService>();

builder.Services.AddScoped<
    DbInitializer>();


builder.Services.AddSingleton<
    TunnelService>();


// ============================================================
// AUDITORÍA DE ACCESO
// ============================================================

/*
 * Registramos primero la implementación concreta.
 *
 * CameraHostedService necesita AccessAuditService directamente
 * porque utiliza ProcessEventWithResultAsync() para obtener el
 * RegistrosAcceso.Id recién generado.
 */
builder.Services.AddScoped<
    AccessAuditService>();

/*
 * Los consumidores existentes que utilizan IAccessAuditService
 * reciben exactamente la misma instancia scoped.
 */
builder.Services.AddScoped<
    IAccessAuditService>(
        serviceProvider =>
            serviceProvider
                .GetRequiredService<
                    AccessAuditService>());


// ============================================================
// CONTROL FÍSICO ESP32
// ============================================================

/*
 * Un único controlador serial para todo el backend.
 *
 * Esp32LockService protege internamente el puerto mediante
 * SemaphoreSlim, evitando escrituras concurrentes.
 */
builder.Services.AddSingleton<
    IEsp32LockService,
    Esp32LockService>();


// ============================================================
// CLIENTE FASTAPI / TELEACCESS
// ============================================================

builder.Services.AddHttpClient<BiometricClient>(
    (serviceProvider, http) =>
    {
        var configuration =
            serviceProvider
                .GetRequiredService<
                    IConfiguration>();

        var baseUrl =
            configuration[
                "Biometric:BaseUrl"]
            ?? "http://127.0.0.1:8100";

        http.BaseAddress =
            new Uri(baseUrl);

        http.Timeout =
            TimeSpan.FromSeconds(5);
    });


// ============================================================
// BACKGROUND BIOMETRIC POLLER
// ============================================================

builder.Services.AddHostedService<
    CameraHostedService>();


// ============================================================
// JWT
// ============================================================

var secretKey =
    builder.Configuration[
        "Jwt:SecretKey"]
    ?? throw new InvalidOperationException(
        "JWT SecretKey no configurada. " +
        "Ejecuta: dotnet user-secrets set " +
        "\"Jwt:SecretKey\" " +
        "\"tu-clave-de-32-caracteres-minimo!\"");

builder.Services
    .AddAuthentication(
        JwtBearerDefaults
            .AuthenticationScheme)
    .AddJwtBearer(
        options =>
        {
            options.TokenValidationParameters =
                new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,

                    ValidIssuer =
                        builder.Configuration[
                            "Jwt:Issuer"]
                        ?? "SistemaBiometrico.Api",

                    ValidAudience =
                        builder.Configuration[
                            "Jwt:Audience"]
                        ?? "SistemaBiometrico.Client",

                    IssuerSigningKey =
                        new SymmetricSecurityKey(
                            Encoding.UTF8
                                .GetBytes(
                                    secretKey)),

                    ClockSkew =
                        TimeSpan.Zero
                };

            options.Events =
                new JwtBearerEvents
                {
                    OnAuthenticationFailed =
                        context =>
                        {
                            if (builder.Environment
                                .IsDevelopment())
                            {
                                Console.WriteLine(
                                    "[JWT Auth Failed] " +
                                    context.Exception
                                        .Message);
                            }

                            return Task.CompletedTask;
                        }
                };
        });

builder.Services.AddAuthorization();


// ============================================================
// RATE LIMITING
// ============================================================

builder.Services.AddRateLimiter(
    options =>
    {
        options.AddFixedWindowLimiter(
            "auth",
            limiter =>
            {
                limiter.PermitLimit = 5;

                limiter.Window =
                    TimeSpan.FromMinutes(1);

                limiter.QueueProcessingOrder =
                    QueueProcessingOrder
                        .OldestFirst;

                limiter.QueueLimit = 0;
            });

        options.OnRejected =
            async (
                context,
                token) =>
            {
                context.HttpContext
                    .Response.StatusCode =
                    StatusCodes
                        .Status429TooManyRequests;

                context.HttpContext
                    .Response.ContentType =
                    "application/json";

                await context.HttpContext
                    .Response.WriteAsync(
                        """
                        {
                          "title": "Too Many Requests",
                          "detail": "Has excedido el límite de intentos. Espera 1 minuto.",
                          "status": 429
                        }
                        """,
                        token);
            };
    });


var app =
    builder.Build();


// ============================================================
// OPENAPI DEVELOPMENT
// ============================================================

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.MapScalarApiReference(
        options =>
        {
            options.Title =
                "Sistema Biométrico API";

            options.Theme =
                ScalarTheme.Mars;

            options.Authentication =
                new ScalarAuthenticationOptions
                {
                    PreferredSecuritySchemes =
                    [
                        "Bearer"
                    ]
                };
        });
}


// ============================================================
// HTTP PIPELINE
// ============================================================

// HTTPS se configurará en la fase de despliegue.
// app.UseHttpsRedirection();

app.UseCors(
    "WasmPolicy");

app.UseAuthentication();

app.UseAuthorization();

app.UseRateLimiter();


// ============================================================
// DATABASE INITIALIZATION
// ============================================================

using (var scope =
    app.Services.CreateScope())
{
    var initializer =
        scope.ServiceProvider
            .GetRequiredService<
                DbInitializer>();

    await initializer.SeedAsync();
}


// ============================================================
// ENDPOINT GROUPS
// ============================================================

app.MapAuthEndpoints();

app.MapDashboardEndpoints();

app.MapReportEndpoints();

app.MapBiometricEndpoints();

app.MapTunnelEndpoints();


// ============================================================
// SYSTEM HEALTH
// ============================================================

app.MapGet(
    "/health",
    [AllowAnonymous]
    () =>
        Results.Ok(
            new
            {
                status = "healthy",
                timestamp =
                    DateTime.UtcNow,
                environment =
                    app.Environment
                        .EnvironmentName
            }))
    .WithName(
        "HealthCheck")
    .WithTags(
        "Sistema");


// ============================================================
// CLEAN CAMERA FRAME
// ============================================================

app.MapGet(
    "/camera/frame",
    [Authorize]
    async (
        BiometricClient biometric,
        CancellationToken ct) =>
    {
        var bytes =
            await biometric
                .GetFrameAsync(ct);

        if (bytes is null ||
            bytes.Length == 0)
        {
            return Results.StatusCode(
                StatusCodes
                    .Status503ServiceUnavailable);
        }

        return Results.File(
            bytes,
            "image/jpeg",
            enableRangeProcessing: false);
    })
    .WithName(
        "GetCameraFrame")
    .WithTags(
        "Cámara")
    .WithSummary(
        "Frame limpio de cámara vía TeleAccess FastAPI")
    .Produces(
        StatusCodes.Status200OK,
        contentType: "image/jpeg")
    .ProducesProblem(
        StatusCodes.Status401Unauthorized)
    .ProducesProblem(
        StatusCodes.Status503ServiceUnavailable);


// ============================================================
// SYSTEM CONFIG
// ============================================================

app.MapGet(
    "/system/config",
    [AllowAnonymous]
    () =>
    {
        var version =
            builder.Configuration[
                "System:Version"]
            ?? "1.0.0";

        var licencia =
            builder.Configuration[
                "System:Licencia"];

        return Results.Ok(
            new SystemConfigDto(
                version,
                licencia));
    })
    .WithName(
        "GetSystemConfig")
    .WithTags(
        "Sistema")
    .WithSummary(
        "Información estática del sistema")
    .Produces<SystemConfigDto>(
        StatusCodes.Status200OK);


// ============================================================
// ADMIN CONTACT
// ============================================================

app.MapGet(
    "/system/admin-contact",
    [AllowAnonymous]
    async (
        AppDbContext db) =>
    {
        var admin =
            await db.UsuariosSistema
                .AsNoTracking()
                .Include(
                    u => u.RolUsuario)
                .Include(
                    u => u.Personas)
                .Where(
                    u =>
                        u.RolUsuario != null
                        &&
                        u.RolUsuario.Rol ==
                            "Administrador"
                        &&
                        u.EstaActivo)
                .OrderBy(
                    u => u.Id)
                .FirstOrDefaultAsync();

        if (admin is null)
        {
            return Results.Ok(
                new UserProfileDto(
                    Nombre:
                        "Administrador",

                    Correo:
                        null,

                    Telefono:
                        null,

                    Cargo:
                        "Administrador",

                    FechaCreacion:
                        null));
        }

        var persona =
            admin.Personas
                .FirstOrDefault();

        var nombre =
            persona is not null
                ? $"{persona.Nombre} " +
                  $"{persona.Apellido}"
                    .Trim()
                : admin.Usuario;

        var cargo =
            admin.RolUsuario?.Rol
            ?? "Administrador";

        return Results.Ok(
            new UserProfileDto(
                Nombre:
                    nombre,

                Correo:
                    admin.Usuario,

                Telefono:
                    null,

                Cargo:
                    cargo,

                FechaCreacion:
                    admin.FechaCreacion
                        .ToUniversalTime()
                        .ToString("O")));
    })
    .WithName(
        "GetAdminContact")
    .WithTags(
        "Sistema")
    .WithSummary(
        "Datos del administrador principal")
    .Produces<UserProfileDto>(
        StatusCodes.Status200OK);


app.Run();
