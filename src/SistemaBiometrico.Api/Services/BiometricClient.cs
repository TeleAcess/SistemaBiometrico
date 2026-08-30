using System.Net;
using System.Net.Http.Json;
using SistemaBiometrico.Api.DTOs;

namespace SistemaBiometrico.Api.Services;

public sealed class BiometricClient
{
    private readonly HttpClient _http;
    private readonly ILogger<BiometricClient> _logger;

    public BiometricClient(
        HttpClient http,
        ILogger<BiometricClient> logger)
    {
        _http = http;
        _logger = logger;
    }


    // ============================================================
    // HEALTH
    // ============================================================

    public async Task<BiometricHealthDto?> GetHealthAsync(
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync(
                "/health",
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess("/health", response.StatusCode);
                return null;
            }

            return await response.Content
                .ReadFromJsonAsync<BiometricHealthDto>(
                    cancellationToken: ct);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(
                "[Biometric] Timeout consultando /health.");

            return null;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                "[Biometric] FastAPI no disponible en /health: {Message}",
                ex.Message);

            return null;
        }
    }


    // ============================================================
    // STATUS
    // ============================================================

    public async Task<BiometricStatusDto?> GetStatusAsync(
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync(
                "/status",
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess("/status", response.StatusCode);
                return null;
            }

            return await response.Content
                .ReadFromJsonAsync<BiometricStatusDto>(
                    cancellationToken: ct);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] /status: {Message}",
                ex.Message);

            return null;
        }
    }


    // ============================================================
    // FRAMES
    // ============================================================

    public async Task<byte[]?> GetFrameAsync(
        CancellationToken ct = default)
    {
        return await GetImageAsync(
            "/frame",
            ct);
    }


    public async Task<byte[]?> GetAnnotatedFrameAsync(
        CancellationToken ct = default)
    {
        return await GetImageAsync(
            "/frame/annotated",
            ct);
    }


    private async Task<byte[]?> GetImageAsync(
        string path,
        CancellationToken ct)
    {
        try
        {
            using var response = await _http.GetAsync(
                path,
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess(
                    path,
                    response.StatusCode);

                return null;
            }

            return await response.Content
                .ReadAsByteArrayAsync(ct);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] {Path}: {Message}",
                path,
                ex.Message);

            return null;
        }
    }


    // ============================================================
    // RECOGNITION
    // ============================================================

    public async Task<RecognitionResultDto?> GetCurrentRecognitionAsync(
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync(
                "/recognition/current",
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess(
                    "/recognition/current",
                    response.StatusCode);

                return null;
            }

            var envelope = await response.Content
                .ReadFromJsonAsync<RecognitionEnvelopeDto>(
                    cancellationToken: ct);

            if (envelope is null ||
                !envelope.Available)
            {
                return null;
            }

            return envelope.Recognition;
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] /recognition/current: {Message}",
                ex.Message);

            return null;
        }
    }


    // ============================================================
    // ACCESS
    // ============================================================

    public async Task<AccessDecisionDto?> GetCurrentAccessAsync(
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync(
                "/access/current",
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess(
                    "/access/current",
                    response.StatusCode);

                return null;
            }

            var envelope = await response.Content
                .ReadFromJsonAsync<AccessEnvelopeDto>(
                    cancellationToken: ct);

            if (envelope is null ||
                !envelope.Available)
            {
                return null;
            }

            return envelope.Access;
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] /access/current: {Message}",
                ex.Message);

            return null;
        }
    }


    // ============================================================
    // USERS
    // ============================================================

    public async Task<IReadOnlyList<BiometricUserDto>?> GetUsersAsync(
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync(
                "/users",
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess(
                    "/users",
                    response.StatusCode);

                return null;
            }

            var envelope = await response.Content
                .ReadFromJsonAsync<BiometricUsersEnvelopeDto>(
                    cancellationToken: ct);

            return envelope?.Users;
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] /users: {Message}",
                ex.Message);

            return null;
        }
    }


    public async Task<BiometricUserDto?> GetUserAsync(
        string userKey,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userKey))
            return null;

        try
        {
            var encodedKey = Uri.EscapeDataString(
                userKey.Trim());

            using var response = await _http.GetAsync(
                $"/users/{encodedKey}",
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess(
                    $"/users/{encodedKey}",
                    response.StatusCode);

                return null;
            }

            return await response.Content
                .ReadFromJsonAsync<BiometricUserDto>(
                    cancellationToken: ct);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] GET usuario {UserKey}: {Message}",
                userKey,
                ex.Message);

            return null;
        }
    }


    public Task<bool> EnableUserAsync(
        string userKey,
        CancellationToken ct = default)
    {
        return PostWithoutBodyAsync(
            $"/users/{Uri.EscapeDataString(userKey)}/enable",
            ct);
    }


    public Task<bool> DisableUserAsync(
        string userKey,
        CancellationToken ct = default)
    {
        return PostWithoutBodyAsync(
            $"/users/{Uri.EscapeDataString(userKey)}/disable",
            ct);
    }


    public async Task<bool> DeleteUserAsync(
        string userKey,
        CancellationToken ct = default)
    {
        try
        {
            var encodedKey = Uri.EscapeDataString(
                userKey);

            using var response = await _http.DeleteAsync(
                $"/users/{encodedKey}",
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess(
                    $"/users/{encodedKey}",
                    response.StatusCode);

                return false;
            }

            return true;
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] DELETE usuario {UserKey}: {Message}",
                userKey,
                ex.Message);

            return false;
        }
    }


    public Task<bool> ReloadUsersAsync(
        CancellationToken ct = default)
    {
        return PostWithoutBodyAsync(
            "/users/reload",
            ct);
    }


    // ============================================================
    // ENROLLMENT
    // ============================================================

    public async Task<EnrollmentStatusDto?> StartEnrollmentAsync(
        EnrollmentStartRequestDto request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.UserKey))
            throw new ArgumentException(
                "UserKey es obligatorio.",
                nameof(request));

        try
        {
            using var response = await _http.PostAsJsonAsync(
                "/enrollment/start",
                request,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess(
                    "/enrollment/start",
                    response.StatusCode);

                return null;
            }

            return await response.Content
                .ReadFromJsonAsync<EnrollmentStatusDto>(
                    cancellationToken: ct);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] /enrollment/start: {Message}",
                ex.Message);

            return null;
        }
    }


    public async Task<EnrollmentStatusDto?> GetEnrollmentStatusAsync(
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync(
                "/enrollment/status",
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess(
                    "/enrollment/status",
                    response.StatusCode);

                return null;
            }

            return await response.Content
                .ReadFromJsonAsync<EnrollmentStatusDto>(
                    cancellationToken: ct);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] /enrollment/status: {Message}",
                ex.Message);

            return null;
        }
    }


    public Task<bool> CaptureEnrollmentAsync(
        CancellationToken ct = default)
    {
        return PostWithoutBodyAsync(
            "/enrollment/capture",
            ct);
    }


    public Task<bool> NextEnrollmentAsync(
        CancellationToken ct = default)
    {
        return PostWithoutBodyAsync(
            "/enrollment/next",
            ct);
    }


    public Task<bool> PreviousEnrollmentAsync(
        CancellationToken ct = default)
    {
        return PostWithoutBodyAsync(
            "/enrollment/previous",
            ct);
    }


    public async Task<EnrollmentStatusDto?> FinishEnrollmentAsync(
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.PostAsync(
                "/enrollment/finish",
                null,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess(
                    "/enrollment/finish",
                    response.StatusCode);

                return null;
            }

            return await response.Content
                .ReadFromJsonAsync<EnrollmentStatusDto>(
                    cancellationToken: ct);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] /enrollment/finish: {Message}",
                ex.Message);

            return null;
        }
    }


    public Task<bool> CancelEnrollmentAsync(
        CancellationToken ct = default)
    {
        return PostWithoutBodyAsync(
            "/enrollment/cancel",
            ct);
    }


    // ============================================================
    // COMMON POST
    // ============================================================

    private async Task<bool> PostWithoutBodyAsync(
        string path,
        CancellationToken ct)
    {
        try
        {
            using var response = await _http.PostAsync(
                path,
                null,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                LogNonSuccess(
                    path,
                    response.StatusCode);

                return false;
            }

            return true;
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(
                "[Biometric] POST {Path}: {Message}",
                path,
                ex.Message);

            return false;
        }
    }


    private void LogNonSuccess(
        string path,
        HttpStatusCode statusCode)
    {
        _logger.LogWarning(
            "[Biometric] {Path} respondió HTTP {StatusCode}.",
            path,
            (int)statusCode);
    }
}