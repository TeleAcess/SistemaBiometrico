using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.Entities;

namespace SistemaBiometrico.Api.Services;

public class DbInitializer(
    AppDbContext db,
    IConfiguration configuration,
    ILogger<DbInitializer> logger)
{
    private readonly PasswordHasher<object> _hasher = new();

    public async Task SeedAsync()
    {
        logger.LogInformation("Iniciando seed de base de datos...");

        await db.Database.MigrateAsync();

        // Solo seedear usuarios si no existen
        if (await db.UsuariosSistema.AnyAsync())
        {
            logger.LogInformation("La base de datos ya contiene usuarios. Seed omitido.");
            return;
        }

        var now = DateTime.UtcNow;

        // Leer configuración de seed desde User Secrets
        var seedUsers = new[]
        {
            new { Id = 1, User = "admin",        PassKey = "SeedUsers:Admin:Password",        RolId = 1 },
            new { Id = 2, User = "auditor",      PassKey = "SeedUsers:Auditor:Password",      RolId = 1 },
            new { Id = 3, User = "decano",       PassKey = "SeedUsers:Decano:Password",       RolId = 1 },
            new { Id = 4, User = "coordinador",  PassKey = "SeedUsers:Coordinador:Password",  RolId = 2 },
            new { Id = 5, User = "ingIntriago",  PassKey = "SeedUsers:IngIntriago:Password",  RolId = 2 },
            new { Id = 6, User = "presidenteGeneralTelematica", PassKey = "SeedUsers:PresidenteTelematica:Password", RolId = 2 },
            new { Id = 7, User = "señorConserje",PassKey = "SeedUsers:Conserje:Password",     RolId = 2 },
        };

        foreach (var seed in seedUsers)
        {
            var plainPassword = configuration[seed.PassKey];

            if (string.IsNullOrWhiteSpace(plainPassword))
            {
                logger.LogWarning("No se encontró contraseña en secrets para {User}. Omitiendo.", seed.User);
                continue;
            }

            var hash = _hasher.HashPassword(null!, plainPassword);

            db.UsuariosSistema.Add(new UsuariosSistema
            {
                Id = seed.Id,
                Usuario = seed.User,
                HashPassword = hash,
                EstaActivo = true,
                FechaCreacion = now,
                FechaModificacion = now,
                RefreshToken = null,
                RefreshTokenExpire = null,
                IdIncidencias = null,
                IdRolUsuario = seed.RolId
            });

            logger.LogInformation("Usuario {User} preparado para seed.", seed.User);
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Seed completado exitosamente.");
    }
}