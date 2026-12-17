#nullable enable
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface IUsuarioService
{
    Task<IReadOnlyList<UsuarioDto>> ObtenerUsuariosAsync(CancellationToken cancellationToken = default);
    Task<UsuarioDto> CrearUsuarioAsync(UsuarioCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<UsuarioDto?> ActualizarUsuarioAsync(int idUsuario, UsuarioCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> EliminarUsuarioAsync(int idUsuario, CancellationToken cancellationToken = default);
    Task RehashearContraseñasAsync(CancellationToken cancellationToken = default);
    Task<UsuarioDto?> AutenticarAsync(string nombreUsuario, string contraseña, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UsuarioDto>> ObtenerUsuariosPorRolAsync(int idRol, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UsuarioDto>> ObtenerUsuariosPorRolAsync(RolUsuarioEnum rol, CancellationToken cancellationToken = default)
        => ObtenerUsuariosPorRolAsync((int)rol, cancellationToken);
}
