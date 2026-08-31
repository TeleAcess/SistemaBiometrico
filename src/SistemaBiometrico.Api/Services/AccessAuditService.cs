using Microsoft.EntityFrameworkCore;
using SistemaBiometrico.Api.Data;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Entities;
using System.Collections.Concurrent;

namespace SistemaBiometrico.Api.Services;

public sealed record AccessAuditResult(
    bool Persisted,
    long? RegistroAccesoId,
    int? UsuarioModeloIAId,
    bool IdentityResolved);

public sealed class AccessAuditService : IAccessAuditService
{
    private const int UnknownBiometricUserId = 1;

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AccessAuditService> _logger;
    private readonly TimeSpan _cooldownWindow;

    private static readonly ConcurrentDictionary<string, DateTime>
        _cooldownTracker =
            new(StringComparer.Ordinal);

    public AccessAuditService(
        IServiceProvider serviceProvider,
        ILogger<AccessAuditService> logger,
        IConfiguration config)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;

        var cooldownSeconds =
            config.GetValue<int>(
                "Biometric:EventCooldownSeconds",
                5);

        cooldownSeconds =
            Math.Clamp(
                cooldownSeconds,
                1,
                300);

        _cooldownWindow =
            TimeSpan.FromSeconds(
                cooldownSeconds);
    }

    /*
     * Método conservado para mantener compatibilidad con
     * IAccessAuditService y consumidores existentes.
     */
    public async Task<bool> ProcessEventAsync(
        BiometricEventDto eventDto,
        CancellationToken ct = default)
    {
        var result =
            await ProcessEventWithResultAsync(
                eventDto,
                ct);

        return result.Persisted;
    }

    /*
     * Versión enriquecida utilizada por CameraHostedService.
     *
     * Entrega:
     *
     * - si el evento fue persistido;
     * - RegistrosAcceso.Id;
     * - UsuariosModeloIA.Id;
     * - si la identidad quedó realmente vinculada.
     */
    public async Task<AccessAuditResult>
        ProcessEventWithResultAsync(
            BiometricEventDto eventDto,
            CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(
            eventDto);

        var eventType =
            NormalizeEventType(
                eventDto.EventType);

        var identity =
            NormalizeIdentity(
                eventDto.Identity);

        var cooldownKey =
            BuildCooldownKey(
                eventType,
                identity);

        var now =
            DateTime.UtcNow;

        // ====================================================
        // COOLDOWN
        // ====================================================

        if (_cooldownTracker.TryGetValue(
                cooldownKey,
                out var lastPersistedAt))
        {
            var elapsed =
                now - lastPersistedAt;

            if (elapsed < _cooldownWindow)
            {
                _logger.LogDebug(
                    "[Audit] Cooldown activo para '{Key}' " +
                    "({Elapsed:F1}s < {Window:F1}s). Ignorado.",
                    cooldownKey,
                    elapsed.TotalSeconds,
                    _cooldownWindow.TotalSeconds);

                return new AccessAuditResult(
                    Persisted: false,
                    RegistroAccesoId: null,
                    UsuarioModeloIAId: null,
                    IdentityResolved: false);
            }
        }

        // ====================================================
        // DB CONTEXT
        // ====================================================

        await using var scope =
            _serviceProvider
                .CreateAsyncScope();

        var db =
            scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        // ====================================================
        // RESOLUCIÓN DE IDENTIDAD
        // ====================================================

        var idUsuarioModeloIA =
            await ResolveUserIdAsync(
                db,
                identity,
                ct);

        var identityResolved =
            !string.IsNullOrWhiteSpace(
                identity)
            &&
            idUsuarioModeloIA
                != UnknownBiometricUserId;

        // ====================================================
        // PERSISTENCIA
        // ====================================================

        var registro =
            new RegistrosAcceso
            {
                FechaHora =
                    now,

                ResultadoDecision =
                    eventType,

                NivelConfianza =
                    SanitizeConfidence(
                        eventDto.Confidence),

                /*
                 * Compatibilidad temporal con Dashboard/Reports.
                 */
                IdUsuario =
                    idUsuarioModeloIA,

                /*
                 * FK biométrica explícita.
                 */
                IdUsuarioModeloIA =
                    idUsuarioModeloIA,

                CapturaPath =
                    "/dev/shm/teleaccess_frame.jpg",

                DuracionMs =
                    0,

                FechaCreacion =
                    now,

                FechaModificacion =
                    now
            };

        db.RegistrosAcceso.Add(
            registro);

        await db.SaveChangesAsync(
            ct);

        /*
         * SQLite/EF ya asignó registro.Id.
         *
         * RegistrosAcceso.Id es long, por eso se mantiene
         * long en todo el flujo hasta el ESP32.
         */
        _cooldownTracker[
            cooldownKey] = now;

        _logger.LogInformation(
            "[Audit] RegistroId={RegistroId} | " +
            "{EventType} | Identity={Identity} | " +
            "UsuarioModeloIAId={UsuarioModeloIAId} | " +
            "IdentityResolved={IdentityResolved} | " +
            "Confianza={Confidence:F2} | Reason={Reason}",
            registro.Id,
            eventType,
            identity ?? "N/A",
            idUsuarioModeloIA,
            identityResolved,
            registro.NivelConfianza,
            eventDto.Reason);

        return new AccessAuditResult(
            Persisted:
                true,

            RegistroAccesoId:
                registro.Id,

            UsuarioModeloIAId:
                idUsuarioModeloIA,

            IdentityResolved:
                identityResolved);
    }

    public async Task<int> ResolveUserIdAsync(
        string? identityKey,
        CancellationToken ct = default)
    {
        await using var scope =
            _serviceProvider
                .CreateAsyncScope();

        var db =
            scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        return await ResolveUserIdAsync(
            db,
            NormalizeIdentity(
                identityKey),
            ct);
    }

    private async Task<int> ResolveUserIdAsync(
        AppDbContext db,
        string? identityKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(
            identityKey))
        {
            return UnknownBiometricUserId;
        }

        /*
         * Único match válido:
         *
         * FastAPI identity
         *       ==
         * UsuariosModeloIA.BiometricUserKey
         */
        var usuario =
            await db.UsuariosModeloIA
                .AsNoTracking()
                .Where(
                    u =>
                        u.BiometricUserKey != null
                        &&
                        u.BiometricUserKey
                            == identityKey)
                .Select(
                    u => new
                    {
                        u.Id,
                        u.BiometricUserKey
                    })
                .SingleOrDefaultAsync(
                    ct);

        if (usuario is not null)
        {
            return usuario.Id;
        }

        _logger.LogWarning(
            "[Audit] Identity biométrica '{Identity}' no está " +
            "vinculada en UsuariosModeloIA. " +
            "Se registrará como desconocido (Id={UnknownId}).",
            identityKey,
            UnknownBiometricUserId);

        return UnknownBiometricUserId;
    }

    private static string? NormalizeIdentity(
        string? identity)
    {
        if (string.IsNullOrWhiteSpace(
            identity))
        {
            return null;
        }

        return identity.Trim();
    }

    private static string NormalizeEventType(
        string? eventType)
    {
        if (string.IsNullOrWhiteSpace(
            eventType))
        {
            return "unknown_event";
        }

        return eventType.Trim();
    }

    private static string BuildCooldownKey(
        string eventType,
        string? identity)
    {
        return string.Concat(
            eventType.ToLowerInvariant(),
            "|",
            (identity ?? "unknown")
                .ToLowerInvariant());
    }

    private static float SanitizeConfidence(
        float confidence)
    {
        if (float.IsNaN(
                confidence)
            ||
            float.IsInfinity(
                confidence))
        {
            return 0f;
        }

        return Math.Clamp(
            confidence,
            0f,
            1f);
    }
}
