#nullable enable
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using QuestPDF.Infrastructure;

namespace HSis.Logic.Services;

public sealed class ReportExportService : IReportExportService
{
    static ReportExportService()
    {
        // Establecer licencia para QuestPDF antes de cualquier invocación
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public Task<byte[]> GenerarExcelAsync(
        ReporteKpisDto kpis,
        IReadOnlyList<TicketDto> tickets,
        DateTime inicio,
        DateTime fin,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kpis);
        ArgumentNullException.ThrowIfNull(tickets);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(ReportExportExcelBuilder.Construir(kpis, tickets, inicio, fin, cancellationToken));
    }

    public Task<byte[]> GenerarPdfAsync(
        ReporteKpisDto kpis,
        IReadOnlyList<TicketDto> tickets,
        DateTime inicio,
        DateTime fin,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kpis);
        ArgumentNullException.ThrowIfNull(tickets);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(ReportExportPdfBuilder.Construir(kpis, inicio, fin));
    }
}
