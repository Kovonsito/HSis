#nullable enable
using System.Runtime.Versioning;
using HSis.Contracts.Services;
using HSis.UI.Coordinators;
using HSis.UI.Factories;
using HSis.UI.Helpers;

namespace HSis.UI.Forms.Dashboards;

[SupportedOSPlatform("windows")]
public partial class DashboardAdminForm : Form
{
    private readonly CoordinadorDashboardAdmin _coordinador;

    public DashboardAdminForm(
        ITicketService ticketService,
        IUsuarioService usuarioService,
        IMaterialService materialService,
        IDepartamentoService departamentoService,
        ISucursalService sucursalService,
        IEmpresaService empresaService,
        IPuestoService puestoService,
        IRolUsuarioService rolUsuarioService,
        IAdministradorSesionUsuario contextoSesion,
        IAlmacenamientoCredencialesLocal sessionCache,
        IFabricaFormularios fabricaFormularios,
        IClienteSignalRNotificaciones notificationClient,
        INotificacionesApiClient notificacionesApiClient,
        IBusEventosNotificaciones eventBus)
    {
        InitializeComponent();

        var controles = new ControlesDashboardAdmin(
            this,
            sidebarAdmin,
            topBarAdmin,
            vistaTickets,
            tabMain,
            btnNuevoTicket,
            btnAbrirReportes);
        var catalogos = new ServiciosCatalogosAdmin(
            usuarioService,
            materialService,
            departamentoService,
            sucursalService,
            empresaService,
            puestoService,
            rolUsuarioService);
        var dependencias = new DependenciasDashboardBase(
            contextoSesion,
            sessionCache,
            fabricaFormularios,
            notificationClient,
            notificacionesApiClient,
            eventBus);

        _coordinador = new CoordinadorDashboardAdmin(controles, ticketService, catalogos, dependencias);
        AtajosTecladoHelper.Configurar(this, onNuevo: () => btnNuevoTicket.PerformClick());
    }

    private async void DashboardAdmin_Load(object sender, EventArgs e)
    {
        await _coordinador.IniciarAsync();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED: composición nativa sin parpadeos
            return cp;
        }
    }
}
