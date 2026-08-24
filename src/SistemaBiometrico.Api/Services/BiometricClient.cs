using System.Text.Json.Serialization;

namespace SistemaBiometrico.Api.Services;

public class BiometricClient
{
    private readonly HttpClient _http;
    private readonly ILogger<BiometricClient> _logger;

    public BiometricClient(IConfiguration config, ILogger<BiometricClient> logger)
    {
        _logger = logger;
        var baseUrl = config["Biometric:BaseUrl"] ?? "http://127.0.0.1:8100";

        _http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl),
            Timeout = TimeSpan.FromSeconds(5)
        };
    }

    // ─── Health & Status ─────────────────────────────────────────
    public async Task<BiometricHealthDto?> GetHealthAsync(CancellationToken ct = default)
    {
        try { return await _http.GetFromJsonAsync<BiometricHealthDto>("/health", ct); }
        catch (Exception ex) { _logger.LogWarning("[Biometric] /health: {Message}", ex.Message); return null; }
    }

    public async Task<BiometricStatusDto?> GetStatusAsync(CancellationToken ct = default)
    {
        try { return await _http.GetFromJsonAsync<BiometricStatusDto>("/status", ct); }
        catch (Exception ex) { _logger.LogWarning("[Biometric] /status: {Message}", ex.Message); return null; }
    }

    // ─── Frame ───────────────────────────────────────────────────
    public async Task<byte[]?> GetFrameAsync(CancellationToken ct = default)
    {
        try { return await _http.GetByteArrayAsync("/frame", ct); }
        catch (Exception ex) { _logger.LogWarning("[Biometric] /frame: {Message}", ex.Message); return null; }
    }

    public async Task<byte[]?> GetAnnotatedFrameAsync(CancellationToken ct = default)
    {
        try { return await _http.GetByteArrayAsync("/frame/annotated", ct); }
        catch (Exception ex) { _logger.LogWarning("[Biometric] /frame/annotated: {Message}", ex.Message); return null; }
    }

    // ─── Recognition ─────────────────────────────────────────────
    public async Task<RecognitionResultDto?> GetCurrentRecognitionAsync(CancellationToken ct = default)
    {
        try { return await _http.GetFromJsonAsync<RecognitionResultDto>("/recognition/current", ct); }
        catch (Exception ex) { _logger.LogWarning("[Biometric] /recognition/current: {Message}", ex.Message); return null; }
    }

    // ─── Access Decision ─────────────────────────────────────────
    public async Task<AccessDecisionDto?> GetCurrentAccessAsync(CancellationToken ct = default)
    {
        try { return await _http.GetFromJsonAsync<AccessDecisionDto>("/access/current", ct); }
        catch (Exception ex) { _logger.LogWarning("[Biometric] /access/current: {Message}", ex.Message); return null; }
    }

    // ─── Users ───────────────────────────────────────────────────
    public async Task<List<BiometricUserDto>?> GetUsersAsync(CancellationToken ct = default)
    {
        try { return await _http.GetFromJsonAsync<List<BiometricUserDto>>("/users", ct); }
        catch (Exception ex) { _logger.LogWarning("[Biometric] /users: {Message}", ex.Message); return null; }
    }

    public async Task<BiometricUserDto?> GetUserAsync(string userKey, CancellationToken ct = default)
    {
        try { return await _http.GetFromJsonAsync<BiometricUserDto>($"/users/{userKey}", ct); }
        catch (Exception ex) { _logger.LogWarning("[Biometric] /users/{Key}: {Message}", userKey, ex.Message); return null; }
    }

    public async Task<bool> EnableUserAsync(string userKey, CancellationToken ct = default)
    {
        try { var r = await _http.PostAsync($"/users/{userKey}/enable", null, ct); return r.IsSuccessStatusCode; }
        catch { return false; }
    }

    public async Task<bool> DisableUserAsync(string userKey, CancellationToken ct = default)
    {
        try { var r = await _http.PostAsync($"/users/{userKey}/disable", null, ct); return r.IsSuccessStatusCode; }
        catch { return false; }
    }

    public async Task<bool> DeleteUserAsync(string userKey, CancellationToken ct = default)
    {
        try { var r = await _http.DeleteAsync($"/users/{userKey}", ct); return r.IsSuccessStatusCode; }
        catch { return false; }
    }

    public async Task<bool> ReloadUsersAsync(CancellationToken ct = default)
    {
        try { var r = await _http.PostAsync("/users/reload", null, ct); return r.IsSuccessStatusCode; }
        catch { return false; }
    }

    // ─── Enrollment ──────────────────────────────────────────────


    public async Task<EnrollmentStatusDto?> GetEnrollmentStatusAsync(CancellationToken ct = default)
    {
        try { return await _http.GetFromJsonAsync<EnrollmentStatusDto>("/enrollment/status", ct); }
        catch (Exception ex) { _logger.LogWarning("[Biometric] /enrollment/status: {Message}", ex.Message); return null; }
    }

    public async Task<bool> CaptureEnrollmentAsync(CancellationToken ct = default)
    {
        try { var r = await _http.PostAsync("/enrollment/capture", null, ct); return r.IsSuccessStatusCode; }
        catch { return false; }
    }

    public async Task<bool> NextEnrollmentAsync(CancellationToken ct = default)
    {
        try { var r = await _http.PostAsync("/enrollment/next", null, ct); return r.IsSuccessStatusCode; }
        catch { return false; }
    }

    public async Task<bool> PreviousEnrollmentAsync(CancellationToken ct = default)
    {
        try { var r = await _http.PostAsync("/enrollment/previous", null, ct); return r.IsSuccessStatusCode; }
        catch { return false; }
    }

    public async Task<EnrollmentStatusDto?> StartEnrollmentAsync(CancellationToken ct = default)
{
    try
    {
        var response = await _http.PostAsync("/enrollment/start", null, ct);
        if (response.IsSuccessStatusCode)
            return await response.Content.ReadFromJsonAsync<EnrollmentStatusDto>(cancellationToken: ct);
        return null;
    }
    catch (Exception ex)
    {
        _logger.LogWarning("[Biometric] /enrollment/start: {Message}", ex.Message);
        return null;
    }
}

public async Task<EnrollmentStatusDto?> FinishEnrollmentAsync(CancellationToken ct = default)
{
    try
    {
        var response = await _http.PostAsync("/enrollment/finish", null, ct);
        if (response.IsSuccessStatusCode)
            return await response.Content.ReadFromJsonAsync<EnrollmentStatusDto>(cancellationToken: ct);
        return null;
    }
    catch (Exception ex)
    {
        _logger.LogWarning("[Biometric] /enrollment/finish: {Message}", ex.Message);
        return null;
    }
}

    public async Task<bool> CancelEnrollmentAsync(CancellationToken ct = default)
    {
        try { var r = await _http.PostAsync("/enrollment/cancel", null, ct); return r.IsSuccessStatusCode; }
        catch { return false; }
    }
}

// ─── DTOs ──────────────────────────────────────────────────────
public class BiometricHealthDto
{
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("frame_counter")] public int FrameCounter { get; set; }
    [JsonPropertyName("last_frame_at")] public string? LastFrameAt { get; set; }
    [JsonPropertyName("frame_age_seconds")] public float FrameAgeSeconds { get; set; }
    [JsonPropertyName("frames_operational")] public bool FramesOperational { get; set; }
    [JsonPropertyName("vision_thread_alive")] public bool VisionThreadAlive { get; set; }
    [JsonPropertyName("detector_ready")] public bool DetectorReady { get; set; }
    [JsonPropertyName("recognition_ready")] public bool RecognitionReady { get; set; }
    [JsonPropertyName("antispoof_ready")] public bool AntispoofReady { get; set; }
    [JsonPropertyName("errors")] public List<string> Errors { get; set; } = new();
}

public class BiometricStatusDto
{
    [JsonPropertyName("active")] public bool Active { get; set; }
    [JsonPropertyName("identity_locked")] public bool IdentityLocked { get; set; }
    [JsonPropertyName("locked_identity")] public string? LockedIdentity { get; set; }
    [JsonPropertyName("is_live")] public bool IsLive { get; set; }
    [JsonPropertyName("confidence")] public float Confidence { get; set; }
}

public class RecognitionResultDto
{
    [JsonPropertyName("identity")] public string? Identity { get; set; }
    [JsonPropertyName("confidence")] public float Confidence { get; set; }
    [JsonPropertyName("is_live")] public bool IsLive { get; set; }
    [JsonPropertyName("identity_state")] public string? IdentityState { get; set; }
}

public class AccessDecisionDto
{
    [JsonPropertyName("granted")] public bool Granted { get; set; }
    [JsonPropertyName("identity")] public string? Identity { get; set; }
    [JsonPropertyName("reason")] public string? Reason { get; set; }
    [JsonPropertyName("timestamp")] public string? Timestamp { get; set; }
    // NOTA: /access/current NO devuelve confidence. Eso está en /recognition/current
}

public class BiometricUserDto
{
    [JsonPropertyName("key")] public string? Key { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("enabled")] public bool Enabled { get; set; }
}

public class EnrollmentStatusDto
{
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("current_pose")] public int? CurrentPose { get; set; }
    [JsonPropertyName("total_poses")] public int? TotalPoses { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
}