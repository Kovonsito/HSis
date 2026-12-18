#nullable enable
using HSis.Contracts.DTOs;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HSis.Logic.Services;

internal static class ReportExportPdfBuilder
{
    public static byte[] Construir(ReporteKpisDto kpis, DateTime inicio, DateTime fin)
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.5f, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(9).FontFamily("Segoe UI").FontColor(Colors.Grey.Darken3));

                page.Header().Element(header => ConstruirCabecera(header, inicio, fin));
                page.Content().PaddingVertical(1, Unit.Centimetre).Element(content => ConstruirContenido(content, kpis));
                page.Footer().Element(ConstruirPiePagina);
            });
        });

        return document.GeneratePdf();
    }

    private static void ConstruirCabecera(IContainer container, DateTime inicio, DateTime fin)
    {
        container.Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text("HSis - MÓDULO DE TICKETS").FontSize(14).Bold().FontColor(Colors.Blue.Medium);
                col.Item().Text("Reporte Ejecutivo de Incidencias").FontSize(10).Italic();
            });

            row.ConstantItem(150).Column(col =>
            {
                col.Item().AlignRight().Text($"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8).FontColor(Colors.Grey.Medium);
                col.Item().AlignRight().Text($"Rango: {inicio:dd/MM/yyyy} - {fin:dd/MM/yyyy}").FontSize(8).FontColor(Colors.Grey.Medium);
            });
        });
    }

    private static void ConstruirContenido(IContainer container, ReporteKpisDto kpis)
    {
        container.Column(col =>
        {
            col.Spacing(15);
            col.Item().Element(c => ConstruirTarjetasKpi(c, kpis));
            col.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten2);
            col.Item().Element(c => ConstruirTablaProductividad(c, kpis.ProductividadTecnica));
            col.Item().PaddingTop(10).Element(c => ConstruirTablaDepartamentos(c, kpis.DemandaDepartamentos));
            col.Item().PaddingTop(10).Element(c => ConstruirTablaUsuarios(c, kpis.DemandaUsuarios));
        });
    }

    private static void ConstruirTarjetasKpi(IContainer container, ReporteKpisDto kpis)
    {
        container.Row(row =>
        {
            row.Spacing(10);
            AgregarTarjetaKpi(row, "TICKETS CREADOS", kpis.TotalCreados.ToString(), Colors.Blue.Medium);
            AgregarTarjetaKpi(row, "TICKETS RESUELTOS", kpis.TotalResueltos.ToString(), Colors.Green.Medium);
            AgregarTarjetaKpi(row, "TASA DE CIERRE", $"{kpis.TasaCierre:F1}%", Colors.Orange.Medium);
            AgregarTarjetaKpi(row, "TIEMPO PROM. ATN", $"{kpis.TiempoPromedioAtencionHoras:F1} Hrs", Colors.Purple.Medium);
        });
    }

    private static void AgregarTarjetaKpi(RowDescriptor row, string titulo, string valor, string color)
    {
        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Background(Colors.Grey.Lighten4).Padding(8).Column(c =>
        {
            c.Item().AlignCenter().Text(titulo).FontSize(8).Bold().FontColor(Colors.Grey.Medium);
            c.Item().AlignCenter().Text(valor).FontSize(16).Bold().FontColor(color);
        });
    }

    private static void ConstruirTablaProductividad(IContainer container, IReadOnlyList<PersonalProductividadDto> productividad)
    {
        container.Column(col =>
        {
            col.Item().Text("Productividad del Personal Técnico").FontSize(11).Bold().FontColor(Colors.Blue.Darken2);
            col.Item().Table(table =>
            {
                DefinirColumnasTabla4(table);
                table.Header(header =>
                {
                    AgregarCabeceraCelda(header, "Nombre Técnico", Colors.Grey.Darken3, centrar: false);
                    AgregarCabeceraCelda(header, "Asignados", Colors.Grey.Darken3, centrar: true);
                    AgregarCabeceraCelda(header, "Resueltos", Colors.Grey.Darken3, centrar: true);
                    AgregarCabeceraCelda(header, "Tasa de Cierre", Colors.Grey.Darken3, centrar: true);
                });

                bool alternado = false;
                foreach (var tech in productividad)
                {
                    var bgColor = alternado ? Colors.Grey.Lighten4 : Colors.White;
                    table.Cell().Background(bgColor).Padding(4).Text(tech.Tecnico);
                    table.Cell().Background(bgColor).Padding(4).AlignCenter().Text(tech.TicketsAsignados.ToString());
                    table.Cell().Background(bgColor).Padding(4).AlignCenter().Text(tech.TicketsResueltos.ToString());
                    table.Cell().Background(bgColor).Padding(4).AlignCenter().Text($"{tech.TasaCierre:F1}%");
                    alternado = !alternado;
                }
            });
        });
    }

    private static void ConstruirTablaDepartamentos(IContainer container, IReadOnlyList<DepartamentoMetricaDto> departamentos)
    {
        container.Column(col =>
        {
            col.Item().Text("Demanda y Distribución por Departamento").FontSize(11).Bold().FontColor(Colors.Blue.Darken2);
            col.Item().Table(table =>
            {
                DefinirColumnasTabla4(table);
                table.Header(header =>
                {
                    AgregarCabeceraCelda(header, "Departamento", Colors.Blue.Lighten1, centrar: false);
                    AgregarCabeceraCelda(header, "Tickets", Colors.Blue.Lighten1, centrar: true);
                    AgregarCabeceraCelda(header, "Prioridad Alta", Colors.Blue.Lighten1, centrar: true);
                    AgregarCabeceraCelda(header, "% Del Total", Colors.Blue.Lighten1, centrar: true);
                });

                bool alternado = false;
                foreach (var dpto in departamentos)
                {
                    var bgColor = alternado ? Colors.Grey.Lighten4 : Colors.White;
                    table.Cell().Background(bgColor).Padding(4).Text(dpto.Departamento);
                    table.Cell().Background(bgColor).Padding(4).AlignCenter().Text(dpto.TotalTickets.ToString());
                    table.Cell().Background(bgColor).Padding(4).AlignCenter().Text(dpto.AltaPrioridad.ToString());
                    table.Cell().Background(bgColor).Padding(4).AlignCenter().Text($"{dpto.PorcentajeDelTotal:F1}%");
                    alternado = !alternado;
                }
            });
        });
    }

    private static void ConstruirTablaUsuarios(IContainer container, IReadOnlyList<UsuarioDemandaDto> usuarios)
    {
        container.Column(col =>
        {
            col.Item().Text("Mayores Demandantes (Top 10 Usuarios)").FontSize(11).Bold().FontColor(Colors.Blue.Darken2);
            col.Item().Table(table =>
            {
                DefinirColumnasTabla4(table);
                table.Header(header =>
                {
                    header.Cell().Background(Colors.Grey.Lighten2).Padding(4).Text("Usuario").Bold();
                    header.Cell().Background(Colors.Grey.Lighten2).Padding(4).AlignCenter().Text("Creados").Bold();
                    header.Cell().Background(Colors.Grey.Lighten2).Padding(4).AlignCenter().Text("Resueltos").Bold();
                    header.Cell().Background(Colors.Grey.Lighten2).Padding(4).AlignCenter().Text("Pendientes").Bold();
                });

                bool alternado = false;
                foreach (var usr in usuarios)
                {
                    var bgColor = alternado ? Colors.Grey.Lighten4 : Colors.White;
                    table.Cell().Background(bgColor).Padding(4).Text(usr.Usuario);
                    table.Cell().Background(bgColor).Padding(4).AlignCenter().Text(usr.TicketsCreados.ToString());
                    table.Cell().Background(bgColor).Padding(4).AlignCenter().Text(usr.TicketsResueltos.ToString());
                    table.Cell().Background(bgColor).Padding(4).AlignCenter().Text(usr.TicketsPendientes.ToString());
                    alternado = !alternado;
                }
            });
        });
    }

    private static void ConstruirPiePagina(IContainer container)
    {
        container.Row(row =>
        {
            row.RelativeItem().Text("HSis - Sistema Integrado de Gestión Operativa").FontSize(8).FontColor(Colors.Grey.Medium);
            row.ConstantItem(50).AlignRight().Text(x =>
            {
                x.CurrentPageNumber();
                x.Span(" / ");
                x.TotalPages();
            });
        });
    }

    private static void DefinirColumnasTabla4(TableDescriptor table)
    {
        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn(3);
            columns.RelativeColumn(1);
            columns.RelativeColumn(1);
            columns.RelativeColumn(1);
        });
    }

    private static void AgregarCabeceraCelda(
        TableCellDescriptor header,
        string texto,
        string backgroundColor,
        bool centrar)
    {
        var cell = header.Cell().Background(backgroundColor).Padding(5);
        if (centrar)
        {
            cell.AlignCenter().Text(texto).Bold().FontColor(Colors.White);
        }
        else
        {
            cell.Text(texto).Bold().FontColor(Colors.White);
        }
    }
}
