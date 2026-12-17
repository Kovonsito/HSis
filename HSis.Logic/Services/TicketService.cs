using HSis.Contracts.Services;
using HSis.Data.Models;
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;
using HSis.Logic.Exceptions;
using HSis.Logic.Helpers;
using Mapster;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HSis.Logic.Services
{
    public sealed class TicketService(
        IDbContextFactory<HSisDbContext> dbContextFactory,
        IMapper mapper,
        FluentValidation.IValidator<TicketCreateDto> createValidator,
        FluentValidation.IValidator<TicketUpdateDto> updateValidator,
        INotificacionDestinatariosService? notificationRecipients = null,
        IServerNotificationDispatcher? notificationDispatcher = null,
        ILogger<TicketService>? logger = null,
        NotificacionTicketCoordinator? notificationTicketCoordinator = null) : ITicketService
    {
        private readonly IDbContextFactory<HSisDbContext> dbContextFactory = dbContextFactory;
        private readonly IMapper mapper = mapper;
        private readonly FluentValidation.IValidator<TicketCreateDto> createValidator = createValidator;
        private readonly FluentValidation.IValidator<TicketUpdateDto> updateValidator = updateValidator;
        private readonly INotificacionDestinatariosService? notificationRecipients = notificationRecipients;
        private readonly IServerNotificationDispatcher? notificationDispatcher = notificationDispatcher;
        private readonly ILogger<TicketService>? logger = logger;
        private readonly NotificacionTicketCoordinator? notificationTicketCoordinator = notificationTicketCoordinator;

        private static DateTime ObtenerLimiteSLA()
        {
            return DateTime.Now.AddHours(-48);
        }

        // Obtener todos los tickets - Async

        public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsAsync(CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            return mapper.Map<List<TicketDto>>(await db.Tickets
                .AsNoTracking()
                .Include(t => t.Usuario)
                .Include(t => t.Tecnico)
                .ToListAsync(cancellationToken).ConfigureAwait(false));
        }

        // Obtener un ticket por su id - Async
        public async Task<TicketDto?> ObtenerTicketPorIdAsync(int id, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            var ticket = await db.Tickets
                .AsNoTracking()
                .Include(t => t.Usuario)
                .ThenInclude(u => u.Departamento)
                .Include(t => t.Tecnico)
                .FirstOrDefaultAsync(t => t.IdTicket == id, cancellationToken).ConfigureAwait(false);
            return ticket is null ? null : mapper.Map<TicketDto>(ticket);
        }

        // Obtener tickets filtrados por SLA (urgentes/no urgentes) - Async
        public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsPorSLAAsync(bool esUrgente, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            DateTime fechaLimite = ObtenerLimiteSLA();

            var query = db.Tickets.AsNoTracking().ApplySlaFilter(esUrgente, fechaLimite);

            return mapper.Map<List<TicketDto>>(await query
                .Include(t => t.Usuario)
                .Include(t => t.Tecnico)
                .ToListAsync(cancellationToken).ConfigureAwait(false));
        }

        // Obtener tickets por estatus - Async
        public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsPorEstatusAsync(string estatus, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            return mapper.Map<List<TicketDto>>(await db.Tickets
                .AsNoTracking()
                .Where(t => t.Estatus == estatus)
                .Include(t => t.Usuario)
                .Include(t => t.Tecnico)
                .ToListAsync(cancellationToken).ConfigureAwait(false));
        }

        // Contar tickets por SLA - Async
        public async Task<int> ObtenerCountTicketsPorSLAAsync(bool esUrgente, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            DateTime fechaLimite = ObtenerLimiteSLA();

            return await db.Tickets.AsNoTracking().ApplySlaFilter(esUrgente, fechaLimite).CountAsync(cancellationToken).ConfigureAwait(false);
        }

        // Contar tickets por estatus - Async
        public async Task<int> ObtenerCountTicketsPorEstatusAsync(string estatus, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            return await db.Tickets.AsNoTracking().CountAsync(t => t.Estatus == estatus, cancellationToken).ConfigureAwait(false);
        }

        // Obtener historial de cambios de un ticket - Async
        public async Task<IReadOnlyList<HistorialCambiosDto>> ObtenerHistorialPorTicketAsync(int idTicket, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            return await db.HistorialCambiosTickets
                .AsNoTracking()
                .Include(h => h.UsuarioCambio)
                .Where(h => h.IdTicket == idTicket)
                .OrderByDescending(h => h.FechaMovimiento)
                .Select(h => new HistorialCambiosDto
                {
                    IdTicket = h.IdTicket,
                    UsuarioCambio = h.UsuarioCambio.Nombre ?? "-",
                    FechaMovimiento = h.FechaMovimiento,
                    CampoModificado = h.CampoModificado,
                    ValorAnterior = h.ValorAnterior ?? "-",
                    ValorNuevo = h.ValorNuevo ?? "-"
                })
                .ToListAsync(cancellationToken).ConfigureAwait(false);
        }

        // Actualizar ticket
        public async Task ActualizarTicketAsync(TicketUpdateDto ticketDto, CancellationToken cancellationToken = default)
        {
            var validacionResult = await updateValidator.ValidateAsync(ticketDto, cancellationToken).ConfigureAwait(false);
            if (!validacionResult.IsValid) throw new FluentValidation.ValidationException(validacionResult.Errors);

            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

            var ticketTracked = await db.Tickets.FindAsync([ticketDto.IdTicket], cancellationToken).ConfigureAwait(false)
                ?? throw new TicketNotFoundException(ticketDto.IdTicket);

            var estadoAnterior = CrearEstadoNotificacion(ticketTracked);

            if (ticketDto.Estatus == ConstantesEstatus.REABIERTO)
            {
                ticketDto.FechaCierre = null;
            }
            else if (ticketDto.Estatus == ConstantesEstatus.EN_PROCESO && ticketTracked.FechaAtencion == null && ticketDto.FechaAtencion == null)
            {
                ticketDto.FechaAtencion = DateTime.Now;
            }
            else if (ticketDto.Estatus == ConstantesEstatus.CERRADO && ticketDto.FechaCierre == null)
            {
                ticketDto.FechaCierre = DateTime.Now;
            }
            else if (ticketDto.Estatus == ConstantesEstatus.ABIERTO)
            {
                ticketDto.FechaAtencion = null;
                ticketDto.FechaCierre = null;
            }

            IReadOnlyList<NotificacionTicketPendiente> notificacionesPendientes = [];
            await DbTransactionHelper.EjecutarAsync(db, async () =>
            {
                mapper.Map(ticketDto, ticketTracked);

                if (notificationTicketCoordinator is not null)
                {
                    notificacionesPendientes = await notificationTicketCoordinator.DetectarCambiosAsync(
                        estadoAnterior,
                        ticketTracked,
                        cancellationToken).ConfigureAwait(false);

                    db.Notificaciones.AddRange(
                        notificacionesPendientes.SelectMany(notificacion =>
                            notificacion.Destinatarios.Select(idUsuario => NotificacionFactory.Crear(
                                idUsuario,
                                notificacion.TicketId,
                                notificacion.Tipo,
                                notificacion.Mensaje))));
                }

                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }, logger, cancellationToken).ConfigureAwait(false);

            foreach (var notificacion in notificacionesPendientes)
            {
                await PublicarNotificacionSeguraAsync(
                    dispatcher => dispatcher.NotifyTicketChangeAsync(
                        notificacion.Destinatarios,
                        notificacion.TicketId,
                        notificacion.Tipo,
                        notificacion.Mensaje),
                    notificacion.Tipo,
                    notificacion.TicketId).ConfigureAwait(false);
            }
        }

        // Obtener tickets por usuario - Async
        public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsPorUsuarioAsync(int idUsuario, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            return mapper.Map<List<TicketDto>>(await db.Tickets
                .AsNoTracking()
                .Where(t => t.IdUsuario == idUsuario)
                .Include(t => t.Tecnico)
                .OrderByDescending(t => t.FechaAlta)
                .ToListAsync(cancellationToken).ConfigureAwait(false));
        }

        private static Ticket CrearEstadoNotificacion(Ticket ticket)
            => new()
            {
                IdTicket = ticket.IdTicket,
                IdUsuario = ticket.IdUsuario,
                IdTecnico = ticket.IdTecnico,
                Estatus = ticket.Estatus,
                Prioridad = ticket.Prioridad,
                Solucion = ticket.Solucion
            };

        // Obtener tickets asignados a un técnico (no cerrados) - Async
        public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsAsignadosATecnicoAsync(int idTecnico, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            return mapper.Map<List<TicketDto>>(await db.Tickets
                .AsNoTracking()
                .Where(t => t.IdTecnico == idTecnico && t.Estatus != ConstantesEstatus.CERRADO)
                .Include(t => t.Usuario)
                .OrderByDescending(t => t.FechaAlta)
                .ToListAsync(cancellationToken).ConfigureAwait(false));
        }

        // Obtener tickets cerrados por un técnico - Async
        public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsCerradosPorTecnicoAsync(int idTecnico, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            return mapper.Map<List<TicketDto>>(await db.Tickets
                .AsNoTracking()
                .Where(t => t.IdTecnico == idTecnico && t.Estatus == ConstantesEstatus.CERRADO)
                .Include(t => t.Usuario)
                .OrderByDescending(t => t.FechaCierre)
                .ToListAsync(cancellationToken).ConfigureAwait(false));
        }

        // Obtener tickets disponibles (abiertos sin técnico asignado) - Async
        public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsDisponiblesAsync(CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            return mapper.Map<List<TicketDto>>(await db.Tickets
                .AsNoTracking()
                .Where(t => t.Estatus == ConstantesEstatus.ABIERTO && t.IdTecnico == null)
                .Include(t => t.Usuario)
                .OrderByDescending(t => t.FechaAlta)
                .ToListAsync(cancellationToken).ConfigureAwait(false));
        }

        // Crear un nuevo ticket - Async
        public async Task<TicketDto> CrearTicketAsync(TicketCreateDto ticketDto, CancellationToken cancellationToken = default)
        {
            var validacionResult = await createValidator.ValidateAsync(ticketDto, cancellationToken).ConfigureAwait(false);
            if (!validacionResult.IsValid) throw new FluentValidation.ValidationException(validacionResult.Errors);

            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

            var nuevoTicket = mapper.Map<Ticket>(ticketDto);
            nuevoTicket.FechaAlta = DateTime.Now;
            nuevoTicket.Estatus = ConstantesEstatus.ABIERTO;

            IReadOnlyList<int> destinatarios = [];
            var recipientsService = notificationRecipients;
            await DbTransactionHelper.EjecutarAsync(db, async () =>
            {
                db.Tickets.Add(nuevoTicket);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                destinatarios = recipientsService is null
                    ? []
                    : await recipientsService.ObtenerDestinatariosNuevoTicketAsync(cancellationToken).ConfigureAwait(false);

                if (destinatarios.Count > 0)
                {
                    var mensaje = NotificacionFactory.CrearMensajeNuevoTicket(
                        nuevoTicket.IdTicket,
                        nuevoTicket.IdTicket.ToString(),
                        nuevoTicket.Descripcion ?? string.Empty);
                    db.Notificaciones.AddRange(destinatarios.Select(idUsuario => NotificacionFactory.Crear(
                        idUsuario,
                        nuevoTicket.IdTicket,
                        ConstantesTiposNotificacion.NuevoTicket,
                        mensaje)));
                    await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }
            }, logger, cancellationToken).ConfigureAwait(false);

            await PublicarNotificacionSeguraAsync(
                dispatcher => dispatcher.NotifyTicketCreatedAsync(
                    nuevoTicket.IdTicket,
                    nuevoTicket.IdTicket.ToString(),
                    nuevoTicket.Descripcion ?? string.Empty),
                "creación de ticket",
                nuevoTicket.IdTicket).ConfigureAwait(false);

            return mapper.Map<TicketDto>(nuevoTicket);
        }

        // Lógica de dominio: Transiciones de estatus permitidas (SRP)
        public static List<string> ObtenerEstatusPermitidos(int idRolUsuario, string estatusActual)
            => ReglasEstatusTicket.ObtenerEstatusPermitidos(idRolUsuario, estatusActual);

        // Obtener tickets filtrados dinámicamente - Async
        public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsFiltradosAsync(TicketFilterDto filtros, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            var query = db.Tickets
                .AsNoTracking()
                .Include(t => t.Usuario)
                .Include(t => t.Tecnico)
                .ApplyFilters(filtros);

            return mapper.Map<List<TicketDto>>(await query.OrderByDescending(t => t.FechaAlta).ToListAsync(cancellationToken).ConfigureAwait(false));
        }

        // Obtener tickets filtrados y paginados dinámicamente - Async
        public async Task<PaginatedResultDto<TicketDto>> ObtenerTicketsFiltradosPaginadosAsync(
            TicketFilterDto filtros,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            var baseQuery = db.Tickets
                .AsNoTracking()
                .ApplyFilters(filtros);

            var totalCount = await baseQuery.CountAsync(cancellationToken).ConfigureAwait(false);
            var items = await baseQuery
                .Include(t => t.Usuario)
                .Include(t => t.Tecnico)
                .OrderByDescending(t => t.FechaAlta)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            return new PaginatedResultDto<TicketDto>
            {
                Items = mapper.Map<List<TicketDto>>(items),
                TotalCount = totalCount
            };
        }

        // Obtener DTO de KPIs y Analítica de Reportes - Async
        public async Task<ReporteKpisDto> ObtenerReporteKpisAsync(DateTime inicio, DateTime fin, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

            // Forzamos fin a las 23:59:59 del día seleccionado para incluir todos sus registros
            var finDelDia = fin.Date.AddDays(1).AddTicks(-1);
            var inicioDelDia = inicio.Date;

            var tickets = await db.Tickets
                .AsNoTracking()
                .Include(t => t.Usuario)
                    .ThenInclude(u => u.Departamento)
                .Include(t => t.Tecnico)
                .Where(t => t.FechaAlta >= inicioDelDia && t.FechaAlta <= finDelDia)
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            var totalCreados = tickets.Count;
            var totalResueltos = tickets.Count(t => t.Estatus == ConstantesEstatus.CERRADO);
            var tasaCierre = totalCreados > 0 ? (double)totalResueltos / totalCreados * 100 : 0;

            var attendedTickets = tickets.Where(t => t.FechaAtencion.HasValue && t.FechaAlta.HasValue).ToList();
            double tiempoPromedio = attendedTickets.Count > 0
                ? attendedTickets.Average(t => (t.FechaAtencion!.Value - t.FechaAlta!.Value).TotalHours)
                : 0;

            // Productividad Técnica
            var productividad = tickets
                .GroupBy(t => t.IdTecnico)
                .Select(g =>
                {
                    var tecnicoNombre = g.First().Tecnico?.Nombre ?? "Sin Asignar";
                    var asignados = g.Count();
                    var resueltos = g.Count(t => t.Estatus == ConstantesEstatus.CERRADO);
                    return new PersonalProductividadDto
                    {
                        Tecnico = tecnicoNombre,
                        TicketsAsignados = asignados,
                        TicketsResueltos = resueltos,
                        TasaCierre = asignados > 0 ? (double)resueltos / asignados * 100 : 0
                    };
                })
                .OrderByDescending(p => p.TicketsResueltos)
                .ToList();

            // Demanda por Usuario (Top 10)
            var demandaUsuarios = tickets
                .GroupBy(t => t.IdUsuario)
                .Select(g =>
                {
                    var usuarioNombre = g.First().Usuario?.Nombre ?? "Desconocido";
                    var creados = g.Count();
                    var resueltos = g.Count(t => t.Estatus == ConstantesEstatus.CERRADO);
                    return new UsuarioDemandaDto
                    {
                        Usuario = usuarioNombre,
                        TicketsCreados = creados,
                        TicketsResueltos = resueltos,
                        TicketsPendientes = creados - resueltos
                    };
                })
                .OrderByDescending(d => d.TicketsCreados)
                .Take(10)
                .ToList();

            // Demanda por Departamento
            var demandaDepartamentos = tickets
                .GroupBy(t => t.Usuario?.Departamento?.Nombre ?? "Sin Departamento")
                .Select(g =>
                {
                    var dptoNombre = g.Key;
                    var total = g.Count();
                    var altaPrioridad = g.Count(t => t.Prioridad == "Alta" || t.Prioridad == "Urgente");
                    return new DepartamentoMetricaDto
                    {
                        Departamento = dptoNombre,
                        TotalTickets = total,
                        AltaPrioridad = altaPrioridad,
                        PorcentajeDelTotal = totalCreados > 0 ? (double)total / totalCreados * 100 : 0
                    };
                })
                .OrderByDescending(d => d.TotalTickets)
                .ToList();

            // Análisis Temporal
            var totalDias = (finDelDia - inicioDelDia).TotalDays;
            var groupedTemporal = totalDias <= 31
                ? tickets.Where(t => t.FechaAlta.HasValue).GroupBy(t => t.FechaAlta!.Value.ToString("dd/MM/yyyy"))
                : tickets.Where(t => t.FechaAlta.HasValue).GroupBy(t => t.FechaAlta!.Value.ToString("yyyy-MM (MMMM)"));

            var analisisTemporal = groupedTemporal
                .Select(g => new AnalisisTemporalDto
                {
                    Periodo = g.Key,
                    Cantidad = g.Count()
                })
                .OrderBy(a => a.Periodo)
                .ToList();

            return new ReporteKpisDto
            {
                TotalCreados = totalCreados,
                TotalResueltos = totalResueltos,
                TasaCierre = Math.Round(tasaCierre, 2),
                TiempoPromedioAtencionHoras = Math.Round(tiempoPromedio, 2),
                ProductividadTecnica = productividad,
                DemandaUsuarios = demandaUsuarios,
                DemandaDepartamentos = demandaDepartamentos,
                AnalisisTemporal = analisisTemporal
            };
        }

        // Registrar calificación del cliente para un ticket
        public async Task<bool> RegistrarCalificacionAsync(
            int idTicket,
            int calificacion,
            string? comentario,
            CancellationToken cancellationToken = default)
        {
            if (calificacion < 1 || calificacion > 5)
                throw new TicketRatingInvalidException(calificacion);

            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            var ticket = await db.Tickets.FindAsync([idTicket], cancellationToken).ConfigureAwait(false)
                ?? throw new TicketNotFoundException(idTicket);

            if (ticket.Estatus != ConstantesEstatus.CERRADO)
                throw new TicketNotClosedException(idTicket);

            ticket.Calificacion = calificacion;
            ticket.ComentarioEvaluacion = comentario;
            ticket.FechaEvaluacion = DateTime.Now;

            var destinatarios = notificationRecipients is null
                ? []
                : await notificationRecipients.ObtenerDestinatariosCalificacionAsync(ticket.IdTecnico, cancellationToken).ConfigureAwait(false);
            var mensaje = NotificacionFactory.CrearMensajeCalificacion(
                ticket.IdTicket,
                ticket.IdTicket.ToString(),
                calificacion,
                comentario);
            await DbTransactionHelper.EjecutarAsync(db, async () =>
            {
                db.Notificaciones.AddRange(destinatarios.Select(idUsuario => NotificacionFactory.Crear(
                    idUsuario,
                    ticket.IdTicket,
                    ConstantesTiposNotificacion.Calificacion,
                    mensaje)));
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }, logger, cancellationToken).ConfigureAwait(false);

            await PublicarNotificacionSeguraAsync(
                dispatcher => dispatcher.NotifyTicketRatedAsync(
                    ticket.IdTecnico ?? 0,
                    ticket.IdTicket,
                    ticket.IdTicket.ToString(),
                    calificacion,
                    comentario ?? string.Empty),
                "calificación de ticket",
                ticket.IdTicket).ConfigureAwait(false);
            return true;
        }

        private async Task PublicarNotificacionSeguraAsync(
            Func<IServerNotificationDispatcher, Task> publicar,
            string evento,
            int ticketId)
        {
            if (notificationDispatcher is null)
            {
                return;
            }

            try
            {
                await publicar(notificationDispatcher).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger?.LogError(
                    ex,
                    "No se pudo publicar la notificación de {Evento} para el ticket {TicketId}. El historial persistido queda disponible para sincronización.",
                    evento,
                    ticketId);
            }
        }

        // Obtener promedio de calificación de un técnico
        public async Task<double> ObtenerPromedioCalificacionTecnicoAsync(int idTecnico, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            var calificaciones = await db.Tickets
                .AsNoTracking()
                .Where(t => t.IdTecnico == idTecnico && t.Calificacion.HasValue)
                .Select(t => t.Calificacion!.Value)
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            if (calificaciones.Count == 0) return 0.0;
            return calificaciones.Average();
        }

        // Obtener la lista de calificaciones y comentarios recibidos por un técnico
        public async Task<IReadOnlyList<TicketDto>> ObtenerFeedbackTecnicoAsync(int idTecnico, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            return mapper.Map<List<TicketDto>>(await db.Tickets
                .AsNoTracking()
                .Where(t => t.IdTecnico == idTecnico && t.Calificacion.HasValue)
                .Include(t => t.Usuario)
                .OrderByDescending(t => t.FechaEvaluacion)
                .ToListAsync(cancellationToken).ConfigureAwait(false));
        }

        // Obtener resumen consolidado de métricas para el Dashboard
        public async Task<DashboardResumenDto> ObtenerResumenDashboardAsync(
            int? idTecnico = null,
            DateTime? fechaInicio = null,
            DateTime? fechaFin = null,
            CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            var query = db.Tickets.AsNoTracking();
            if (idTecnico.HasValue && idTecnico.Value > 0)
            {
                query = query.Where(t => t.IdTecnico == idTecnico.Value);
            }

            var datos = await query
                .Select(t => new
                {
                    t.Estatus,
                    t.IdTecnico,
                    t.FechaAlta,
                    t.Calificacion
                })
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            var fechaLimiteSla = ObtenerLimiteSLA();

            int nuevos = 0;
            int urgentes = 0;
            int enProceso = 0;
            int reabiertos = 0;
            int cerrados = 0;
            int sumaCalificaciones = 0;
            int countCalificaciones = 0;
            DateTime? fechaPrimerTicket = null;

            foreach (var t in datos)
            {
                if (t.FechaAlta.HasValue)
                {
                    if (fechaPrimerTicket == null || t.FechaAlta.Value < fechaPrimerTicket.Value)
                    {
                        fechaPrimerTicket = t.FechaAlta.Value;
                    }
                }

                // 1. KPIs Operativos en tiempo real (activos/vivos)
                if (t.Estatus == ConstantesEstatus.ABIERTO)
                {
                    if (t.FechaAlta.HasValue)
                    {
                        if (t.FechaAlta.Value >= fechaLimiteSla)
                        {
                            if (t.IdTecnico == null) nuevos++;
                        }
                        else
                        {
                            urgentes++;
                        }
                    }
                }
                else if (t.Estatus == ConstantesEstatus.EN_PROCESO)
                {
                    enProceso++;
                }
                else if (t.Estatus == ConstantesEstatus.REABIERTO)
                {
                    reabiertos++;
                }

                // 2. KPIs Acumulativos que respetan el período seleccionado si se especifica
                bool dentroDeRango = true;
                if (fechaInicio.HasValue && (!t.FechaAlta.HasValue || t.FechaAlta.Value < fechaInicio.Value))
                {
                    dentroDeRango = false;
                }
                if (fechaFin.HasValue && (!t.FechaAlta.HasValue || t.FechaAlta.Value > fechaFin.Value))
                {
                    dentroDeRango = false;
                }

                if (dentroDeRango)
                {
                    if (t.Estatus == ConstantesEstatus.CERRADO)
                    {
                        cerrados++;
                    }

                    if (t.Calificacion.HasValue)
                    {
                        sumaCalificaciones += t.Calificacion.Value;
                        countCalificaciones++;
                    }
                }
            }

            double promedioCalificacion = countCalificaciones > 0
                ? Math.Round((double)sumaCalificaciones / countCalificaciones, 1)
                : 0.0;
            var pendientes = nuevos + urgentes + enProceso + reabiertos;

            return new DashboardResumenDto
            {
                TotalNuevos = nuevos,
                TotalUrgentes = urgentes,
                TotalEnProceso = enProceso,
                TotalCerrados = cerrados,
                TotalReabiertos = reabiertos,
                TotalPendientes = pendientes,
                PromedioCalificacion = promedioCalificacion,
                FechaPrimerTicket = fechaPrimerTicket
            };
        }

        public async Task<IndicadoresTecnicoDto> ObtenerIndicadoresTecnicoAsync(int idTecnico, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            var datos = await db.Tickets
                .AsNoTracking()
                .Where(t => t.IdTecnico == idTecnico || (t.Estatus == ConstantesEstatus.ABIERTO && t.IdTecnico == null))
                .Select(t => new
                {
                    t.IdTecnico,
                    t.Estatus,
                    t.Calificacion,
                    t.FechaAlta
                })
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            int asignados = 0;
            int disponibles = 0;
            int cerrados = 0;
            int urgentes = 0;
            int sumaCalificaciones = 0;
            int countCalificaciones = 0;
            DateTime? fechaPrimerTicket = null;
            DateTime fechaLimiteSla = ObtenerLimiteSLA();

            foreach (var t in datos)
            {
                if (t.FechaAlta.HasValue)
                {
                    if (fechaPrimerTicket == null || t.FechaAlta.Value < fechaPrimerTicket.Value)
                    {
                        fechaPrimerTicket = t.FechaAlta.Value;
                    }
                }

                if (t.IdTecnico == idTecnico)
                {
                    if (t.Estatus == ConstantesEstatus.CERRADO)
                    {
                        cerrados++;
                    }
                    else
                    {
                        asignados++;
                    }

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

                // SLA Vencido (>48h sin atención inicial: estatus Abierto tanto en cola como asignado al técnico)
                if (t.Estatus == ConstantesEstatus.ABIERTO && t.FechaAlta.HasValue && t.FechaAlta.Value < fechaLimiteSla)
                {
                    urgentes++;
                }
            }

            double promedio = countCalificaciones > 0
                ? Math.Round((double)sumaCalificaciones / countCalificaciones, 1)
                : 0.0;

            return new IndicadoresTecnicoDto(asignados, disponibles, cerrados, promedio, fechaPrimerTicket, urgentes);
        }

        public async Task<ResumenClienteDto> ObtenerResumenClienteAsync(int idUsuario, CancellationToken cancellationToken = default)
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            var tickets = await db.Tickets
                .AsNoTracking()
                .Where(t => t.IdUsuario == idUsuario)
                .Include(t => t.Usuario)
                .OrderByDescending(t => t.FechaAlta)
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            var ticketsDto = mapper.Map<List<TicketDto>>(tickets);
            int activos = ticketsDto.Count(t => t.Estatus != ConstantesEstatus.CERRADO);
            int cerrados = ticketsDto.Count(t => t.Estatus == ConstantesEstatus.CERRADO);
            DateTime? fechaPrimerTicket = tickets.Where(t => t.FechaAlta.HasValue).Min(t => (DateTime?)t.FechaAlta);

            return new ResumenClienteDto(activos, cerrados, ticketsDto, fechaPrimerTicket);
        }
    }
}
