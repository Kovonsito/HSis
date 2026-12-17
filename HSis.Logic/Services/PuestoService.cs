#nullable enable
using FluentValidation;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace HSis.Logic.Services;

public sealed class PuestoService(
    IDbContextFactory<HSisDbContext> dbContextFactory,
    IValidator<Puesto>? validator = null) : IPuestoService
{
    public async Task<IReadOnlyList<PuestoDto>> ObtenerPuestosAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await db.Puestos
            .AsNoTracking()
            .OrderBy(puesto => puesto.Nombre)
            .Select(puesto => new PuestoDto
            {
                IdPuesto = puesto.IdPuesto,
                Nombre = puesto.Nombre ?? string.Empty,
                Descripcion = puesto.Descripcion
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<PuestoDto> CrearPuestoAsync(
        PuestoCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var entidad = new Puesto
        {
            Nombre = request.Nombre,
            Descripcion = request.Descripcion
        };
        await CatalogoValidation.ValidarAsync(validator, entidad, cancellationToken).ConfigureAwait(false);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        db.Puestos.Add(entidad);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(entidad);
    }

    public async Task<PuestoDto?> ActualizarPuestoAsync(
        int idPuesto,
        PuestoCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entidad = await db.Puestos.FindAsync([idPuesto], cancellationToken).ConfigureAwait(false);
        if (entidad is null)
        {
            return null;
        }

        entidad.Nombre = request.Nombre;
        entidad.Descripcion = request.Descripcion;
        await CatalogoValidation.ValidarAsync(validator, entidad, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(entidad);
    }

    public async Task<bool> EliminarPuestoAsync(int idPuesto, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entidad = await db.Puestos.FindAsync([idPuesto], cancellationToken).ConfigureAwait(false);
        if (entidad is null)
        {
            return false;
        }

        db.Puestos.Remove(entidad);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static PuestoDto Convertir(Puesto entidad) => new()
    {
        IdPuesto = entidad.IdPuesto,
        Nombre = entidad.Nombre ?? string.Empty,
        Descripcion = entidad.Descripcion
    };
}
