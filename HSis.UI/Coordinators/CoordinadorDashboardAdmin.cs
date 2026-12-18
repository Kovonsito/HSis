#nullable enable
using System.Runtime.Versioning;
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using HSis.UI.Controls;
using HSis.UI.Factories;
using HSis.UI.Forms.Otros;
using HSis.UI.Forms.Tickets;
using HSis.UI.Helpers;

namespace HSis.UI.Coordinators;

public sealed record ControlesDashboardAdmin(
    Form Formulario,
    SidebarControl Sidebar,
    TopBarControl TopBar,
    VistaTicketsDashboardControl VistaTickets,
    TabControl TabMain,
    Control BtnNuevoTicket,
    Control BtnAbrirReportes);

public sealed record DependenciasDashboardBase(
    IAdministradorSesionUsuario ContextoSesion,
    IAlmacenamientoCredencialesLocal SessionCache,
    IFabricaFormularios FormFactory,
    IClienteSignalRNotificaciones NotificationClient,
    INotificacionesApiClient NotificacionesApiClient,
    IBusEventosNotificaciones EventBus);

[SupportedOSPlatform("windows")]
public sealed class CoordinadorDashboardAdmin(
    ControlesDashboardAdmin controles,
    ITicketService ticketService,
    ServiciosCatalogosAdmin catalogos,
    DependenciasDashboardBase dependencias)
    : CoordinadorDashboardBase(
        controles.Formulario,
        controles.Sidebar,
        controles.TopBar,
        controles.VistaTickets,
        dependencias.ContextoSesion,
        dependencias.SessionCache,
        dependencias.FormFactory,
        dependencias.NotificationClient,
        dependencias.NotificacionesApiClient,
        dependencias.EventBus)
{
    private readonly CoordinadorCatalogosAdmin _catalogosAdmin = new(
        controles.Formulario,
        controles.TabMain,
        dependencias.FormFactory,
        catalogos);
    private List<TicketDto> _tickets = [];
    private TipoKpiDashboard? _kpiActivo;
    private int _numeroRecarga;

    protected override void ConfigurarNavegacion()
    {
        _catalogosAdmin.ConfigurarPestanas();
        ConfiguradorSidebarDashboard.Configurar(
            Sidebar,
            TopBar,
            SessionCache,
            ContextoSesion,
            FabricaMenusSidebar.ParaAdmin(),
            "tickets",
            SeleccionarVista);
    }

    protected override void ConfigurarVistaTickets()
    {
        VistaTickets.ConfigurarKpis(
            [
                TipoKpiDashboard.Disponibles,
                TipoKpiDashboard.Urgentes,
                TipoKpiDashboard.EnProceso,
                TipoKpiDashboard.Cerrados,
                TipoKpiDashboard.Pendientes,
                TipoKpiDashboard.Calificacion
            ],
            [controles.BtnNuevoTicket, controles.BtnAbrirReportes]);

        VistaTickets.Filtro.InicializarFiltros(ConfiguracionFiltrosTickets.ObtenerCamposAdmin());
        VistaTickets.ControladorPaginacion.Vincular(async () => await CargarPaginaActualAsync(recargarKpis: false));
        VistaTickets.KpiClic += MostrarVistaKpi;
        VistaTickets.Grid.CellDoubleClick += VistaTickets_DoubleClick;

        controles.BtnNuevoTicket.Click += (_, _) =>
        {
            using var formularioNuevo = FormFactory.Crear<NuevoTicketForm>();
            if (formularioNuevo.ShowDialog(Formulario) == DialogResult.OK)
            {
                _ = RecargarDatosAsync();
            }
        };

        controles.BtnAbrirReportes.Click += (_, _) => AbrirGeneradorReportes();
    }

    protected override async Task PrepararFiltrosAsync()
    {
        var tecnicos = await catalogos.UsuarioService.ObtenerUsuariosPorRolAsync(RolUsuarioEnum.Tecnico);
        var opciones = new List<object> { "Todos" };
        opciones.AddRange(tecnicos
            .OrderBy(t => t.Nombre)
            .Select(t => (object)new ElementoCombo<int>(t.Nombre ?? $"Técnico #{t.IdUsuario}", t.IdUsuario)));

        VistaTickets.Filtro.CargarOpcionesCombo("Tecnico", opciones);
    }

    public override async Task RecargarDatosAsync()
    {
        VistaTickets.ControladorPaginacion.ReiniciarAPrimeraPagina();
        await CargarPaginaActualAsync(recargarKpis: true);
    }

    private async Task CargarPaginaActualAsync(bool recargarKpis)
    {
        var numeroRecarga = Interlocked.Increment(ref _numeroRecarga);

        await Formulario.EjecutarOperacionAsync(async () =>
        {
            var valores = VistaTickets.Filtro.ObtenerValoresFiltros();
            var filtros = ConstruirFiltrosConKpi(valores);
            SincronizarKpiSeleccionado(valores);

            var pagina = Math.Max(1, VistaTickets.ControladorPaginacion.PaginaActual);
            var tamanoPagina = VistaTickets.ControladorPaginacion.TamanoPagina > 0
                ? VistaTickets.ControladorPaginacion.TamanoPagina
                : 25;

            var ticketsTask = ticketService.ObtenerTicketsFiltradosPaginadosAsync(filtros, pagina, tamanoPagina);
            var resumenTask = recargarKpis
                ? ticketService.ObtenerResumenDashboardAsync(filtros.IdTecnico, filtros.FechaAltaInicio, filtros.FechaAltaFin)
                : null;

            if (resumenTask is not null)
            {
                await Task.WhenAll(ticketsTask, resumenTask);
            }
            else
            {
                await ticketsTask;
            }

            if (numeroRecarga != Volatile.Read(ref _numeroRecarga))
            {
                return;
            }

            var resultadoPaginado = await ticketsTask;
            _tickets = resultadoPaginado.Items;
            if (resumenTask is not null)
            {
                ActualizarKpis(await resumenTask);
            }

            AplicarResultadosEnGrid(resultadoPaginado.TotalCount, pagina, tamanoPagina);
        }, "Error al cargar el dashboard de administración", "dashboard-admin", VistaTickets.Grid);
    }

    private TicketFilterDto ConstruirFiltrosConKpi(Dictionary<string, object?> valores)
    {
        var filtros = ConfiguracionFiltrosTickets.MapearFiltrosAdmin(valores);
        if (_kpiActivo == TipoKpiDashboard.Calificacion)
        {
            filtros.SoloCalificados = true;
            return filtros;
        }

        switch (_kpiActivo)
        {
            case TipoKpiDashboard.Disponibles:
                filtros.Estatus = "Nuevos";
                filtros.SinTecnicoAsignado = true;
                break;
            case TipoKpiDashboard.Urgentes:
                filtros.Estatus = "Urgentes";
                break;
            case TipoKpiDashboard.EnProceso:
                filtros.Estatus = ConstantesEstatus.EN_PROCESO;
                break;
            case TipoKpiDashboard.Cerrados:
                filtros.Estatus = ConstantesEstatus.CERRADO;
                break;
            case TipoKpiDashboard.Pendientes:
                filtros.SoloPendientes = true;
                filtros.Estatus = null;
                break;
        }

        return filtros;
    }

    private void SincronizarKpiSeleccionado(Dictionary<string, object?> valores)
    {
        if (_kpiActivo.HasValue ||
            !valores.TryGetValue("Estatus", out var estObj) ||
            estObj?.ToString() is not string estFiltro)
        {
            VistaTickets.SeleccionarKpi(_kpiActivo);
            return;
        }

        TipoKpiDashboard? kpiAsociado = estFiltro switch
        {
            "En Proceso" => TipoKpiDashboard.EnProceso,
            "Cerrado" => TipoKpiDashboard.Cerrados,
            "Nuevos" => TipoKpiDashboard.Disponibles,
            "Urgentes" => TipoKpiDashboard.Urgentes,
            _ => null
        };
        VistaTickets.SeleccionarKpi(kpiAsociado);
    }

    private void AplicarResultadosEnGrid(int totalCount, int pagina, int tamanoPagina)
    {
        VistaTickets.Grid.DataSource = new ListaVinculableOrdenable<TicketDto>(_tickets);

        if (_kpiActivo == TipoKpiDashboard.Calificacion)
        {
            ConfiguracionColumnasDashboard.AplicarPerfilCalificaciones(VistaTickets.Grid);
        }
        else
        {
            ConfiguracionColumnasDashboard.AplicarPerfilAdmin(VistaTickets.Grid);
        }

        VistaTickets.ControladorPaginacion.Actualizar(totalCount, pagina, tamanoPagina);
    }

    private void ActualizarKpis(DashboardResumenDto resumen)
    {
        VistaTickets.ActualizarValorKpi(TipoKpiDashboard.Disponibles, resumen.TotalNuevos);
        VistaTickets.ActualizarValorKpi(TipoKpiDashboard.Urgentes, resumen.TotalUrgentes);
        VistaTickets.ActualizarValorKpi(TipoKpiDashboard.EnProceso, resumen.TotalEnProceso);
        VistaTickets.ActualizarValorKpi(TipoKpiDashboard.Cerrados, resumen.TotalCerrados);
        VistaTickets.ActualizarValorKpi(TipoKpiDashboard.Pendientes, resumen.TotalPendientes);
        VistaTickets.ActualizarValorKpi(TipoKpiDashboard.Calificacion, resumen.PromedioCalificacion, true);

        if (resumen.FechaPrimerTicket.HasValue)
        {
            VistaTickets.Filtro.ConfigurarLimitesFecha(resumen.FechaPrimerTicket.Value, DateTime.Today);
        }
    }

    private void MostrarVistaKpi(TipoKpiDashboard tipo)
        => _ = ManejadorErroresUI.EjecutarSeguroAsync(
            () => MostrarVistaKpiAsync(tipo),
            "filtrar tickets por indicador KPI",
            Formulario);

    private async Task MostrarVistaKpiAsync(TipoKpiDashboard tipo)
    {
        _kpiActivo = _kpiActivo == tipo ? null : tipo;
        VistaTickets.SeleccionarKpi(_kpiActivo);

        var nuevoEstatus = _kpiActivo switch
        {
            TipoKpiDashboard.Disponibles => "Nuevos",
            TipoKpiDashboard.Urgentes => "Urgentes",
            TipoKpiDashboard.EnProceso => "En Proceso",
            TipoKpiDashboard.Cerrados => "Cerrado",
            _ => "Todos"
        };
        VistaTickets.Filtro.EstablecerValorFiltro("Estatus", nuevoEstatus, dispararEvento: false);

        if (_kpiActivo is TipoKpiDashboard.Disponibles or TipoKpiDashboard.Urgentes or TipoKpiDashboard.EnProceso or TipoKpiDashboard.Pendientes)
        {
            VistaTickets.Filtro.EstablecerValorFiltro("Periodo", "Todos", dispararEvento: false);
        }

        var (titulo, subtitulo) = _kpiActivo switch
        {
            TipoKpiDashboard.Calificacion => ("Calificaciones", "Retroalimentación registrada por los usuarios"),
            TipoKpiDashboard.Urgentes => ("Tickets Fuera de SLA (>48h)", "Tickets abiertos cuyo tiempo de primera respuesta excede el SLA establecido"),
            TipoKpiDashboard.Pendientes => ("Total de Tickets Pendientes", "Solicitudes abiertas y en proceso que requieren resolución"),
            _ => ("Panel de Control", "Mesa de Servicio y Gestión Global")
        };

        TopBar.Titulo = titulo;
        TopBar.Subtitulo = subtitulo;
        await RecargarDatosAsync();
    }

    private async void VistaTickets_DoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0)
        {
            return;
        }

        await VistaTickets.Grid.ManejarDetalleTicketAsync(
            e.RowIndex,
            FormFactory,
            RecargarDatosAsync,
            "IdTicket",
            abrirEnRetroalimentacion: _kpiActivo == TipoKpiDashboard.Calificacion);
    }

    private void SeleccionarVista(string clave)
    {
        if (string.Equals(clave, "reportes", StringComparison.OrdinalIgnoreCase))
        {
            AbrirGeneradorReportes();
            return;
        }

        if (string.Equals(clave, "logs", StringComparison.OrdinalIgnoreCase))
        {
            AbrirVisorLogs();
            return;
        }

        if (_catalogosAdmin.IntentarSeleccionarCatalogo(clave, TopBar))
        {
            return;
        }

        if (string.Equals(clave, "tickets", StringComparison.OrdinalIgnoreCase))
        {
            controles.TabMain.SelectedIndex = 0;
        }

        _kpiActivo = null;
        TopBar.Titulo = "Panel de Control";
        TopBar.Subtitulo = "Mesa de Servicio y Gestión Global";
        _ = RecargarDatosAsync();
    }

    private void AbrirGeneradorReportes()
    {
        using var formularioReportes = FormFactory.Crear<GeneradorReportesForm>();
        formularioReportes.ShowDialog(Formulario);
    }

    private void AbrirVisorLogs()
    {
        using var visorLogs = FormFactory.Crear<VisorLogsForm>();
        visorLogs.ShowDialog(Formulario);
    }
}
