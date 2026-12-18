#nullable enable
using System.Net.Http;
using System.Net.Http.Json;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;

namespace HSis.UI.ApiClients;

public sealed class UsuarioApiClientService(HttpClient httpClient, IAdministradorSesionUsuario sesionUsuario) : IUsuarioService
{
    public async Task<IReadOnlyList<UsuarioDto>> ObtenerUsuariosAsync(CancellationToken cancellationToken = default)
        => await httpClient.GetFromJsonWithDetailsAsync<List<UsuarioDto>>("api/Catalogos/usuarios", cancellationToken).ConfigureAwait(false) ?? [];

    public async Task<UsuarioDto> CrearUsuarioAsync(
        UsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/Catalogos/usuarios", request, cancellationToken).ConfigureAwait(false);
        return await response.ReadRequiredJsonWithDetailsAsync<UsuarioDto>("usuario creado", cancellationToken).ConfigureAwait(false);
    }

    public async Task<UsuarioDto?> ActualizarUsuarioAsync(
        int idUsuario,
        UsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync($"api/Catalogos/usuarios/{idUsuario}", request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        return await response.ReadFromJsonWithDetailsAsync<UsuarioDto>(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> EliminarUsuarioAsync(int idUsuario, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/Catalogos/usuarios/{idUsuario}", cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }

        await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public Task RehashearContraseñasAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Operación administrativa exclusiva del servidor.");

    public async Task<UsuarioDto?> AutenticarAsync(
        string nombreUsuario,
        string contraseña,
        CancellationToken cancellationToken = default)
    {
        var request = new LoginRequestDto
        {
            Username = nombreUsuario,
            Password = contraseña
        };
        using var response = await httpClient.PostAsJsonAsync("api/Auth/login", request, cancellationToken).ConfigureAwait(false);

        if (response.IsSuccessStatusCode)
        {
            var loginResponse = await response.ReadFromJsonWithDetailsAsync<LoginResponseDto>(cancellationToken).ConfigureAwait(false);
            if (loginResponse != null)
            {
                sesionUsuario.TokenJWT = loginResponse.Token;
                return loginResponse.Usuario;
            }
        }

        await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);
        return null;
    }

    public async Task<IReadOnlyList<UsuarioDto>> ObtenerUsuariosPorRolAsync(
        int idRol,
        CancellationToken cancellationToken = default)
        => await httpClient.GetFromJsonWithDetailsAsync<List<UsuarioDto>>($"api/Usuarios/rol/{idRol}", cancellationToken).ConfigureAwait(false) ?? [];
}
