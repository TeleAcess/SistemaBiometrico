using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Entities;

namespace SistemaBiometrico.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
    //---Tablas de mi base de datos---
    public DbSet<UsuariosSistema> UsuariosSistema => Set<UsuariosSistema>();
    public DbSet<RolUsuario> RolUsuarios => Set<RolUsuario>();
    public DbSet<Persona> Personas => Set<Persona>();
    public DbSet<Incidencias> Incidencias => Set<Incidencias>();
    public DbSet<TipoAsuntoIncidencias> TipoAsuntoIncidencias => Set<TipoAsuntoIncidencias>();
    public DbSet<UsuariosModeloIA> UsuariosModeloIA => Set<UsuariosModeloIA>();
    public DbSet<RegistrosAcceso> RegistrosAcceso => Set<RegistrosAcceso>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        //---Índice único en Usuario---
        modelBuilder.Entity<UsuariosSistema>()
            .HasIndex(u => u.Usuario)
            .IsUnique();

        //---Relaciones---
        modelBuilder.Entity<UsuariosSistema>()
            .HasOne(u => u.RolUsuario)
            .WithMany(r => r.Usuarios)
            .HasForeignKey(u => u.IdRolUsuario);

        modelBuilder.Entity<UsuariosSistema>()
            .HasOne(u => u.Incidencias)
            .WithMany(i => i.Usuarios)
            .HasForeignKey(u => u.IdIncidencias);

        modelBuilder.Entity<Persona>()
            .HasOne(p => p.UsuarioSistema)
            .WithMany(u => u.Personas)
            .HasForeignKey(p => p.IdUsuariosSistema);

        //---Seed seguro: SOLO datos públicos (roles, tipos de asunto)---
        //----Las contraseñas las inyectamos vía DbInitializer, NUNCA aquí---

        modelBuilder.Entity<RolUsuario>().HasData(
            new RolUsuario { Id = 1, Rol = "Administrador", FechaCreacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), FechaModificacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new RolUsuario { Id = 2, Rol = "Operador", FechaCreacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), FechaModificacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new RolUsuario { Id = 3, Rol = "Auditor", FechaCreacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), FechaModificacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) }
        );

        modelBuilder.Entity<TipoAsuntoIncidencias>().HasData(
            new TipoAsuntoIncidencias { Id = 1, Titulo = "Fallo de reconocimiento facial", FechaCreacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), FechaModificacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new TipoAsuntoIncidencias { Id = 2, Titulo = "Error en la cámara", FechaCreacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), FechaModificacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new TipoAsuntoIncidencias { Id = 3, Titulo = "Problema con mi cuenta", FechaCreacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), FechaModificacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new TipoAsuntoIncidencias { Id = 4, Titulo = "Otro", FechaCreacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), FechaModificacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) }
        );

        modelBuilder.Entity<UsuariosModeloIA>().HasData(
           new UsuariosModeloIA { Id = 1, Observacion = "Usuario Desconocido", Cargo = "Desconocido", FotoUrl = "UrlDesconocida", FechaCreacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), FechaModificacion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) }
       );
    }
}