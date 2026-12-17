#nullable enable
using FluentValidation;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace HSis.Logic.Services;

public sealed class RolUsuarioService(
    IDbContextFactory<HSisDbContext> dbContextFactory,
    IValidator<RolUsuario>? validator = null) : IRolUsuarioService
{
    public async Task<IReadOnlyList<RolUsuarioDto>> ObtenerRolesUsuarioAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await db.RolesUsuarios
            .AsNoTracking()
            .OrderBy(rol => rol.Descripcion)
            .Select(rol => new RolUsuarioDto
            {
                IdRol = rol.IdRol,
                Descripcion = rol.Descripcion ?? string.Empty
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<RolUsuarioDto> CrearRolUsuarioAsync(
        RolUsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var entidad = new RolUsuario
        {
            Descripcion = request.Descripcion
        };
        await CatalogoValidation.ValidarAsync(validator, entidad, cancellationToken).ConfigureAwait(false);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        db.RolesUsuarios.Add(entidad);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(entidad);
    }

    public async Task<RolUsuarioDto?> ActualizarRolUsuarioAsync(
        int idRol,
        RolUsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entidad = await db.RolesUsuarios.FindAsync([idRol], cancellationToken).ConfigureAwait(false);
        if (entidad is null)
        {
            return null;
        }

        entidad.Descripcion = request.Descripcion;
        await CatalogoValidation.ValidarAsync(validator, entidad, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(entidad);
    }

    public async Task<bool> EliminarRolUsuarioAsync(int idRol, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entidad = await db.RolesUsuarios.FindAsync([idRol], cancellationToken).ConfigureAwait(false);
        if (entidad is null)
        {
            return false;
        }

        db.RolesUsuarios.Remove(entidad);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static RolUsuarioDto Convertir(RolUsuario entidad) => new()
    {
        IdRol = entidad.IdRol,
        Descripcion = entidad.Descripcion ?? string.Empty
    };
}
