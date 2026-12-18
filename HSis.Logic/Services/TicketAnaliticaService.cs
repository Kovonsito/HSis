#nullable enable
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;
using HSis.Data.Models;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;

namespace HSis.Logic.Services;

internal sealed class TicketAnaliticaService(
    IDbContextFactory<HSisDbContext> dbContextFactory,
    IMapper mapper)
{
    private static DateTime ObtenerLimiteSla() => DateTime.Now.AddHours(-48);

    public async Task<ReporteKpisDto> ObtenerReporteKpisAsync(
        DateTime inicio,
        DateTime fin,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var inicioDelDia = inicio.Date;
        var finDelDia = fin.Date.AddDays(1).AddTicks(-1);

        var tickets = await db.Tickets
            .AsNoTracking()
            .Include(t => t.Usuario)
                .ThenInclude(u => u.Departamento)
            .Include(t => t.Tecnico)
            .Where(t => t.FechaAlta >= inicioDelDia && t.FechaAlta <= finDelDia)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var totalCreados = tickets.Count;
        var totalResueltos = tickets.Count(t => t.Estatus == ConstantesEstatus.CERRADO);
        var tasaCierre = totalCreados > 0 ? (double)totalResueltos / totalCreados * 100 : 0;
        var tiempoPromedio = CalcularTiempoPromedioAtencion(tickets);

        return new ReporteKpisDto
        {
            TotalCreados = totalCreados,
            TotalResueltos = totalResueltos,
            TasaCierre = Math.Round(tasaCierre, 2),
            TiempoPromedioAtencionHoras = Math.Round(tiempoPromedio, 2),
            ProductividadTecnica = CalcularProductividadTecnica(tickets),
            DemandaUsuarios = CalcularDemandaUsuarios(tickets),
            DemandaDepartamentos = CalcularDemandaDepartamentos(tickets, totalCreados),
            AnalisisTemporal = CalcularAnalisisTemporal(tickets, inicioDelDia, finDelDia)
        };
    }

    public async Task<double> ObtenerPromedioCalificacionTecnicoAsync(
        int idTecnico,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var calificaciones = await db.Tickets
            .AsNoTracking()
            .Where(t => t.IdTecnico == idTecnico && t.Calificacion.HasValue)
            .Select(t => t.Calificacion!.Value)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return calificaciones.Count == 0 ? 0.0 : calificaciones.Average();
    }

    public async Task<IReadOnlyList<TicketDto>> ObtenerFeedbackTecnicoAsync(
        int idTecnico,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var tickets = await db.Tickets
            .AsNoTracking()
            .Where(t => t.IdTecnico == idTecnico && t.Calificacion.HasValue)
            .Include(t => t.Usuario)
            .OrderByDescending(t => t.FechaEvaluacion)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return mapper.Map<List<TicketDto>>(tickets);
    }

    public async Task<DashboardResumenDto> ObtenerResumenDashboardAsync(
        int? idTecnico = null,
        DateTime? fechaInicio = null,
        DateTime? fechaFin = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var query = db.Tickets.AsNoTracking();
        if (idTecnico is > 0)
        {
            query = query.Where(t => t.IdTecnico == idTecnico.Value);
        }

        var datos = await query
            .Select(t => new ResumenTicketItem(t.Estatus, t.IdTecnico, t.FechaAlta, t.Calificacion))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return CalcularResumenDashboard(datos, ObtenerLimiteSla(), fechaInicio, fechaFin);
    }

    public async Task<IndicadoresTecnicoDto> ObtenerIndicadoresTecnicoAsync(
        int idTecnico,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var datos = await db.Tickets
            .AsNoTracking()
            .Where(t => t.IdTecnico == idTecnico || (t.Estatus == ConstantesEstatus.ABIERTO && t.IdTecnico == null))
            .Select(t => new ResumenTicketItem(t.Estatus, t.IdTecnico, t.FechaAlta, t.Calificacion))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return CalcularIndicadoresTecnico(datos, idTecnico, ObtenerLimiteSla());
    }

    public async Task<ResumenClienteDto> ObtenerResumenClienteAsync(
        int idUsuario,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var tickets = await db.Tickets
            .AsNoTracking()
            .Where(t => t.IdUsuario == idUsuario)
            .Include(t => t.Usuario)
            .OrderByDescending(t => t.FechaAlta)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var ticketsDto = mapper.Map<List<TicketDto>>(tickets);
        var activos = ticketsDto.Count(t => t.Estatus != ConstantesEstatus.CERRADO);
        var cerrados = ticketsDto.Count(t => t.Estatus == ConstantesEstatus.CERRADO);
        var fechaPrimerTicket = tickets.Where(t => t.FechaAlta.HasValue).Min(t => (DateTime?)t.FechaAlta);

        return new ResumenClienteDto(activos, cerrados, ticketsDto, fechaPrimerTicket);
    }

    private static double CalcularTiempoPromedioAtencion(IReadOnlyList<Ticket> tickets)
    {
        var atendidos = tickets.Where(t => t.FechaAtencion.HasValue && t.FechaAlta.HasValue).ToList();
        return atendidos.Count > 0
            ? atendidos.Average(t => (t.FechaAtencion!.Value - t.FechaAlta!.Value).TotalHours)
            : 0;
    }

    private static List<PersonalProductividadDto> CalcularProductividadTecnica(IReadOnlyList<Ticket> tickets)
        => tickets
            .GroupBy(t => t.IdTecnico)
            .Select(g =>
            {
                var asignados = g.Count();
                var resueltos = g.Count(t => t.Estatus == ConstantesEstatus.CERRADO);
                return new PersonalProductividadDto
                {
                    Tecnico = g.First().Tecnico?.Nombre ?? "Sin Asignar",
                    TicketsAsignados = asignados,
                    TicketsResueltos = resueltos,
                    TasaCierre = asignados > 0 ? (double)resueltos / asignados * 100 : 0
                };
            })
            .OrderByDescending(p => p.TicketsResueltos)
            .ToList();

    private static List<UsuarioDemandaDto> CalcularDemandaUsuarios(IReadOnlyList<Ticket> tickets)
        => tickets
            .GroupBy(t => t.IdUsuario)
            .Select(g =>
            {
                var creados = g.Count();
                var resueltos = g.Count(t => t.Estatus == ConstantesEstatus.CERRADO);
                return new UsuarioDemandaDto
                {
                    Usuario = g.First().Usuario?.Nombre ?? "Desconocido",
                    TicketsCreados = creados,
                    TicketsResueltos = resueltos,
                    TicketsPendientes = creados - resueltos
                };
            })
            .OrderByDescending(d => d.TicketsCreados)
            .Take(10)
            .ToList();

    private static List<DepartamentoMetricaDto> CalcularDemandaDepartamentos(
        IReadOnlyList<Ticket> tickets,
        int totalCreados)
        => tickets
            .GroupBy(t => t.Usuario?.Departamento?.Nombre ?? "Sin Departamento")
            .Select(g =>
            {
                var total = g.Count();
                return new DepartamentoMetricaDto
                {
                    Departamento = g.Key,
                    TotalTickets = total,
                    AltaPrioridad = g.Count(t => t.Prioridad is "Alta" or "Urgente"),
                    PorcentajeDelTotal = totalCreados > 0 ? (double)total / totalCreados * 100 : 0
                };
            })
            .OrderByDescending(d => d.TotalTickets)
            .ToList();

    private static List<AnalisisTemporalDto> CalcularAnalisisTemporal(
        IReadOnlyList<Ticket> tickets,
        DateTime inicioDelDia,
        DateTime finDelDia)
    {
        var formato = (finDelDia - inicioDelDia).TotalDays <= 31 ? "dd/MM/yyyy" : "yyyy-MM (MMMM)";
        return tickets
            .Where(t => t.FechaAlta.HasValue)
            .GroupBy(t => t.FechaAlta!.Value.ToString(formato))
            .Select(g => new AnalisisTemporalDto { Periodo = g.Key, Cantidad = g.Count() })
            .OrderBy(a => a.Periodo)
            .ToList();
    }

    private static DashboardResumenDto CalcularResumenDashboard(
        IReadOnlyList<ResumenTicketItem> datos,
        DateTime fechaLimiteSla,
        DateTime? fechaInicio,
        DateTime? fechaFin)
    {
        int nuevos = 0, urgentes = 0, enProceso = 0, reabiertos = 0, cerrados = 0;
        int sumaCalificaciones = 0, countCalificaciones = 0;
        DateTime? fechaPrimerTicket = null;

        foreach (var t in datos)
        {
            fechaPrimerTicket = ActualizarFechaMinima(fechaPrimerTicket, t.FechaAlta);
            AcumularOperativosDashboard(t, fechaLimiteSla, ref nuevos, ref urgentes, ref enProceso, ref reabiertos);

            if (!EstaDentroDeRango(t.FechaAlta, fechaInicio, fechaFin))
            {
                continue;
            }

            if (t.Estatus == ConstantesEstatus.CERRADO) cerrados++;
            if (t.Calificacion.HasValue)
            {
                sumaCalificaciones += t.Calificacion.Value;
                countCalificaciones++;
            }
        }

        return new DashboardResumenDto
        {
            TotalNuevos = nuevos,
            TotalUrgentes = urgentes,
            TotalEnProceso = enProceso,
            TotalCerrados = cerrados,
            TotalReabiertos = reabiertos,
            TotalPendientes = nuevos + urgentes + enProceso + reabiertos,
            PromedioCalificacion = countCalificaciones > 0 ? Math.Round((double)sumaCalificaciones / countCalificaciones, 1) : 0.0,
            FechaPrimerTicket = fechaPrimerTicket
        };
    }

    private static void AcumularOperativosDashboard(
        ResumenTicketItem t,
        DateTime fechaLimiteSla,
        ref int nuevos,
        ref int urgentes,
        ref int enProceso,
        ref int reabiertos)
    {
        if (t.Estatus == ConstantesEstatus.ABIERTO && t.FechaAlta.HasValue)
        {
            if (t.FechaAlta.Value < fechaLimiteSla) urgentes++;
            else if (t.IdTecnico == null) nuevos++;
            return;
        }

        if (t.Estatus == ConstantesEstatus.EN_PROCESO) enProceso++;
        else if (t.Estatus == ConstantesEstatus.REABIERTO) reabiertos++;
    }

    private static IndicadoresTecnicoDto CalcularIndicadoresTecnico(
        IReadOnlyList<ResumenTicketItem> datos,
        int idTecnico,
        DateTime fechaLimiteSla)
    {
        int asignados = 0, disponibles = 0, cerrados = 0, urgentes = 0;
        int sumaCalificaciones = 0, countCalificaciones = 0;
        DateTime? fechaPrimerTicket = null;

        foreach (var t in datos)
        {
            fechaPrimerTicket = ActualizarFechaMinima(fechaPrimerTicket, t.FechaAlta);

            if (t.IdTecnico == idTecnico)
            {
                if (t.Estatus == ConstantesEstatus.CERRADO) cerrados++;
                else asignados++;

                if (t.Calificacion.HasValue)
                {
                    sumaCalificaciones += t.Calificacion.Value;
                    countCalificaciones++;
                }
            }
            else if (t.Estatus == ConstantesEstatus.ABIERTO && t.IdTecnico == null)
            {
                disponibles++;
            }

            if (t.Estatus == ConstantesEstatus.ABIERTO && t.FechaAlta.HasValue && t.FechaAlta.Value < fechaLimiteSla)
            {
                urgentes++;
            }
        }

        var promedio = countCalificaciones > 0 ? Math.Round((double)sumaCalificaciones / countCalificaciones, 1) : 0.0;
        return new IndicadoresTecnicoDto(asignados, disponibles, cerrados, promedio, fechaPrimerTicket, urgentes);
    }

    private static DateTime? ActualizarFechaMinima(DateTime? actual, DateTime? candidata)
        => candidata.HasValue && (!actual.HasValue || candidata.Value < actual.Value)
            ? candidata.Value
            : actual;

    private static bool EstaDentroDeRango(DateTime? fecha, DateTime? inicio, DateTime? fin)
        => (!inicio.HasValue || (fecha.HasValue && fecha.Value >= inicio.Value))
        && (!fin.HasValue || (fecha.HasValue && fecha.Value <= fin.Value));

    private sealed record ResumenTicketItem(
        string? Estatus,
        int? IdTecnico,
        DateTime? FechaAlta,
        int? Calificacion);
}
