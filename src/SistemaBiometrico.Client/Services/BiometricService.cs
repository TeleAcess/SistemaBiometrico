using Application.Models;
using System.Net;
using System.Net.Http.Json;

namespace Application.Services;

public sealed class BiometricService
{
    private readonly HttpClient _http;

    public BiometricService(HttpClient http)
    {
        _http = http;
    }

    // ========================================================
    // HEALTH / STATUS
    // ========================================================

    public async Task<BiometricHealthDto?> GetHealthAsync(
        CancellationToken ct = default)
    {
        return await GetAsync<BiometricHealthDto>(
            "biometric/health",
            ct);
    }

    public async Task<BiometricStatusDto?> GetStatusAsync(
        CancellationToken ct = default)
    {
        return await GetAsync<BiometricStatusDto>(
            "biometric/status",
            ct);
    }

    public async Task<RecognitionApiResponseDto?> GetRecognitionAsync(
        CancellationToken ct = default)
    {
        return await GetAsync<RecognitionApiResponseDto>(
            "biometric/recognition",
            ct);
    }

    public async Task<AccessApiResponseDto?> GetAccessAsync(
        CancellationToken ct = default)
    {
        return await GetAsync<AccessApiResponseDto>(
            "biometric/access",
            ct);
    }

    // ========================================================
    // USERS
    // ========================================================

    public async Task<BiometricUsersResponseDto?> GetUsersAsync(
        CancellationToken ct = default)
    {
        return await GetAsync<BiometricUsersResponseDto>(
            "biometric/users",
            ct);
    }

    public async Task<BiometricUserDto?> GetUserAsync(
        string userKey,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userKey))
            return null;

        return await GetAsync<BiometricUserDto>(
            $"biometric/users/{Uri.EscapeDataString(userKey)}",
            ct);
    }

    public async Task<bool> EnableUserAsync(
        string userKey,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userKey))
            return false;

        return await PostWithoutBodyAsync(
            $"biometric/users/{Uri.EscapeDataString(userKey)}/enable",
            ct);
    }

    public async Task<bool> DisableUserAsync(
        string userKey,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userKey))
            return false;

        return await PostWithoutBodyAsync(
            $"biometric/users/{Uri.EscapeDataString(userKey)}/disable",
            ct);
    }

    public async Task<bool> DeleteUserAsync(
        string userKey,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userKey))
            return false;

        try
        {
            using var response = await _http.DeleteAsync(
                $"biometric/users/{Uri.EscapeDataString(userKey)}",
                ct);

            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> ReloadUsersAsync(
        CancellationToken ct = default)
    {
        return await PostWithoutBodyAsync(
            "biometric/users/reload",
            ct);
    }

    // ========================================================
    // ENROLLMENT
    // ========================================================

    public async Task<EnrollmentStartResponseDto?> StartEnrollmentAsync(
        EnrollmentStartRequestDto request,
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.PostAsJsonAsync(
                "biometric/enrollment/start",
                request,
                ct);

            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content
                .ReadFromJsonAsync<EnrollmentStartResponseDto>(
                    cancellationToken: ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    public async Task<EnrollmentStatusDto?> GetEnrollmentStatusAsync(
        CancellationToken ct = default)
    {
        return await GetAsync<EnrollmentStatusDto>(
            "biometric/enrollment/status",
            ct);
    }

    public async Task<bool> CaptureEnrollmentAsync(
        CancellationToken ct = default)
    {
        return await PostWithoutBodyAsync(
            "biometric/enrollment/capture",
            ct);
    }

    public async Task<bool> NextEnrollmentAsync(
        CancellationToken ct = default)
    {
        return await PostWithoutBodyAsync(
            "biometric/enrollment/next",
            ct);
    }

    public async Task<bool> PreviousEnrollmentAsync(
        CancellationToken ct = default)
    {
        return await PostWithoutBodyAsync(
            "biometric/enrollment/previous",
            ct);
    }

    public async Task<EnrollmentFinishResponseDto?> FinishEnrollmentAsync(
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.PostAsync(
                "biometric/enrollment/finish",
                null,
                ct);

            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content
                .ReadFromJsonAsync<EnrollmentFinishResponseDto>(
                    cancellationToken: ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> CancelEnrollmentAsync(
        CancellationToken ct = default)
    {
        return await PostWithoutBodyAsync(
            "biometric/enrollment/cancel",
            ct);
    }

    // ========================================================
    // HELPERS
    // ========================================================

    private async Task<T?> GetAsync<T>(
        string url,
        CancellationToken ct)
    {
        try
        {
            using var response = await _http.GetAsync(url, ct);

            if (response.StatusCode == HttpStatusCode.NoContent)
                return default;

            if (!response.IsSuccessStatusCode)
                return default;

            return await response.Content.ReadFromJsonAsync<T>(
                cancellationToken: ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return default;
        }
    }

    private async Task<bool> PostWithoutBodyAsync(
        string url,
        CancellationToken ct)
    {
        try
        {
            using var response = await _http.PostAsync(
                url,
                null,
                ct);

            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }
}
