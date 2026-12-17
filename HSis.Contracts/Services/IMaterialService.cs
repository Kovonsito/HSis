#nullable enable
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface IMaterialService
{
    Task<IReadOnlyList<MaterialDto>> ObtenerMaterialesAsync(CancellationToken cancellationToken = default);
    Task<MaterialDto> CrearMaterialAsync(MaterialCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<MaterialDto?> ActualizarMaterialAsync(int idMaterial, MaterialCatalogoRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> EliminarMaterialAsync(int idMaterial, CancellationToken cancellationToken = default);
    Task ActualizarCostoMaterialAsync(int idMaterial, decimal nuevoCosto, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<KardexMovimientoDto>> ObtenerKardexPorMaterialAsync(int idMaterial, CancellationToken cancellationToken = default);
    Task RegistrarMovimientoAsync(KardexMovimientoDto movimiento, CancellationToken cancellationToken = default);
}
