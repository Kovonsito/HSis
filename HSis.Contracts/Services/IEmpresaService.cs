#nullable enable
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface IEmpresaService
{
    Task<IReadOnlyList<EmpresaDto>> ObtenerEmpresasAsync(CancellationToken cancellationToken = default);
    Task<EmpresaDto> CrearEmpresaAsync(EmpresaCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<EmpresaDto?> ActualizarEmpresaAsync(int idEmpresa, EmpresaCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> EliminarEmpresaAsync(int idEmpresa, CancellationToken cancellationToken = default);
}
