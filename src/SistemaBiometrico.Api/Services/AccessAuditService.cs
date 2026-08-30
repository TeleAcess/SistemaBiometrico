using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Entities;
using System.Collections.Concurrent;

namespace SistemaBiometrico.Api.Services;

public class AccessAuditService : IAccessAuditService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AccessAuditService> _logger;
    private readonly TimeSpan _cooldownWindow;

    // Cooldown en memoria: identityKey -> último UTC persistido
    private static readonly ConcurrentDictionary<string, DateTime> _cooldownTracker = new();

    public AccessAuditService(
        IServiceProvider serviceProvider,
        ILogger<AccessAuditService> logger,
        IConfiguration config)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _cooldownWindow = TimeSpan.FromSeconds(
            config.GetValue<int>("Biometric:EventCooldownSeconds", 5));
    }

    public async Task<bool> ProcessEventAsync(BiometricEventDto eventDto, CancellationToken ct = default)
    {
        var cooldownKey = (eventDto.Identity ?? "unknown").Trim().ToLowerInvariant();

        // ─── Anti-duplicación / Cooldown ───
        if (_cooldownTracker.TryGetValue(cooldownKey.ToString(), out var lastTime))
        {
            if (DateTime.UtcNow - lastTime < _cooldownWindow)
            {
                _logger.LogDebug(
                    "[Audit] Cooldown activo para '{Key}' ({Elapsed:F1}s < {Window}s). Ignorado.",
                    cooldownKey, (DateTime.UtcNow - lastTime).TotalSeconds, _cooldownWindow.TotalSeconds);
                return false;
            }
        }

        // ─── Scope para DbContext (HostedService = singleton, DbContext = scoped) ───
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var idUsuario = await ResolveUserIdAsync(eventDto.Identity, ct);

        var registro = new RegistrosAcceso
        {
            FechaHora = DateTime.UtcNow,
            ResultadoDecision = eventDto.EventType,
            NivelConfianza = eventDto.Confidence,
            CapturaPath = "/dev/shm/teleaccess_frame.jpg",
            DuracionMs = 0,
            FechaCreacion = DateTime.UtcNow,
            FechaModificacion = DateTime.UtcNow,
            IdUsuario = idUsuario
        };

        db.RegistrosAcceso.Add(registro);
        await db.SaveChangesAsync(ct);

        _cooldownTracker[cooldownKey.ToString()] = DateTime.UtcNow;

        _logger.LogInformation(
            "[Audit] {EventType} | Identity={Identity} | UserId={UserId} | Confianza={Confidence:F2} | Reason={Reason}",
            eventDto.EventType, eventDto.Identity ?? "N/A", idUsuario, eventDto.Confidence, eventDto.Reason);

        return true;
    }

    public async Task<int> ResolveUserIdAsync(string? identityKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(identityKey))
            return 1; // Usuario Desconocido (seed)

        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Intentamos match por Observacion (nombre/key biométrico) o Cargo
        var usuario = await db.UsuariosModeloIA
            .AsNoTracking()
            .FirstOrDefaultAsync(u =>
                u.Observacion == identityKey ||
                u.Cargo == identityKey, ct);

        if (usuario != null)
            return usuario.Id;

        _logger.LogWarning(
            "[Audit] No se encontró mapeo para identity '{Identity}'. Usando desconocido (Id=1).",
            identityKey);

        return 1;
    }
}