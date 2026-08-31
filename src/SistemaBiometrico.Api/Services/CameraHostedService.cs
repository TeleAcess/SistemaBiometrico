using SistemaBiometrico.Api.DTOs;

namespace SistemaBiometrico.Api.Services;

public sealed class CameraHostedService : BackgroundService
{
    private const int UnknownBiometricUserId = 1;

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<CameraHostedService> _logger;
    private readonly BiometricClient _biometric;
    private readonly IEsp32LockService _lockController;

    private readonly TimeSpan _pollingInterval;
    private readonly TimeSpan _cooldownWindow;
    private readonly TimeSpan _maxDecisionAge;

    /*
     * Tiempo continuo de ausencia de rostro requerido antes
     * de ARMAR o REARMAR físicamente la cerradura.
     */
    private readonly TimeSpan _safeIdleArmWindow;

    /*
     * Tiempo que un track debe permanecer realmente desconocido
     * antes de generar unknown_user.
     *
     * Esto evita registrar:
     *
     * unknown -> lost -> candidate -> Sebastian
     *
     * como unknown_user mientras el reconocimiento todavía
     * está estabilizándose.
     */
    private readonly TimeSpan _unknownStabilizationWindow;

    /*
     * Último evento de negocio procesado.
     */
    private string? _lastEventSignature;

    /*
     * El hardware siempre inicia DESARMADO.
     */
    private bool _hardwareArmed;

    /*
     * Track que ya produjo un intento físico.
     */
    private int? _hardwareAttemptedTrackId;

    /*
     * Estado candidato para REPOSO / no_face.
     */
    private DateTime? _safeIdleCandidateSinceUtc;
    private int? _safeIdleCandidateTrackId;

    /*
     * Ciclo de vida del track biométrico actual.
     */
    private int? _activeTrackId;

    /*
     * Momento en el que el track comenzó a permanecer
     * continuamente como unknown/lost.
     */
    private DateTime? _unknownCandidateSinceUtc;

    /*
     * Impide más de un unknown_user por track.
     */
    private bool _unknownEmittedForTrack;

    /*
     * Si el track llegó a una identidad definitiva,
     * nunca debe degradarse posteriormente a unknown_user.
     */
    private bool _identityResolvedForTrack;


    public CameraHostedService(
        IServiceProvider serviceProvider,
        ILogger<CameraHostedService> logger,
        BiometricClient biometric,
        IEsp32LockService lockController,
        IConfiguration config)
    {
        _serviceProvider =
            serviceProvider;

        _logger =
            logger;

        _biometric =
            biometric;

        _lockController =
            lockController;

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

        var safeIdleArmSeconds =
            config.GetValue<int>(
                "DoorControl:SafeIdleArmSeconds",
                5);

        var unknownStabilizationSeconds =
            config.GetValue<int>(
                "Biometric:UnknownStabilizationSeconds",
                3);

        pollingMs =
            Math.Clamp(
                pollingMs,
                200,
                5000);

        cooldownSeconds =
            Math.Clamp(
                cooldownSeconds,
                1,
                300);

        maxDecisionAgeSeconds =
            Math.Clamp(
                maxDecisionAgeSeconds,
                1,
                30);

        /*
         * No permitimos rearmado demasiado rápido.
         */
        safeIdleArmSeconds =
            Math.Clamp(
                safeIdleArmSeconds,
                3,
                30);

        /*
         * Un unknown de unas pocas muestras no debe generar
         * inmediatamente un registro de auditoría.
         */
        unknownStabilizationSeconds =
            Math.Clamp(
                unknownStabilizationSeconds,
                1,
                10);

        _pollingInterval =
            TimeSpan.FromMilliseconds(
                pollingMs);

        _cooldownWindow =
            TimeSpan.FromSeconds(
                cooldownSeconds);

        _maxDecisionAge =
            TimeSpan.FromSeconds(
                maxDecisionAgeSeconds);

        _safeIdleArmWindow =
            TimeSpan.FromSeconds(
                safeIdleArmSeconds);

        _unknownStabilizationWindow =
            TimeSpan.FromSeconds(
                unknownStabilizationSeconds);

        _hardwareArmed =
            false;

        _hardwareAttemptedTrackId =
            null;

        ResetSafeIdleCandidate();
        ResetTrackLifecycle();
    }


    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "[Poller] Iniciado. " +
            "Intervalo={Interval}ms | " +
            "Cooldown={Cooldown}s | " +
            "MaxDecisionAge={MaxDecisionAge}s | " +
            "SafeIdleArm={SafeIdleArm}s | " +
            "UnknownStabilization={UnknownStabilization}s | " +
            "DoorControlEnabled={DoorEnabled}",
            _pollingInterval.TotalMilliseconds,
            _cooldownWindow.TotalSeconds,
            _maxDecisionAge.TotalSeconds,
            _safeIdleArmWindow.TotalSeconds,
            _unknownStabilizationWindow.TotalSeconds,
            _lockController.Enabled);

        _logger.LogInformation(
            "[Poller] Control físico inicia DESARMADO. " +
            "Debe observarse no_face continuo antes de una apertura.");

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
             * FastAPI ausente/no disponible jamás debe
             * interpretarse como cámara vacía.
             */
            ResetSafeIdleCandidate();
            ResetUnknownCandidate();

            return;
        }


        // ========================================================
        // 1. CONSISTENCIA DE TRACK
        // ========================================================

        if (access.TrackId !=
            recognition.TrackId)
        {
            _logger.LogDebug(
                "[Poller] Track inconsistente. " +
                "AccessTrack={AccessTrack} | " +
                "RecognitionTrack={RecognitionTrack}",
                access.TrackId,
                recognition.TrackId);

            ResetSafeIdleCandidate();
            ResetUnknownCandidate();

            return;
        }


        // ========================================================
        // 2. TIMESTAMPS VÁLIDOS
        // ========================================================

        if (!IsValidUnixTimestamp(
                access.Timestamp)
            ||
            !IsValidUnixTimestamp(
                recognition.Timestamp))
        {
            _logger.LogWarning(
                "[Poller] Timestamp biométrico inválido. " +
                "AccessTimestamp={AccessTimestamp} | " +
                "RecognitionTimestamp={RecognitionTimestamp} | " +
                "Track={TrackId}",
                access.Timestamp,
                recognition.Timestamp,
                access.TrackId);

            ResetSafeIdleCandidate();
            ResetUnknownCandidate();

            return;
        }


        // ========================================================
        // 3. COHERENCIA TEMPORAL ENTRE ACCESS Y RECOGNITION
        // ========================================================

        var timestampDelta =
            Math.Abs(
                access.Timestamp -
                recognition.Timestamp);

        if (timestampDelta >
            _maxDecisionAge.TotalSeconds)
        {
            _logger.LogDebug(
                "[Poller] Access/Recognition temporalmente " +
                "inconsistentes. Delta={Delta:F3}s | " +
                "Track={TrackId}",
                timestampDelta,
                access.TrackId);

            ResetSafeIdleCandidate();
            ResetUnknownCandidate();

            return;
        }


        // ========================================================
        // 4. FRESCURA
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

        if (accessAgeSeconds < -1.0 ||
            recognitionAgeSeconds < -1.0)
        {
            _logger.LogWarning(
                "[Poller] Timestamp biométrico en el futuro. " +
                "AccessAge={AccessAge:F3}s | " +
                "RecognitionAge={RecognitionAge:F3}s | " +
                "Track={TrackId}",
                accessAgeSeconds,
                recognitionAgeSeconds,
                access.TrackId);

            ResetSafeIdleCandidate();
            ResetUnknownCandidate();

            return;
        }

        if (accessAgeSeconds >
                _maxDecisionAge.TotalSeconds
            ||
            recognitionAgeSeconds >
                _maxDecisionAge.TotalSeconds)
        {
            /*
             * Un estado antiguo no prueba presencia ni ausencia.
             */
            _logger.LogDebug(
                "[Poller] Estado biométrico antiguo ignorado. " +
                "AccessAge={AccessAge:F3}s | " +
                "RecognitionAge={RecognitionAge:F3}s | " +
                "Track={TrackId}",
                accessAgeSeconds,
                recognitionAgeSeconds,
                access.TrackId);

            ResetSafeIdleCandidate();
            ResetUnknownCandidate();

            return;
        }


        // ========================================================
        // 5. NO FACE / REPOSO SEGURO
        // ========================================================

        if (access.TrackId <= 0)
        {
            /*
             * Un nuevo rostro futuro debe poder generar
             * eventos desde cero.
             */
            ResetEventState();
            ResetTrackLifecycle();

            /*
             * Si ya está armado, no necesitamos iniciar
             * continuamente nuevos temporizadores de no_face.
             */
            if (_hardwareArmed)
            {
                ResetSafeIdleCandidate();

                return;
            }

            /*
             * Ahora NO armamos con una sola muestra track=0.
             *
             * Python debe publicar continuamente:
             *
             * track_id = 0
             * reason = no_face
             * identity_state = idle
             * is_live = false
             *
             * durante SafeIdleArmSeconds.
             */
            TryConfirmExplicitNoFaceIdle(
                access,
                recognition);

            return;
        }


        // ========================================================
        // 6. EXISTE UN TRACK POSITIVO
        // ========================================================

        /*
         * Cualquier track > 0 cancela inmediatamente un
         * temporizador de ausencia.
         */
        ResetSafeIdleCandidate();

        EnsureTrackLifecycle(
            access.TrackId);

        UpdateTrackRecognitionProgress(
            access,
            recognition);


        // ========================================================
        // 7. UNKNOWN CON ESTABILIZACIÓN
        // ========================================================

        BiometricEventDto? eventDto;

        if (IsRawUnknownState(
                access,
                recognition))
        {
            eventDto =
                TryCreateStabilizedUnknownEvent(
                    access,
                    recognition);

            /*
             * Mientras no complete la ventana de estabilización,
             * NO persistimos nada.
             */
            if (eventDto is null)
            {
                return;
            }
        }
        else
        {
            /*
             * Si el track dejó de estar unknown/lost,
             * la ventana debe comenzar desde cero si vuelve
             * posteriormente a unknown.
             *
             * Ejemplo:
             *
             * unknown -> candidate
             *
             * cancela el unknown pendiente.
             */
            ResetUnknownCandidate();

            eventDto =
                DetectDefinitiveEvent(
                    access,
                    recognition);

            if (eventDto is null)
            {
                return;
            }
        }


        // ========================================================
        // 8. DEDUPLICACIÓN DE EVENTOS
        // ========================================================

        var eventSignature =
            BuildEventSignature(
                eventDto,
                access.TrackId);

        if (string.Equals(
            eventSignature,
            _lastEventSignature,
            StringComparison.Ordinal))
        {
            return;
        }

        _lastEventSignature =
            eventSignature;


        // ========================================================
        // 9. AUDITORÍA
        // ========================================================

        await using var scope =
            _serviceProvider
                .CreateAsyncScope();

        var audit =
            scope.ServiceProvider
                .GetRequiredService<
                    AccessAuditService>();

        var auditResult =
            await audit
                .ProcessEventWithResultAsync(
                    eventDto,
                    ct);

        if (!auditResult.Persisted)
        {
            _logger.LogDebug(
                "[Poller] Evento ignorado por auditoría/cooldown | " +
                "EventType={EventType} | " +
                "Identity={Identity} | " +
                "Track={TrackId}",
                eventDto.EventType,
                eventDto.Identity ?? "N/A",
                access.TrackId);

            return;
        }

        _logger.LogInformation(
            "[Poller] Evento {EventType} persistido | " +
            "RegistroId={RegistroId} | " +
            "Identity={Identity} | " +
            "UsuarioModeloIAId={UsuarioModeloIAId} | " +
            "Track={TrackId}",
            eventDto.EventType,
            auditResult.RegistroAccesoId,
            eventDto.Identity ?? "N/A",
            auditResult.UsuarioModeloIAId,
            access.TrackId);


        // ========================================================
        // 10. ELEGIBILIDAD PARA APERTURA FÍSICA
        // ========================================================

        if (!IsPhysicalUnlockEligible(
                eventDto,
                auditResult))
        {
            return;
        }


        // ========================================================
        // 11. HARDWARE ARMADO
        // ========================================================

        if (!_hardwareArmed)
        {
            _logger.LogWarning(
                "[Door] Access granted para {Identity}, " +
                "pero hardware está DESARMADO. " +
                "Debe observarse no_face continuo antes " +
                "de otra apertura.",
                eventDto.Identity);

            return;
        }


        // ========================================================
        // 12. ANTI-REPETICIÓN POR TRACK
        // ========================================================

        if (_hardwareAttemptedTrackId ==
            access.TrackId)
        {
            _logger.LogWarning(
                "[Door] Track {TrackId} ya intentó " +
                "accionar la cerradura. No se repetirá.",
                access.TrackId);

            return;
        }


        // ========================================================
        // 13. CONTROL FÍSICO HABILITADO
        // ========================================================

        if (!_lockController.Enabled)
        {
            _logger.LogWarning(
                "[Door] Evento válido RegistroId={RegistroId}, " +
                "pero DoorControl está DESHABILITADO.",
                auditResult.RegistroAccesoId);

            return;
        }


        // ========================================================
        // 14. DESARMAR ANTES DEL OPEN
        // ========================================================

        /*
         * Fail-closed.
         *
         * Una vez llegado aquí, una segunda apertura requerirá
         * nuevamente SafeIdleArmSeconds de no_face.
         */
        _hardwareAttemptedTrackId =
            access.TrackId;

        _hardwareArmed =
            false;

        ResetSafeIdleCandidate();

        var registroId =
            auditResult
                .RegistroAccesoId!
                .Value;

        _logger.LogInformation(
            "[Door] AUTORIZACIÓN FÍSICA | " +
            "RegistroId={RegistroId} | " +
            "Identity={Identity} | " +
            "UsuarioModeloIAId={UsuarioModeloIAId} | " +
            "Track={TrackId}",
            registroId,
            eventDto.Identity,
            auditResult.UsuarioModeloIAId,
            access.TrackId);

        _logger.LogInformation(
            "[Door] Control físico DESARMADO antes del OPEN. " +
            "Requerirá {Seconds:F1}s continuos de no_face " +
            "para rearmarse.",
            _safeIdleArmWindow.TotalSeconds);


        // ========================================================
        // 15. ESP32
        // ========================================================

        var opened =
            await _lockController
                .OpenAsync(
                    registroId,
                    ct);

        if (opened)
        {
            _logger.LogInformation(
                "[Door] APERTURA CONFIRMADA POR ESP32 | " +
                "RegistroId={RegistroId} | " +
                "Identity={Identity}",
                registroId,
                eventDto.Identity);

            return;
        }

        /*
         * Ante fallo serial NO rearmamos automáticamente.
         */
        _logger.LogError(
            "[Door] FALLO DE ACTUACIÓN | " +
            "RegistroId={RegistroId} | " +
            "Identity={Identity}. " +
            "No se recibió confirmación válida del ESP32. " +
            "El hardware permanece DESARMADO.",
            registroId,
            eventDto.Identity);
    }


    // ============================================================
    // EXPLICIT NO_FACE / SAFE ARMING
    // ============================================================

    private bool TryConfirmExplicitNoFaceIdle(
        AccessDecisionDto access,
        RecognitionResultDto recognition)
    {
        if (!IsExplicitNoFaceState(
                access,
                recognition))
        {
            ResetSafeIdleCandidate();

            return false;
        }

        var nowUtc =
            DateTime.UtcNow;

        if (_safeIdleCandidateTrackId !=
                access.TrackId
            ||
            !_safeIdleCandidateSinceUtc.HasValue)
        {
            _safeIdleCandidateTrackId =
                access.TrackId;

            _safeIdleCandidateSinceUtc =
                nowUtc;

            _logger.LogInformation(
                "[Poller] Reposo no_face detectado. " +
                "Esperando {Seconds:F1}s continuos para ARMAR | " +
                "Track={TrackId}",
                _safeIdleArmWindow.TotalSeconds,
                access.TrackId);

            return false;
        }

        var elapsed =
            nowUtc -
            _safeIdleCandidateSinceUtc.Value;

        if (elapsed <
            _safeIdleArmWindow)
        {
            return false;
        }

        ConfirmSafeIdle(
            $"no_face estable durante " +
            $"{elapsed.TotalSeconds:F1}s",
            access.TrackId);

        return true;
    }


    private static bool IsExplicitNoFaceState(
        AccessDecisionDto access,
        RecognitionResultDto recognition)
    {
        var accessReason =
            access.Reason?
                .Trim()
                .ToLowerInvariant();

        var identityState =
            recognition.IdentityState?
                .Trim()
                .ToLowerInvariant();

        return
            access.TrackId <= 0
            &&
            recognition.TrackId <= 0
            &&
            !access.Granted
            &&
            string.IsNullOrWhiteSpace(
                access.Identity)
            &&
            string.IsNullOrWhiteSpace(
                recognition.Identity)
            &&
            string.IsNullOrWhiteSpace(
                recognition.CandidateIdentity)
            &&
            !recognition.IsLive
            &&
            accessReason == "no_face"
            &&
            identityState == "idle"
            &&
            IsNearZero(
                access.Confidence)
            &&
            IsNearZero(
                recognition.Confidence);
    }


    private void ConfirmSafeIdle(
        string evidence,
        int trackId)
    {
        _hardwareAttemptedTrackId =
            null;

        ResetSafeIdleCandidate();

        if (!_hardwareArmed)
        {
            _hardwareArmed =
                true;

            _logger.LogInformation(
                "[Poller] Control físico ARMADO. " +
                "Evidencia de reposo: {Evidence} | " +
                "Track={TrackId}",
                evidence,
                trackId);

            return;
        }

        _logger.LogDebug(
            "[Poller] Reposo confirmado con hardware " +
            "ya armado | Evidence={Evidence} | Track={TrackId}",
            evidence,
            trackId);
    }


    private void ResetSafeIdleCandidate()
    {
        _safeIdleCandidateSinceUtc =
            null;

        _safeIdleCandidateTrackId =
            null;
    }


    // ============================================================
    // TRACK LIFECYCLE
    // ============================================================

    private void EnsureTrackLifecycle(
        int trackId)
    {
        if (_activeTrackId ==
            trackId)
        {
            return;
        }

        _activeTrackId =
            trackId;

        _unknownCandidateSinceUtc =
            null;

        _unknownEmittedForTrack =
            false;

        _identityResolvedForTrack =
            false;

        /*
         * Cada TrackId representa una nueva sesión biométrica.
         */
        ResetEventState();

        _logger.LogDebug(
            "[Poller] Nuevo ciclo de track | Track={TrackId}",
            trackId);
    }


    private void ResetTrackLifecycle()
    {
        _activeTrackId =
            null;

        _unknownCandidateSinceUtc =
            null;

        _unknownEmittedForTrack =
            false;

        _identityResolvedForTrack =
            false;
    }


    private void UpdateTrackRecognitionProgress(
        AccessDecisionDto access,
        RecognitionResultDto recognition)
    {
        var identityState =
            recognition.IdentityState?
                .Trim()
                .ToLowerInvariant();

        /*
         * Si ya apareció una identidad real, este track no debe
         * convertirse posteriormente en unknown_user.
         */
        if (!string.IsNullOrWhiteSpace(
                access.Identity)
            ||
            !string.IsNullOrWhiteSpace(
                recognition.Identity))
        {
            _identityResolvedForTrack =
                true;

            ResetUnknownCandidate();

            return;
        }

        /*
         * candidate significa que el reconocedor sigue
         * trabajando. Cancelamos el temporizador unknown,
         * pero todavía no lo consideramos identidad resuelta.
         */
        if (identityState ==
                "candidate"
            ||
            !string.IsNullOrWhiteSpace(
                recognition.CandidateIdentity))
        {
            ResetUnknownCandidate();
        }
    }


    // ============================================================
    // UNKNOWN STABILIZATION
    // ============================================================

    private BiometricEventDto? TryCreateStabilizedUnknownEvent(
        AccessDecisionDto access,
        RecognitionResultDto recognition)
    {
        /*
         * Nunca degradar a unknown después de haber resuelto
         * una identidad durante el mismo track.
         */
        if (_identityResolvedForTrack)
        {
            ResetUnknownCandidate();

            return null;
        }

        /*
         * Máximo un unknown_user por TrackId.
         */
        if (_unknownEmittedForTrack)
        {
            return null;
        }

        var nowUtc =
            DateTime.UtcNow;

        if (!_unknownCandidateSinceUtc.HasValue)
        {
            _unknownCandidateSinceUtc =
                nowUtc;

            _logger.LogDebug(
                "[Poller] Unknown candidato | Track={TrackId}. " +
                "Esperando {Seconds:F1}s continuos antes " +
                "de persistir.",
                access.TrackId,
                _unknownStabilizationWindow.TotalSeconds);

            return null;
        }

        var elapsed =
            nowUtc -
            _unknownCandidateSinceUtc.Value;

        if (elapsed <
            _unknownStabilizationWindow)
        {
            return null;
        }

        _unknownEmittedForTrack =
            true;

        _unknownCandidateSinceUtc =
            null;

        _logger.LogInformation(
            "[Poller] Unknown confirmado después de " +
            "{Seconds:F1}s continuos | Track={TrackId}",
            elapsed.TotalSeconds,
            access.TrackId);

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


    private static bool IsRawUnknownState(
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

        return
            access.TrackId > 0
            &&
            recognition.TrackId > 0
            &&
            !access.Granted
            &&
            string.IsNullOrWhiteSpace(
                access.Identity)
            &&
            string.IsNullOrWhiteSpace(
                recognition.Identity)
            &&
            (
                identityState == "unknown"
                ||
                identityState == "lost"
            )
            &&
            accessReason == "unknown_user";
    }


    private void ResetUnknownCandidate()
    {
        _unknownCandidateSinceUtc =
            null;
    }


    // ============================================================
    // PHYSICAL UNLOCK ELIGIBILITY
    // ============================================================

    private static bool IsPhysicalUnlockEligible(
        BiometricEventDto eventDto,
        AccessAuditResult auditResult)
    {
        if (!string.Equals(
                eventDto.EventType,
                "access_granted",
                StringComparison.Ordinal))
        {
            return false;
        }

        if (!eventDto.Granted)
        {
            return false;
        }

        if (!eventDto.IsLive)
        {
            return false;
        }

        if (!string.Equals(
                eventDto.IdentityState?.Trim(),
                "locked",
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(
            eventDto.Identity))
        {
            return false;
        }

        if (!auditResult.IdentityResolved)
        {
            return false;
        }

        if (auditResult.RegistroAccesoId
            is null
            or <= 0)
        {
            return false;
        }

        if (auditResult.UsuarioModeloIAId
            is null
            or <= UnknownBiometricUserId)
        {
            return false;
        }

        return true;
    }


    // ============================================================
    // DEFINITIVE EVENTS
    // ============================================================

    private static BiometricEventDto? DetectDefinitiveEvent(
        AccessDecisionDto access,
        RecognitionResultDto recognition)
    {
        var identityState =
            recognition.IdentityState?
                .Trim()
                .ToLowerInvariant();


        // ========================================================
        // A. ACCESS GRANTED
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
        // B. SPOOF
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
        // C. ACCESS DENIED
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


        /*
         * unknown_user NO se genera aquí.
         *
         * Pasa obligatoriamente por
         * TryCreateStabilizedUnknownEvent().
         */
        return null;
    }


    // ============================================================
    // EVENT SIGNATURE
    // ============================================================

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


    private void ResetEventState()
    {
        _lastEventSignature =
            null;
    }


    // ============================================================
    // HELPERS
    // ============================================================

    private static bool IsNearZero(
        double value)
    {
        if (double.IsNaN(value) ||
            double.IsInfinity(value))
        {
            return false;
        }

        return Math.Abs(value) <=
            0.01;
    }


    private static bool IsValidUnixTimestamp(
        double timestamp)
    {
        return !double.IsNaN(timestamp)
            &&
            !double.IsInfinity(timestamp)
            &&
            timestamp > 0.0;
    }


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
