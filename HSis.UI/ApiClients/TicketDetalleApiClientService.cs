#nullable enable
using System.Net.Http;
using System.Net.Http.Json;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;

namespace HSis.UI.ApiClients;

public sealed class TicketDetalleApiClientService(HttpClient httpClient) : ITicketDetalleService
{
    public async Task<IReadOnlyList<TicketDetalleDto>> ObtenerDetallesTicketAsync(
        int idTicket,
        CancellationToken cancellationToken = default)
        => await httpClient.GetFromJsonWithDetailsAsync<List<TicketDetalleDto>>($"api/TicketDetalle/ticket/{idTicket}", cancellationToken).ConfigureAwait(false) ?? [];

    public async Task<TicketDetalleDto?> ObtenerDetallePorIdAsync(
        int idTicket,
        int idMaterial,
        CancellationToken cancellationToken = default)
        => await httpClient.GetFromJsonWithDetailsAsync<TicketDetalleDto>($"api/TicketDetalle/ticket/{idTicket}/material/{idMaterial}", cancellationToken).ConfigureAwait(false);

    public async Task AgregarMaterialATicketAsync(
        TicketDetalleDto detTicketDto,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/TicketDetalle", detTicketDto, cancellationToken).ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ActualizarDetalleTicketAsync(
        TicketDetalleDto detTicketDto,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync("api/TicketDetalle", detTicketDto, cancellationToken).ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task EliminarMaterialDeTicketAsync(
        int idTicket,
        int idMaterial,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/TicketDetalle/ticket/{idTicket}/material/{idMaterial}", cancellationToken).ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<decimal> ObtenerCostoTotalMaterialesTicketAsync(
        int idTicket,
        CancellationToken cancellationToken = default)
        => await httpClient.GetFromJsonWithDetailsAsync<decimal>($"api/TicketDetalle/ticket/{idTicket}/costo-total", cancellationToken).ConfigureAwait(false);
}
