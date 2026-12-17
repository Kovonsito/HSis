#nullable enable
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HSis.Server.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public sealed class ReportExportController(IReportExportService reportExportService) : ControllerBase
{
    [HttpPost("excel")]
    public async Task<IActionResult> ExportarExcel(
        [FromBody] ReporteExportRequestDto request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var bytes = await reportExportService.GenerarExcelAsync(
            request.Kpis,
            request.Tickets,
            request.Inicio,
            request.Fin,
            cancellationToken);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Reporte_HSis.xlsx");
    }

    [HttpPost("pdf")]
    public async Task<IActionResult> ExportarPdf(
        [FromBody] ReporteExportRequestDto request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var bytes = await reportExportService.GenerarPdfAsync(
            request.Kpis,
            request.Tickets,
            request.Inicio,
            request.Fin,
            cancellationToken);
        return File(bytes, "application/pdf", "Reporte_HSis.pdf");
    }
}
