#nullable enable
using FluentValidation;
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.Data.Models;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;

namespace HSis.Logic.Services;

/// <summary>
/// Servicio para gestionar operaciones relacionadas con Usuarios.
/// Incluye autenticación, creación y obtención de datos de usuario.
/// </summary>
public sealed class UsuarioService(
    IDbContextFactory<HSisDbContext> dbContextFactory,
    IMapper mapper,
    IValidator<UsuarioDto>? validator = null) : IUsuarioService
{
    public async Task<IReadOnlyList<UsuarioDto>> ObtenerUsuariosAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var usuarios = await db.Usuarios
            .AsNoTracking()
            .Include(usuario => usuario.Departamento)
            .Include(usuario => usuario.Puesto)
            .Include(usuario => usuario.Sucursal)
            .Include(usuario => usuario.Rol)
            .OrderBy(usuario => usuario.Nombre)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return mapper.Map<List<UsuarioDto>>(usuarios);
    }

    public async Task<UsuarioDto> CrearUsuarioAsync(
        UsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var usuarioDto = new UsuarioDto
        {
            Nombre = request.Nombre,
            IdDepartamento = request.IdDepartamento,
            IdPuesto = request.IdPuesto,
            IdSucursal = request.IdSucursal,
            IdRol = request.IdRol,
            Contraseña = request.Contraseña
        };
        await CatalogoValidation.ValidarAsync(validator, usuarioDto, cancellationToken).ConfigureAwait(false);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var usuario = new Usuario
        {
            Nombre = request.Nombre,
            IdDepartamento = request.IdDepartamento,
            IdPuesto = request.IdPuesto,
            IdSucursal = request.IdSucursal,
            IdRol = request.IdRol,
            Contraseña = HashPassword(request.Contraseña)
        };
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await CargarRelacionesAsync(db, usuario, cancellationToken).ConfigureAwait(false);
        return mapper.Map<UsuarioDto>(usuario);
    }

    public async Task<UsuarioDto?> ActualizarUsuarioAsync(
        int idUsuario,
        UsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var usuarioDto = new UsuarioDto
        {
            IdUsuario = idUsuario,
            Nombre = request.Nombre,
            IdDepartamento = request.IdDepartamento,
            IdPuesto = request.IdPuesto,
            IdSucursal = request.IdSucursal,
            IdRol = request.IdRol,
            Contraseña = request.Contraseña
        };
        await CatalogoValidation.ValidarAsync(validator, usuarioDto, cancellationToken).ConfigureAwait(false);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var usuario = await db.Usuarios.FindAsync([idUsuario], cancellationToken).ConfigureAwait(false);
        if (usuario is null)
        {
            return null;
        }

        usuario.Nombre = request.Nombre;
        usuario.IdDepartamento = request.IdDepartamento;
        usuario.IdPuesto = request.IdPuesto;
        usuario.IdSucursal = request.IdSucursal;
        usuario.IdRol = request.IdRol;
        if (!string.IsNullOrWhiteSpace(request.Contraseña))
        {
            usuario.Contraseña = HashPassword(request.Contraseña);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await CargarRelacionesAsync(db, usuario, cancellationToken).ConfigureAwait(false);
        return mapper.Map<UsuarioDto>(usuario);
    }

    public async Task<bool> EliminarUsuarioAsync(int idUsuario, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var usuario = await db.Usuarios.FindAsync([idUsuario], cancellationToken).ConfigureAwait(false);
        if (usuario is null)
        {
            return false;
        }

        db.Usuarios.Remove(usuario);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public static string HashPassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return string.Empty;
        }

        return BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);
    }

    private static bool VerifyPassword(string? password, string? hash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hash))
        {
            return false;
        }

        return BCrypt.Net.BCrypt.Verify(password, hash);
    }

    public async Task RehashearContraseñasAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var usuarios = await db.Usuarios.ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (var usuario in usuarios)
        {
            cancellationToken.ThrowIfCancellationRequested();
            usuario.Contraseña = HashPassword(usuario.Contraseña);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<UsuarioDto?> AutenticarAsync(
        string nombreUsuario,
        string contraseña,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var usuario = await db.Usuarios
            .AsNoTracking()
            .Include(u => u.Departamento)
            .Include(u => u.Puesto)
            .Include(u => u.Sucursal)
            .Include(u => u.Rol)
            .FirstOrDefaultAsync(u => u.Nombre == nombreUsuario, cancellationToken)
            .ConfigureAwait(false);

        if (usuario != null && VerifyPassword(contraseña, usuario.Contraseña))
        {
            return mapper.Map<UsuarioDto>(usuario);
        }

        return null;
    }

    public async Task<IReadOnlyList<UsuarioDto>> ObtenerUsuariosPorRolAsync(
        int idRol,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var usuarios = await db.Usuarios
            .AsNoTracking()
            .Where(u => u.IdRol == idRol)
            .Include(u => u.Departamento)
            .Include(u => u.Puesto)
            .Include(u => u.Sucursal)
            .Include(u => u.Rol)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return mapper.Map<List<UsuarioDto>>(usuarios);
    }

    public Task<IReadOnlyList<UsuarioDto>> ObtenerUsuariosPorRolAsync(
        RolUsuarioEnum rol,
        CancellationToken cancellationToken = default)
        => ObtenerUsuariosPorRolAsync((int)rol, cancellationToken);

    private static async Task CargarRelacionesAsync(
        HSisDbContext db,
        Usuario usuario,
        CancellationToken cancellationToken)
    {
        await db.Entry(usuario).Reference(u => u.Departamento).LoadAsync(cancellationToken).ConfigureAwait(false);
        await db.Entry(usuario).Reference(u => u.Puesto).LoadAsync(cancellationToken).ConfigureAwait(false);
        await db.Entry(usuario).Reference(u => u.Sucursal).LoadAsync(cancellationToken).ConfigureAwait(false);
        await db.Entry(usuario).Reference(u => u.Rol).LoadAsync(cancellationToken).ConfigureAwait(false);
    }
}
