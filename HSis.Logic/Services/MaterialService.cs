#nullable enable
using FluentValidation;
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.Data.Models;
using HSis.Logic.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HSis.Logic.Services;

/// <summary>
/// Servicio para gestionar operaciones relacionadas con Materiales e inventario.
/// </summary>
public sealed class MaterialService(
    IDbContextFactory<HSisDbContext> dbContextFactory,
    IValidator<Material>? validator = null,
    INotificacionDestinatariosService? notificationRecipients = null,
    IServerNotificationDispatcher? notificationDispatcher = null,
    ICurrentUserService? currentUserService = null,
    ILogger<MaterialService>? logger = null) : IMaterialService
{
    public async Task<MaterialDto> CrearMaterialAsync(
        MaterialCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var material = new Material
        {
            Nombre = request.Nombre,
            Costo = request.CostoUnitario,
            Inventario = request.StockActual,
            UnidadMedida = request.UnidadMedida
        };
        await CatalogoValidation.ValidarAsync(validator, material, cancellationToken).ConfigureAwait(false);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        db.Materials.Add(material);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(material);
    }

    public async Task<MaterialDto?> ActualizarMaterialAsync(
        int idMaterial,
        MaterialCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var material = await db.Materials.FindAsync([idMaterial], cancellationToken).ConfigureAwait(false);
        if (material is null)
        {
            return null;
        }

        material.Nombre = request.Nombre;
        material.Costo = request.CostoUnitario;
        material.Inventario = request.StockActual;
        material.UnidadMedida = request.UnidadMedida;
        await CatalogoValidation.ValidarAsync(validator, material, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(material);
    }

    public async Task<bool> EliminarMaterialAsync(int idMaterial, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var material = await db.Materials.FindAsync([idMaterial], cancellationToken).ConfigureAwait(false);
        if (material is null)
        {
            return false;
        }

        db.Materials.Remove(material);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task ActualizarCostoMaterialAsync(
        int idMaterial,
        decimal nuevoCosto,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var material = await db.Materials.FindAsync([idMaterial], cancellationToken).ConfigureAwait(false);
        if (material != null)
        {
            material.Costo = nuevoCosto;
            db.Materials.Update(material);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<MaterialDto>> ObtenerMaterialesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await db.Materials
            .AsNoTracking()
            .Select(m => new MaterialDto
            {
                IdMaterial = m.IdMaterial,
                Nombre = m.Nombre,
                CostoUnitario = m.Costo,
                StockActual = m.Inventario,
                UnidadMedida = m.UnidadMedida
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private static MaterialDto Convertir(Material material) => new()
    {
        IdMaterial = material.IdMaterial,
        Nombre = material.Nombre,
        CostoUnitario = material.Costo,
        StockActual = material.Inventario,
        UnidadMedida = material.UnidadMedida
    };

    public async Task<IReadOnlyList<KardexMovimientoDto>> ObtenerKardexPorMaterialAsync(
        int idMaterial,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await db.VHistorialInventarios
            .AsNoTracking()
            .Where(h => h.IdMaterial == idMaterial)
            .OrderByDescending(h => h.Fecha)
            .Select(h => new KardexMovimientoDto
            {
                IdMaterial = h.IdMaterial,
                MaterialNombre = h.Material,
                Fecha = h.Fecha ?? DateTime.Now,
                TipoMovimiento = h.TipoMovimiento,
                Cantidad = h.Cantidad ?? 0,
                CostoUnitario = h.CostoUnitario,
                UsuarioNombre = h.UsuarioResponsable ?? string.Empty,
                Motivo = h.Motivo ?? string.Empty
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task RegistrarMovimientoAsync(
        KardexMovimientoDto movimiento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimiento);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var material = await db.Materials.FindAsync([movimiento.IdMaterial], cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"No existe el material {movimiento.IdMaterial}.");

        var usuarioId = currentUserService?.GetCurrentUserId() is > 0
            ? currentUserService.GetCurrentUserId()
            : movimiento.IdUsuario;
        var destinatarios = notificationRecipients is null
            ? Array.Empty<int>()
            : await notificationRecipients.ObtenerDestinatariosMovimientoMaterialAsync(cancellationToken).ConfigureAwait(false);

        var entity = new MovimientoMaterial
        {
            IdMaterial = movimiento.IdMaterial,
            Cantidad = movimiento.Cantidad,
            CostoUnitario = movimiento.CostoUnitario,
            FechaMovimiento = movimiento.Fecha == default ? DateTime.Now : movimiento.Fecha,
            IdUsuario = usuarioId,
            Motivo = movimiento.Motivo
        };

        var existenciaPosterior = material.Inventario + movimiento.Cantidad;
        var mensajeNotificacion = NotificacionFactory.CrearMensajeMovimientoMaterial(
            material.IdMaterial,
            material.Nombre,
            movimiento.TipoMovimiento,
            movimiento.Cantidad,
            existenciaPosterior,
            movimiento.Motivo);

        await DbTransactionHelper.EjecutarAsync(db, async () =>
        {
            db.MovimientosMateriales.Add(entity);
            material.Inventario = existenciaPosterior;
            if (movimiento.CostoUnitario > 0)
            {
                material.Costo = movimiento.CostoUnitario;
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            if (destinatarios.Count > 0)
            {
                db.Notificaciones.AddRange(destinatarios.Select(idUsuarioDestino => NotificacionFactory.Crear(
                    idUsuarioDestino,
                    null,
                    ConstantesTiposNotificacion.MovimientoMaterial,
                    mensajeNotificacion,
                    materialId: material.IdMaterial)));
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }, logger, cancellationToken).ConfigureAwait(false);

        if (notificationDispatcher is not null)
        {
            await PublicarNotificacionSeguraAsync(
                () => notificationDispatcher.NotifyMaterialChangeAsync(
                    destinatarios,
                    null,
                    material.IdMaterial,
                    ConstantesTiposNotificacion.MovimientoMaterial,
                    mensajeNotificacion),
                "movimiento de material",
                material.IdMaterial).ConfigureAwait(false);
        }
    }

    private async Task PublicarNotificacionSeguraAsync(
        Func<Task> publicar,
        string evento,
        int materialId)
    {
        try
        {
            await publicar().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger?.LogError(
                ex,
                "No se pudo publicar la notificación de {Evento} para el material {MaterialId}. El historial persistido queda disponible para sincronización.",
                evento,
                materialId);
        }
    }
}
