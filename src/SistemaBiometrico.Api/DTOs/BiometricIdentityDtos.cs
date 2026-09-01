using System.ComponentModel.DataAnnotations;

namespace SistemaBiometrico.Api.DTOs;

public sealed record AdoptBiometricUserRequest(
    [Required, MinLength(1), MaxLength(128)]
    string UserKey,

    [Required, MinLength(2), MaxLength(100)]
    string Nombre,

    [Required, MinLength(2), MaxLength(100)]
    string Apellido,

    [Required]
    [RegularExpression(
        @"^\d{6,20}$",
        ErrorMessage =
            "La cédula debe contener únicamente números.")]
    string Cedula,

    [MaxLength(150)]
    string? Cargo,

    [MaxLength(500)]
    string? Observacion
);

public sealed record AdoptBiometricUserResponse(
    int PersonaId,
    int UsuarioModeloIAId,
    string BiometricUserKey,
    string? ExternalId,
    string Nombre,
    string Apellido,
    string Cedula
);
