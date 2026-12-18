#nullable enable
using ClosedXML.Excel;
using HSis.Contracts.DTOs;

namespace HSis.Logic.Services;

internal static class ReportExportExcelBuilder
{
    private static readonly string[] CabecerasTickets =
    [
        "Folio", "Usuario Emisor", "Departamento", "Estatus", "Prioridad",
        "Fecha de Alta", "Fecha de Atención", "Fecha de Cierre",
        "Personal de Seguimiento", "Descripción", "Solución"
    ];

    public static byte[] Construir(
        ReporteKpisDto kpis,
        IReadOnlyList<TicketDto> tickets,
        DateTime inicio,
        DateTime fin,
        CancellationToken cancellationToken)
    {
        using var workbook = new XLWorkbook();

        ConstruirHojaResumenKpis(workbook, kpis, inicio, fin);
        ConstruirHojaListadoTickets(workbook, tickets, cancellationToken);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static void ConstruirHojaResumenKpis(
        XLWorkbook workbook,
        ReporteKpisDto kpis,
        DateTime inicio,
        DateTime fin)
    {
        var ws = workbook.Worksheets.Add("Resumen KPIs");
        ws.ShowGridLines = false;

        EscribirEncabezadoResumen(ws, inicio, fin);
        EscribirTarjetasKpi(ws, kpis);
        EscribirTablaProductividad(ws, kpis.ProductividadTecnica);
        EscribirTablaDepartamentos(ws, kpis.DemandaDepartamentos);

        ws.Columns("B:J").AdjustToContents();
    }

    private static void EscribirEncabezadoResumen(IXLWorksheet ws, DateTime inicio, DateTime fin)
    {
        var cellTitle = ws.Cell("B2");
        cellTitle.Value = "HSis - Reporte de Incidencias y KPIs";
        cellTitle.Style.Font.FontSize = 16;
        cellTitle.Style.Font.Bold = true;
        cellTitle.Style.Font.FontColor = XLColor.FromHtml("#1F2937");

        var cellSub = ws.Cell("B3");
        cellSub.Value = $"Periodo del {inicio:dd/MM/yyyy} al {fin:dd/MM/yyyy} | Generado el {DateTime.Now:dd/MM/yyyy HH:mm}";
        cellSub.Style.Font.Italic = true;
        cellSub.Style.Font.FontColor = XLColor.FromHtml("#4B5563");
    }

    private static void EscribirTarjetasKpi(IXLWorksheet ws, ReporteKpisDto kpis)
    {
        string[] titulos = ["TICKETS CREADOS", "TICKETS RESUELTOS", "TASA DE CIERRE", "TIEMPO PROM. ATENCIÓN"];
        string[] valores = [kpis.TotalCreados.ToString(), kpis.TotalResueltos.ToString(), $"{kpis.TasaCierre:F1}%", $"{kpis.TiempoPromedioAtencionHoras:F1} Hrs"];
        string[] colores = ["#3B82F6", "#10B981", "#F59E0B", "#8B5CF6"];

        for (int i = 0; i < 4; i++)
        {
            var col = (char)('B' + i);
            var cellVal = ws.Cell($"{col}5");
            cellVal.Value = valores[i];
            cellVal.Style.Font.FontSize = 18;
            cellVal.Style.Font.Bold = true;
            cellVal.Style.Font.FontColor = XLColor.FromHtml(colores[i]);
            cellVal.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            var cellLbl = ws.Cell($"{col}6");
            cellLbl.Value = titulos[i];
            cellLbl.Style.Font.FontSize = 9;
            cellLbl.Style.Font.Bold = true;
            cellLbl.Style.Font.FontColor = XLColor.FromHtml("#9CA3AF");
            cellLbl.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            var range = ws.Range($"{col}5:{col}6");
            range.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetOutsideBorderColor(XLColor.FromHtml("#E5E7EB"));
            range.Style.Fill.SetBackgroundColor(XLColor.FromHtml("#F9FAFB"));
        }
    }

    private static void EscribirTablaProductividad(IXLWorksheet ws, IReadOnlyList<PersonalProductividadDto> productividad)
    {
        var title = ws.Cell("B9");
        title.Value = "Productividad del Personal Técnico";
        title.Style.Font.FontSize = 12;
        title.Style.Font.Bold = true;
        title.Style.Font.FontColor = XLColor.FromHtml("#111827");

        ws.Cell("B10").Value = "Técnico";
        ws.Cell("C10").Value = "Asignados";
        ws.Cell("D10").Value = "Resueltos";
        ws.Cell("E10").Value = "Tasa de Cierre";
        AplicarEstiloCabeceraTabla(ws.Range("B10:E10"), "#1F2937");

        var rowIdx = 11;
        foreach (var tech in productividad)
        {
            ws.Cell($"B{rowIdx}").Value = tech.Tecnico;
            ws.Cell($"C{rowIdx}").Value = tech.TicketsAsignados;
            ws.Cell($"D{rowIdx}").Value = tech.TicketsResueltos;
            ws.Cell($"E{rowIdx}").Value = tech.TasaCierre / 100.0;
            ws.Cell($"E{rowIdx}").Style.NumberFormat.Format = "0.0%";

            ws.Range($"B{rowIdx}:E{rowIdx}").Style.Border.SetBottomBorder(XLBorderStyleValues.Thin).Border.SetBottomBorderColor(XLColor.FromHtml("#F3F4F6"));
            ws.Cell($"C{rowIdx}").Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            ws.Cell($"D{rowIdx}").Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            ws.Cell($"E{rowIdx}").Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            rowIdx++;
        }
    }

    private static void EscribirTablaDepartamentos(IXLWorksheet ws, IReadOnlyList<DepartamentoMetricaDto> departamentos)
    {
        var title = ws.Cell("G9");
        title.Value = "Incidencias por Departamento";
        title.Style.Font.FontSize = 12;
        title.Style.Font.Bold = true;
        title.Style.Font.FontColor = XLColor.FromHtml("#111827");

        ws.Cell("G10").Value = "Departamento";
        ws.Cell("H10").Value = "Tickets";
        ws.Cell("I10").Value = "% Del Total";
        AplicarEstiloCabeceraTabla(ws.Range("G10:I10"), "#3B82F6");

        var rowIdx = 11;
        foreach (var dpto in departamentos)
        {
            ws.Cell($"G{rowIdx}").Value = dpto.Departamento;
            ws.Cell($"H{rowIdx}").Value = dpto.TotalTickets;
            ws.Cell($"I{rowIdx}").Value = dpto.PorcentajeDelTotal / 100.0;
            ws.Cell($"I{rowIdx}").Style.NumberFormat.Format = "0.0%";

            ws.Range($"G{rowIdx}:I{rowIdx}").Style.Border.SetBottomBorder(XLBorderStyleValues.Thin).Border.SetBottomBorderColor(XLColor.FromHtml("#F3F4F6"));
            ws.Cell($"H{rowIdx}").Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            ws.Cell($"I{rowIdx}").Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            rowIdx++;
        }
    }

    private static void ConstruirHojaListadoTickets(
        XLWorkbook workbook,
        IReadOnlyList<TicketDto> tickets,
        CancellationToken cancellationToken)
    {
        var ws = workbook.Worksheets.Add("Listado de Tickets");
        ws.ShowGridLines = true;

        for (int i = 0; i < CabecerasTickets.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = CabecerasTickets[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.SetBackgroundColor(XLColor.FromHtml("#1F2937"));
            cell.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        }

        var rowIdx = 2;
        foreach (var ticket in tickets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            EscribirFilaTicket(ws, rowIdx, ticket);
            rowIdx++;
        }

        ws.Range(1, 1, rowIdx - 1, CabecerasTickets.Length).SetAutoFilter();
        ws.Columns().AdjustToContents();
    }

    private static void EscribirFilaTicket(IXLWorksheet ws, int rowIdx, TicketDto ticket)
    {
        ws.Cell(rowIdx, 1).Value = ticket.IdTicket;
        ws.Cell(rowIdx, 2).Value = ticket.NombreUsuario;
        ws.Cell(rowIdx, 3).Value = ticket.DepartamentoUsuario;

        AplicarEstiloEstatus(ws.Cell(rowIdx, 4), ticket.Estatus);

        ws.Cell(rowIdx, 5).Value = ticket.Prioridad ?? "N/A";
        ws.Cell(rowIdx, 5).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        EscribirFechaCelda(ws.Cell(rowIdx, 6), ticket.FechaAlta);
        EscribirFechaCelda(ws.Cell(rowIdx, 7), ticket.FechaAtencion);
        EscribirFechaCelda(ws.Cell(rowIdx, 8), ticket.FechaCierre);

        ws.Cell(rowIdx, 9).Value = string.IsNullOrWhiteSpace(ticket.NombreTecnico) ? "Sin Asignar" : ticket.NombreTecnico;
        ws.Cell(rowIdx, 10).Value = ticket.Descripcion ?? "N/A";
        ws.Cell(rowIdx, 11).Value = ticket.Solucion ?? "N/A";

        ws.Range(rowIdx, 1, rowIdx, CabecerasTickets.Length).Style.Border
            .SetBottomBorder(XLBorderStyleValues.Thin)
            .Border.SetBottomBorderColor(XLColor.FromHtml("#E5E7EB"));
    }

    private static void AplicarEstiloCabeceraTabla(IXLRange range, string hexColor)
    {
        range.Style.Font.Bold = true;
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Fill.SetBackgroundColor(XLColor.FromHtml(hexColor));
        range.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
    }

    private static void AplicarEstiloEstatus(IXLCell cellStatus, string? estatus)
    {
        cellStatus.Value = estatus ?? "N/A";
        var (fondo, texto) = estatus switch
        {
            "Cerrado" => ("#D1FAE5", "#065F46"),
            "Abierto" or "Reabierto" => ("#FEE2E2", "#991B1B"),
            _ => ("#FEF3C7", "#92400E")
        };

        cellStatus.Style.Fill.SetBackgroundColor(XLColor.FromHtml(fondo));
        cellStatus.Style.Font.FontColor = XLColor.FromHtml(texto);
        cellStatus.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
    }

    private static void EscribirFechaCelda(IXLCell cell, DateTime? fecha)
    {
        if (!fecha.HasValue)
        {
            return;
        }

        cell.Value = fecha.Value;
        cell.Style.NumberFormat.Format = "dd/MM/yyyy HH:mm";
    }
}
