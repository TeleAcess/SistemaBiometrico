using Application.Models;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Application.Services;

public sealed class BiometricService
{
    private readonly HttpClient _http;


    public BiometricService(
        HttpClient http)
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
            using var response =
                await _http.DeleteAsync(
                    $"biometric/users/{Uri.EscapeDataString(userKey)}",
                    ct);

            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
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
    // ADOPT / LINK
    // ========================================================

    public async Task<AdoptBiometricUserOperationResult>
        AdoptUserAsync(
            AdoptBiometricUserRequestDto request,
            CancellationToken ct = default)
    {
        try
        {
            using var response =
                await _http.PostAsJsonAsync(
                    "biometric/users/adopt",
                    request,
                    ct);

            if (response.IsSuccessStatusCode)
            {
                var data =
                    await response.Content
                        .ReadFromJsonAsync<AdoptBiometricUserResponseDto>(
                            cancellationToken: ct);

                return new AdoptBiometricUserOperationResult
                {
                    Success =
                        data is not null,

                    StatusCode =
                        (int)response.StatusCode,

                    Data =
                        data,

                    ErrorMessage =
                        data is null
                            ? "El backend respondió correctamente, pero no devolvió el vínculo creado."
                            : null
                };
            }

            var error =
                await ReadProblemMessageAsync(
                    response,
                    ct);

            return new AdoptBiometricUserOperationResult
            {
                Success =
                    false,

                StatusCode =
                    (int)response.StatusCode,

                ErrorMessage =
                    error
            };
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new AdoptBiometricUserOperationResult
            {
                Success =
                    false,

                StatusCode =
                    0,

                ErrorMessage =
                    ex.Message
            };
        }
    }


    // ========================================================
    // LINKED ENROLLMENT
    // ========================================================

    /*
     * Ruta oficial de alta.
     *
     * El backend prepara primero:
     *
     * Persona
     * UsuariosModeloIA
     * BiometricUserKey
     * ExternalId
     *
     * y solamente después inicia FastAPI.
     */
    public async Task<EnrollmentStartResponseDto?>
        StartLinkedEnrollmentAsync(
            AdoptBiometricUserRequestDto request,
            CancellationToken ct = default)
    {
        try
        {
            using var response =
                await _http.PostAsJsonAsync(
                    "biometric/enrollment/start-linked",
                    request,
                    ct);

            if (!response.IsSuccessStatusCode)
            {
                var error =
                    await ReadProblemMessageAsync(
                        response,
                        ct);

                Console.WriteLine(
                    $"[Biometric] start-linked rechazado: {error}");

                return null;
            }

            return await response.Content
                .ReadFromJsonAsync<EnrollmentStartResponseDto>(
                    cancellationToken: ct);
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[Biometric] start-linked error: {ex.Message}");

            return null;
        }
    }


    public async Task<bool> CancelLinkedEnrollmentAsync(
        string userKey,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userKey))
            return false;

        try
        {
            using var response =
                await _http.PostAsync(
                    $"biometric/enrollment/cancel-linked/{Uri.EscapeDataString(userKey)}",
                    null,
                    ct);

            if (response.IsSuccessStatusCode)
                return true;

            var error =
                await ReadProblemMessageAsync(
                    response,
                    ct);

            Console.WriteLine(
                $"[Biometric] cancel-linked rechazado: {error}");

            return false;
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[Biometric] cancel-linked error: {ex.Message}");

            return false;
        }
    }


    // ========================================================
    // LEGACY ENROLLMENT START
    // ========================================================

    /*
     * Se conserva por compatibilidad interna.
     *
     * BiometricUsers.razor NO debe usar este método para
     * registrar identidades nuevas.
     */
    public async Task<EnrollmentStartResponseDto?> StartEnrollmentAsync(
        EnrollmentStartRequestDto request,
        CancellationToken ct = default)
    {
        try
        {
            using var response =
                await _http.PostAsJsonAsync(
                    "biometric/enrollment/start",
                    request,
                    ct);

            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content
                .ReadFromJsonAsync<EnrollmentStartResponseDto>(
                    cancellationToken: ct);
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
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
            using var response =
                await _http.PostAsync(
                    "biometric/enrollment/finish",
                    null,
                    ct);

            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content
                .ReadFromJsonAsync<EnrollmentFinishResponseDto>(
                    cancellationToken: ct);
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }


    /*
     * Legacy. El alta normal usa CancelLinkedEnrollmentAsync.
     */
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
            using var response =
                await _http.GetAsync(
                    url,
                    ct);

            if (response.StatusCode ==
                HttpStatusCode.NoContent)
            {
                return default;
            }

            if (!response.IsSuccessStatusCode)
                return default;

            return await response.Content
                .ReadFromJsonAsync<T>(
                    cancellationToken: ct);
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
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
            using var response =
                await _http.PostAsync(
                    url,
                    null,
                    ct);

            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }


    private static async Task<string>
        ReadProblemMessageAsync(
            HttpResponseMessage response,
            CancellationToken ct)
    {
        try
        {
            var body =
                await response.Content
                    .ReadAsStringAsync(ct);

            if (string.IsNullOrWhiteSpace(body))
            {
                return
                    $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}";
            }

            using var document =
                JsonDocument.Parse(body);

            var root =
                document.RootElement;

            if (
                root.TryGetProperty(
                    "detail",
                    out var detail)
                &&
                detail.ValueKind ==
                    JsonValueKind.String
                &&
                !string.IsNullOrWhiteSpace(
                    detail.GetString()))
            {
                return detail.GetString()!;
            }

            if (
                root.TryGetProperty(
                    "title",
                    out var title)
                &&
                title.ValueKind ==
                    JsonValueKind.String
                &&
                !string.IsNullOrWhiteSpace(
                    title.GetString()))
            {
                return title.GetString()!;
            }

            if (
                root.TryGetProperty(
                    "errors",
                    out var errors)
                &&
                errors.ValueKind ==
                    JsonValueKind.Object)
            {
                var messages =
                    new List<string>();

                foreach (
                    var property
                    in errors.EnumerateObject())
                {
                    if (
                        property.Value.ValueKind ==
                        JsonValueKind.Array)
                    {
                        foreach (
                            var item
                            in property.Value.EnumerateArray())
                        {
                            if (
                                item.ValueKind ==
                                JsonValueKind.String)
                            {
                                var value =
                                    item.GetString();

                                if (
                                    !string.IsNullOrWhiteSpace(
                                        value))
                                {
                                    messages.Add(
                                        value);
                                }
                            }
                        }
                    }
                }

                if (messages.Count > 0)
                {
                    return string.Join(
                        " ",
                        messages);
                }
            }

            return
                $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}";
        }
        catch
        {
            return
                $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}";
        }
    }
}
