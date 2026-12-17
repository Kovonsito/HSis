#nullable enable
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface IPuestoService
{
    Task<IReadOnlyList<PuestoDto>> ObtenerPuestosAsync(CancellationToken cancellationToken = default);
    Task<PuestoDto> CrearPuestoAsync(PuestoCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<PuestoDto?> ActualizarPuestoAsync(int idPuesto, PuestoCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> EliminarPuestoAsync(int idPuesto, CancellationToken cancellationToken = default);
}
