#nullable enable
using HSis.Contracts.DTOs;
using HSis.Contracts.Errors;
using HSis.Contracts.Services;
using HSis.Server.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HSis.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class TicketDetalleController(
    ITicketDetalleService ticketDetalleService,
    AccesoTicketService accesoTicket) : ControllerBase
{
    [HttpGet("ticket/{idTicket}")]
    public async Task<ActionResult<IReadOnlyList<TicketDetalleDto>>> ObtenerDetallesTicket(
        int idTicket,
        CancellationToken cancellationToken)
    {
        if (!await accesoTicket.PermiteAsync(User, idTicket, AlcanceTicket.Gestion, cancellationToken))
        {
            return Forbid();
        }

        return Ok(await ticketDetalleService.ObtenerDetallesTicketAsync(idTicket, cancellationToken));
    }

    [HttpGet("ticket/{idTicket}/material/{idMaterial}")]
    public async Task<ActionResult<TicketDetalleDto>> ObtenerDetallePorId(
        int idTicket,
        int idMaterial,
        CancellationToken cancellationToken)
    {
        if (!await accesoTicket.PermiteAsync(User, idTicket, AlcanceTicket.Gestion, cancellationToken))
        {
            return Forbid();
        }

        var detalle = await ticketDetalleService.ObtenerDetallePorIdAsync(idTicket, idMaterial, cancellationToken);
        if (detalle == null)
        {
            return this.ProblemConCodigo(
                statusCode: StatusCodes.Status404NotFound,
                title: "Material del ticket no encontrado",
                detail: "No se encontró el material asociado al ticket solicitado.",
                code: ApiErrorCodes.ResourceNotFound);
        }

        return Ok(detalle);
    }

    [HttpPost]
    public async Task<IActionResult> AgregarMaterialATicket(
        [FromBody] TicketDetalleDto detTicketDto,
        CancellationToken cancellationToken)
    {
        if (!await accesoTicket.PermiteAsync(User, detTicketDto.IdTicket, AlcanceTicket.Materiales, cancellationToken))
        {
            return Forbid();
        }

        try
        {
            await ticketDetalleService.AgregarMaterialATicketAsync(detTicketDto, cancellationToken);
            return Ok();
        }
        catch (InvalidOperationException ex)
        {
            return this.ProblemConCodigo(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Operación de inventario inválida",
                detail: ex.Message,
                code: ApiErrorCodes.BadRequest);
        }
    }

    [HttpPut]
    public async Task<IActionResult> ActualizarDetalleTicket(
        [FromBody] TicketDetalleDto detTicketDto,
        CancellationToken cancellationToken)
    {
        if (!await accesoTicket.PermiteAsync(User, detTicketDto.IdTicket, AlcanceTicket.Materiales, cancellationToken))
        {
            return Forbid();
        }

        try
        {
            await ticketDetalleService.ActualizarDetalleTicketAsync(detTicketDto, cancellationToken);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return this.ProblemConCodigo(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Operación de inventario inválida",
                detail: ex.Message,
                code: ApiErrorCodes.BadRequest);
        }
    }

    [HttpDelete("ticket/{idTicket}/material/{idMaterial}")]
    public async Task<IActionResult> EliminarMaterialDeTicket(
        int idTicket,
        int idMaterial,
        CancellationToken cancellationToken)
    {
        if (!await accesoTicket.PermiteAsync(User, idTicket, AlcanceTicket.Materiales, cancellationToken))
        {
            return Forbid();
        }

        await ticketDetalleService.EliminarMaterialDeTicketAsync(idTicket, idMaterial, cancellationToken);
        return NoContent();
    }

    [HttpGet("ticket/{idTicket}/costo-total")]
    public async Task<ActionResult<decimal>> ObtenerCostoTotalMaterialesTicket(
        int idTicket,
        CancellationToken cancellationToken)
    {
        if (!await accesoTicket.PermiteAsync(User, idTicket, AlcanceTicket.Gestion, cancellationToken))
        {
            return Forbid();
        }

        return Ok(await ticketDetalleService.ObtenerCostoTotalMaterialesTicketAsync(idTicket, cancellationToken));
    }
}
