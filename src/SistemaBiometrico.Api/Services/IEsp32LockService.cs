namespace SistemaBiometrico.Api.Services;

public interface IEsp32LockService
{
    bool Enabled { get; }

    string Device { get; }

    Task<bool> OpenAsync(
        long accessEventId,
        CancellationToken ct = default);
}
