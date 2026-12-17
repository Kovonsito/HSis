#nullable enable
using System.Net.Http;
using System.Net.Http.Json;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;

namespace HSis.UI.ApiClients;

public sealed class MaterialApiClientService(HttpClient httpClient) : IMaterialService
{
    public async Task<MaterialDto> CrearMaterialAsync(MaterialCatalogoRequestDto request)
    {
        using var response = await httpClient.PostAsJsonAsync("api/Catalogos/materiales", request).ConfigureAwait(false);
        return await response.ReadRequiredJsonWithDetailsAsync<MaterialDto>("material creado").ConfigureAwait(false);
    }

    public async Task<MaterialDto?> ActualizarMaterialAsync(int idMaterial, MaterialCatalogoRequestDto request)
    {
        using var response = await httpClient.PutAsJsonAsync($"api/Catalogos/materiales/{idMaterial}", request).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        return await response.ReadFromJsonWithDetailsAsync<MaterialDto>().ConfigureAwait(false);
    }

    public async Task<bool> EliminarMaterialAsync(int idMaterial)
    {
        using var response = await httpClient.DeleteAsync($"api/Catalogos/materiales/{idMaterial}").ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }

        await response.EnsureSuccessStatusCodeWithDetailsAsync().ConfigureAwait(false);
        return true;
    }

    public async Task ActualizarCostoMaterialAsync(int idMaterial, decimal nuevoCosto)
    {
        using var response = await httpClient.PutAsJsonAsync($"api/Materiales/{idMaterial}/costo", nuevoCosto).ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync().ConfigureAwait(false);
    }

    public async Task<List<MaterialDto>> ObtenerMaterialesAsync()
        => await httpClient.GetFromJsonWithDetailsAsync<List<MaterialDto>>("api/Materiales").ConfigureAwait(false) ?? [];

    public async Task<List<KardexMovimientoDto>> ObtenerKardexPorMaterialAsync(int idMaterial)
        => await httpClient.GetFromJsonWithDetailsAsync<List<KardexMovimientoDto>>($"api/Materiales/{idMaterial}/kardex").ConfigureAwait(false) ?? [];

    public async Task RegistrarMovimientoAsync(KardexMovimientoDto movimiento)
    {
        using var response = await httpClient.PostAsJsonAsync("api/Materiales/movimientos", movimiento).ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync().ConfigureAwait(false);
    }
}
