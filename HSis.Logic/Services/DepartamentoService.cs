#nullable enable
using FluentValidation;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace HSis.Logic.Services;

public sealed class DepartamentoService(
    IDbContextFactory<HSisDbContext> dbContextFactory,
    IValidator<Departamento>? validator = null) : IDepartamentoService
{
    public async Task<IReadOnlyList<DepartamentoDto>> ObtenerDepartamentosAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await db.Departamentos
            .AsNoTracking()
            .OrderBy(departamento => departamento.Nombre)
            .Select(departamento => new DepartamentoDto
            {
                IdDepartamento = departamento.IdDepartamento,
                Nombre = departamento.Nombre ?? string.Empty,
                Descripcion = departamento.Descripcion
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<DepartamentoDto> CrearDepartamentoAsync(
        DepartamentoCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var entidad = new Departamento
        {
            Nombre = request.Nombre,
            Descripcion = request.Descripcion
        };
        await CatalogoValidation.ValidarAsync(validator, entidad, cancellationToken).ConfigureAwait(false);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        db.Departamentos.Add(entidad);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(entidad);
    }

    public async Task<DepartamentoDto?> ActualizarDepartamentoAsync(
        int idDepartamento,
        DepartamentoCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entidad = await db.Departamentos.FindAsync([idDepartamento], cancellationToken).ConfigureAwait(false);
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

    public async Task<bool> EliminarDepartamentoAsync(int idDepartamento, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entidad = await db.Departamentos.FindAsync([idDepartamento], cancellationToken).ConfigureAwait(false);
        if (entidad is null)
        {
            return false;
        }

        db.Departamentos.Remove(entidad);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static DepartamentoDto Convertir(Departamento entidad) => new()
    {
        IdDepartamento = entidad.IdDepartamento,
        Nombre = entidad.Nombre ?? string.Empty,
        Descripcion = entidad.Descripcion
    };
}
