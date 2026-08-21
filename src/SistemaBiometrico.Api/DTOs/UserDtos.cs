namespace SistemaBiometrico.Api.DTOs;

public record UserProfileDto(
    string Nombre,
    string? Correo,
    string? Telefono,
    string Cargo
);

public record SystemConfigDto(
    string Version,
    string? Licencia
);