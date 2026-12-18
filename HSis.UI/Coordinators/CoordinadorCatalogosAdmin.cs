#nullable enable
using System.Runtime.Versioning;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.UI.Controls;
using HSis.UI.Factories;
using HSis.UI.Forms.Catalogos;
using HSis.UI.Forms.Otros;
using HSis.UI.Helpers;

namespace HSis.UI.Coordinators;

public sealed record ServiciosCatalogosAdmin(
    IUsuarioService UsuarioService,
    IMaterialService MaterialService,
    IDepartamentoService DepartamentoService,
    ISucursalService SucursalService,
    IEmpresaService EmpresaService,
    IPuestoService PuestoService,
    IRolUsuarioService RolUsuarioService);

[SupportedOSPlatform("windows")]
public sealed class CoordinadorCatalogosAdmin(
    Form formulario,
    TabControl tabMain,
    IFabricaFormularios formFactory,
    ServiciosCatalogosAdmin servicios)
{
    private readonly VistaCatalogoAdminControl _vistaMateriales = new("Inventario", mostrarKardex: true);
    private readonly VistaCatalogoAdminControl _vistaUsuarios = new("Usuarios");
    private readonly VistaCatalogoAdminControl _vistaDepartamentos = new("Departamentos");
    private readonly VistaCatalogoAdminControl _vistaSucursales = new("Sucursales");
    private readonly VistaCatalogoAdminControl _vistaEmpresas = new("Empresas");
    private readonly VistaCatalogoAdminControl _vistaPuestos = new("Puestos");
    private readonly VistaCatalogoAdminControl _vistaRoles = new("Roles");
    private readonly Dictionary<string, TabPage> _paginasCatalogos = [];
    private readonly HashSet<string> _catalogosCargados = [];

    public void ConfigurarPestanas()
    {
        if (_paginasCatalogos.Count > 0)
        {
            return;
        }

        ConfigurarColumnasCatalogos();
        RegistrarPaginasCatalogos();
        VincularEventosCatalogos();
    }

    public bool IntentarSeleccionarCatalogo(string clave, TopBarControl topBar)
    {
        if (!_paginasCatalogos.TryGetValue(clave, out var paginaCatalogo))
        {
            return false;
        }

        tabMain.SelectedTab = paginaCatalogo;
        ConfigurarEncabezadoCatalogo(clave, topBar);
        _ = ManejadorErroresUI.EjecutarSeguroAsync(
            () => CargarCatalogoPorClaveAsync(clave),
            $"cargar el catálogo {clave}",
            formulario);
        return true;
    }

    private void ConfigurarColumnasCatalogos()
    {
        _vistaMateriales.ConfigurarColumnas(
            ("IdMaterial", "Id", 70), ("Nombre", "Nombre", 180), ("Costo", "Costo", 100),
            ("Inventario", "Existencias", 100), ("UnidadMedida", "Unidad de medida", 140));
        _vistaUsuarios.ConfigurarColumnas(
            ("IdUsuario", "Id", 70), ("Nombre", "Nombre", 170), ("Departamento", "Departamento", 130),
            ("Puesto", "Puesto", 130), ("Sucursal", "Sucursal", 130), ("Rol", "Rol", 80));
        _vistaDepartamentos.ConfigurarColumnas(
            ("IdDepartamento", "Id", 70), ("Nombre", "Nombre", 180), ("Descripcion", "Descripción", 260));
        _vistaSucursales.ConfigurarColumnas(
            ("IdSucursal", "Id", 70), ("Nombre", "Nombre", 150), ("Empresa", "Empresa", 140),
            ("Calle", "Calle", 140), ("Numero", "Número", 80), ("Colonia", "Colonia", 130), ("Telefono", "Teléfono", 120));
        _vistaEmpresas.ConfigurarColumnas(
            ("IdEmpresa", "Id", 70), ("Nombre", "Nombre", 170), ("Calle", "Calle", 140),
            ("Numero", "Número", 80), ("Colonia", "Colonia", 130), ("Telefono", "Teléfono", 120));
        _vistaPuestos.ConfigurarColumnas(
            ("IdPuesto", "Id", 70), ("Nombre", "Nombre", 180), ("Descripcion", "Descripción", 260));
        _vistaRoles.ConfigurarColumnas(
            ("IdRol", "Id", 70), ("Descripcion", "Descripción", 260));
    }

    private void RegistrarPaginasCatalogos()
    {
        AgregarPaginaCatalogo("inventario", "Inventario", _vistaMateriales);
        AgregarPaginaCatalogo("usuarios", "Usuarios", _vistaUsuarios);
        AgregarPaginaCatalogo("departamentos", "Departamentos", _vistaDepartamentos);
        AgregarPaginaCatalogo("sucursales", "Sucursales", _vistaSucursales);
        AgregarPaginaCatalogo("empresas", "Empresas", _vistaEmpresas);
        AgregarPaginaCatalogo("puestos", "Puestos", _vistaPuestos);
        AgregarPaginaCatalogo("roles", "Roles", _vistaRoles);
    }

    private void VincularEventosCatalogos()
    {
        VincularCrudVista<MaterialCatalogoForm, MaterialDto>(
            _vistaMateriales, "material", CargarMaterialesAsync,
            (frm, dto) => frm.Editar(dto),
            dto => servicios.MaterialService.EliminarMaterialAsync(dto.IdMaterial));
        _vistaMateriales.KardexClic += (_, _) => AbrirKardex();

        VincularCrudVista<UsuarioCatalogoForm, UsuarioDto>(
            _vistaUsuarios, "usuario", CargarUsuariosAsync,
            (frm, dto) => frm.Editar(dto),
            dto => servicios.UsuarioService.EliminarUsuarioAsync(dto.IdUsuario));

        VincularCrudVista<DepartamentoCatalogoForm, DepartamentoDto>(
            _vistaDepartamentos, "departamento", CargarDepartamentosAsync,
            (frm, dto) => frm.Editar(dto),
            dto => servicios.DepartamentoService.EliminarDepartamentoAsync(dto.IdDepartamento));

        VincularCrudVista<SucursalCatalogoForm, SucursalDto>(
            _vistaSucursales, "sucursal", CargarSucursalesAsync,
            (frm, dto) => frm.Editar(dto),
            dto => servicios.SucursalService.EliminarSucursalAsync(dto.IdSucursal));

        VincularCrudVista<EmpresaCatalogoForm, EmpresaDto>(
            _vistaEmpresas, "empresa", CargarEmpresasAsync,
            (frm, dto) => frm.Editar(dto),
            dto => servicios.EmpresaService.EliminarEmpresaAsync(dto.IdEmpresa));

        VincularCrudVista<PuestoCatalogoForm, PuestoDto>(
            _vistaPuestos, "puesto", CargarPuestosAsync,
            (frm, dto) => frm.Editar(dto),
            dto => servicios.PuestoService.EliminarPuestoAsync(dto.IdPuesto));

        VincularCrudVista<RolUsuarioCatalogoForm, RolUsuarioDto>(
            _vistaRoles, "rol", CargarRolesAsync,
            (frm, dto) => frm.Editar(dto),
            dto => servicios.RolUsuarioService.EliminarRolUsuarioAsync(dto.IdRol));
    }

    private void VincularCrudVista<TForm, TDto>(
        VistaCatalogoAdminControl vista,
        string nombreEntidad,
        Func<Task> cargar,
        Action<TForm, TDto> prepararEdicion,
        Func<TDto, Task<bool>> eliminar)
        where TForm : Form
        where TDto : class
    {
        vista.ActualizarClic += async (_, _) => await cargar();
        vista.NuevoClic += async (_, _) =>
        {
            using var frm = formFactory.Crear<TForm>();
            if (frm.ShowDialog(formulario) == DialogResult.OK)
            {
                await cargar();
            }
        };
        vista.EditarClic += async (_, _) =>
        {
            var seleccionado = vista.ObtenerSeleccionado<TDto>();
            if (seleccionado is null) return;

            using var frm = formFactory.Crear<TForm>();
            prepararEdicion(frm, seleccionado);
            if (frm.ShowDialog(formulario) == DialogResult.OK)
            {
                await cargar();
            }
        };
        vista.EliminarClic += async (_, _) =>
        {
            var seleccionado = vista.ObtenerSeleccionado<TDto>();
            if (seleccionado is null) return;

            await EliminarCatalogoAsync(vista, nombreEntidad, () => eliminar(seleccionado), cargar);
        };
    }

    private void AgregarPaginaCatalogo(string clave, string titulo, VistaCatalogoAdminControl vista)
    {
        var pagina = new TabPage(titulo)
        {
            Name = $"tab{titulo.Replace(" ", string.Empty)}",
            BackColor = TemaVisual.FondoApp,
            Padding = new Padding(3)
        };
        pagina.Controls.Add(vista);
        tabMain.Controls.Add(pagina);
        _paginasCatalogos[clave] = pagina;
    }

    private void AbrirKardex()
    {
        using var frmK = formFactory.Crear<KardexForm>();
        frmK.ShowDialog(formulario);
    }

    private Task CargarMaterialesAsync()
        => CargarCatalogoAsync(
            "inventario", _vistaMateriales, servicios.MaterialService.ObtenerMaterialesAsync,
            m => new FilaCatalogoAdmin(m, [m.IdMaterial, m.Nombre, m.CostoUnitario.ToString("C2"), m.StockActual, m.UnidadMedida]),
            "Error al cargar los materiales");

    private Task CargarUsuariosAsync()
        => CargarCatalogoAsync(
            "usuarios", _vistaUsuarios, servicios.UsuarioService.ObtenerUsuariosAsync,
            u => new FilaCatalogoAdmin(u, [u.IdUsuario, u.Nombre, u.DepartamentoNombre ?? "Sin departamento", u.PuestoNombre ?? "Sin puesto", u.SucursalNombre ?? "Sin sucursal", u.RolNombre ?? "Sin rol"]),
            "Error al cargar los usuarios");

    private Task CargarDepartamentosAsync()
        => CargarCatalogoAsync(
            "departamentos", _vistaDepartamentos, servicios.DepartamentoService.ObtenerDepartamentosAsync,
            d => new FilaCatalogoAdmin(d, [d.IdDepartamento, d.Nombre, d.Descripcion ?? string.Empty]),
            "Error al cargar los departamentos");

    private Task CargarSucursalesAsync()
        => CargarCatalogoAsync(
            "sucursales", _vistaSucursales, servicios.SucursalService.ObtenerSucursalesAsync,
            s => new FilaCatalogoAdmin(s, [s.IdSucursal, s.Nombre, s.EmpresaNombre ?? "Sin empresa", s.Calle ?? string.Empty, s.Numero ?? string.Empty, s.Colonia ?? string.Empty, s.Telefono ?? string.Empty]),
            "Error al cargar las sucursales");

    private Task CargarEmpresasAsync()
        => CargarCatalogoAsync(
            "empresas", _vistaEmpresas, servicios.EmpresaService.ObtenerEmpresasAsync,
            e => new FilaCatalogoAdmin(e, [e.IdEmpresa, e.Nombre, e.Calle ?? string.Empty, e.Numero ?? string.Empty, e.Colonia ?? string.Empty, e.Telefono ?? string.Empty]),
            "Error al cargar las empresas");

    private Task CargarPuestosAsync()
        => CargarCatalogoAsync(
            "puestos", _vistaPuestos, servicios.PuestoService.ObtenerPuestosAsync,
            p => new FilaCatalogoAdmin(p, [p.IdPuesto, p.Nombre, p.Descripcion ?? string.Empty]),
            "Error al cargar los puestos");

    private Task CargarRolesAsync()
        => CargarCatalogoAsync(
            "roles", _vistaRoles, servicios.RolUsuarioService.ObtenerRolesUsuarioAsync,
            r => new FilaCatalogoAdmin(r, [r.IdRol, r.Descripcion]),
            "Error al cargar los roles");

    private async Task CargarCatalogoAsync<T>(
        string clave,
        VistaCatalogoAdminControl vista,
        Func<CancellationToken, Task<IReadOnlyList<T>>> obtener,
        Func<T, FilaCatalogoAdmin> crearFila,
        string mensajeError)
    {
        await vista.EjecutarCargaAsync(async () =>
        {
            await formulario.EjecutarOperacionAsync(async () =>
            {
                var registros = await obtener(CancellationToken.None);
                vista.CargarFilas(registros.Select(crearFila));
                _catalogosCargados.Add(clave);
            }, mensajeError, $"catalogo-{clave}-carga");
        }, $"catalogo-{clave}");
    }

    private async Task EliminarCatalogoAsync(
        VistaCatalogoAdminControl vista,
        string entidad,
        Func<Task<bool>> eliminar,
        Func<Task> recargar)
    {
        if (!DialogoUIHelper.Confirmar($"¿Desea eliminar el {entidad} seleccionado?"))
        {
            return;
        }

        var eliminado = false;
        await vista.EjecutarCargaAsync(async () =>
        {
            await formulario.EjecutarOperacionAsync(async () =>
            {
                eliminado = await eliminar();
                if (!eliminado)
                {
                    throw new KeyNotFoundException($"El {entidad} ya no existe.");
                }
            }, $"Error al eliminar el {entidad}", $"catalogo-{entidad}-eliminar");
        }, $"catalogo-{entidad}");

        if (eliminado)
        {
            await recargar();
        }
    }

    private Task CargarCatalogoPorClaveAsync(string clave)
        => clave switch
        {
            "inventario" => CargarSiEsNecesarioAsync(clave, CargarMaterialesAsync),
            "usuarios" => CargarSiEsNecesarioAsync(clave, CargarUsuariosAsync),
            "departamentos" => CargarSiEsNecesarioAsync(clave, CargarDepartamentosAsync),
            "sucursales" => CargarSiEsNecesarioAsync(clave, CargarSucursalesAsync),
            "empresas" => CargarSiEsNecesarioAsync(clave, CargarEmpresasAsync),
            "puestos" => CargarSiEsNecesarioAsync(clave, CargarPuestosAsync),
            "roles" => CargarSiEsNecesarioAsync(clave, CargarRolesAsync),
            _ => Task.CompletedTask
        };

    private async Task CargarSiEsNecesarioAsync(string clave, Func<Task> cargar)
    {
        if (_catalogosCargados.Contains(clave))
        {
            return;
        }

        await cargar();
    }

    private static void ConfigurarEncabezadoCatalogo(string clave, TopBarControl topBar)
    {
        var (titulo, subtitulo) = clave switch
        {
            "inventario" => ("Inventario", "Gestión de materiales y existencias"),
            "usuarios" => ("Usuarios", "Gestión de usuarios y asignación de roles"),
            "departamentos" => ("Departamentos", "Catálogo de departamentos"),
            "sucursales" => ("Sucursales", "Catálogo de sucursales y empresas"),
            "empresas" => ("Empresas", "Catálogo de empresas"),
            "puestos" => ("Puestos", "Catálogo de puestos"),
            "roles" => ("Roles", "Catálogo de roles de usuario"),
            _ => ("Panel de Control", "Mesa de Servicio y Gestión Global")
        };

        topBar.Titulo = titulo;
        topBar.Subtitulo = subtitulo;
    }
}
