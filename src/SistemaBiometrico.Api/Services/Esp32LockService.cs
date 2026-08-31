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

    public int OpenDurationMs { get; }

    public Esp32LockService(
        ILogger<Esp32LockService> logger,
        IConfiguration configuration)
    {
        _logger = logger;

        Enabled =
            configuration.GetValue<bool>(
                "DoorControl:Enabled",
                false);

        Device =
            configuration[
                "DoorControl:Device"]
            ?? DefaultDevice;

        var openDurationMs =
            configuration.GetValue<int>(
                "DoorControl:OpenDurationMs",
                3000);

        OpenDurationMs =
            Math.Clamp(
                openDurationMs,
                500,
                5000);

        var baudRate =
            configuration.GetValue<int>(
                "DoorControl:BaudRate",
                115200);

        _baudRate =
            baudRate is >= 9600 and <= 921600
                ? baudRate
                : 115200;

        var commandTimeoutMs =
            configuration.GetValue<int>(
                "DoorControl:CommandTimeoutMs",
                2000);

        _commandTimeoutMs =
            Math.Clamp(
                commandTimeoutMs,
                500,
                5000);

        _logger.LogInformation(
            "[ESP32] Configurado | Enabled={Enabled} | " +
            "Device={Device} | Baud={Baud} | " +
            "OpenDuration={OpenDuration}ms",
            Enabled,
            Device,
            _baudRate,
            OpenDurationMs);
    }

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

        await _serialLock.WaitAsync(ct);

        try
        {
            /*
             * Máximo dos intentos.
             *
             * El firmware del ESP32 hace el comando idempotente:
             *
             * ACK DUPLICATE <eventId>
             *
             * Por tanto, si el primer OPEN llegó pero se perdió
             * su ACK, un segundo intento no vuelve a abrir.
             */
            for (var attempt = 1;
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

    private async Task<bool> TryOpenOnceAsync(
        long accessEventId,
        CancellationToken ct)
    {
        if (!File.Exists(Device))
        {
            _logger.LogError(
                "[ESP32] Dispositivo serial no encontrado: {Device}",
                Device);

            return false;
        }

        await ConfigureSerialPortAsync(ct);

        await using var stream =
            new FileStream(
                Device,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.ReadWrite,
                bufferSize: 1024,
                options:
                    FileOptions.Asynchronous);

        var command =
            $"OPEN {accessEventId} {OpenDurationMs}\r\n";

        var bytes =
            Encoding.ASCII.GetBytes(
                command);

        _logger.LogInformation(
            "[ESP32] >> OPEN {EventId} {Duration}ms",
            accessEventId,
            OpenDurationMs);

        await stream.WriteAsync(
            bytes,
            ct);

        await stream.FlushAsync(ct);

        return await ReadResponseAsync(
            stream,
            accessEventId,
            ct);
    }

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

                if (c == '\r')
                {
                    continue;
                }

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

                var expectedOpenPrefix =
                    $"ACK OPEN {accessEventId} ";

                if (response.StartsWith(
                    expectedOpenPrefix,
                    StringComparison.Ordinal))
                {
                    return true;
                }

                var expectedDuplicate =
                    $"ACK DUPLICATE {accessEventId}";

                if (string.Equals(
                    response,
                    expectedDuplicate,
                    StringComparison.Ordinal))
                {
                    /*
                     * Éxito idempotente.
                     *
                     * Significa que el ESP32 recibió este evento
                     * en un intento anterior.
                     */
                    return true;
                }

                if (response.StartsWith(
                    "ERR ",
                    StringComparison.Ordinal))
                {
                    _logger.LogError(
                        "[ESP32] Firmware rechazó el comando: {Response}",
                        response);

                    return false;
                }

                /*
                 * Otros mensajes como:
                 *
                 * READY
                 * STATUS
                 * EVENT AUTO_CLOSE
                 *
                 * se ignoran hasta encontrar el ACK correspondiente
                 * al evento solicitado.
                 */
            }
        }
        catch (OperationCanceledException)
            when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(
                "[ESP32] Timeout esperando ACK del evento {EventId}.",
                accessEventId);

            return false;
        }
    }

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
        startInfo.ArgumentList.Add(Device);

        startInfo.ArgumentList.Add(
            _baudRate.ToString());

        startInfo.ArgumentList.Add("cs8");
        startInfo.ArgumentList.Add("-cstopb");
        startInfo.ArgumentList.Add("-parenb");
        startInfo.ArgumentList.Add("-ixon");
        startInfo.ArgumentList.Add("-ixoff");
        startInfo.ArgumentList.Add("-crtscts");
        startInfo.ArgumentList.Add("raw");
        startInfo.ArgumentList.Add("-echo");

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
