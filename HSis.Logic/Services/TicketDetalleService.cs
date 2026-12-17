#nullable enable
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.Data.Models;
using HSis.Logic.Helpers;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HSis.Logic.Services;

/// <summary>
/// Servicio para gestionar operaciones relacionadas con Detalles de Tickets.
/// Incluye obtención, creación y gestión de materiales asociados a tickets.
/// </summary>
public sealed class TicketDetalleService(
    IDbContextFactory<HSisDbContext> dbContextFactory,
    INotificacionDestinatariosService? notificationRecipients = null,
    IServerNotificationDispatcher? notificationDispatcher = null,
    ILogger<TicketDetalleService>? logger = null) : ITicketDetalleService
{
    public async Task<IReadOnlyList<TicketDetalleDto>> ObtenerDetallesTicketAsync(
        int idTicket,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var detalles = await db.DetTickets
            .AsNoTracking()
            .Include(dt => dt.Material)
            .Where(dt => dt.IdTicket == idTicket)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return detalles.Adapt<List<TicketDetalleDto>>();
    }

    public async Task<TicketDetalleDto?> ObtenerDetallePorIdAsync(
        int idTicket,
        int idMaterial,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var detalle = await db.DetTickets
            .AsNoTracking()
            .Include(dt => dt.Material)
            .FirstOrDefaultAsync(dt => dt.IdTicket == idTicket && dt.IdMaterial == idMaterial, cancellationToken)
            .ConfigureAwait(false);

        return detalle?.Adapt<TicketDetalleDto>();
    }

    public async Task AgregarMaterialATicketAsync(
        TicketDetalleDto detalleDto,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(detalleDto);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var ticket = await db.Tickets.FindAsync([detalleDto.IdTicket], cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"No existe el ticket {detalleDto.IdTicket}.");
        var material = await db.Materials.FindAsync([detalleDto.IdMaterial], cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"No existe el material {detalleDto.IdMaterial}.");

        if (detalleDto.Cantidad <= 0)
        {
            throw new InvalidOperationException("La cantidad debe ser mayor a 0.");
        }

        var detTicketExistente = await db.DetTickets
            .SingleOrDefaultAsync(item => item.IdTicket == detalleDto.IdTicket && item.IdMaterial == detalleDto.IdMaterial, cancellationToken)
            .ConfigureAwait(false);

        int cantidadTotalRequerida = (detTicketExistente?.Cantidad ?? 0) + detalleDto.Cantidad;
        int stockDisponibleAdicional = material.Inventario;

        if (detalleDto.Cantidad > stockDisponibleAdicional)
        {
            throw new InvalidOperationException($"Stock insuficiente para '{material.Nombre}'. Disponible: {stockDisponibleAdicional}, Solicitado: {detalleDto.Cantidad}.");
        }

        DetTicket detTicket;
        if (detTicketExistente != null)
        {
            detTicketExistente.Cantidad = cantidadTotalRequerida;
            detTicketExistente.CostoUnitarioAplicado = material.Costo;
            detTicket = detTicketExistente;
        }
        else
        {
            detTicket = new DetTicket
            {
                IdTicket = detalleDto.IdTicket,
                IdMaterial = detalleDto.IdMaterial,
                Cantidad = detalleDto.Cantidad,
                CostoUnitarioAplicado = material.Costo
            };
        }

        var destinatarios = notificationRecipients is null
            ? Array.Empty<int>()
            : await notificationRecipients.ObtenerDestinatariosCambioMaterialTicketAsync(
                ticket.IdUsuario,
                ticket.IdTecnico,
                cancellationToken).ConfigureAwait(false);
        var mensaje = NotificacionFactory.CrearMensajeMaterialTicket(
            ticket.IdTicket,
            ticket.IdTicket.ToString(),
            material.Nombre,
            detTicket.Cantidad,
            agregado: true);

        await DbTransactionHelper.EjecutarAsync(db, async () =>
        {
            if (detTicketExistente == null)
            {
                db.DetTickets.Add(detTicket);
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await GuardarNotificacionesAsync(
                db,
                destinatarios,
                ticket.IdTicket,
                material.IdMaterial,
                mensaje,
                cancellationToken).ConfigureAwait(false);
        }, logger, cancellationToken).ConfigureAwait(false);

        await PublicarNotificacionSeguraAsync(
            destinatarios,
            ticket.IdTicket,
            material.IdMaterial,
            mensaje,
            "agregar material al ticket").ConfigureAwait(false);
    }

    public async Task ActualizarDetalleTicketAsync(
        TicketDetalleDto detalleDto,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(detalleDto);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var detTicket = await db.DetTickets
            .SingleOrDefaultAsync(item =>
                item.IdTicket == detalleDto.IdTicket &&
                item.IdMaterial == detalleDto.IdMaterial,
                cancellationToken)
            .ConfigureAwait(false);
        if (detTicket is null)
        {
            return;
        }

        if (detalleDto.Cantidad <= 0)
        {
            throw new InvalidOperationException("La cantidad debe ser mayor a 0.");
        }

        var ticket = await db.Tickets.FindAsync([detalleDto.IdTicket], cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"No existe el ticket {detalleDto.IdTicket}.");
        var material = await db.Materials.FindAsync([detalleDto.IdMaterial], cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"No existe el material {detalleDto.IdMaterial}.");

        var cantidadAnterior = detTicket.Cantidad;
        int diferencia = detalleDto.Cantidad - cantidadAnterior;
        if (diferencia > 0 && diferencia > material.Inventario)
        {
            throw new InvalidOperationException($"Stock insuficiente para '{material.Nombre}'. Disponible adicional: {material.Inventario}, Solicitado adicional: {diferencia}.");
        }

        detTicket.Cantidad = detalleDto.Cantidad;
        detTicket.CostoUnitarioAplicado = material.Costo;

        if (cantidadAnterior == detTicket.Cantidad)
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        var destinatarios = notificationRecipients is null
            ? Array.Empty<int>()
            : await notificationRecipients.ObtenerDestinatariosCambioMaterialTicketAsync(
                ticket.IdUsuario,
                ticket.IdTecnico,
                cancellationToken).ConfigureAwait(false);
        var mensaje = NotificacionFactory.CrearMensajeActualizacionMaterialTicket(
            ticket.IdTicket,
            ticket.IdTicket.ToString(),
            material.Nombre,
            cantidadAnterior,
            detTicket.Cantidad);

        await DbTransactionHelper.EjecutarAsync(db, async () =>
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await GuardarNotificacionesAsync(
                db,
                destinatarios,
                ticket.IdTicket,
                material.IdMaterial,
                mensaje,
                cancellationToken).ConfigureAwait(false);
        }, logger, cancellationToken).ConfigureAwait(false);

        await PublicarNotificacionSeguraAsync(
            destinatarios,
            ticket.IdTicket,
            material.IdMaterial,
            mensaje,
            "actualizar material del ticket").ConfigureAwait(false);
    }

    public async Task EliminarMaterialDeTicketAsync(
        int idTicket,
        int idMaterial,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var detTicket = await db.DetTickets
            .SingleOrDefaultAsync(item => item.IdTicket == idTicket && item.IdMaterial == idMaterial, cancellationToken)
            .ConfigureAwait(false);
        if (detTicket is null)
        {
            return;
        }

        if (notificationRecipients is null)
        {
            db.DetTickets.Remove(detTicket);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        var ticket = await db.Tickets.FindAsync([idTicket], cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"No existe el ticket {idTicket}.");
        var material = await db.Materials.FindAsync([idMaterial], cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"No existe el material {idMaterial}.");
        var destinatarios = await notificationRecipients.ObtenerDestinatariosCambioMaterialTicketAsync(
            ticket.IdUsuario,
            ticket.IdTecnico,
            cancellationToken).ConfigureAwait(false);
        var mensaje = NotificacionFactory.CrearMensajeMaterialTicket(
            ticket.IdTicket,
            ticket.IdTicket.ToString(),
            material.Nombre,
            detTicket.Cantidad,
            agregado: false);

        await DbTransactionHelper.EjecutarAsync(db, async () =>
        {
            db.DetTickets.Remove(detTicket);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await GuardarNotificacionesAsync(
                db,
                destinatarios,
                ticket.IdTicket,
                material.IdMaterial,
                mensaje,
                cancellationToken).ConfigureAwait(false);
        }, logger, cancellationToken).ConfigureAwait(false);

        await PublicarNotificacionSeguraAsync(
            destinatarios,
            ticket.IdTicket,
            material.IdMaterial,
            mensaje,
            "retirar material del ticket").ConfigureAwait(false);
    }

    public async Task<decimal> ObtenerCostoTotalMaterialesTicketAsync(
        int idTicket,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await db.DetTickets
            .AsNoTracking()
            .Where(dt => dt.IdTicket == idTicket)
            .SumAsync(dt => dt.CostoUnitarioAplicado * dt.Cantidad, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task GuardarNotificacionesAsync(
        HSisDbContext db,
        IReadOnlyList<int> destinatarios,
        int ticketId,
        int materialId,
        string mensaje,
        CancellationToken cancellationToken)
    {
        if (destinatarios.Count == 0)
        {
            return;
        }

        db.Notificaciones.AddRange(destinatarios.Select(idUsuario => NotificacionFactory.Crear(
            idUsuario,
            ticketId,
            ConstantesTiposNotificacion.MaterialTicket,
            mensaje,
            materialId: materialId)));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task PublicarNotificacionSeguraAsync(
        IReadOnlyList<int> destinatarios,
        int ticketId,
        int materialId,
        string mensaje,
        string evento)
    {
        if (notificationDispatcher is null || destinatarios.Count == 0)
        {
            return;
        }

        try
        {
            await notificationDispatcher.NotifyMaterialChangeAsync(
                destinatarios,
                ticketId,
                materialId,
                ConstantesTiposNotificacion.MaterialTicket,
                mensaje).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger?.LogError(
                ex,
                "No se pudo publicar la notificación de {Evento} para el ticket {TicketId} y material {MaterialId}. El historial persistido queda disponible para sincronización.",
                evento,
                ticketId,
                materialId);
        }
    }
}
