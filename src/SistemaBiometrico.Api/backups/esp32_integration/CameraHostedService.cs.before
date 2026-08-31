using SistemaBiometrico.Api.DTOs;

namespace SistemaBiometrico.Api.Services;

public sealed class CameraHostedService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<CameraHostedService> _logger;
    private readonly BiometricClient _biometric;

    private readonly TimeSpan _pollingInterval;
    private readonly TimeSpan _cooldownWindow;
    private readonly TimeSpan _maxDecisionAge;

    /*
     * Última firma de evento biométrico procesado.
     *
     * Evita convertir cada polling del mismo estado consolidado
     * en un evento nuevo.
     */
    private string? _lastEventSignature;


    public CameraHostedService(
        IServiceProvider serviceProvider,
        ILogger<CameraHostedService> logger,
        BiometricClient biometric,
        IConfiguration config)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _biometric = biometric;

        var pollingMs =
            config.GetValue<int>(
                "Biometric:PollingIntervalMs",
                500);

        var cooldownSeconds =
            config.GetValue<int>(
                "Biometric:EventCooldownSeconds",
                5);

        var maxDecisionAgeSeconds =
            config.GetValue<int>(
                "Biometric:MaxDecisionAgeSeconds",
                3);

        /*
         * Protecciones contra configuraciones accidentales.
         */
        pollingMs = Math.Clamp(
            pollingMs,
            200,
            5000);

        cooldownSeconds = Math.Clamp(
            cooldownSeconds,
            1,
            300);

        maxDecisionAgeSeconds = Math.Clamp(
            maxDecisionAgeSeconds,
            1,
            30);

        _pollingInterval =
            TimeSpan.FromMilliseconds(
                pollingMs);

        _cooldownWindow =
            TimeSpan.FromSeconds(
                cooldownSeconds);

        _maxDecisionAge =
            TimeSpan.FromSeconds(
                maxDecisionAgeSeconds);
    }


    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "[Poller] Iniciado. Intervalo={Interval}ms | Cooldown={Cooldown}s | MaxDecisionAge={MaxDecisionAge}s",
            _pollingInterval.TotalMilliseconds,
            _cooldownWindow.TotalSeconds,
            _maxDecisionAge.TotalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PollCycleAsync(
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "[Poller] Error en ciclo de polling.");
            }

            try
            {
                await Task.Delay(
                    _pollingInterval,
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation(
            "[Poller] Detenido.");
    }


    private async Task PollCycleAsync(
        CancellationToken ct)
    {
        /*
         * FastAPI mantiene estados "current".
         *
         * Por ello no basta con recibir HTTP 200:
         * también debemos comprobar que la decisión corresponde
         * a un track facial real y que sigue siendo reciente.
         */
        var access =
            await _biometric
                .GetCurrentAccessAsync(ct);

        var recognition =
            await _biometric
                .GetCurrentRecognitionAsync(ct);

        if (access is null ||
            recognition is null)
        {
            /*
             * No reseteamos la firma por una caída temporal.
             *
             * Una reconexión no debe transformar el último
             * evento conocido en un evento nuevo.
             */
            return;
        }


        // ========================================================
        // 1. CONSISTENCIA DE TRACK
        // ========================================================

        if (access.TrackId != recognition.TrackId)
        {
            _logger.LogDebug(
                "[Poller] Track inconsistente. AccessTrack={AccessTrack} | RecognitionTrack={RecognitionTrack}",
                access.TrackId,
                recognition.TrackId);

            return;
        }


        // ========================================================
        // 2. TRACK FACIAL REAL
        // ========================================================

        /*
         * TrackId <= 0 se considera ausencia de un track facial
         * válido para generar eventos de negocio.
         *
         * Esto evita convertir el estado idle/default:
         *
         * track_id = 0
         * identity = null
         * identity_state = unknown
         * reason = unknown_user
         *
         * en un intento de acceso real.
         */
        if (access.TrackId <= 0)
        {
            ResetEventState();

            return;
        }


        // ========================================================
        // 3. TIMESTAMPS VÁLIDOS
        // ========================================================

        if (!IsValidUnixTimestamp(access.Timestamp) ||
            !IsValidUnixTimestamp(recognition.Timestamp))
        {
            _logger.LogWarning(
                "[Poller] Timestamp biométrico inválido. AccessTimestamp={AccessTimestamp} | RecognitionTimestamp={RecognitionTimestamp} | Track={TrackId}",
                access.Timestamp,
                recognition.Timestamp,
                access.TrackId);

            return;
        }


        // ========================================================
        // 4. ACCESS Y RECOGNITION DEL MISMO INSTANTE
        // ========================================================

        /*
         * Las dos consultas HTTP son secuenciales.
         *
         * Un mismo TrackId no es suficiente si FastAPI actualizó
         * uno de los estados entre ambas peticiones.
         */
        var timestampDelta =
            Math.Abs(
                access.Timestamp -
                recognition.Timestamp);

        if (timestampDelta >
            _maxDecisionAge.TotalSeconds)
        {
            _logger.LogDebug(
                "[Poller] Access/Recognition temporalmente inconsistentes. Delta={Delta:F3}s | Track={TrackId}",
                timestampDelta,
                access.TrackId);

            return;
        }


        // ========================================================
        // 5. FRESCURA DEL EVENTO
        // ========================================================

        var nowUnix =
            DateTimeOffset.UtcNow
                .ToUnixTimeMilliseconds()
            / 1000.0;

        var accessAgeSeconds =
            nowUnix -
            access.Timestamp;

        var recognitionAgeSeconds =
            nowUnix -
            recognition.Timestamp;


        /*
         * Si el reloj del motor aparece demasiado adelantado,
         * tampoco utilizamos la decisión.
         *
         * Permitimos una pequeña tolerancia de 1 segundo por
         * diferencias normales entre lecturas.
         */
        if (accessAgeSeconds < -1.0 ||
            recognitionAgeSeconds < -1.0)
        {
            _logger.LogWarning(
                "[Poller] Timestamp biométrico en el futuro. AccessAge={AccessAge:F3}s | RecognitionAge={RecognitionAge:F3}s | Track={TrackId}",
                accessAgeSeconds,
                recognitionAgeSeconds,
                access.TrackId);

            return;
        }


        if (accessAgeSeconds >
                _maxDecisionAge.TotalSeconds ||
            recognitionAgeSeconds >
                _maxDecisionAge.TotalSeconds)
        {
            /*
             * No reseteamos aquí la firma.
             *
             * Es simplemente un estado antiguo conservado por
             * FastAPI, no una transición biométrica nueva.
             */
            _logger.LogDebug(
                "[Poller] Estado biométrico antiguo ignorado. AccessAge={AccessAge:F3}s | RecognitionAge={RecognitionAge:F3}s | Track={TrackId}",
                accessAgeSeconds,
                recognitionAgeSeconds,
                access.TrackId);

            return;
        }


        // ========================================================
        // 6. CONVERSIÓN A EVENTO DE NEGOCIO
        // ========================================================

        var eventDto =
            DetectDefinitiveEvent(
                access,
                recognition);

        if (eventDto is null)
        {
            /*
             * Tenemos un track válido y reciente, pero no está
             * actualmente en un estado definitivo.
             *
             * Permitimos que una futura transición del mismo
             * track pueda producir un nuevo evento.
             */
            ResetEventState();

            return;
        }


        var eventSignature =
            BuildEventSignature(
                eventDto,
                access.TrackId);


        // ========================================================
        // 7. DEDUPLICACIÓN POR TRANSICIÓN
        // ========================================================

        if (string.Equals(
            eventSignature,
            _lastEventSignature,
            StringComparison.Ordinal))
        {
            return;
        }


        /*
         * Marcamos primero la transición.
         *
         * AccessAuditService mantiene una segunda defensa
         * mediante cooldown.
         */
        _lastEventSignature =
            eventSignature;


        // ========================================================
        // 8. AUDITORÍA
        // ========================================================

        await using var scope =
            _serviceProvider
                .CreateAsyncScope();

        var audit =
            scope.ServiceProvider
                .GetRequiredService<IAccessAuditService>();


        var persisted =
            await audit.ProcessEventAsync(
                eventDto,
                ct);


        if (!persisted)
        {
            _logger.LogDebug(
                "[Poller] Evento ignorado por auditoría/cooldown | EventType={EventType} | Identity={Identity} | Track={TrackId}",
                eventDto.EventType,
                eventDto.Identity ?? "N/A",
                access.TrackId);

            return;
        }


        _logger.LogInformation(
            "[Poller] Evento {EventType} persistido | Identity={Identity} | Track={TrackId}",
            eventDto.EventType,
            eventDto.Identity ?? "N/A",
            access.TrackId);


        /*
         * El control físico se implementará mediante un servicio
         * independiente.
         *
         * Nunca debe abrirse la cerradura simplemente porque
         * exista un reconocimiento candidato.
         */
        if (eventDto.EventType ==
            "access_granted")
        {
            _logger.LogInformation(
                "[Poller] >>> SEÑAL A ESP32 PENDIENTE: abrir cerradura para {Identity}",
                eventDto.Identity);
        }
    }


    /// <summary>
    /// Convierte estados biométricos consolidados y recientes
    /// en eventos de negocio.
    /// </summary>
    private static BiometricEventDto? DetectDefinitiveEvent(
        AccessDecisionDto access,
        RecognitionResultDto recognition)
    {
        var identityState =
            recognition.IdentityState?
                .Trim()
                .ToLowerInvariant();

        var accessReason =
            access.Reason?
                .Trim()
                .ToLowerInvariant();


        // ========================================================
        // A. ACCESO CONCEDIDO
        // ========================================================

        if (access.Granted
            &&
            recognition.IsLive
            &&
            identityState == "locked"
            &&
            !string.IsNullOrWhiteSpace(
                access.Identity))
        {
            return new BiometricEventDto(
                EventType:
                    "access_granted",

                Identity:
                    access.Identity.Trim(),

                Granted:
                    true,

                Reason:
                    access.Reason
                    ?? "access_granted",

                Confidence:
                    ToConfidenceFloat(
                        recognition.Confidence),

                IsLive:
                    true,

                IdentityState:
                    recognition.IdentityState,

                Timestamp:
                    DateTime.UtcNow);
        }


        // ========================================================
        // B. SPOOF / LIVENESS RECHAZADO
        // ========================================================

        if (!access.Granted
            &&
            !recognition.IsLive
            &&
            !string.IsNullOrWhiteSpace(
                access.Identity))
        {
            return new BiometricEventDto(
                EventType:
                    "spoof_detected",

                Identity:
                    access.Identity.Trim(),

                Granted:
                    false,

                Reason:
                    access.Reason
                    ?? "liveness_failed",

                Confidence:
                    ToConfidenceFloat(
                        recognition.Confidence),

                IsLive:
                    false,

                IdentityState:
                    recognition.IdentityState,

                Timestamp:
                    DateTime.UtcNow);
        }


        // ========================================================
        // C. USUARIO DESCONOCIDO
        // ========================================================

        /*
         * Llegar aquí implica que PollCycleAsync ya verificó:
         *
         * - TrackId > 0.
         * - Access y Recognition pertenecen al mismo track.
         * - Sus timestamps son válidos.
         * - Ambos estados son recientes.
         *
         * Por tanto "unknown" ya no puede provenir simplemente
         * del estado idle track_id=0.
         */
        if (!access.Granted
            &&
            string.IsNullOrWhiteSpace(
                access.Identity)
            &&
            identityState == "unknown"
            &&
            (
                string.IsNullOrWhiteSpace(
                    accessReason)
                ||
                accessReason ==
                    "unknown_user"
            ))
        {
            return new BiometricEventDto(
                EventType:
                    "unknown_user",

                Identity:
                    null,

                Granted:
                    false,

                Reason:
                    access.Reason
                    ?? "unknown_user",

                Confidence:
                    ToConfidenceFloat(
                        recognition.Confidence),

                IsLive:
                    recognition.IsLive,

                IdentityState:
                    recognition.IdentityState,

                Timestamp:
                    DateTime.UtcNow);
        }


        // ========================================================
        // D. ACCESO DENEGADO POR OTRA RAZÓN
        // ========================================================

        if (!access.Granted
            &&
            !string.IsNullOrWhiteSpace(
                access.Identity)
            &&
            recognition.IsLive)
        {
            return new BiometricEventDto(
                EventType:
                    "access_denied",

                Identity:
                    access.Identity.Trim(),

                Granted:
                    false,

                Reason:
                    access.Reason
                    ?? "denied",

                Confidence:
                    ToConfidenceFloat(
                        recognition.Confidence),

                IsLive:
                    true,

                IdentityState:
                    recognition.IdentityState,

                Timestamp:
                    DateTime.UtcNow);
        }


        return null;
    }


    /// <summary>
    /// Genera una firma estable para un evento biométrico.
    /// </summary>
    private static string BuildEventSignature(
        BiometricEventDto eventDto,
        int trackId)
    {
        var identity =
            string.IsNullOrWhiteSpace(
                eventDto.Identity)
                ? "unknown"
                : eventDto.Identity
                    .Trim()
                    .ToLowerInvariant();

        return string.Concat(
            eventDto.EventType,
            "|",
            identity,
            "|",
            trackId);
    }


    /// <summary>
    /// Resetea el estado de transición cuando existe evidencia
    /// válida de que el evento anterior terminó.
    /// </summary>
    private void ResetEventState()
    {
        _lastEventSignature = null;
    }


    /// <summary>
    /// Valida que un timestamp Unix recibido desde FastAPI
    /// sea numéricamente utilizable.
    /// </summary>
    private static bool IsValidUnixTimestamp(
        double timestamp)
    {
        return !double.IsNaN(timestamp)
            &&
            !double.IsInfinity(timestamp)
            &&
            timestamp > 0.0;
    }


    /// <summary>
    /// El motor IA expone confianza como double.
    /// El modelo de persistencia utiliza float.
    /// </summary>
    private static float ToConfidenceFloat(
        double confidence)
    {
        if (double.IsNaN(confidence) ||
            double.IsInfinity(confidence))
        {
            return 0.0f;
        }

        return (float)Math.Clamp(
            confidence,
            0.0,
            1.0);
    }
}
