#nullable enable
using FluentValidation;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace HSis.Logic.Services;

public sealed class SucursalService(
    IDbContextFactory<HSisDbContext> dbContextFactory,
    IValidator<Sucursal>? validator = null) : ISucursalService
{
    public async Task<IReadOnlyList<SucursalDto>> ObtenerSucursalesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await db.Sucursales
            .AsNoTracking()
            .Include(sucursal => sucursal.Empresa)
            .OrderBy(sucursal => sucursal.Nombre)
            .Select(sucursal => new SucursalDto
            {
                IdSucursal = sucursal.IdSucursal,
                Nombre = sucursal.Nombre ?? string.Empty,
                Calle = sucursal.Calle,
                Numero = sucursal.Numero,
                Colonia = sucursal.Colonia,
                Telefono = sucursal.Telefono,
                IdEmpresa = sucursal.IdEmpresa,
                EmpresaNombre = sucursal.Empresa == null ? null : sucursal.Empresa.Nombre
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<SucursalDto> CrearSucursalAsync(
        SucursalCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var entidad = new Sucursal
        {
            Nombre = request.Nombre,
            Calle = request.Calle,
            Numero = request.Numero,
            Colonia = request.Colonia,
            Telefono = request.Telefono,
            IdEmpresa = request.IdEmpresa
        };
        await CatalogoValidation.ValidarAsync(validator, entidad, cancellationToken).ConfigureAwait(false);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        db.Sucursales.Add(entidad);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await db.Entry(entidad).Reference(sucursal => sucursal.Empresa).LoadAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(entidad);
    }

    public async Task<SucursalDto?> ActualizarSucursalAsync(
        int idSucursal,
        SucursalCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entidad = await db.Sucursales.FindAsync([idSucursal], cancellationToken).ConfigureAwait(false);
        if (entidad is null)
        {
            return null;
        }

        entidad.Nombre = request.Nombre;
        entidad.Calle = request.Calle;
        entidad.Numero = request.Numero;
        entidad.Colonia = request.Colonia;
        entidad.Telefono = request.Telefono;
        entidad.IdEmpresa = request.IdEmpresa;
        await CatalogoValidation.ValidarAsync(validator, entidad, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await db.Entry(entidad).Reference(sucursal => sucursal.Empresa).LoadAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(entidad);
    }

    public async Task<bool> EliminarSucursalAsync(int idSucursal, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entidad = await db.Sucursales.FindAsync([idSucursal], cancellationToken).ConfigureAwait(false);
        if (entidad is null)
        {
            return false;
        }

        db.Sucursales.Remove(entidad);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static SucursalDto Convertir(Sucursal entidad) => new()
    {
        IdSucursal = entidad.IdSucursal,
        Nombre = entidad.Nombre ?? string.Empty,
        Calle = entidad.Calle,
        Numero = entidad.Numero,
        Colonia = entidad.Colonia,
        Telefono = entidad.Telefono,
        IdEmpresa = entidad.IdEmpresa,
        EmpresaNombre = entidad.Empresa?.Nombre
    };
}
