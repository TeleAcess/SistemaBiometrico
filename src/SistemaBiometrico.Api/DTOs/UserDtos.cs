namespace SistemaBiometrico.Api.DTOs;

public record UserProfileDto(
    string Nombre,
    string? Correo,
    string? Telefono,
    string Cargo,
    string? FechaCreacion
);

public record SystemConfigDto(
    string Version,
    string? Licencia
);