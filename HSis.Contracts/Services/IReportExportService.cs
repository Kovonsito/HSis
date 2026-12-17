#nullable enable
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface IReportExportService
{
    Task<byte[]> GenerarExcelAsync(
        ReporteKpisDto kpis,
        IReadOnlyList<TicketDto> tickets,
        DateTime inicio,
        DateTime fin,
        CancellationToken cancellationToken = default);

    Task<byte[]> GenerarPdfAsync(
        ReporteKpisDto kpis,
        IReadOnlyList<TicketDto> tickets,
        DateTime inicio,
        DateTime fin,
        CancellationToken cancellationToken = default);
}
