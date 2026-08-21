using System.Net.Http.Json;
using Application.Models;

namespace Application.Services;

public class AccountService
{
    private readonly HttpClient _http;

    public AccountService(HttpClient http) => _http = http;

    public async Task<UserProfileDto?> GetProfileAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<UserProfileDto>("auth/profile");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AccountService] Error perfil: {ex.Message}");
            return null;
        }
    }

    public async Task<ConfigInfoDto> GetConfigAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<ConfigInfoDto>("system/config")
                   ?? new ConfigInfoDto();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AccountService] Error cargando config: {ex.Message}");
            return new ConfigInfoDto();
        }
    }

    public async Task<UserProfileDto?> GetAdminContactAsync()
{
    try
    {
        return await _http.GetFromJsonAsync<UserProfileDto>("system/admin-contact");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[AccountService] Error admin contact: {ex.Message}");
        return null;
    }
}
}