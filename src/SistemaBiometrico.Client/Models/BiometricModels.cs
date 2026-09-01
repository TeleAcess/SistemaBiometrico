using System.Text.Json;
using System.Text.Json.Serialization;

namespace Application.Models;


// ============================================================
// HEALTH
// ============================================================

public sealed class BiometricHealthDto
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("operational")]
    public bool Operational { get; set; }

    [JsonPropertyName("service_state")]
    public string? ServiceState { get; set; }

    [JsonPropertyName("camera")]
    public bool Camera { get; set; }

    [JsonPropertyName("vision_engine")]
    public bool VisionEngine { get; set; }

    [JsonPropertyName("recognition_engine")]
    public bool RecognitionEngine { get; set; }

    [JsonPropertyName("detector")]
    public bool Detector { get; set; }

    [JsonPropertyName("antispoof")]
    public bool Antispoof { get; set; }

    [JsonPropertyName("users_loaded")]
    public int UsersLoaded { get; set; }

    [JsonPropertyName("vision_thread_alive")]
    public bool VisionThreadAlive { get; set; }

    [JsonPropertyName("recognition_active")]
    public bool RecognitionActive { get; set; }

    [JsonPropertyName("enrollment_active")]
    public bool EnrollmentActive { get; set; }

    [JsonPropertyName("frame_counter")]
    public long FrameCounter { get; set; }

    [JsonPropertyName("last_frame_at")]
    public double? LastFrameAt { get; set; }

    [JsonPropertyName("frame_age_seconds")]
    public double? FrameAgeSeconds { get; set; }

    [JsonPropertyName("frames_operational")]
    public bool FramesOperational { get; set; }

    [JsonPropertyName("last_error")]
    public string? LastError { get; set; }
}


// ============================================================
// STATUS
// ============================================================

public sealed class BiometricStatusDto
{
    [JsonPropertyName("service_state")]
    public string? ServiceState { get; set; }

    [JsonPropertyName("recognition_active")]
    public bool RecognitionActive { get; set; }

    [JsonPropertyName("enrollment_active")]
    public bool EnrollmentActive { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalData { get; set; }
}


// ============================================================
// RECOGNITION
// ============================================================

public sealed class RecognitionApiResponseDto
{
    [JsonPropertyName("available")]
    public bool Available { get; set; }

    [JsonPropertyName("recognition")]
    public RecognitionResultDto? Recognition { get; set; }
}


public sealed class RecognitionResultDto
{
    [JsonPropertyName("timestamp")]
    public double Timestamp { get; set; }

    [JsonPropertyName("track_id")]
    public int TrackId { get; set; }

    [JsonPropertyName("identity")]
    public string? Identity { get; set; }

    [JsonPropertyName("candidate_identity")]
    public string? CandidateIdentity { get; set; }

    [JsonPropertyName("confidence")]
    public double Confidence { get; set; }

    [JsonPropertyName("distance")]
    public double? Distance { get; set; }

    [JsonPropertyName("candidate_distance")]
    public double? CandidateDistance { get; set; }

    [JsonPropertyName("identity_score")]
    public double IdentityScore { get; set; }

    [JsonPropertyName("identity_state")]
    public string? IdentityState { get; set; }

    [JsonPropertyName("is_live")]
    public bool IsLive { get; set; }

    [JsonPropertyName("liveness_score")]
    public double LivenessScore { get; set; }

    [JsonPropertyName("liveness_reason")]
    public string? LivenessReason { get; set; }

    [JsonPropertyName("quality_reason")]
    public string? QualityReason { get; set; }

    [JsonPropertyName("pose_reason")]
    public string? PoseReason { get; set; }
}


// ============================================================
// ACCESS
// ============================================================

public sealed class AccessApiResponseDto
{
    [JsonPropertyName("available")]
    public bool Available { get; set; }

    [JsonPropertyName("access")]
    public AccessDecisionDto? Access { get; set; }
}


public sealed class AccessDecisionDto
{
    [JsonPropertyName("timestamp")]
    public double Timestamp { get; set; }

    [JsonPropertyName("track_id")]
    public int TrackId { get; set; }

    [JsonPropertyName("identity")]
    public string? Identity { get; set; }

    [JsonPropertyName("granted")]
    public bool Granted { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }

    [JsonPropertyName("confidence")]
    public double Confidence { get; set; }

    [JsonPropertyName("identity_score")]
    public double IdentityScore { get; set; }

    [JsonPropertyName("is_live")]
    public bool IsLive { get; set; }

    [JsonPropertyName("liveness_score")]
    public double LivenessScore { get; set; }
}


// ============================================================
// USERS
// ============================================================

public sealed class BiometricUsersResponseDto
{
    [JsonPropertyName("count")]
    public int Count { get; set; }

    [JsonPropertyName("users")]
    public List<BiometricUserDto> Users { get; set; } = [];
}


public sealed class BiometricUserDto
{
    [JsonPropertyName("user_key")]
    public string? UserKey { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("external_id")]
    public string? ExternalId { get; set; }

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("samples_count")]
    public int SamplesCount { get; set; }

    [JsonPropertyName("created_at")]
    public double? CreatedAt { get; set; }

    [JsonPropertyName("updated_at")]
    public double? UpdatedAt { get; set; }

    [JsonPropertyName("has_embedding")]
    public bool HasEmbedding { get; set; }

    [JsonPropertyName("has_embeddings")]
    public bool HasEmbeddings { get; set; }

    [JsonPropertyName("has_template")]
    public bool HasTemplate { get; set; }

    [JsonPropertyName("has_multiprototype")]
    public bool HasMultiprototype { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalData { get; set; }
}


// ============================================================
// ADOPT / LINK WITH .NET DOMAIN
// ============================================================

public sealed class AdoptBiometricUserRequestDto
{
    [JsonPropertyName("userKey")]
    public string UserKey { get; set; } =
        string.Empty;

    [JsonPropertyName("nombre")]
    public string Nombre { get; set; } =
        string.Empty;

    [JsonPropertyName("apellido")]
    public string Apellido { get; set; } =
        string.Empty;

    [JsonPropertyName("cedula")]
    public string Cedula { get; set; } =
        string.Empty;

    [JsonPropertyName("cargo")]
    public string? Cargo { get; set; }

    [JsonPropertyName("observacion")]
    public string? Observacion { get; set; }
}


public sealed class AdoptBiometricUserResponseDto
{
    [JsonPropertyName("personaId")]
    public int PersonaId { get; set; }

    [JsonPropertyName("usuarioModeloIAId")]
    public int UsuarioModeloIAId { get; set; }

    [JsonPropertyName("biometricUserKey")]
    public string BiometricUserKey { get; set; } =
        string.Empty;

    [JsonPropertyName("externalId")]
    public string? ExternalId { get; set; }

    [JsonPropertyName("nombre")]
    public string Nombre { get; set; } =
        string.Empty;

    [JsonPropertyName("apellido")]
    public string Apellido { get; set; } =
        string.Empty;

    [JsonPropertyName("cedula")]
    public string Cedula { get; set; } =
        string.Empty;
}


public sealed class AdoptBiometricUserOperationResult
{
    public bool Success { get; set; }

    public int StatusCode { get; set; }

    public AdoptBiometricUserResponseDto? Data { get; set; }

    public string? ErrorMessage { get; set; }
}


// ============================================================
// ENROLLMENT
// ============================================================

public sealed class EnrollmentStartRequestDto
{
    [JsonPropertyName("user_key")]
    public string UserKey { get; set; } =
        string.Empty;

    [JsonPropertyName("external_id")]
    public string? ExternalId { get; set; }

    [JsonPropertyName("overwrite")]
    public bool Overwrite { get; set; }
}


public class EnrollmentSessionDto
{
    [JsonPropertyName("active")]
    public bool Active { get; set; }

    [JsonPropertyName("session_id")]
    public string? SessionId { get; set; }

    [JsonPropertyName("user_key")]
    public string? UserKey { get; set; }

    [JsonPropertyName("external_id")]
    public string? ExternalId { get; set; }

    [JsonPropertyName("step_index")]
    public int? StepIndex { get; set; }

    [JsonPropertyName("step_number")]
    public int? StepNumber { get; set; }

    [JsonPropertyName("total_steps")]
    public int? TotalSteps { get; set; }

    [JsonPropertyName("step_key")]
    public string? StepKey { get; set; }

    [JsonPropertyName("instruction")]
    public string? Instruction { get; set; }

    [JsonPropertyName("target")]
    public int? Target { get; set; }

    [JsonPropertyName("step_count")]
    public int? StepCount { get; set; }

    [JsonPropertyName("total_samples")]
    public int? TotalSamples { get; set; }

    [JsonPropertyName("minimum_samples")]
    public int? MinimumSamples { get; set; }

    [JsonPropertyName("step_counts")]
    public Dictionary<string, int> StepCounts { get; set; } =
        [];

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalData { get; set; }
}


public sealed class EnrollmentStatusDto :
    EnrollmentSessionDto
{
}


public sealed class EnrollmentStartResponseDto :
    EnrollmentSessionDto
{
    [JsonPropertyName("success")]
    public bool? Success { get; set; }
}


public sealed class EnrollmentFinishResponseDto :
    EnrollmentSessionDto
{
    [JsonPropertyName("success")]
    public bool? Success { get; set; }
}
