using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Endpoints;
using SistemaBiometrico.Api.Services;
using System.Text;
using System.Threading.RateLimiting;
using static System.Net.WebRequestMethods;
using File = System.IO.File;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
QuestPDF.Settings.License = LicenseType.Community;
// ==========================================
// FASE 1: REGISTRO DE SERVICIOS
// ==========================================

// 1. OpenAPI (.NET 10 nativo, sin transformadores manuales de seguridad)
builder.Services.AddOpenApi();

// 2. Base de datos SQLite
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")
        ?? "Data Source=sistema.db"));

//// 3. CORS para Blazor WASM
// CORS con política NOMBRADA (más confiable que AddDefaultPolicy)
/*builder.Services.AddCors(options =>
{
    options.AddPolicy("WasmPolicy", policy =>
    {
        policy.WithOrigins(
                "https://localhost:7244")   // ← Tu frontend exacto
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});*/

builder.Services.AddCors(options =>
{
    options.AddPolicy("WasmPolicy", policy =>
    {
        policy.WithOrigins(
                "http://localhost:5261",    // ← Puerto HTTP de tu frontend Blazor actual
                "https://localhost:7244"   // Opcional, por si vuelves a HTTPS más adelante
              )
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

// 3. CORS para Blazor WASM
//builder.Services.AddCors(options =>
//{
//    options.AddPolicy("WasmPolicy", policy =>
//    {
//        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
//                      ?? new[] { "https://localhost:7244" };
//        policy.WithOrigins(origins)
//              .AllowAnyMethod()
//              .AllowAnyHeader()
//              .AllowCredentials();
//    });
//});

// 4. Servicios de dominio
builder.Services.AddScoped<IPasswordService, PasswordService>();
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<DbInitializer>();
builder.Services.AddHostedService<CameraHostedService>();
builder.Services.AddSingleton<BiometricClient>();

// 5. JWT desde User Secrets
var secretKey = builder.Configuration["Jwt:SecretKey"]
    ?? throw new InvalidOperationException(
        "JWT SecretKey no configurada. Ejecuta: dotnet user-secrets set \"Jwt:SecretKey\" \"tu-clave-de-32-caracteres-minimo!\"");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "SistemaBiometrico.Api",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "SistemaBiometrico.Client",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                if (builder.Environment.IsDevelopment())
                {
                    Console.WriteLine($"[JWT Auth Failed] {context.Exception.Message}");
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

// 6. Rate Limiting (protección contra brute force)
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("auth", opt =>
    {
        opt.PermitLimit = 5;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 0;
    });

    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync(
            """{"title":"Too Many Requests","detail":"Has excedido el límite de intentos. Espera 1 minuto.","status":429}""",
            token);
    };
});

var app = builder.Build();

// ==========================================
// FASE 2: PIPELINE HTTP
// ==========================================

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.Title = "Sistema Biométrico API";
        options.Theme = ScalarTheme.Mars;
        options.Authentication = new ScalarAuthenticationOptions
        {
            PreferredSecuritySchemes = ["Bearer"]
        };
    });
}

//---app.UseHttpsRedirection();---
app.UseCors("WasmPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// ==========================================
// FASE 3: SEED DE BASE DE DATOS
// ==========================================
using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<DbInitializer>();
    await initializer.SeedAsync();
}

// ==========================================
// FASE 4: ENDPOINTS
// ==========================================

//---Registramos los endpoints---
app.MapAuthEndpoints();
app.MapDashboardEndpoints();
app.MapReportEndpoints();
app.MapBiometricEndpoints();

// Health check (sin .WithOpenApi() — obsoleto en .NET 10)
app.MapGet("/health", [AllowAnonymous] () => Results.Ok(new
{
    status = "healthy",
    timestamp = DateTime.UtcNow,
    environment = app.Environment.EnvironmentName
}))
.WithName("HealthCheck")
.WithTags("Sistema");



// ------------------------------------------
// 2. ENDPOINT DE CÁMARA (seguro, JWT requerido)
// ------------------------------------------
app.MapGet("/camera/frame", [Authorize] async (HttpContext ctx) =>
{
    var biometricUrl = builder.Configuration["Biometric:BaseUrl"] ?? "http://127.0.0.1:8100";

    try
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var bytes = await client.GetByteArrayAsync($"{biometricUrl}/frame");

        ctx.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        ctx.Response.Headers.Pragma = "no-cache";
        ctx.Response.Headers.Expires = "0";

        return Results.File(bytes, "image/jpeg");
    }
    catch
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
})
.WithName("GetCameraFrame")
.WithTags("Cámara")
.WithSummary("Obtiene frame de la cámara CSI vía proxy al motor IA (FastAPI)")
.Produces(StatusCodes.Status200OK, contentType: "image/jpeg")
.ProducesProblem(StatusCodes.Status401Unauthorized)
.ProducesProblem(StatusCodes.Status503ServiceUnavailable);

// GET /system/config
app.MapGet("/system/config", [AllowAnonymous] () =>
{
    var version = builder.Configuration["System:Version"] ?? "1.0.0";
    var licencia = builder.Configuration["System:Licencia"];
    
    return Results.Ok(new SystemConfigDto(version, licencia));
})
.WithName("GetSystemConfig")
.WithTags("Sistema")
.WithSummary("Información estática del sistema")
.Produces<SystemConfigDto>(StatusCodes.Status200OK);

// GET /system/admin-contact
app.MapGet("/system/admin-contact", [AllowAnonymous] async (AppDbContext db) =>
{
    var admin = await db.UsuariosSistema
        .AsNoTracking()
        .Include(u => u.RolUsuario)
        .Include(u => u.Personas)
        .Where(u => u.RolUsuario.Rol == "Administrador" && u.EstaActivo)
        .OrderBy(u => u.Id)
        .FirstOrDefaultAsync();

    if (admin == null)
    {
        return Results.Ok(new UserProfileDto(
            "Administrador", null, null, "Administrador", null));
    }

    var persona = admin.Personas.FirstOrDefault();

    return Results.Ok(new UserProfileDto(
        Nombre: persona != null ? $"{persona.Nombre} {persona.Apellido}".Trim() : admin.Usuario,
        Correo: admin.Usuario,
        Telefono: null,
        Cargo: admin.RolUsuario?.Rol ?? "Administrador",
        FechaCreacion: null
    ));
})
.WithName("GetAdminContact")
.WithTags("Sistema")
.WithSummary("Devuelve los datos del administrador principal para contacto de soporte")
.Produces<UserProfileDto>(StatusCodes.Status200OK);

app.Run();
/*

// ------------------------------------------
// 3. INCIDENCIAS / REPORTES
// ------------------------------------------
app.MapGet("/api/incidencias", async (AppDbContext db) =>
{
    var incidencias = await db.Incidencia.OrderByDescending(i => i.Fecha).ToListAsync();
    return Results.Ok(incidencias);
}).WithTags("Incidencias");

app.MapPost("/api/incidencias", async (Incidencias nuevaIncidencia, AppDbContext db) =>
{
    // Garantizamos la fecha del servidor siempre
    nuevaIncidencia.Fecha = DateTime.Now;

    db.Incidencia.Add(nuevaIncidencia);
    await db.SaveChangesAsync();
    return Results.Created($"/api/incidencias/{nuevaIncidencia.Id}", nuevaIncidencia);
}).WithTags("Incidencias");

// ------------------------------------------
// 4. USUARIOS & REGISTROS DE ACCESO
// ------------------------------------------
app.MapGet("/api/usuarios", async (AppDbContext db) =>
{
    var usuarios = await db.UsuariosSistemas.ToListAsync();
    return Results.Ok(usuarios);
}).WithTags("Usuarios");

app.MapPost("/api/registros-acceso", async (RegistrosAcceso nuevoRegistro, AppDbContext db) =>
{
    db.RegistrosAccesos.Add(nuevoRegistro);
    await db.SaveChangesAsync();
    return Results.Created($"/api/registros-acceso/{nuevoRegistro.Id}", nuevoRegistro);
}).WithTags("Logs de Acceso");
*/
