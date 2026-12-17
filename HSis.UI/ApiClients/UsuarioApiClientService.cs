#nullable enable
using System.Net.Http;
using System.Net.Http.Json;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;

namespace HSis.UI.ApiClients;

public sealed class UsuarioApiClientService(HttpClient httpClient, IAdministradorSesionUsuario sesionUsuario) : IUsuarioService
{
    public async Task<List<UsuarioDto>> ObtenerUsuariosAsync()
        => await httpClient.GetFromJsonWithDetailsAsync<List<UsuarioDto>>("api/Catalogos/usuarios").ConfigureAwait(false) ?? [];

    public async Task<UsuarioDto> CrearUsuarioAsync(UsuarioCatalogoRequestDto request)
    {
        using var response = await httpClient.PostAsJsonAsync("api/Catalogos/usuarios", request).ConfigureAwait(false);
        return await response.ReadRequiredJsonWithDetailsAsync<UsuarioDto>("usuario creado").ConfigureAwait(false);
    }

    public async Task<UsuarioDto?> ActualizarUsuarioAsync(int idUsuario, UsuarioCatalogoRequestDto request)
    {
        using var response = await httpClient.PutAsJsonAsync($"api/Catalogos/usuarios/{idUsuario}", request).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        return await response.ReadFromJsonWithDetailsAsync<UsuarioDto>().ConfigureAwait(false);
    }

    public async Task<bool> EliminarUsuarioAsync(int idUsuario)
    {
        using var response = await httpClient.DeleteAsync($"api/Catalogos/usuarios/{idUsuario}").ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }

        await response.EnsureSuccessStatusCodeWithDetailsAsync().ConfigureAwait(false);
        return true;
    }

    public Task RehashearContraseñasAsync()
        => throw new NotSupportedException("Operación administrativa exclusiva del servidor.");

    public async Task<UsuarioDto?> AutenticarAsync(string nombreUsuario, string contraseña)
    {
        var request = new LoginRequestDto
        {
            Username = nombreUsuario,
            Password = contraseña
        };
        using var response = await httpClient.PostAsJsonAsync("api/Auth/login", request).ConfigureAwait(false);

        if (response.IsSuccessStatusCode)
        {
            var loginResponse = await response.ReadFromJsonWithDetailsAsync<LoginResponseDto>().ConfigureAwait(false);
            if (loginResponse != null)
            {
                sesionUsuario.TokenJWT = loginResponse.Token;
                return loginResponse.Usuario;
            }
        }

        await response.EnsureSuccessStatusCodeWithDetailsAsync().ConfigureAwait(false);
        return null;
    }

    public async Task<List<UsuarioDto>> ObtenerUsuariosPorRolAsync(int idRol)
        => await httpClient.GetFromJsonWithDetailsAsync<List<UsuarioDto>>($"api/Usuarios/rol/{idRol}").ConfigureAwait(false) ?? [];
}
