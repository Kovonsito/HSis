#nullable enable
using System.Security.Claims;
using HSis.Contracts.DTOs;

namespace HSis.Server.Security;

// El costo es informacion de administracion: al resto de roles se les entrega en cero para no exponerlo por la API.
public static class RedaccionCostos
{
    public static IReadOnlyList<MaterialDto> Para(ClaimsPrincipal usuario, IReadOnlyList<MaterialDto> materiales)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(materiales);

        if (usuario.EsAdministrador())
        {
            return materiales;
        }

        return [.. materiales.Select(m => new MaterialDto
        {
            IdMaterial = m.IdMaterial,
            Nombre = m.Nombre,
            StockActual = m.StockActual,
            UnidadMedida = m.UnidadMedida
        })];
    }

    public static IReadOnlyList<KardexMovimientoDto> Para(ClaimsPrincipal usuario, IReadOnlyList<KardexMovimientoDto> movimientos)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(movimientos);

        if (usuario.EsAdministrador())
        {
            return movimientos;
        }

        return [.. movimientos.Select(m => new KardexMovimientoDto
        {
            IdMovimiento = m.IdMovimiento,
            IdMaterial = m.IdMaterial,
            MaterialNombre = m.MaterialNombre,
            IdUsuario = m.IdUsuario,
            UsuarioNombre = m.UsuarioNombre,
            Fecha = m.Fecha,
            Cantidad = m.Cantidad,
            Motivo = m.Motivo,
            TipoMovimiento = m.TipoMovimiento
        })];
    }
}
