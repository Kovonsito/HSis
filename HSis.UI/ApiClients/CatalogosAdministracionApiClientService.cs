#nullable enable
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;

namespace HSis.UI.ApiClients;

public sealed class CatalogosAdministracionApiClientService(HttpClient httpClient) :
    IDepartamentoService,
    ISucursalService,
    IEmpresaService,
    IPuestoService,
    IRolUsuarioService
{
    public Task<IReadOnlyList<DepartamentoDto>> ObtenerDepartamentosAsync(CancellationToken cancellationToken = default)
        => ObtenerListaAsync<DepartamentoDto>("api/Catalogos/departamentos", cancellationToken);

    public Task<DepartamentoDto> CrearDepartamentoAsync(
        DepartamentoCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
        => CrearAsync<DepartamentoDto>("api/Catalogos/departamentos", request, "departamento", cancellationToken);

    public Task<DepartamentoDto?> ActualizarDepartamentoAsync(
        int idDepartamento,
        DepartamentoCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
        => ActualizarAsync<DepartamentoDto>($"api/Catalogos/departamentos/{idDepartamento}", request, cancellationToken);

    public Task<bool> EliminarDepartamentoAsync(int idDepartamento, CancellationToken cancellationToken = default)
        => EliminarAsync($"api/Catalogos/departamentos/{idDepartamento}", cancellationToken);

    public Task<IReadOnlyList<SucursalDto>> ObtenerSucursalesAsync(CancellationToken cancellationToken = default)
        => ObtenerListaAsync<SucursalDto>("api/Catalogos/sucursales", cancellationToken);

    public Task<SucursalDto> CrearSucursalAsync(
        SucursalCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
        => CrearAsync<SucursalDto>("api/Catalogos/sucursales", request, "sucursal", cancellationToken);

    public Task<SucursalDto?> ActualizarSucursalAsync(
        int idSucursal,
        SucursalCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
        => ActualizarAsync<SucursalDto>($"api/Catalogos/sucursales/{idSucursal}", request, cancellationToken);

    public Task<bool> EliminarSucursalAsync(int idSucursal, CancellationToken cancellationToken = default)
        => EliminarAsync($"api/Catalogos/sucursales/{idSucursal}", cancellationToken);

    public Task<IReadOnlyList<EmpresaDto>> ObtenerEmpresasAsync(CancellationToken cancellationToken = default)
        => ObtenerListaAsync<EmpresaDto>("api/Catalogos/empresas", cancellationToken);

    public Task<EmpresaDto> CrearEmpresaAsync(
        EmpresaCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
        => CrearAsync<EmpresaDto>("api/Catalogos/empresas", request, "empresa", cancellationToken);

    public Task<EmpresaDto?> ActualizarEmpresaAsync(
        int idEmpresa,
        EmpresaCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
        => ActualizarAsync<EmpresaDto>($"api/Catalogos/empresas/{idEmpresa}", request, cancellationToken);

    public Task<bool> EliminarEmpresaAsync(int idEmpresa, CancellationToken cancellationToken = default)
        => EliminarAsync($"api/Catalogos/empresas/{idEmpresa}", cancellationToken);

    public Task<IReadOnlyList<PuestoDto>> ObtenerPuestosAsync(CancellationToken cancellationToken = default)
        => ObtenerListaAsync<PuestoDto>("api/Catalogos/puestos", cancellationToken);

    public Task<PuestoDto> CrearPuestoAsync(
        PuestoCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
        => CrearAsync<PuestoDto>("api/Catalogos/puestos", request, "puesto", cancellationToken);

    public Task<PuestoDto?> ActualizarPuestoAsync(
        int idPuesto,
        PuestoCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
        => ActualizarAsync<PuestoDto>($"api/Catalogos/puestos/{idPuesto}", request, cancellationToken);

    public Task<bool> EliminarPuestoAsync(int idPuesto, CancellationToken cancellationToken = default)
        => EliminarAsync($"api/Catalogos/puestos/{idPuesto}", cancellationToken);

    public Task<IReadOnlyList<RolUsuarioDto>> ObtenerRolesUsuarioAsync(CancellationToken cancellationToken = default)
        => ObtenerListaAsync<RolUsuarioDto>("api/Catalogos/roles", cancellationToken);

    public Task<RolUsuarioDto> CrearRolUsuarioAsync(
        RolUsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
        => CrearAsync<RolUsuarioDto>("api/Catalogos/roles", request, "rol", cancellationToken);

    public Task<RolUsuarioDto?> ActualizarRolUsuarioAsync(
        int idRol,
        RolUsuarioCatalogoRequestDto request,
        CancellationToken cancellationToken = default)
        => ActualizarAsync<RolUsuarioDto>($"api/Catalogos/roles/{idRol}", request, cancellationToken);

    public Task<bool> EliminarRolUsuarioAsync(int idRol, CancellationToken cancellationToken = default)
        => EliminarAsync($"api/Catalogos/roles/{idRol}", cancellationToken);

    private async Task<IReadOnlyList<T>> ObtenerListaAsync<T>(string route, CancellationToken cancellationToken)
        => await httpClient.GetFromJsonWithDetailsAsync<List<T>>(route, cancellationToken).ConfigureAwait(false) ?? [];

    private async Task<T> CrearAsync<T>(string route, object request, string nombre, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsJsonAsync(route, request, cancellationToken).ConfigureAwait(false);
        return await response.ReadRequiredJsonWithDetailsAsync<T>($"{nombre} creado", cancellationToken).ConfigureAwait(false);
    }

    private async Task<T?> ActualizarAsync<T>(string route, object request, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PutAsJsonAsync(route, request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return default;
        }

        return await response.ReadFromJsonWithDetailsAsync<T>(cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> EliminarAsync(string route, CancellationToken cancellationToken)
    {
        using var response = await httpClient.DeleteAsync(route, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }
}
