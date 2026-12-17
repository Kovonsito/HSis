#nullable enable
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.Server.Configurations;
using HSis.Server.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HSis.Server.Controllers;

[ApiController]
[Authorize(Policy = PoliticasAutorizacion.PersonalAtencion)]
[Route("api/[controller]")]
public sealed class MaterialesController(IMaterialService materialService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MaterialDto>>> ObtenerTodos(CancellationToken cancellationToken)
        => Ok(RedaccionCostos.Para(User, await materialService.ObtenerMaterialesAsync(cancellationToken)));

    [HttpGet("{idMaterial}/kardex")]
    public async Task<ActionResult<IReadOnlyList<KardexMovimientoDto>>> ObtenerKardex(
        int idMaterial,
        CancellationToken cancellationToken)
        => Ok(RedaccionCostos.Para(User, await materialService.ObtenerKardexPorMaterialAsync(idMaterial, cancellationToken)));

    [Authorize(Policy = PoliticasAutorizacion.Administrador)]
    [HttpPut("{idMaterial}/costo")]
    public async Task<IActionResult> ActualizarCosto(
        int idMaterial,
        [FromBody] decimal nuevoCosto,
        CancellationToken cancellationToken)
    {
        await materialService.ActualizarCostoMaterialAsync(idMaterial, nuevoCosto, cancellationToken);
        return NoContent();
    }

    [HttpPost("movimientos")]
    public async Task<IActionResult> RegistrarMovimiento(
        [FromBody] KardexMovimientoDto movimiento,
        CancellationToken cancellationToken)
    {
        await materialService.RegistrarMovimientoAsync(movimiento, cancellationToken);
        return Ok();
    }
}
