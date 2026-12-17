#nullable enable
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;
using HSis.Contracts.Errors;
using HSis.Contracts.Services;
using HSis.Server.Configurations;
using HSis.Server.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HSis.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class TicketsController(ITicketService ticketService, AccesoTicketService accesoTicket) : ControllerBase
{
    [Authorize(Policy = PoliticasAutorizacion.Administrador)]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> ObtenerTickets(CancellationToken cancellationToken)
        => Ok(await ticketService.ObtenerTicketsAsync(cancellationToken));

    [HttpGet("{id}")]
    public async Task<ActionResult<TicketDto>> ObtenerTicketPorId(int id, CancellationToken cancellationToken)
    {
        if (!await accesoTicket.PermiteAsync(User, id, AlcanceTicket.Consulta, cancellationToken))
        {
            return Forbid();
        }

        var ticket = await ticketService.ObtenerTicketPorIdAsync(id, cancellationToken);
        if (ticket == null)
        {
            return this.ProblemConCodigo(
                statusCode: StatusCodes.Status404NotFound,
                title: "Ticket no encontrado",
                detail: "No se encontró el ticket solicitado. Puede que haya sido eliminado o que ya no esté disponible.",
                code: ApiErrorCodes.TicketNotFound);
        }

        return Ok(ticket);
    }

    [HttpPost]
    public async Task<ActionResult<TicketDto>> CrearTicket(
        [FromBody] TicketCreateDto ticketDto,
        CancellationToken cancellationToken)
    {
        if (User.ObtenerRol() == RolUsuarioEnum.Cliente &&
            (ticketDto.IdUsuario != User.ObtenerIdUsuario() || ticketDto.IdTecnico is not null || ticketDto.Prioridad is not null))
        {
            return Forbid();
        }

        var ticket = await ticketService.CrearTicketAsync(ticketDto, cancellationToken);
        return CreatedAtAction(nameof(ObtenerTicketPorId), new { id = ticket.IdTicket }, ticket);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> ActualizarTicket(
        int id,
        [FromBody] TicketUpdateDto ticketDto,
        CancellationToken cancellationToken)
    {
        if (id != ticketDto.IdTicket)
        {
            return this.ProblemConCodigo(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Identificador de ticket no válido",
                detail: "El identificador de la ruta no coincide con el identificador incluido en los datos enviados.",
                code: ApiErrorCodes.BadRequest);
        }

        if (!await accesoTicket.PermiteAsync(User, id, AlcanceTicket.Gestion, cancellationToken))
        {
            return Forbid();
        }

        if (!User.EsAdministrador() && ticketDto.IdTecnico is not null && ticketDto.IdTecnico != User.ObtenerIdUsuario())
        {
            return Forbid();
        }

        await ticketService.ActualizarTicketAsync(ticketDto, cancellationToken);
        return NoContent();
    }

    [HttpGet("usuario/{idUsuario}")]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> ObtenerTicketsPorUsuario(
        int idUsuario,
        CancellationToken cancellationToken)
    {
        if (!User.EsAdministradorOMismo(idUsuario))
        {
            return Forbid();
        }

        return Ok(await ticketService.ObtenerTicketsPorUsuarioAsync(idUsuario, cancellationToken));
    }

    [HttpGet("tecnico/{idTecnico}/asignados")]
    [Authorize(Policy = PoliticasAutorizacion.PersonalAtencion)]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> ObtenerTicketsAsignados(
        int idTecnico,
        CancellationToken cancellationToken)
    {
        if (!User.EsAdministradorOMismo(idTecnico))
        {
            return Forbid();
        }

        return Ok(await ticketService.ObtenerTicketsAsignadosATecnicoAsync(idTecnico, cancellationToken));
    }

    [HttpPost("filtrar")]
    [Authorize(Policy = PoliticasAutorizacion.Administrador)]
    public async Task<ActionResult<PaginatedResultDto<TicketDto>>> FiltrarPaginados(
        [FromBody] TicketFilterDto filtros,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
        => Ok(await ticketService.ObtenerTicketsFiltradosPaginadosAsync(filtros, pageNumber, pageSize, cancellationToken));

    [HttpGet("{id}/historial")]
    public async Task<ActionResult<IReadOnlyList<HistorialCambiosDto>>> ObtenerHistorial(
        int id,
        CancellationToken cancellationToken)
    {
        if (!await accesoTicket.PermiteAsync(User, id, AlcanceTicket.Gestion, cancellationToken))
        {
            return Forbid();
        }

        return Ok(await ticketService.ObtenerHistorialPorTicketAsync(id, cancellationToken));
    }

    [HttpPost("{id}/calificar")]
    public async Task<IActionResult> CalificarTicket(
        int id,
        [FromBody] CalificarTicketRequest request,
        CancellationToken cancellationToken)
    {
        if (!await accesoTicket.PermiteAsync(User, id, AlcanceTicket.Solicitante, cancellationToken))
        {
            return Forbid();
        }

        var exito = await ticketService.RegistrarCalificacionAsync(id, request.Calificacion, request.Comentario, cancellationToken);
        if (!exito)
        {
            return this.ProblemConCodigo(
                statusCode: StatusCodes.Status400BadRequest,
                title: "No se pudo registrar la calificación",
                detail: "No se pudo guardar la calificación del ticket. Compruebe que el ticket esté disponible e inténtelo de nuevo.",
                code: ApiErrorCodes.BadRequest);
        }

        return Ok();
    }

    [HttpGet("disponibles")]
    [Authorize(Policy = PoliticasAutorizacion.PersonalAtencion)]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> ObtenerTicketsDisponibles(CancellationToken cancellationToken)
        => Ok(await ticketService.ObtenerTicketsDisponiblesAsync(cancellationToken));

    [HttpGet("tecnico/{idTecnico}/cerrados")]
    [Authorize(Policy = PoliticasAutorizacion.PersonalAtencion)]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> ObtenerTicketsCerradosPorTecnico(
        int idTecnico,
        CancellationToken cancellationToken)
    {
        if (!User.EsAdministradorOMismo(idTecnico))
        {
            return Forbid();
        }

        return Ok(await ticketService.ObtenerTicketsCerradosPorTecnicoAsync(idTecnico, cancellationToken));
    }

    [HttpGet("tecnico/{idTecnico}/promedio-calificacion")]
    [Authorize(Policy = PoliticasAutorizacion.PersonalAtencion)]
    public async Task<ActionResult<double>> ObtenerPromedioCalificacionTecnico(
        int idTecnico,
        CancellationToken cancellationToken)
    {
        if (!User.EsAdministradorOMismo(idTecnico))
        {
            return Forbid();
        }

        return Ok(await ticketService.ObtenerPromedioCalificacionTecnicoAsync(idTecnico, cancellationToken));
    }

    [HttpGet("tecnico/{idTecnico}/feedback")]
    [Authorize(Policy = PoliticasAutorizacion.PersonalAtencion)]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> ObtenerFeedbackTecnico(
        int idTecnico,
        CancellationToken cancellationToken)
    {
        if (!User.EsAdministradorOMismo(idTecnico))
        {
            return Forbid();
        }

        return Ok(await ticketService.ObtenerFeedbackTecnicoAsync(idTecnico, cancellationToken));
    }

    [HttpGet("sla")]
    [Authorize(Policy = PoliticasAutorizacion.Administrador)]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> ObtenerTicketsPorSLA(
        [FromQuery] bool esUrgente,
        CancellationToken cancellationToken)
        => Ok(await ticketService.ObtenerTicketsPorSLAAsync(esUrgente, cancellationToken));

    [HttpGet("sla/count")]
    [Authorize(Policy = PoliticasAutorizacion.Administrador)]
    public async Task<ActionResult<int>> ObtenerCountTicketsPorSLA(
        [FromQuery] bool esUrgente,
        CancellationToken cancellationToken)
        => Ok(await ticketService.ObtenerCountTicketsPorSLAAsync(esUrgente, cancellationToken));

    [HttpGet("estatus/{estatus}")]
    [Authorize(Policy = PoliticasAutorizacion.Administrador)]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> ObtenerTicketsPorEstatus(
        string estatus,
        CancellationToken cancellationToken)
        => Ok(await ticketService.ObtenerTicketsPorEstatusAsync(estatus, cancellationToken));

    [HttpGet("estatus/{estatus}/count")]
    [Authorize(Policy = PoliticasAutorizacion.Administrador)]
    public async Task<ActionResult<int>> ObtenerCountTicketsPorEstatus(
        string estatus,
        CancellationToken cancellationToken)
        => Ok(await ticketService.ObtenerCountTicketsPorEstatusAsync(estatus, cancellationToken));

    [HttpPost("filtrar/todos")]
    [Authorize(Policy = PoliticasAutorizacion.Administrador)]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> ObtenerTicketsFiltrados(
        [FromBody] TicketFilterDto filtros,
        CancellationToken cancellationToken)
        => Ok(await ticketService.ObtenerTicketsFiltradosAsync(filtros, cancellationToken));

    [HttpGet("kpis")]
    [Authorize(Policy = PoliticasAutorizacion.Administrador)]
    public async Task<ActionResult<ReporteKpisDto>> ObtenerReporteKpis(
        [FromQuery] DateTime inicio,
        [FromQuery] DateTime fin,
        CancellationToken cancellationToken)
        => Ok(await ticketService.ObtenerReporteKpisAsync(inicio, fin, cancellationToken));

    [HttpGet("dashboard-resumen")]
    [Authorize(Policy = PoliticasAutorizacion.Administrador)]
    public async Task<ActionResult<DashboardResumenDto>> ObtenerResumenDashboard(
        [FromQuery] int? idTecnico = null,
        [FromQuery] DateTime? fechaInicio = null,
        [FromQuery] DateTime? fechaFin = null,
        CancellationToken cancellationToken = default)
        => Ok(await ticketService.ObtenerResumenDashboardAsync(idTecnico, fechaInicio, fechaFin, cancellationToken));

    [HttpGet("tecnico/{idTecnico}/indicadores")]
    [Authorize(Policy = PoliticasAutorizacion.PersonalAtencion)]
    public async Task<ActionResult<IndicadoresTecnicoDto>> ObtenerIndicadoresTecnico(
        int idTecnico,
        CancellationToken cancellationToken)
    {
        if (!User.EsAdministradorOMismo(idTecnico))
        {
            return Forbid();
        }

        return Ok(await ticketService.ObtenerIndicadoresTecnicoAsync(idTecnico, cancellationToken));
    }

    [HttpGet("usuario/{idUsuario}/resumen")]
    public async Task<ActionResult<ResumenClienteDto>> ObtenerResumenCliente(
        int idUsuario,
        CancellationToken cancellationToken)
    {
        if (!User.EsAdministradorOMismo(idUsuario))
        {
            return Forbid();
        }

        return Ok(await ticketService.ObtenerResumenClienteAsync(idUsuario, cancellationToken));
    }
}

public sealed class CalificarTicketRequest
{
    public int Calificacion { get; set; }
    public string? Comentario { get; set; }
}
