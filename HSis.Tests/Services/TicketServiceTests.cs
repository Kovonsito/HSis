using FluentAssertions;
using FluentValidation;
using HSis.Data.Models;
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;
using HSis.Logic.Services;
using HSis.Contracts.Validators;
using Mapster;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace HSis.Tests.Services
{
    public class TicketServiceTests
    {
        private readonly IMapper _mapper;
        private readonly TicketCreateValidator _createValidator;
        private readonly TicketUpdateValidator _updateValidator;

        public TicketServiceTests()
        {
            // Configuración real de Mapster para las pruebas
            var config = new TypeAdapterConfig();
            new Logic.Profiles.TicketProfile().Register(config);
            _mapper = new Mapper(config);
            _createValidator = new TicketCreateValidator();
            _updateValidator = new TicketUpdateValidator();
        }

        private static IDbContextFactory<HSisDbContext> CreateFactory(DbContextOptions<HSisDbContext> options)
        {
            var mockFactory = new Mock<IDbContextFactory<HSisDbContext>>();
            mockFactory.Setup(f => f.CreateDbContext()).Returns(() => new HSisDbContext(options));
            mockFactory.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => new HSisDbContext(options));
            return mockFactory.Object;
        }

        [Fact]
        public async Task CrearTicketAsyncConDatosValidosDebeGuardarYRetornarDto()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<HSisDbContext>()
                .UseInMemoryDatabase(databaseName: "HSis_Test_Crear")
                .Options;

            var service = new TicketService(CreateFactory(options), _mapper, _createValidator, _updateValidator);

            var nuevoTicketDto = new TicketCreateDto
            {
                IdUsuario = 1,
                Descripcion = "Problema con la impresora de etiquetas."
            };

            // Act
            var resultado = await service.CrearTicketAsync(nuevoTicketDto);

            // Assert
            resultado.Should().NotBeNull();
            resultado.IdTicket.Should().BeGreaterThan(0);
            resultado.Estatus.Should().Be("Abierto");

            using var contextVerification = new HSisDbContext(options);
            var ticketEnBd = await contextVerification.Tickets.FindAsync(resultado.IdTicket);
            ticketEnBd.Should().NotBeNull();
            ticketEnBd!.Descripcion.Should().Be(nuevoTicketDto.Descripcion);
            ticketEnBd.Estatus.Should().Be(ConstantesEstatus.ABIERTO);
            ticketEnBd.FechaAtencion.Should().BeNull();
        }

        [Fact]
        public async Task CrearTicketAsyncConTecnicoAsignadoDebePermanecerAbierto()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<HSisDbContext>()
                .UseInMemoryDatabase(databaseName: "HSis_Test_CrearConTecnico")
                .Options;

            var service = new TicketService(CreateFactory(options), _mapper, _createValidator, _updateValidator);

            var nuevoTicketDto = new TicketCreateDto
            {
                IdUsuario = 1,
                IdTecnico = 8,
                Descripcion = "Ticket creado con técnico preasignado pero aún sin iniciar."
            };

            // Act
            var resultado = await service.CrearTicketAsync(nuevoTicketDto);

            // Assert
            resultado.Should().NotBeNull();
            resultado.Estatus.Should().Be(ConstantesEstatus.ABIERTO);
            resultado.FechaAtencion.Should().BeNull();
            resultado.IdTecnico.Should().Be(8);
        }

        [Fact]
        public async Task CrearTicketAsyncConSolicitanteNoRegistradoDebeGuardarEtiquetaEnDescripcion()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<HSisDbContext>()
                .UseInMemoryDatabase(databaseName: "HSis_Test_SolicitanteNoRegistrado")
                .Options;

            var service = new TicketService(CreateFactory(options), _mapper, _createValidator, _updateValidator);

            string nombreSolicitante = "Zulema Ortiz";
            string descripcionProblema = "Fallo en la impresión de reporte.";
            string descripcionConTag = $"[Solicitante no registrado: {nombreSolicitante}]\r\n\r\n{descripcionProblema}";

            var nuevoTicketDto = new TicketCreateDto
            {
                IdUsuario = 1,
                Descripcion = descripcionConTag
            };

            // Act
            var resultado = await service.CrearTicketAsync(nuevoTicketDto);

            // Assert
            resultado.Should().NotBeNull();
            resultado.IdTicket.Should().BeGreaterThan(0);

            using var contextVerification = new HSisDbContext(options);
            var ticketEnBd = await contextVerification.Tickets.FindAsync(resultado.IdTicket);
            ticketEnBd.Should().NotBeNull();
            ticketEnBd!.Descripcion.Should().StartWith($"[Solicitante no registrado: {nombreSolicitante}]");
        }

        [Fact]
        public async Task CrearTicketAsyncConDescripcionCortaDebeLanzarValidationException()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<HSisDbContext>()
                .UseInMemoryDatabase(databaseName: "HSis_Test_Validacion")
                .Options;

            var service = new TicketService(CreateFactory(options), _mapper, _createValidator, _updateValidator);

            var ticketInvalido = new TicketCreateDto
            {
                IdUsuario = 1,
                Descripcion = "Corto" // Menos de 10 caracteres
            };

            // Act & Assert
            await Assert.ThrowsAsync<ValidationException>(() => service.CrearTicketAsync(ticketInvalido));
        }

        [Fact]
        public void ObtenerEstatusPermitidosParaAdminDebeRetornarTodosLosEstatus()
        {
            // Act
            var resultado = TicketService.ObtenerEstatusPermitidos(1, "Abierto"); // Rol 1 = Admin

            // Assert
            resultado.Should().Contain("Cerrado");
            resultado.Should().Contain("Reabierto");
            resultado.Should().HaveCount(4);
        }

        [Fact]
        public async Task ObtenerTicketsFiltradosAsyncConFiltrosVariosDebeFiltrarCorrectamente()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<HSisDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString()) // Nombre único para evitar conflictos de BD en memoria
                .Options;

            var factory = CreateFactory(options);
            var service = new TicketService(factory, _mapper, _createValidator, _updateValidator);

            // Poblar base de datos de prueba
            using (var db = new HSisDbContext(options))
            {
                db.Usuarios.Add(new Usuario { IdUsuario = 10, Nombre = "Juan Perez" });
                db.Usuarios.Add(new Usuario { IdUsuario = 11, Nombre = "Pedro Gomez" });

                db.Tickets.Add(new Ticket { IdTicket = 101, IdUsuario = 10, Estatus = "Abierto", Prioridad = ConstantesPrioridad.ALTA, FechaAlta = DateTime.Today });
                db.Tickets.Add(new Ticket { IdTicket = 102, IdUsuario = 10, Estatus = "En Proceso", Prioridad = ConstantesPrioridad.MEDIA, FechaAlta = DateTime.Today });
                db.Tickets.Add(new Ticket { IdTicket = 103, IdUsuario = 11, Estatus = "Cerrado", Prioridad = ConstantesPrioridad.BAJA, FechaAlta = DateTime.Today.AddDays(-5) });

                await db.SaveChangesAsync();
            }

            // Act 1: Filtrar por Estatus
            var filtroEstatus = new TicketFilterDto { Estatus = "Abierto" };
            var resultadoEstatus = await service.ObtenerTicketsFiltradosAsync(filtroEstatus);

            // Assert 1
            resultadoEstatus.Should().HaveCount(1);
            resultadoEstatus.First().IdTicket.Should().Be(101);

            // Act 2: Filtrar por Usuario Emisor
            var filtroUsuario = new TicketFilterDto { UsuarioEmisor = "Juan" };
            var resultadoUsuario = await service.ObtenerTicketsFiltradosAsync(filtroUsuario);

            // Assert 2
            resultadoUsuario.Should().HaveCount(2);

            // Act 3: Filtrar por Prioridad y Rango Temporal
            var filtroComplejo = new TicketFilterDto { Prioridad = ConstantesPrioridad.MEDIA, RangoTemporal = VistaTemporal.Semana };

            var resultadoComplejo = await service.ObtenerTicketsFiltradosAsync(filtroComplejo);

            // Assert 3
            resultadoComplejo.Should().HaveCount(1);
            resultadoComplejo.First().IdTicket.Should().Be(102);
        }

        [Fact]
        public async Task ObtenerIndicadoresTecnicoAsyncDebeCalcularKPIsCorrectamente()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<HSisDbContext>()
                .UseInMemoryDatabase(databaseName: "HSis_Test_IndicadoresTecnico")
                .Options;

            var service = new TicketService(CreateFactory(options), _mapper, _createValidator, _updateValidator);

            using (var db = new HSisDbContext(options))
            {
                // Tecnico 5
                db.Tickets.Add(new Ticket { IdTicket = 201, IdTecnico = 5, Estatus = ConstantesEstatus.EN_PROCESO, Calificacion = 5, FechaAlta = DateTime.Now.AddHours(-10) });
                db.Tickets.Add(new Ticket { IdTicket = 202, IdTecnico = 5, Estatus = ConstantesEstatus.CERRADO, Calificacion = 4, FechaAlta = DateTime.Now.AddHours(-20) });
                // Ticket asignado a técnico 5 pero abierto con SLA vencido (>48h)
                db.Tickets.Add(new Ticket { IdTicket = 205, IdTecnico = 5, Estatus = ConstantesEstatus.ABIERTO, FechaAlta = DateTime.Now.AddHours(-50) });
                // Ticket disponible (sin tecnico, estatus Abierto) dentro de SLA (<48h)
                db.Tickets.Add(new Ticket { IdTicket = 203, IdTecnico = null, Estatus = ConstantesEstatus.ABIERTO, FechaAlta = DateTime.Now.AddHours(-10) });
                // Ticket disponible (sin tecnico, estatus Abierto) con SLA vencido (>48h)
                db.Tickets.Add(new Ticket { IdTicket = 206, IdTecnico = null, Estatus = ConstantesEstatus.ABIERTO, FechaAlta = DateTime.Now.AddHours(-60) });
                // Otro tecnico
                db.Tickets.Add(new Ticket { IdTicket = 204, IdTecnico = 6, Estatus = ConstantesEstatus.EN_PROCESO, FechaAlta = DateTime.Now.AddHours(-5) });

                await db.SaveChangesAsync();
            }

            // Act
            var indicadores = await service.ObtenerIndicadoresTecnicoAsync(5);

            // Assert
            indicadores.Asignados.Should().Be(2); // 201 (En Proceso) + 205 (Abierto)
            indicadores.Cerrados.Should().Be(1); // 202
            indicadores.Disponibles.Should().Be(2); // 203, 206
            indicadores.Urgentes.Should().Be(2); // 205 (asignado abierto >48h) + 206 (disponible abierto >48h)
            indicadores.PromedioCalificacion.Should().Be(4.5); // (5+4)/2
        }

        [Fact]
        public async Task ObtenerResumenClienteAsyncDebeRetornarTicketsYContadores()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<HSisDbContext>()
                .UseInMemoryDatabase(databaseName: "HSis_Test_ResumenCliente")
                .Options;

            var service = new TicketService(CreateFactory(options), _mapper, _createValidator, _updateValidator);

            using (var db = new HSisDbContext(options))
            {
                db.Usuarios.Add(new Usuario { IdUsuario = 20, Nombre = "Cliente 1" });
                db.Tickets.Add(new Ticket { IdTicket = 301, IdUsuario = 20, Estatus = ConstantesEstatus.ABIERTO, FechaAlta = DateTime.Now });
                db.Tickets.Add(new Ticket { IdTicket = 302, IdUsuario = 20, Estatus = ConstantesEstatus.EN_PROCESO, FechaAlta = DateTime.Now });
                db.Tickets.Add(new Ticket { IdTicket = 303, IdUsuario = 20, Estatus = ConstantesEstatus.CERRADO, FechaAlta = DateTime.Now });
                // Otro usuario
                db.Tickets.Add(new Ticket { IdTicket = 304, IdUsuario = 21, Estatus = ConstantesEstatus.ABIERTO, FechaAlta = DateTime.Now });

                await db.SaveChangesAsync();
            }

            // Act
            var resumen = await service.ObtenerResumenClienteAsync(20);

            // Assert
            resumen.Activos.Should().Be(2); // 301, 302
            resumen.Cerrados.Should().Be(1); // 303
            resumen.Tickets.Should().HaveCount(3);
        }

        [Fact]
        public async Task ObtenerResumenDashboardAsyncDebeCalcularNuevosYUrgentesCorrectamente()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<HSisDbContext>()
                .UseInMemoryDatabase(databaseName: "HSis_Test_ResumenDashboard")
                .Options;

            var service = new TicketService(CreateFactory(options), _mapper, _createValidator, _updateValidator);

            using (var db = new HSisDbContext(options))
            {
                // 1. Abierto, sin técnico, dentro de 48h -> Nuevo/Disponible
                db.Tickets.Add(new Ticket { IdTicket = 401, IdTecnico = null, Estatus = ConstantesEstatus.ABIERTO, FechaAlta = DateTime.Now.AddHours(-5) });
                // 2. Abierto, CON técnico asignado, dentro de 48h -> NO es Nuevo/Disponible
                db.Tickets.Add(new Ticket { IdTicket = 402, IdTecnico = 10, Estatus = ConstantesEstatus.ABIERTO, FechaAlta = DateTime.Now.AddHours(-5) });
                // 3. Abierto, sin técnico, > 48h -> Urgente
                db.Tickets.Add(new Ticket { IdTicket = 403, IdTecnico = null, Estatus = ConstantesEstatus.ABIERTO, FechaAlta = DateTime.Now.AddHours(-60) });
                // 4. En proceso
                db.Tickets.Add(new Ticket { IdTicket = 404, IdTecnico = 10, Estatus = ConstantesEstatus.EN_PROCESO, FechaAlta = DateTime.Now.AddHours(-10) });
                // 5. Cerrado con calificación
                db.Tickets.Add(new Ticket { IdTicket = 405, IdTecnico = 10, Estatus = ConstantesEstatus.CERRADO, Calificacion = 5, FechaAlta = DateTime.Now.AddHours(-20) });
                // 6. Reabierto
                db.Tickets.Add(new Ticket { IdTicket = 406, IdTecnico = null, Estatus = ConstantesEstatus.REABIERTO, FechaAlta = DateTime.Now.AddHours(-1) });

                await db.SaveChangesAsync();
            }

            // Act
            var resumen = await service.ObtenerResumenDashboardAsync();

            // Assert
            resumen.TotalNuevos.Should().Be(1); // 401
            resumen.TotalUrgentes.Should().Be(1); // 403
            resumen.TotalEnProceso.Should().Be(1); // 404
            resumen.TotalCerrados.Should().Be(1); // 405
            resumen.TotalReabiertos.Should().Be(1); // 406
            resumen.TotalPendientes.Should().Be(4); // 401 + 403 + 404 + 406
            resumen.PromedioCalificacion.Should().Be(5.0);
        }

        [Fact]
        public async Task ObtenerResumenDashboardAsyncConRangoFechasDebeFiltrarCerradosYCalificacion()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<HSisDbContext>()
                .UseInMemoryDatabase(databaseName: "HSis_Test_ResumenDashboard_Fechas")
                .Options;

            var service = new TicketService(CreateFactory(options), _mapper, _createValidator, _updateValidator);

            using (var db = new HSisDbContext(options))
            {
                // Cerrado hace 5 días (dentro del rango)
                db.Tickets.Add(new Ticket { IdTicket = 501, Estatus = ConstantesEstatus.CERRADO, Calificacion = 5, FechaAlta = DateTime.Now.AddDays(-5) });
                // Cerrado hace 50 días (fuera del rango de 30 días)
                db.Tickets.Add(new Ticket { IdTicket = 502, Estatus = ConstantesEstatus.CERRADO, Calificacion = 1, FechaAlta = DateTime.Now.AddDays(-50) });
                // Operativo: Abierto dentro de 48h
                db.Tickets.Add(new Ticket { IdTicket = 503, IdTecnico = null, Estatus = ConstantesEstatus.ABIERTO, FechaAlta = DateTime.Now.AddHours(-2) });

                await db.SaveChangesAsync();
            }

            // Act - Filtrar últimos 30 días
            var inicio = DateTime.Today.AddDays(-30);
            var fin = DateTime.Today.AddDays(1);
            var resumen = await service.ObtenerResumenDashboardAsync(fechaInicio: inicio, fechaFin: fin);

            // Assert
            resumen.TotalNuevos.Should().Be(1); // 503 (operacional)
            resumen.TotalPendientes.Should().Be(1); // 503
            resumen.TotalCerrados.Should().Be(1); // Solo 501 (502 queda fuera del rango)
            resumen.PromedioCalificacion.Should().Be(5.0); // Solo la calificación de 501
        }
    }
}

