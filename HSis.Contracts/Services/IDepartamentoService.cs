#nullable enable
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface IDepartamentoService
{
    Task<IReadOnlyList<DepartamentoDto>> ObtenerDepartamentosAsync(CancellationToken cancellationToken = default);
    Task<DepartamentoDto> CrearDepartamentoAsync(DepartamentoCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<DepartamentoDto?> ActualizarDepartamentoAsync(int idDepartamento, DepartamentoCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> EliminarDepartamentoAsync(int idDepartamento, CancellationToken cancellationToken = default);
}
