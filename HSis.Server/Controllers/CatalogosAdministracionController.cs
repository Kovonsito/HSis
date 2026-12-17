#nullable enable
using HSis.Contracts.DTOs;
using HSis.Contracts.Errors;
using HSis.Contracts.Services;
using HSis.Server.Configurations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HSis.Server.Controllers;

[ApiController]
[Authorize(Policy = PoliticasAutorizacion.AdministrarCatalogos)]
[Route("api/Catalogos")]
public sealed class CatalogosAdministracionController(
    IMaterialService materialService,
    IUsuarioService usuarioService,
    IDepartamentoService departamentoService,
    ISucursalService sucursalService,
    IEmpresaService empresaService,
    IPuestoService puestoService,
    IRolUsuarioService rolUsuarioService,
    ILogger<CatalogosAdministracionController> logger) : ControllerBase
{
    [HttpGet("materiales")]
    public async Task<ActionResult<IReadOnlyList<MaterialDto>>> ObtenerMateriales(CancellationToken cancellationToken)
        => Ok(await materialService.ObtenerMaterialesAsync(cancellationToken));

    [HttpPost("materiales")]
    public async Task<ActionResult<MaterialDto>> CrearMaterial(
        MaterialCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var material = await materialService.CrearMaterialAsync(request, cancellationToken);
        return Created($"api/Catalogos/materiales/{material.IdMaterial}", material);
    }

    [HttpPut("materiales/{idMaterial:int}")]
    public async Task<ActionResult<MaterialDto>> ActualizarMaterial(
        int idMaterial,
        MaterialCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var material = await materialService.ActualizarMaterialAsync(idMaterial, request, cancellationToken);
        return material is null ? RecursoNoEncontrado("material", idMaterial) : Ok(material);
    }

    [HttpDelete("materiales/{idMaterial:int}")]
    public async Task<IActionResult> EliminarMaterial(int idMaterial, CancellationToken cancellationToken)
        => await materialService.EliminarMaterialAsync(idMaterial, cancellationToken)
            ? NoContent()
            : RecursoNoEncontrado("material", idMaterial);

    [HttpGet("usuarios")]
    public async Task<ActionResult<IReadOnlyList<UsuarioDto>>> ObtenerUsuarios(CancellationToken cancellationToken)
        => Ok(await usuarioService.ObtenerUsuariosAsync(cancellationToken));

    [HttpPost("usuarios")]
    public async Task<ActionResult<UsuarioDto>> CrearUsuario(
        UsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var usuario = await usuarioService.CrearUsuarioAsync(request, cancellationToken);
        return Created($"api/Catalogos/usuarios/{usuario.IdUsuario}", usuario);
    }

    [HttpPut("usuarios/{idUsuario:int}")]
    public async Task<ActionResult<UsuarioDto>> ActualizarUsuario(
        int idUsuario,
        UsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var usuario = await usuarioService.ActualizarUsuarioAsync(idUsuario, request, cancellationToken);
        return usuario is null ? RecursoNoEncontrado("usuario", idUsuario) : Ok(usuario);
    }

    [HttpDelete("usuarios/{idUsuario:int}")]
    public async Task<IActionResult> EliminarUsuario(int idUsuario, CancellationToken cancellationToken)
        => await usuarioService.EliminarUsuarioAsync(idUsuario, cancellationToken)
            ? NoContent()
            : RecursoNoEncontrado("usuario", idUsuario);

    [HttpGet("departamentos")]
    public async Task<ActionResult<IReadOnlyList<DepartamentoDto>>> ObtenerDepartamentos(CancellationToken cancellationToken)
        => Ok(await departamentoService.ObtenerDepartamentosAsync(cancellationToken));

    [HttpPost("departamentos")]
    public async Task<ActionResult<DepartamentoDto>> CrearDepartamento(
        DepartamentoCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var departamento = await departamentoService.CrearDepartamentoAsync(request, cancellationToken);
        return Created($"api/Catalogos/departamentos/{departamento.IdDepartamento}", departamento);
    }

    [HttpPut("departamentos/{idDepartamento:int}")]
    public async Task<ActionResult<DepartamentoDto>> ActualizarDepartamento(
        int idDepartamento,
        DepartamentoCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var departamento = await departamentoService.ActualizarDepartamentoAsync(idDepartamento, request, cancellationToken);
        return departamento is null ? RecursoNoEncontrado("departamento", idDepartamento) : Ok(departamento);
    }

    [HttpDelete("departamentos/{idDepartamento:int}")]
    public async Task<IActionResult> EliminarDepartamento(int idDepartamento, CancellationToken cancellationToken)
        => await departamentoService.EliminarDepartamentoAsync(idDepartamento, cancellationToken)
            ? NoContent()
            : RecursoNoEncontrado("departamento", idDepartamento);

    [HttpGet("sucursales")]
    public async Task<ActionResult<IReadOnlyList<SucursalDto>>> ObtenerSucursales(CancellationToken cancellationToken)
        => Ok(await sucursalService.ObtenerSucursalesAsync(cancellationToken));

    [HttpPost("sucursales")]
    public async Task<ActionResult<SucursalDto>> CrearSucursal(
        SucursalCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var sucursal = await sucursalService.CrearSucursalAsync(request, cancellationToken);
        return Created($"api/Catalogos/sucursales/{sucursal.IdSucursal}", sucursal);
    }

    [HttpPut("sucursales/{idSucursal:int}")]
    public async Task<ActionResult<SucursalDto>> ActualizarSucursal(
        int idSucursal,
        SucursalCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var sucursal = await sucursalService.ActualizarSucursalAsync(idSucursal, request, cancellationToken);
        return sucursal is null ? RecursoNoEncontrado("sucursal", idSucursal) : Ok(sucursal);
    }

    [HttpDelete("sucursales/{idSucursal:int}")]
    public async Task<IActionResult> EliminarSucursal(int idSucursal, CancellationToken cancellationToken)
        => await sucursalService.EliminarSucursalAsync(idSucursal, cancellationToken)
            ? NoContent()
            : RecursoNoEncontrado("sucursal", idSucursal);

    [HttpGet("empresas")]
    public async Task<ActionResult<IReadOnlyList<EmpresaDto>>> ObtenerEmpresas(CancellationToken cancellationToken)
        => Ok(await empresaService.ObtenerEmpresasAsync(cancellationToken));

    [HttpPost("empresas")]
    public async Task<ActionResult<EmpresaDto>> CrearEmpresa(
        EmpresaCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var empresa = await empresaService.CrearEmpresaAsync(request, cancellationToken);
        return Created($"api/Catalogos/empresas/{empresa.IdEmpresa}", empresa);
    }

    [HttpPut("empresas/{idEmpresa:int}")]
    public async Task<ActionResult<EmpresaDto>> ActualizarEmpresa(
        int idEmpresa,
        EmpresaCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var empresa = await empresaService.ActualizarEmpresaAsync(idEmpresa, request, cancellationToken);
        return empresa is null ? RecursoNoEncontrado("empresa", idEmpresa) : Ok(empresa);
    }

    [HttpDelete("empresas/{idEmpresa:int}")]
    public async Task<IActionResult> EliminarEmpresa(int idEmpresa, CancellationToken cancellationToken)
        => await empresaService.EliminarEmpresaAsync(idEmpresa, cancellationToken)
            ? NoContent()
            : RecursoNoEncontrado("empresa", idEmpresa);

    [HttpGet("puestos")]
    public async Task<ActionResult<IReadOnlyList<PuestoDto>>> ObtenerPuestos(CancellationToken cancellationToken)
        => Ok(await puestoService.ObtenerPuestosAsync(cancellationToken));

    [HttpPost("puestos")]
    public async Task<ActionResult<PuestoDto>> CrearPuesto(
        PuestoCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var puesto = await puestoService.CrearPuestoAsync(request, cancellationToken);
        return Created($"api/Catalogos/puestos/{puesto.IdPuesto}", puesto);
    }

    [HttpPut("puestos/{idPuesto:int}")]
    public async Task<ActionResult<PuestoDto>> ActualizarPuesto(
        int idPuesto,
        PuestoCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var puesto = await puestoService.ActualizarPuestoAsync(idPuesto, request, cancellationToken);
        return puesto is null ? RecursoNoEncontrado("puesto", idPuesto) : Ok(puesto);
    }

    [HttpDelete("puestos/{idPuesto:int}")]
    public async Task<IActionResult> EliminarPuesto(int idPuesto, CancellationToken cancellationToken)
        => await puestoService.EliminarPuestoAsync(idPuesto, cancellationToken)
            ? NoContent()
            : RecursoNoEncontrado("puesto", idPuesto);

    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<RolUsuarioDto>>> ObtenerRoles(CancellationToken cancellationToken)
        => Ok(await rolUsuarioService.ObtenerRolesUsuarioAsync(cancellationToken));

    [HttpPost("roles")]
    public async Task<ActionResult<RolUsuarioDto>> CrearRol(
        RolUsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var rol = await rolUsuarioService.CrearRolUsuarioAsync(request, cancellationToken);
        return Created($"api/Catalogos/roles/{rol.IdRol}", rol);
    }

    [HttpPut("roles/{idRol:int}")]
    public async Task<ActionResult<RolUsuarioDto>> ActualizarRol(
        int idRol,
        RolUsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken)
    {
        var rol = await rolUsuarioService.ActualizarRolUsuarioAsync(idRol, request, cancellationToken);
        return rol is null ? RecursoNoEncontrado("rol de usuario", idRol) : Ok(rol);
    }

    [HttpDelete("roles/{idRol:int}")]
    public async Task<IActionResult> EliminarRol(int idRol, CancellationToken cancellationToken)
        => await rolUsuarioService.EliminarRolUsuarioAsync(idRol, cancellationToken)
            ? NoContent()
            : RecursoNoEncontrado("rol de usuario", idRol);

    private ObjectResult RecursoNoEncontrado(string recurso, int id)
    {
        logger.LogWarning(
            "No se encontró el recurso de catálogo {Recurso} con identificador {Id}. TraceId: {TraceId}",
            recurso,
            id,
            HttpContext.TraceIdentifier);

        return this.ProblemConCodigo(
            statusCode: StatusCodes.Status404NotFound,
            title: "Registro no encontrado",
            detail: $"No se encontró el {recurso} con identificador {id}. Compruebe el dato e inténtelo de nuevo.",
            code: ApiErrorCodes.ResourceNotFound);
    }
}
