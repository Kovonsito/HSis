#nullable enable
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface IRolUsuarioService
{
    Task<IReadOnlyList<RolUsuarioDto>> ObtenerRolesUsuarioAsync(CancellationToken cancellationToken = default);
    Task<RolUsuarioDto> CrearRolUsuarioAsync(RolUsuarioCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<RolUsuarioDto?> ActualizarRolUsuarioAsync(int idRol, RolUsuarioCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> EliminarRolUsuarioAsync(int idRol, CancellationToken cancellationToken = default);
}
