namespace SistemaBiometrico.Api.Services;

public interface IEsp32LockService
{
    bool Enabled { get; }

    string Device { get; }

    int OpenDurationMs { get; }

    Task<bool> OpenAsync(
        long accessEventId,
        CancellationToken ct = default);
}
