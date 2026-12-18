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

namespace HSis.UI.Coordinators
{
    /// <summary>
    /// Coordinador unificado para el Dashboard del Técnico.
    /// Maneja tickets asignados, cola disponible, historial, calificaciones y kardex.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public class CoordinadorDashboardTecnico(
        Form formulario,
        SidebarControl sidebar,
        TopBarControl topBar,
        VistaTicketsDashboardControl vistaTickets,
        Control btnNuevoTicket,
        ITicketService ticketService,
        IAdministradorSesionUsuario contextoSesion,
        IAlmacenamientoCredencialesLocal sessionCache,
        IFabricaFormularios formFactory,
        IClienteSignalRNotificaciones notificationClient,
        INotificacionesApiClient notificacionesApiClient,
        IBusEventosNotificaciones eventBus) : CoordinadorDashboardBase(formulario, sidebar, topBar, vistaTickets, contextoSesion, sessionCache, formFactory, notificationClient, notificacionesApiClient, eventBus)
    {
        public enum VistaTecnico
        {
            MisAsignados,
            Disponibles,
            Urgentes,
            Cerrados,
            Calificaciones
        }

        private readonly ITicketService _ticketService = ticketService;
        private readonly Control _btnNuevoTicket = btnNuevoTicket;

        private VistaTecnico _vistaActual = VistaTecnico.MisAsignados;
        private List<TicketDto> _todosLosTickets = [];
        private List<TicketDto> _ticketsFiltrados = [];
        private List<FeedbackTecnicoDto> _todosLosFeedbacks = [];

        protected override void ConfigurarNavegacion()
        {
            ConfiguradorSidebarDashboard.Configurar(
                sidebar: Sidebar,
                topBar: TopBar,
                sessionCache: SessionCache,
                contextoSesion: ContextoSesion,
                items: FabricaMenusSidebar.ParaTecnico(),
                claveDefault: "asignados",
                alSeleccionar: SeleccionarVista
            );

            TopBar.ModoBotonIzquierdo = TopBarControl.ModoBotonIzquierdoTopBar.Kardex;
            TopBar.BotonIzquierdoClic += (_, _) => AbrirKardex();
        }

        private void AbrirKardex()
        {
            using var frmK = FormFactory.Crear<KardexForm>();
            frmK.ShowDialog(Formulario);
        }

        protected override void ConfigurarVistaTickets()
        {
            VistaTickets.ConfigurarKpis([
                TipoKpiDashboard.MisAsignados,
                TipoKpiDashboard.Disponibles,
                TipoKpiDashboard.Urgentes,
                TipoKpiDashboard.MisCerrados,
                TipoKpiDashboard.Calificacion
            ], [_btnNuevoTicket]);

            VistaTickets.Filtro.InicializarFiltros(ConfiguracionFiltrosTickets.ObtenerCamposTecnico());
            VistaTickets.ControladorPaginacion.Vincular(() => { MostrarPaginaActual(); return Task.CompletedTask; });
            // Suscripciones locales removidas: RecargarClic, FiltroCambiado y LimpiarClic.
            // Estas suscripciones se centralizaron en CoordinadorDashboardBase para evitar recargas duplicadas.

            VistaTickets.Grid.CellDoubleClick += async (_, e) =>
            {
                if (e.RowIndex >= 0)
                {
                    await VistaTickets.Grid.ManejarDetalleTicketAsync(
                        e.RowIndex,
                        FormFactory,
                        RecargarDatosAsync,
                        abrirEnRetroalimentacion: _vistaActual == VistaTecnico.Calificaciones);
                }
            };
            VistaTickets.KpiClic += tipo =>
            {
                switch (tipo)
                {
                    case TipoKpiDashboard.MisAsignados:
                        CambiarVista(VistaTecnico.MisAsignados, "asignados", "Mis Tickets Asignados", "Tickets activos bajo mi responsabilidad");
                        break;
                    case TipoKpiDashboard.Disponibles:
                        CambiarVista(VistaTecnico.Disponibles, "disponibles", "Tickets Disponibles en Cola", "Tickets abiertos listos para ser tomados");
                        break;
                    case TipoKpiDashboard.Urgentes:
                        CambiarVista(VistaTecnico.Urgentes, "urgentes", "Tickets con SLA Vencido (>48h)", "Solicitudes pendientes sin atención oportuna");
                        break;
                    case TipoKpiDashboard.MisCerrados:
                        CambiarVista(VistaTecnico.Cerrados, "cerrados", "Historial de Tickets Cerrados", "Tickets completados satisfactoriamente");
                        break;
                    case TipoKpiDashboard.Calificacion:
                        CambiarVista(VistaTecnico.Calificaciones, "calificaciones", "Mis Calificaciones", "Evaluaciones y comentarios de usuarios");
                        break;
                }
            };

            _btnNuevoTicket.Click += async (s, e) =>
            {
                try
                {
                    using var frm = FormFactory.Crear<NuevoTicketForm>();
                    if (frm.ShowDialog(Formulario) == DialogResult.OK)
                    {
                        await RecargarDatosAsync();
                    }
                }
                catch (Exception ex)
                {
                    DialogoUIHelper.MostrarError($"Error al abrir el formulario: {ex.Message}", "Error", Formulario);
                }
            };
        }

        public override async Task RecargarDatosAsync()
        {
            ActualizarKpiSeleccionado();
            await CargarIndicadoresAsync(ContextoSesion.IdUsuario);
            await CargarTicketsSegunVistaAsync();
        }

        public void SeleccionarVista(string clave)
            => _ = ManejadorErroresUI.EjecutarSeguroAsync(
                () => SeleccionarVistaAsync(clave),
                "cambiar la vista del panel técnico",
                Formulario);

        public async Task SeleccionarVistaAsync(string clave)
        {
            if (clave == "kardex")
            {
                using (var frmK = FormFactory.Crear<KardexForm>())
                {
                    frmK.ShowDialog(Formulario);
                }
                string claveActual = _vistaActual switch
                {
                    VistaTecnico.MisAsignados => "asignados",
                    VistaTecnico.Disponibles => "disponibles",
                    VistaTecnico.Urgentes => "urgentes",
                    VistaTecnico.Cerrados => "cerrados",
                    VistaTecnico.Calificaciones => "calificaciones",
                    _ => "asignados"
                };
                Sidebar.SeleccionarItem(claveActual);
                TopBar.ActualizarItemActivo(claveActual);
                return;
            }

            _vistaActual = clave switch
            {
                "asignados" => VistaTecnico.MisAsignados,
                "disponibles" => VistaTecnico.Disponibles,
                "urgentes" => VistaTecnico.Urgentes,
                "cerrados" => VistaTecnico.Cerrados,
                "calificaciones" => VistaTecnico.Calificaciones,
                _ => VistaTecnico.MisAsignados
            };

            Sidebar.SeleccionarItem(clave);
            TopBar.ActualizarItemActivo(clave);

            TopBar.Titulo = _vistaActual switch
            {
                VistaTecnico.MisAsignados => "Mis Tickets Asignados",
                VistaTecnico.Disponibles => "Tickets Disponibles en Cola",
                VistaTecnico.Urgentes => "Tickets con SLA Vencido (>48h)",
                VistaTecnico.Cerrados => "Historial de Tickets Cerrados",
                VistaTecnico.Calificaciones => "Mis Calificaciones",
                _ => "Panel Técnico"
            };

            TopBar.Subtitulo = _vistaActual switch
            {
                VistaTecnico.MisAsignados => "Tickets activos bajo mi responsabilidad",
                VistaTecnico.Disponibles => "Tickets abiertos listos para ser tomados",
                VistaTecnico.Urgentes => "Solicitudes pendientes sin atención oportuna",
                VistaTecnico.Cerrados => "Tickets completados satisfactoriamente",
                VistaTecnico.Calificaciones => "Evaluaciones y comentarios de usuarios",
                _ => string.Empty
            };

            ActualizarKpiSeleccionado();
            await CargarTicketsSegunVistaAsync();
        }

        private void CambiarVista(VistaTecnico vista, string clave, string titulo, string subtitulo)
            => _ = ManejadorErroresUI.EjecutarSeguroAsync(
                () => CambiarVistaAsync(vista, clave, titulo, subtitulo),
                "actualizar la vista de tickets del técnico",
                Formulario);

        private async Task CambiarVistaAsync(VistaTecnico vista, string clave, string titulo, string subtitulo)
        {
            _vistaActual = vista;
            Sidebar.SeleccionarItem(clave);
            TopBar.ActualizarItemActivo(clave);
            TopBar.Titulo = titulo;
            TopBar.Subtitulo = subtitulo;

            // Sincronizar período temporal: para vistas operativas (cola viva de tickets asignados, disponibles o urgentes),
            // poner el período en "Todos" para no truncar la cola activa.
            if (_vistaActual == VistaTecnico.MisAsignados || _vistaActual == VistaTecnico.Disponibles || _vistaActual == VistaTecnico.Urgentes)
            {
                VistaTickets.Filtro.EstablecerValorFiltro("Periodo", "Todos", dispararEvento: false);
            }

            ActualizarKpiSeleccionado();
            await CargarTicketsSegunVistaAsync();
        }

        private void ActualizarKpiSeleccionado()
        {
            TipoKpiDashboard? kpi = _vistaActual switch
            {
                VistaTecnico.MisAsignados => TipoKpiDashboard.MisAsignados,
                VistaTecnico.Disponibles => TipoKpiDashboard.Disponibles,
                VistaTecnico.Urgentes => TipoKpiDashboard.Urgentes,
                VistaTecnico.Cerrados => TipoKpiDashboard.MisCerrados,
                VistaTecnico.Calificaciones => TipoKpiDashboard.Calificacion,
                _ => null
            };
            VistaTickets.SeleccionarKpi(kpi);
        }

        private async Task CargarIndicadoresAsync(int idTecnico)
        {
            await Formulario.EjecutarOperacionAsync(async () =>
            {
                var ind = await _ticketService.ObtenerIndicadoresTecnicoAsync(idTecnico);
                VistaTickets.ActualizarValorKpi(TipoKpiDashboard.MisAsignados, ind.Asignados);
                VistaTickets.ActualizarValorKpi(TipoKpiDashboard.Disponibles, ind.Disponibles);
                VistaTickets.ActualizarValorKpi(TipoKpiDashboard.Urgentes, ind.Urgentes);
                VistaTickets.ActualizarValorKpi(TipoKpiDashboard.MisCerrados, ind.Cerrados);
                VistaTickets.ActualizarValorKpi(TipoKpiDashboard.Calificacion, ind.PromedioCalificacion, esCalificacionEstrellas: true);

                if (ind.FechaPrimerTicket.HasValue)
                {
                    VistaTickets.Filtro.ConfigurarLimitesFecha(ind.FechaPrimerTicket.Value, DateTime.Today);
                }
            }, "Error al cargar indicadores técnicos", "indicadores-tecnico");
        }

        private async Task CargarTicketsSegunVistaAsync()
        {
            await Formulario.EjecutarOperacionAsync(async () =>
            {
                int idTecnico = ContextoSesion.IdUsuario;
                if (_vistaActual == VistaTecnico.MisAsignados)
                {
                    _todosLosTickets = [.. await _ticketService.ObtenerTicketsAsignadosATecnicoAsync(idTecnico)];
                    AplicarFiltrosMemoria();
                }
                else if (_vistaActual == VistaTecnico.Disponibles)
                {
                    _todosLosTickets = [.. await _ticketService.ObtenerTicketsDisponiblesAsync()];
                    AplicarFiltrosMemoria();
                }
                else if (_vistaActual == VistaTecnico.Urgentes)
                {
                    var asignados = await _ticketService.ObtenerTicketsAsignadosATecnicoAsync(idTecnico);
                    var disponibles = await _ticketService.ObtenerTicketsDisponiblesAsync();
                    var fechaLimiteSla = DateTime.Now.AddHours(-48);

                    _todosLosTickets = [.. asignados.Concat(disponibles)
                        .Where(t => t.Estatus == ConstantesEstatus.ABIERTO && t.FechaAlta < fechaLimiteSla)
                        .DistinctBy(t => t.IdTicket)
                        .OrderBy(t => t.FechaAlta)];
                    AplicarFiltrosMemoria();
                }
                else if (_vistaActual == VistaTecnico.Cerrados)
                {
                    _todosLosTickets = [.. await _ticketService.ObtenerTicketsCerradosPorTecnicoAsync(idTecnico)];
                    AplicarFiltrosMemoria();
                }
                else if (_vistaActual == VistaTecnico.Calificaciones)
                {
                    var feedbacks = await _ticketService.ObtenerFeedbackTecnicoAsync(idTecnico);
                    _todosLosFeedbacks = [.. feedbacks.Select(f => new FeedbackTecnicoDto
                    {
                        IdTicket = f.IdTicket,
                        NombreUsuario = f.Usuario,
                        Calificacion = f.Calificacion.HasValue ? $"{f.Calificacion.Value} ⭐" : "N/A",
                        Comentario = f.ComentarioEvaluacion,
                        Fecha = f.FechaEvaluacion
                    })];
                    AplicarFiltrosMemoria();
                }
            }, "Error al cargar tickets", "tickets-tecnico", VistaTickets.Grid);
        }

        private void MostrarPaginaActual()
        {
            var grid = VistaTickets.Grid;
            var ctrl = VistaTickets.ControladorPaginacion;

            if (_vistaActual == VistaTecnico.Calificaciones)
            {
                var pageFeedbacks = ctrl.ObtenerPagina(_todosLosFeedbacks).ToList();
                grid.DataSource = new ListaVinculableOrdenable<FeedbackTecnicoDto>(pageFeedbacks);
                ctrl.Actualizar(_todosLosFeedbacks.Count);
                ConfiguracionColumnasDashboard.AplicarPerfilFeedbackTecnico(grid);
            }
            else
            {
                var pageTickets = ctrl.ObtenerPagina(_ticketsFiltrados).ToList();
                grid.DataSource = new ListaVinculableOrdenable<TicketDto>(pageTickets);
                ctrl.Actualizar(_ticketsFiltrados.Count);
                ConfiguracionColumnasDashboard.AplicarPerfilTecnico(grid);
            }
        }

        private void AplicarFiltrosMemoria()
        {
            var vals = VistaTickets.Filtro.ObtenerValoresFiltros();
            var (texto, fi, ff, prioridad, usuario) = vals.ExtraerFiltrosComunes();
            DateTime fechaInicio = fi ?? DateTime.MinValue;
            DateTime fechaFin = ff ?? DateTime.MaxValue;

            _ticketsFiltrados = [.. _todosLosTickets.Where(t =>
            {
                if (texto != null)
                {
                    bool matchTexto = t.Folio.ToString().Contains(texto, StringComparison.OrdinalIgnoreCase) ||
                                     (t.Descripcion?.Contains(texto, StringComparison.OrdinalIgnoreCase) ?? false) ||
                                     (t.Usuario?.Contains(texto, StringComparison.OrdinalIgnoreCase) ?? false);
                    if (!matchTexto) return false;
                }
                if (prioridad != null && !string.Equals(t.Prioridad, prioridad, StringComparison.OrdinalIgnoreCase)) return false;
                if (usuario != null && !(t.Usuario?.Contains(usuario, StringComparison.OrdinalIgnoreCase) ?? false)) return false;
                if (t.FechaAlta < fechaInicio || t.FechaAlta > fechaFin) return false;
                return true;
            })];

            VistaTickets.ControladorPaginacion.ReiniciarAPrimeraPagina();
            MostrarPaginaActual();
        }
    }
}
