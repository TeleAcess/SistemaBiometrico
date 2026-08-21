using Application.Models;

namespace Application.Services
{
    public class ProfileService
    {
        private readonly HttpClient _http;

        public ProfileService(HttpClient http)
        {
            _http = http;
        }

        public async Task<UserProfileDto> ObtenerPerfilAsync()
        {
            try
            {
                // Retorna datos de perfil local / API
                return new UserProfileDto
                {
                    Nombre = "Usuario TeleAccess",
                    Correo = "usuario@teleaccess.com",
                    Cargo = "Operador",
                    FechaCreacion = DateTime.Now.ToString("yyyy-MM-dd")
                };
            }
            catch
            {
                return new UserProfileDto();
            }
        }
    }
}
