using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Entities;

namespace SistemaBiometrico.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(
        DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    // ========================================================
    // TABLES
    // ========================================================

    public DbSet<UsuariosSistema> UsuariosSistema
        => Set<UsuariosSistema>();

    public DbSet<RolUsuario> RolUsuarios
        => Set<RolUsuario>();

    public DbSet<Persona> Personas
        => Set<Persona>();

    public DbSet<Incidencias> Incidencias
        => Set<Incidencias>();

    public DbSet<TipoAsuntoIncidencias> TipoAsuntoIncidencias
        => Set<TipoAsuntoIncidencias>();

    public DbSet<UsuariosModeloIA> UsuariosModeloIA
        => Set<UsuariosModeloIA>();

    public DbSet<RegistrosAcceso> RegistrosAcceso
        => Set<RegistrosAcceso>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ====================================================
        // USUARIOS SISTEMA
        // ====================================================

        modelBuilder.Entity<UsuariosSistema>()
            .HasIndex(u => u.Usuario)
            .IsUnique();

        modelBuilder.Entity<UsuariosSistema>()
            .HasOne(u => u.RolUsuario)
            .WithMany(r => r.Usuarios)
            .HasForeignKey(u => u.IdRolUsuario);

        modelBuilder.Entity<UsuariosSistema>()
            .HasOne(u => u.Incidencias)
            .WithMany(i => i.Usuarios)
            .HasForeignKey(u => u.IdIncidencias);

        // ====================================================
        // PERSONA
        // ====================================================

        modelBuilder.Entity<Persona>()
            .HasOne(p => p.UsuarioSistema)
            .WithMany(u => u.Personas)
            .HasForeignKey(p => p.IdUsuariosSistema);

        // Relación explícita Persona <-> UsuariosModeloIA.
        //
        // Esto reemplaza la FK sombra UsuariosModeloIAId
        // que EF había creado anteriormente.
        modelBuilder.Entity<Persona>()
            .HasOne(p => p.UsuarioModeloIA)
            .WithOne(u => u.Persona)
            .HasForeignKey<Persona>(
                p => p.IdUsuariosModeloIA)
            .OnDelete(DeleteBehavior.SetNull);

        // ====================================================
        // USUARIOS MODELO IA
        // ====================================================

        modelBuilder.Entity<UsuariosModeloIA>()
            .Property(u => u.BiometricUserKey)
            .HasMaxLength(128);

        modelBuilder.Entity<UsuariosModeloIA>()
            .Property(u => u.ExternalId)
            .HasMaxLength(128);

        // SQLite permite múltiples NULL en índices UNIQUE.
        // Por tanto, los seis registros existentes pueden
        // permanecer inicialmente sin clave biométrica.
        modelBuilder.Entity<UsuariosModeloIA>()
            .HasIndex(u => u.BiometricUserKey)
            .IsUnique();

        modelBuilder.Entity<UsuariosModeloIA>()
            .HasIndex(u => u.ExternalId)
            .IsUnique();

        // ====================================================
        // REGISTROS ACCESO
        // ====================================================

        // Utilizamos la columna física que ya existe en SQLite,
        // pero eliminamos la propiedad sombra del modelo EF.
        modelBuilder.Entity<RegistrosAcceso>()
            .Property(r => r.IdUsuarioModeloIA)
            .HasColumnName("UsuarioModeloIAId");

        modelBuilder.Entity<RegistrosAcceso>()
            .HasOne(r => r.UsuarioModeloIA)
            .WithMany(u => u.RegistrosAcceso)
            .HasForeignKey(r => r.IdUsuarioModeloIA)
            .OnDelete(DeleteBehavior.SetNull);

        // ====================================================
        // SEEDS
        // ====================================================

        // Solo datos públicos.
        // Las contraseñas se gestionan mediante DbInitializer,
        // nunca mediante HasData.

        modelBuilder.Entity<RolUsuario>().HasData(
            new RolUsuario
            {
                Id = 1,
                Rol = "Administrador",
                FechaCreacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc),
                FechaModificacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc)
            },
            new RolUsuario
            {
                Id = 2,
                Rol = "Operador",
                FechaCreacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc),
                FechaModificacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc)
            },
            new RolUsuario
            {
                Id = 3,
                Rol = "Auditor",
                FechaCreacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc),
                FechaModificacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc)
            }
        );

        modelBuilder.Entity<TipoAsuntoIncidencias>().HasData(
            new TipoAsuntoIncidencias
            {
                Id = 1,
                Titulo = "Fallo de reconocimiento facial",
                FechaCreacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc),
                FechaModificacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc)
            },
            new TipoAsuntoIncidencias
            {
                Id = 2,
                Titulo = "Error en la cámara",
                FechaCreacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc),
                FechaModificacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc)
            },
            new TipoAsuntoIncidencias
            {
                Id = 3,
                Titulo = "Problema con mi cuenta",
                FechaCreacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc),
                FechaModificacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc)
            },
            new TipoAsuntoIncidencias
            {
                Id = 4,
                Titulo = "Otro",
                FechaCreacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc),
                FechaModificacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc)
            }
        );

        modelBuilder.Entity<UsuariosModeloIA>().HasData(
            new UsuariosModeloIA
            {
                Id = 1,
                BiometricUserKey = null,
                ExternalId = null,
                Observacion = "Usuario Desconocido",
                Cargo = "Desconocido",
                FotoUrl = "UrlDesconocida",
                FechaCreacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc),
                FechaModificacion =
                    new DateTime(
                        2026, 1, 1,
                        0, 0, 0,
                        DateTimeKind.Utc)
            }
        );
    }
}
