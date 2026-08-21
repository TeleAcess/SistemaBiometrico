using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Entities;
using SistemaBiometrico.Api.Services;

namespace SistemaBiometrico.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth")
            .WithTags("Autenticación");

        //---POST /auth/register---
        group.MapPost("/register", async (
            RegisterRequest dto,
            AppDbContext db,
            IPasswordService passwordService,
            IJwtService jwtService,
            CancellationToken ct) =>
        {
            //---Validamos si el usuario ya existe---
            var exists = await db.UsuariosSistema
                .AnyAsync(u => u.Usuario == dto.Usuario, ct);

            if (exists)
                return Results.Problem(
                    title: "Conflict",
                    detail: "El nombre de usuario ya está registrado.",
                    statusCode: StatusCodes.Status409Conflict);

            //---Verificamos que el rol existe---
            var rol = await db.RolUsuarios.FindAsync(new object[] { dto.IdRolUsuario }, ct);
            if (rol == null)
                return Results.Problem(
                    title: "Bad Request",
                    detail: "El rol especificado no existe.",
                    statusCode: StatusCodes.Status400BadRequest);

            //---Creamos el usuario---
            var usuario = new UsuariosSistema
            {
                Usuario = dto.Usuario,
                HashPassword = passwordService.HashPassword(dto.Password),
                IdRolUsuario = dto.IdRolUsuario,
                EstaActivo = true,
                FechaCreacion = DateTime.UtcNow,
                FechaModificacion = DateTime.UtcNow
            };

            db.UsuariosSistema.Add(usuario);
            await db.SaveChangesAsync(ct);

            //---Crear persona asociada---
            var persona = new Persona
            {
                Nombre = dto.Nombre,
                Apellido = dto.Apellido,
                Cedula = dto.Cedula,
                IdUsuariosSistema = usuario.Id,
                FechaCreacion = DateTime.UtcNow,
                FechaModificacion = DateTime.UtcNow
            };

            db.Personas.Add(persona);
            await db.SaveChangesAsync(ct);

            //---Generamos los tokens---
            var tokens = jwtService.GenerateTokens(usuario, rol.Rol);

            // Guardar refresh token (hash opcional, aquí lo guardo tal cual por simplicidad, 
            // pero en producción deberías hashearlo)
            usuario.RefreshToken = tokens.RefreshToken;
            usuario.RefreshTokenExpire = DateTime.UtcNow.AddDays(7);
            await db.SaveChangesAsync(ct);

            return Results.Ok(tokens);
        })
        .WithName("Register")
        .WithSummary("Registra un nuevo usuario en el sistema")
        .Produces<AuthResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .AllowAnonymous();

        // POST /auth/login
        group.MapPost("/login", async (
            LoginRequest dto,
            AppDbContext db,
            IPasswordService passwordService,
            IJwtService jwtService,
            CancellationToken ct) =>
        {
            var usuario = await db.UsuariosSistema
                .Include(u => u.RolUsuario)
                .FirstOrDefaultAsync(u => u.Usuario == dto.Usuario, ct);

            if (usuario == null || !usuario.EstaActivo)
                return Results.Problem(
                    title: "Unauthorized",
                    detail: "Credenciales inválidas o usuario inactivo.",
                    statusCode: StatusCodes.Status401Unauthorized);

            if (!passwordService.VerifyPassword(dto.Password, usuario.HashPassword))
                return Results.Unauthorized();

            var tokens = jwtService.GenerateTokens(usuario, usuario.RolUsuario!.Rol);

            usuario.RefreshToken = tokens.RefreshToken;
            usuario.RefreshTokenExpire = DateTime.UtcNow.AddDays(7);
            usuario.FechaModificacion = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(tokens);
        })
        .WithName("Login")
        .WithSummary("Inicia sesión y devuelve Access + Refresh Token")
        .Produces<AuthResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .AllowAnonymous();

        // POST /auth/refresh
        group.MapPost("/refresh", async (
            RefreshRequest dto,
            AppDbContext db,
            IJwtService jwtService,
            CancellationToken ct) =>
        {
            var usuario = await db.UsuariosSistema
                .Include(u => u.RolUsuario)
                .FirstOrDefaultAsync(u => u.RefreshToken == dto.RefreshToken, ct);

            if (usuario == null || !jwtService.ValidateRefreshToken(usuario, dto.RefreshToken))
                return Results.Problem(
                    title: "Unauthorized",
                    detail: "Refresh token inválido o expirado.",
                    statusCode: StatusCodes.Status401Unauthorized);

            var tokens = jwtService.GenerateTokens(usuario, usuario.RolUsuario!.Rol);

            usuario.RefreshToken = tokens.RefreshToken;
            usuario.RefreshTokenExpire = DateTime.UtcNow.AddDays(7);
            usuario.FechaModificacion = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(tokens);
        })
        .WithName("RefreshToken")
        .WithSummary("Renueva el Access Token usando el Refresh Token")
        .Produces<AuthResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .AllowAnonymous();

        //// POST /auth/logout
        //group.MapPost("/logout", [Authorize] async (
        //    AppDbContext db,
        //    HttpContext httpContext,
        //    CancellationToken ct) =>
        //{
        //    var userId = httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        //    if (string.IsNullOrEmpty(userId) || !int.TryParse(userId, out var id))
        //        return Results.Unauthorized();

        //    var usuario = await db.UsuariosSistema.FindAsync(new object[] { id }, ct);
        //    if (usuario == null)
        //        return Results.NotFound();

        //    // Invalidar refresh token
        //    usuario.RefreshToken = null;
        //    usuario.RefreshTokenExpire = null;
        //    usuario.FechaModificacion = DateTime.UtcNow;
        //    await db.SaveChangesAsync(ct);

        //    return Results.Ok(new { message = "Sesión cerrada exitosamente." });
        //})
        //.WithName("Logout")
        //.WithSummary("Cierra la sesión invalidando el Refresh Token")
        //.Produces<object>(StatusCodes.Status200OK)
        //.ProducesProblem(StatusCodes.Status401Unauthorized);

        // POST /auth/logout
        group.MapPost("/logout", [Authorize] async (
            AppDbContext db,
            HttpContext httpContext) => // <- Quitas el CancellationToken de los parámetros
        {
            var userId = httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId) || !int.TryParse(userId, out var id))
                return Results.Unauthorized();

            // No le pasas 'ct' a FindAsync para asegurar que la consulta termine
            var usuario = await db.UsuariosSistema.FindAsync(id);
            if (usuario == null)
                return Results.NotFound();

            // Invalidar refresh token
            usuario.RefreshToken = null;
            usuario.RefreshTokenExpire = null;
            usuario.FechaModificacion = DateTime.UtcNow;

            // No le pasas 'ct' a SaveChangesAsync
            await db.SaveChangesAsync();

            return Results.Ok(new { message = "Sesión cerrada exitosamente." });
        })
        .WithName("Logout")
        .WithSummary("Cierra la sesión invalidando el Refresh Token")
        .Produces<object>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        // GET /auth/profile
        group.MapGet("/profile", [Authorize] async (
            AppDbContext db,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId) || !int.TryParse(userId, out var id))
                return Results.Unauthorized();

            var usuario = await db.UsuariosSistema
                .AsNoTracking()
                .Include(u => u.RolUsuario)
                .Include(u => u.Personas)
                .FirstOrDefaultAsync(u => u.Id == id, ct);

            if (usuario == null)
                return Results.NotFound();

            var persona = usuario.Personas.FirstOrDefault();

            var profile = new UserProfileDto(
                Nombre: persona != null ? $"{persona.Nombre} {persona.Apellido}".Trim() : usuario.Usuario,
                Correo: usuario.Usuario,           // ← Mapeamos el login como correo por ahora
                Telefono: null,                    // ← No existe en tu ER aún
                Cargo: usuario.RolUsuario?.Rol ?? "—"
            );

            return Results.Ok(profile);
        })
        .WithName("GetUserProfile")
        .WithSummary("Obtiene el perfil completo del usuario autenticado")
        .Produces<UserProfileDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);


        // GET /auth/me
        group.MapGet("/me", [Authorize] async (
            AppDbContext db,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId) || !int.TryParse(userId, out var id))
                return Results.Unauthorized();

            var usuario = await db.UsuariosSistema
                .Include(u => u.RolUsuario)
                .Include(u => u.Personas)
                .FirstOrDefaultAsync(u => u.Id == id, ct);

            if (usuario == null)
                return Results.NotFound();

            var persona = usuario.Personas.FirstOrDefault();

            return Results.Ok(new UserInfoResponse(
                usuario.Id,
                usuario.Usuario,
                persona?.Nombre ?? "N/A",
                persona?.Apellido ?? "N/A",
                usuario.RolUsuario?.Rol ?? "N/A",
                usuario.EstaActivo
            ));
        })
        .WithName("GetCurrentUser")
        .WithSummary("Obtiene información del usuario autenticado")
        .Produces<UserInfoResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }
}