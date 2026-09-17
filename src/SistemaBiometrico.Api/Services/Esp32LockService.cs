using System.Diagnostics;
using System.Text;

namespace SistemaBiometrico.Api.Services;

public sealed class Esp32LockService : IEsp32LockService
{
    private const string DefaultDevice =
        "/dev/serial/by-id/" +
        "usb-Silicon_Labs_CP2102_USB_to_UART_" +
        "Bridge_Controller_0001-if00-port0";

    private readonly ILogger<Esp32LockService> _logger;

    private readonly SemaphoreSlim _serialLock =
        new(1, 1);

    private readonly int _baudRate;

    private readonly int _commandTimeoutMs;


    public bool Enabled { get; }

    public string Device { get; }


    public Esp32LockService(
        ILogger<Esp32LockService> logger,
        IConfiguration configuration)
    {
        _logger = logger;


        // ====================================================
        // CONTROL FÍSICO HABILITADO / DESHABILITADO
        // ====================================================

        Enabled =
            configuration.GetValue<bool>(
                "DoorControl:Enabled",
                false);


        // ====================================================
        // PUERTO SERIAL DEL ESP32
        // ====================================================

        Device =
            configuration[
                "DoorControl:Device"]
            ?? DefaultDevice;


        // ====================================================
        // BAUDRATE
        // ====================================================

        var baudRate =
            configuration.GetValue<int>(
                "DoorControl:BaudRate",
                115200);

        _baudRate =
            baudRate is >= 9600 and <= 921600
                ? baudRate
                : 115200;


        // ====================================================
        // TIMEOUT DE COMUNICACIÓN
        //
        // IMPORTANTE:
        // Este valor NO controla el tiempo de apertura.
        //
        // Solo indica cuánto tiempo espera .NET
        // una respuesta del ESP32.
        // ====================================================

        var commandTimeoutMs =
            configuration.GetValue<int>(
                "DoorControl:CommandTimeoutMs",
                2000);

        _commandTimeoutMs =
            Math.Clamp(
                commandTimeoutMs,
                500,
                5000);


        // ====================================================
        // LOG DE CONFIGURACIÓN
        // ====================================================

        _logger.LogInformation(
            "[ESP32] Configurado | Enabled={Enabled} | " +
            "Device={Device} | Baud={Baud} | " +
            "CommandTimeout={CommandTimeout}ms",
            Enabled,
            Device,
            _baudRate,
            _commandTimeoutMs);
    }


    // ========================================================
    // OPEN
    //
    // La Jetson únicamente envía:
    //
    // OPEN <accessEventId>
    //
    // Ejemplo:
    //
    // OPEN 418
    //
    // La Jetson NO envía tiempo.
    //
    // El ESP32 genera el pulso hacia PUSH(-).
    // La TECLAM controla el tiempo real de apertura.
    // ========================================================

    public async Task<bool> OpenAsync(
        long accessEventId,
        CancellationToken ct = default)
    {
        if (!Enabled)
        {
            _logger.LogWarning(
                "[ESP32] Control físico deshabilitado. " +
                "Evento {EventId} NO accionará la cerradura.",
                accessEventId);

            return false;
        }


        if (accessEventId <= 0)
        {
            _logger.LogError(
                "[ESP32] EventId inválido: {EventId}.",
                accessEventId);

            return false;
        }


        // ====================================================
        // SOLO UNA OPERACIÓN SERIAL A LA VEZ
        // ====================================================

        await _serialLock.WaitAsync(ct);

        try
        {
            /*
             * Máximo dos intentos.
             *
             * El firmware utiliza el EventId para hacer
             * la operación idempotente.
             *
             * Si el ESP32 recibió el OPEN pero su ACK se perdió,
             * el segundo intento responderá:
             *
             * ACK DUPLICATE <eventId>
             *
             * y NO volverá a generar otro pulso.
             */

            for (
                var attempt = 1;
                attempt <= 2;
                attempt++)
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    var success =
                        await TryOpenOnceAsync(
                            accessEventId,
                            ct);

                    if (success)
                    {
                        return true;
                    }
                }
                catch (OperationCanceledException)
                    when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "[ESP32] Falló intento {Attempt}/2 " +
                        "para evento {EventId}.",
                        attempt,
                        accessEventId);
                }


                if (attempt < 2)
                {
                    await Task.Delay(
                        250,
                        ct);
                }
            }


            _logger.LogError(
                "[ESP32] No fue posible confirmar la apertura " +
                "para evento {EventId}.",
                accessEventId);

            return false;
        }
        finally
        {
            _serialLock.Release();
        }
    }


    // ========================================================
    // UN INTENTO DE APERTURA
    // ========================================================

    private async Task<bool> TryOpenOnceAsync(
        long accessEventId,
        CancellationToken ct)
    {
        // ====================================================
        // COMPROBAR DISPOSITIVO
        // ====================================================

        if (!File.Exists(Device))
        {
            _logger.LogError(
                "[ESP32] Dispositivo serial no encontrado: {Device}",
                Device);

            return false;
        }


        // ====================================================
        // CONFIGURAR SERIAL
        // ====================================================

        await ConfigureSerialPortAsync(ct);


        // ====================================================
        // ABRIR PUERTO
        // ====================================================

        await using var stream =
            new FileStream(
                Device,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.ReadWrite,
                bufferSize: 1024,
                options:
                    FileOptions.Asynchronous);


        // ====================================================
        // COMANDO DEFINITIVO
        //
        // IMPORTANTE:
        //
        // NO se envía durationMs.
        //
        // Ejemplo:
        //
        // OPEN 418\n
        // ====================================================

        var command =
            $"OPEN {accessEventId}\n";

        var bytes =
            Encoding.ASCII.GetBytes(
                command);


        _logger.LogInformation(
            "[ESP32] >> OPEN {EventId}",
            accessEventId);


        // ====================================================
        // ENVIAR
        // ====================================================

        await stream.WriteAsync(
            bytes,
            ct);

        await stream.FlushAsync(ct);


        // ====================================================
        // ESPERAR ACK
        // ====================================================

        return await ReadResponseAsync(
            stream,
            accessEventId,
            ct);
    }


    // ========================================================
    // LEER RESPUESTA DEL ESP32
    // ========================================================

    private async Task<bool> ReadResponseAsync(
        FileStream stream,
        long accessEventId,
        CancellationToken ct)
    {
        using var timeoutCts =
            CancellationTokenSource
                .CreateLinkedTokenSource(ct);


        timeoutCts.CancelAfter(
            _commandTimeoutMs);


        var token =
            timeoutCts.Token;


        var buffer =
            new byte[1];


        var line =
            new StringBuilder(
                capacity: 128);


        try
        {
            while (true)
            {
                var read =
                    await stream.ReadAsync(
                        buffer.AsMemory(0, 1),
                        token);


                if (read <= 0)
                {
                    continue;
                }


                var c =
                    (char)buffer[0];


                // Ignorar CR
                if (c == '\r')
                {
                    continue;
                }


                // =================================================
                // CONSTRUIR LÍNEA
                // =================================================

                if (c != '\n')
                {
                    if (line.Length < 256)
                    {
                        line.Append(c);
                    }
                    else
                    {
                        line.Clear();
                    }

                    continue;
                }


                if (line.Length == 0)
                {
                    continue;
                }


                var response =
                    line
                        .ToString()
                        .Trim();


                line.Clear();


                if (response.Length == 0)
                {
                    continue;
                }


                _logger.LogInformation(
                    "[ESP32] << {Response}",
                    response);


                // =================================================
                // ACK OPEN
                //
                // Firmware actual:
                //
                // ACK OPEN 418 PULSE_MS=500
                //
                // También aceptamos:
                //
                // ACK OPEN 418
                //
                // para que el protocolo sea robusto.
                // =================================================

                var expectedOpen =
                    $"ACK OPEN {accessEventId}";


                if (
                    string.Equals(
                        response,
                        expectedOpen,
                        StringComparison.Ordinal)
                    ||
                    response.StartsWith(
                        expectedOpen + " ",
                        StringComparison.Ordinal))
                {
                    _logger.LogInformation(
                        "[ESP32] Apertura confirmada para " +
                        "evento {EventId}.",
                        accessEventId);

                    return true;
                }


                // =================================================
                // ACK DUPLICATE
                //
                // Si el primer OPEN llegó pero el ACK se perdió,
                // el segundo intento puede responder esto.
                //
                // Se considera éxito.
                // =================================================

                var expectedDuplicate =
                    $"ACK DUPLICATE {accessEventId}";


                if (
                    string.Equals(
                        response,
                        expectedDuplicate,
                        StringComparison.Ordinal))
                {
                    _logger.LogInformation(
                        "[ESP32] Evento {EventId} ya había sido " +
                        "procesado por el ESP32.",
                        accessEventId);

                    return true;
                }


                // =================================================
                // ERROR DEL FIRMWARE
                // =================================================

                if (
                    response.StartsWith(
                        "ERR ",
                        StringComparison.Ordinal))
                {
                    _logger.LogError(
                        "[ESP32] Firmware rechazó el comando: " +
                        "{Response}",
                        response);

                    return false;
                }


                /*
                 * Otros mensajes se ignoran mientras esperamos
                 * el ACK correspondiente:
                 *
                 * READY ...
                 * SAFE_STATE ...
                 * STATUS ...
                 * EVENT PUSH_RELEASED
                 * PONG ...
                 */
            }
        }
        catch (OperationCanceledException)
            when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(
                "[ESP32] Timeout esperando ACK del evento " +
                "{EventId}.",
                accessEventId);

            return false;
        }
    }


    // ========================================================
    // CONFIGURAR PUERTO SERIAL EN LINUX
    // ========================================================

    private async Task ConfigureSerialPortAsync(
        CancellationToken ct)
    {
        var startInfo =
            new ProcessStartInfo
            {
                FileName = "stty",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };


        startInfo.ArgumentList.Add("-F");

        startInfo.ArgumentList.Add(
            Device);


        startInfo.ArgumentList.Add(
            _baudRate.ToString());


        startInfo.ArgumentList.Add("cs8");

        startInfo.ArgumentList.Add(
            "-cstopb");

        startInfo.ArgumentList.Add(
            "-parenb");

        startInfo.ArgumentList.Add(
            "-ixon");

        startInfo.ArgumentList.Add(
            "-ixoff");

        startInfo.ArgumentList.Add(
            "-crtscts");

        startInfo.ArgumentList.Add(
            "raw");

        startInfo.ArgumentList.Add(
            "-echo");


        using var process =
            new Process
            {
                StartInfo = startInfo
            };


        if (!process.Start())
        {
            throw new InvalidOperationException(
                "No fue posible ejecutar stty.");
        }


        using var timeoutCts =
            CancellationTokenSource
                .CreateLinkedTokenSource(ct);


        timeoutCts.CancelAfter(
            TimeSpan.FromSeconds(3));


        try
        {
            await process.WaitForExitAsync(
                timeoutCts.Token);
        }
        catch (OperationCanceledException)
            when (!ct.IsCancellationRequested)
        {
            try
            {
                process.Kill(
                    entireProcessTree: true);
            }
            catch
            {
                /*
                 * El proceso puede haber terminado
                 * simultáneamente.
                 */
            }


            throw new TimeoutException(
                "Timeout configurando el puerto serial con stty.");
        }


        var stderr =
            await process.StandardError
                .ReadToEndAsync();


        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"stty terminó con código " +
                $"{process.ExitCode}: {stderr}");
        }
    }
}
