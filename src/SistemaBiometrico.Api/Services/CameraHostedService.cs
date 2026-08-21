using System.Diagnostics;

namespace SistemaBiometrico.Api.Services;

public class CameraHostedService : IHostedService, IDisposable
{
    private Process? _process;
    private readonly ILogger<CameraHostedService> _logger;

    public CameraHostedService(ILogger<CameraHostedService> logger)
    {
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "camera_stream.sh");

        //---Si no existe junto al binario, usamos la ruta fija de la Jetson---
        if (!File.Exists(scriptPath))
            scriptPath = "/opt/teleaccess/camera_stream.sh";

        if (!File.Exists(scriptPath))
        {
            _logger.LogWarning("Script de cámara no encontrado en {Path}. La cámara no estará disponible.", scriptPath);
            return Task.CompletedTask;
        }

        _process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "/bin/bash",
                Arguments = scriptPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            },
            EnableRaisingEvents = true
        };

        _process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
                _logger.LogDebug("[GStreamer] {Message}", e.Data);
        };

        _process.Exited += (_, _) =>
        {
            _logger.LogWarning("El proceso de cámara terminó inesperadamente.");
        };

        _process.Start();
        _process.BeginErrorReadLine();

        _logger.LogInformation("Servicio de cámara iniciado. Frames en /dev/shm/teleaccess_frame.jpg");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (_process != null && !_process.HasExited)
        {
            try
            {
                _process.Kill(true);
                _process.WaitForExit(2000);
            }
            catch { /* Silenciar */ }
            _process.Dispose();
        }
    }
}