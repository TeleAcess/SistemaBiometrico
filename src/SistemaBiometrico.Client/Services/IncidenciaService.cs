using Application.Models;
using SistemaBiometrico.Client.Models;
using System.Net.Http.Json;

namespace Application.Services
{
    public class IncidenciaService
    {
        private readonly HttpClient _http;

        public IncidenciaService(HttpClient http)
        {
            _http = http;
        }

        public async Task<bool> RegistrarIncidenciaAsync(IncidenciaDto dto)
        {
            try
            {
                var response = await _http.PostAsJsonAsync("api/incidencias", dto);
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public async Task<List<IncidenciaDto>> ObtenerIncidenciasAsync()
        {
            try
            {
                var result = await _http.GetFromJsonAsync<List<IncidenciaDto>>("api/incidencias");
                return result ?? new List<IncidenciaDto>();
            }
            catch
            {
                return new List<IncidenciaDto>();
            }
        }
    }
}