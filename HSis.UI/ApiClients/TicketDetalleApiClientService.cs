#nullable enable
using System.Net.Http;
using System.Net.Http.Json;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;

namespace HSis.UI.ApiClients;

public sealed class TicketDetalleApiClientService(HttpClient httpClient) : ITicketDetalleService
{
    public async Task<List<TicketDetalleDto>> ObtenerDetallesTicketAsync(int idTicket)
        => await httpClient.GetFromJsonWithDetailsAsync<List<TicketDetalleDto>>($"api/TicketDetalle/ticket/{idTicket}").ConfigureAwait(false) ?? [];

    public async Task<TicketDetalleDto?> ObtenerDetallePorIdAsync(int idTicket, int idMaterial)
        => await httpClient.GetFromJsonWithDetailsAsync<TicketDetalleDto>($"api/TicketDetalle/ticket/{idTicket}/material/{idMaterial}").ConfigureAwait(false);

    public async Task AgregarMaterialATicketAsync(TicketDetalleDto detTicketDto)
    {
        using var response = await httpClient.PostAsJsonAsync("api/TicketDetalle", detTicketDto).ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync().ConfigureAwait(false);
    }

    public async Task ActualizarDetalleTicketAsync(TicketDetalleDto detTicketDto)
    {
        using var response = await httpClient.PutAsJsonAsync("api/TicketDetalle", detTicketDto).ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync().ConfigureAwait(false);
    }

    public async Task EliminarMaterialDeTicketAsync(int idTicket, int idMaterial)
    {
        using var response = await httpClient.DeleteAsync($"api/TicketDetalle/ticket/{idTicket}/material/{idMaterial}").ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync().ConfigureAwait(false);
    }

    public async Task<decimal> ObtenerCostoTotalMaterialesTicketAsync(int idTicket)
        => await httpClient.GetFromJsonWithDetailsAsync<decimal>($"api/TicketDetalle/ticket/{idTicket}/costo-total").ConfigureAwait(false);
}
