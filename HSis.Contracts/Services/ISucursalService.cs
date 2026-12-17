#nullable enable
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface ISucursalService
{
    Task<IReadOnlyList<SucursalDto>> ObtenerSucursalesAsync(CancellationToken cancellationToken = default);
    Task<SucursalDto> CrearSucursalAsync(SucursalCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<SucursalDto?> ActualizarSucursalAsync(int idSucursal, SucursalCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> EliminarSucursalAsync(int idSucursal, CancellationToken cancellationToken = default);
}
