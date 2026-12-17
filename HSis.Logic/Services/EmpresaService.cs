#nullable enable
using FluentValidation;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace HSis.Logic.Services;

public sealed class EmpresaService(
    IDbContextFactory<HSisDbContext> dbContextFactory,
    IValidator<Empresa>? validator = null) : IEmpresaService
{
    public async Task<IReadOnlyList<EmpresaDto>> ObtenerEmpresasAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await db.Empresas
            .AsNoTracking()
            .OrderBy(empresa => empresa.Nombre)
            .Select(empresa => new EmpresaDto
            {
                IdEmpresa = empresa.IdEmpresa,
                Nombre = empresa.Nombre ?? string.Empty,
                Calle = empresa.Calle,
                Numero = empresa.Numero,
                Colonia = empresa.Colonia,
                Telefono = empresa.Telefono
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<EmpresaDto> CrearEmpresaAsync(
        EmpresaCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var entidad = new Empresa
        {
            Nombre = request.Nombre,
            Calle = request.Calle,
            Numero = request.Numero,
            Colonia = request.Colonia,
            Telefono = request.Telefono
        };
        await CatalogoValidation.ValidarAsync(validator, entidad, cancellationToken).ConfigureAwait(false);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        db.Empresas.Add(entidad);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(entidad);
    }

    public async Task<EmpresaDto?> ActualizarEmpresaAsync(
        int idEmpresa,
        EmpresaCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entidad = await db.Empresas.FindAsync([idEmpresa], cancellationToken).ConfigureAwait(false);
        if (entidad is null)
        {
            return null;
        }

        entidad.Nombre = request.Nombre;
        entidad.Calle = request.Calle;
        entidad.Numero = request.Numero;
        entidad.Colonia = request.Colonia;
        entidad.Telefono = request.Telefono;
        await CatalogoValidation.ValidarAsync(validator, entidad, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Convertir(entidad);
    }

    public async Task<bool> EliminarEmpresaAsync(int idEmpresa, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entidad = await db.Empresas.FindAsync([idEmpresa], cancellationToken).ConfigureAwait(false);
        if (entidad is null)
        {
            return false;
        }

        db.Empresas.Remove(entidad);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static EmpresaDto Convertir(Empresa entidad) => new()
    {
        IdEmpresa = entidad.IdEmpresa,
        Nombre = entidad.Nombre ?? string.Empty,
        Calle = entidad.Calle,
        Numero = entidad.Numero,
        Colonia = entidad.Colonia,
        Telefono = entidad.Telefono
    };
}
