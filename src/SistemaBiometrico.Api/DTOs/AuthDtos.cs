using System.ComponentModel.DataAnnotations;

namespace SistemaBiometrico.Api.DTOs;

public record RegisterRequest(
    [Required, MinLength(3), MaxLength(50)]
    string Usuario,

    [Required, MinLength(8)]
    string Password,

    [Required, MinLength(2)]
    string Nombre,

    [Required, MinLength(2)]
    string Apellido,

    [Required]
    [RegularExpression(
        @"^\d{6,20}$",
        ErrorMessage =
            "La cédula debe contener únicamente números.")]
    string Cedula,

    [Required]
    int IdRolUsuario
);

public record LoginRequest(
    [Required]
    string Usuario,

    [Required]
    string Password
);

public record RefreshRequest(
    [Required]
    string RefreshToken
);

public record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    string Usuario,
    string Rol
);

public record UserInfoResponse(
    int Id,
    string Usuario,
    string Nombre,
    string Apellido,
    string Rol,
    bool EstaActivo
);
