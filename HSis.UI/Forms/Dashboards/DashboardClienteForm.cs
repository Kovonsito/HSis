#nullable enable
using System.Runtime.Versioning;
using HSis.Contracts.Services;
using HSis.UI.Coordinators;
using HSis.UI.Factories;
using HSis.UI.Helpers;

namespace HSis.UI.Forms.Dashboards
{
    [SupportedOSPlatform("windows")]
    public partial class DashboardClienteForm : Form
    {
        private readonly CoordinadorDashboardCliente _coordinador;

        public DashboardClienteForm(
            ITicketService ticketService,
            IAdministradorSesionUsuario contextoSesion,
            IAlmacenamientoCredencialesLocal sessionCache,
            IFabricaFormularios formFactory,
            IClienteSignalRNotificaciones notificationClient,
            INotificacionesApiClient notificacionesApiClient,
            IBusEventosNotificaciones eventBus)
        {
            InitializeComponent();
            sidebarCliente.Colapsado = true;
            topBarCliente.MostrarHamburguesa = false;
            _coordinador = new CoordinadorDashboardCliente(
                this,
                sidebarCliente,
                topBarCliente,
                vistaTickets,
                btnNuevoReporte,
                ticketService,
                contextoSesion,
                sessionCache,
                formFactory,
                notificationClient,
                notificacionesApiClient,
                eventBus
            );
            AtajosTecladoHelper.Configurar(this, onNuevo: () => btnNuevoReporte.PerformClick());
        }

        private async void frmDashboardCliente_Load(object? sender, EventArgs e)
        {
            await _coordinador.IniciarAsync();
        }

        private void topBarCliente_Load(object sender, EventArgs e)
        {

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
}
