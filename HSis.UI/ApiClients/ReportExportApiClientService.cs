#nullable enable
using System.Net.Http;
using System.Net.Http.Json;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;

namespace HSis.UI.ApiClients;

public sealed class ReportExportApiClientService(HttpClient httpClient) : IReportExportService
{
    public async Task<byte[]> GenerarExcelAsync(
        ReporteKpisDto kpis,
        IReadOnlyList<TicketDto> tickets,
        DateTime inicio,
        DateTime fin,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kpis);
        ArgumentNullException.ThrowIfNull(tickets);

        var request = new ReporteExportRequestDto
        {
            Kpis = kpis,
            Tickets = tickets as List<TicketDto> ?? [.. tickets],
            Inicio = inicio,
            Fin = fin
        };

        using var response = await httpClient
            .PostAsJsonAsync("api/ReportExport/excel", request, cancellationToken)
            .ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync().ConfigureAwait(false);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<byte[]> GenerarPdfAsync(
        ReporteKpisDto kpis,
        IReadOnlyList<TicketDto> tickets,
        DateTime inicio,
        DateTime fin,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kpis);
        ArgumentNullException.ThrowIfNull(tickets);

        var request = new ReporteExportRequestDto
        {
            Kpis = kpis,
            Tickets = tickets as List<TicketDto> ?? [.. tickets],
            Inicio = inicio,
            Fin = fin
        };

        using var response = await httpClient
            .PostAsJsonAsync("api/ReportExport/pdf", request, cancellationToken)
            .ConfigureAwait(false);
        await response.EnsureSuccessStatusCodeWithDetailsAsync().ConfigureAwait(false);
        return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }
}
