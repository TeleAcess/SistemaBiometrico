using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Application.Models;
using Microsoft.JSInterop;


namespace Application.Services
{
    public class AuthService
    {
        private readonly HttpClient _http;
        private readonly IJSRuntime _js;

        //--- Propiedades que consumira MainLayout.razor ---
        public bool IsAuthenticated { get; private set; }
        public bool IsAdmin { get; private set; }
        public string AvatarInitial { get; private set; } = "?";
        public string UserName { get; private set; } = string.Empty;
        //--- Access Token SOLO en memoria RAM (nunca en storage) → mitiga XSS ---
        private string? _accessToken;
        public event Action? OnChange;
        public AuthService(HttpClient http, IJSRuntime js)
        {
            _http = http;
            _js = js;
        }
        //--- Llamamos esto cuando arrancamos la app para restaurar la sesión vía refresh token ---
        public async Task InitializeAsync()
        {
            var refresh = await _js.InvokeAsync<string?>("sessionStorage.getItem", "refreshToken");

            if (!string.IsNullOrEmpty(refresh))
            {
                await TryRefreshAsync(refresh);
            }
            else
            {
                ClearAuthState();
            }
        }
        public async Task<LoginResultDto?> LoginAsync(LoginDto dto)
        {
            try
            {
                // Tu backend expone /auth/login (sin /api/)
                var response = await _http.PostAsJsonAsync("auth/login", dto);

                if (response.IsSuccessStatusCode)
                {
                    var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
                    if (auth != null)
                    {
                        // Persistir SOLO refresh token en sessionStorage
                        await _js.InvokeVoidAsync("sessionStorage.setItem", "refreshToken", auth.RefreshToken);
                        await _js.InvokeVoidAsync("sessionStorage.setItem", "expiresAt", auth.ExpiresAt.ToString("o"));

                        SetAuthState(auth.AccessToken, auth.RefreshToken);

                        return new LoginResultDto
                        {
                            Exitoso = true,
                            Mensaje = $"Bienvenido, {auth.Usuario}."
                        };
                    }
                }

                var error = await response.Content.ReadAsStringAsync();
                return new LoginResultDto
                {
                    Exitoso = false,
                    Mensaje = $"Error {(int)response.StatusCode}: {error}"
                };
            }
            catch (Exception ex)
            {
                return new LoginResultDto
                {
                    Exitoso = false,
                    Mensaje = $"Error de conexión: {ex.Message}"
                };
            }
            //try
            //{
            //    var response = await _http.PostAsJsonAsync("api/auth/login", dto);

            //    if (response.IsSuccessStatusCode)
            //    {
            //        return await response.Content.ReadFromJsonAsync<LoginResultDto>();
            //    }
            //    return new LoginResultDto { Exitoso = false, Mensaje = "Credenciales incorrectas o error en el servidor." };
            //}
            //catch (Exception ex)
            //{
            //    return new LoginResultDto { Exitoso = false, Mensaje = $"Error de conexión: {ex.Message}" };
            //}
        }

        //--- El MainLayout.razor llama Session.Logout() sin await---
        public void Logout()
        {
            _ = LogoutInternalAsync();
        }
        private async Task LogoutInternalAsync()
        {
            try
            {
                //---Invalidamos en el backend (requiere Bearer)---
                if (!string.IsNullOrEmpty(_accessToken))
                {
                    _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
                    await _http.PostAsync("auth/logout", null);
                }
            }
            catch
            {
                // Silenciar errores de red en logout
            }
            finally
            {
                await _js.InvokeVoidAsync("sessionStorage.removeItem", "refreshToken");
                await _js.InvokeVoidAsync("sessionStorage.removeItem", "expiresAt");
                ClearAuthState();
            }
        }

        private async Task TryRefreshAsync(string refreshToken)
        {
            try
            {
                var response = await _http.PostAsJsonAsync("auth/refresh", new { RefreshToken = refreshToken });

                if (response.IsSuccessStatusCode)
                {
                    var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
                    if (auth != null)
                    {
                        await _js.InvokeVoidAsync("sessionStorage.setItem", "refreshToken", auth.RefreshToken);
                        await _js.InvokeVoidAsync("sessionStorage.setItem", "expiresAt", auth.ExpiresAt.ToString("o"));
                        SetAuthState(auth.AccessToken, auth.RefreshToken);
                        return;
                    }
                }
            }
            catch
            {
                // Falló el refresh
            }

            // Refresh inválido o expirado
            await _js.InvokeVoidAsync("sessionStorage.removeItem", "refreshToken");
            await _js.InvokeVoidAsync("sessionStorage.removeItem", "expiresAt");
            ClearAuthState();
        }

        private void SetAuthState(string accessToken, string refreshToken)
        {
            _accessToken = accessToken;

            var claims = ParseJwt(accessToken);
            UserName = claims.GetValueOrDefault("unique_name")
                    ?? claims.GetValueOrDefault("sub")
                    ?? "Usuario";

            AvatarInitial = string.IsNullOrEmpty(UserName) ? "?" : UserName[..1].ToUpperInvariant();

            var role = claims.GetValueOrDefault("role")
                    ?? claims.GetValueOrDefault("http://schemas.microsoft.com/ws/2008/06/identity/claims/role")
                    ?? string.Empty;

            IsAdmin = role.Equals("Administrador", StringComparison.OrdinalIgnoreCase);
            IsAuthenticated = true;

            // Configurar HttpClient global para peticiones futuras
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            NotifyStateChanged();
        }

        private void ClearAuthState()
        {
            _accessToken = null;
            UserName = string.Empty;
            AvatarInitial = "?";
            IsAdmin = false;
            IsAuthenticated = false;
            _http.DefaultRequestHeaders.Authorization = null;
            NotifyStateChanged();
        }

        private void NotifyStateChanged() => OnChange?.Invoke();

        //--- Parseamos manual el JWT payload (Base64Url → JSON) sin dependencias externas ----
        private static Dictionary<string, string> ParseJwt(string token)
        {
            var result = new Dictionary<string, string>();
            try
            {
                var parts = token.Split('.');
                if (parts.Length != 3) return result;

                var payload = parts[1];
                var base64 = payload.Replace('-', '+').Replace('_', '/');
                switch (base64.Length % 4)
                {
                    case 2: base64 += "=="; break;
                    case 3: base64 += "="; break;
                }

                var jsonBytes = Convert.FromBase64String(base64);
                var json = System.Text.Encoding.UTF8.GetString(jsonBytes);

                var dict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
                if (dict == null) return result;

                foreach (var kvp in dict)
                {
                    var value = kvp.Value.ToString();
                    result[kvp.Key] = value.Trim('"');
                }
            }
            catch
            {
                // JWT malformado
            }
            return result;
        }
    }
}