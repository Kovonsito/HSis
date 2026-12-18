#nullable enable
using System.Net.Http;
using System.Net.Http.Json;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;

namespace HSis.UI.ApiClients;

public sealed class MaterialApiClientService(HttpClient httpClient) : IMaterialService
{
    public async Task<MaterialDto> CrearMaterialAsync(
        MaterialCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/Catalogos/materiales", request, cancellationToken).ConfigureAwait(false);
        return await response.ReadRequiredJsonWithDetailsAsync<MaterialDto>("material creado", cancellationToken).ConfigureAwait(false);
    }

    public async Task<MaterialDto?> ActualizarMaterialAsync(
        int idMaterial,
        MaterialCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync($"api/Catalogos/materiales/{idMaterial}", request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        return await response.ReadFromJsonWithDetailsAsync<MaterialDto>(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> EliminarMaterialAsync(int idMaterial, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/Catalogos/materiales/{idMaterial}", cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }

        await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task ActualizarCostoMaterialAsync(
        int idMaterial,
        decimal nuevoCosto,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync($"api/Materiales/{idMaterial}/costo", nuevoCosto, cancellationToken).ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<MaterialDto>> ObtenerMaterialesAsync(CancellationToken cancellationToken = default)
        => await httpClient.GetFromJsonWithDetailsAsync<List<MaterialDto>>("api/Materiales", cancellationToken).ConfigureAwait(false) ?? [];

    public async Task<IReadOnlyList<KardexMovimientoDto>> ObtenerKardexPorMaterialAsync(
        int idMaterial,
        CancellationToken cancellationToken = default)
        => await httpClient.GetFromJsonWithDetailsAsync<List<KardexMovimientoDto>>($"api/Materiales/{idMaterial}/kardex", cancellationToken).ConfigureAwait(false) ?? [];

    public async Task RegistrarMovimientoAsync(
        KardexMovimientoDto movimiento,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/Materiales/movimientos", movimiento, cancellationToken).ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);
    }
}
