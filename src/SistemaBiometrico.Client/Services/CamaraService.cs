using Application.Models;
using System.Net.Http.Json;

namespace Application.Services
{
    public class CamaraService
    {
        private readonly HttpClient _http;

        public CamaraService(HttpClient http)
        {
            _http = http;
        }

        public async Task<EstadoCamaraDto> ObtenerEstadoAsync()
        {
            try
            {
                var estado = await _http.GetFromJsonAsync<EstadoCamaraDto>("api/camara/estado");
                return estado ?? new EstadoCamaraDto();
            }
            catch
            {
                return new EstadoCamaraDto { EstadoConexion = "Error de comunicación" };
            }
        }

        public async Task<bool> IniciarCamaraAsync()
        {
            try
            {
                var response = await _http.PostAsync("api/camara/iniciar", null);
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> DetenerCamaraAsync()
        {
            try
            {
                var response = await _http.PostAsync("api/camara/detener", null);
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }
    }
}
