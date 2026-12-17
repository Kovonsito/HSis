#nullable enable
using System.Net;
using FluentAssertions;
using HSis.Contracts.DTOs;
using HSis.UI.ApiClients;
using Xunit;

namespace HSis.Tests.ApiClients;

public sealed class ReportExportApiClientServiceTests
{
    [Fact]
    public async Task GenerarExcelAsyncConColeccionReadOnlyDebePublicarEnEndpointYRetornarBytes()
    {
        byte[] esperado = [0x50, 0x4B, 0x03, 0x04];
        var manejador = new ManejadorReporteStub(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(esperado)
        });
        using var cliente = new HttpClient(manejador) { BaseAddress = new Uri("https://localhost/") };
        var servicio = new ReportExportApiClientService(cliente);
        IReadOnlyList<TicketDto> tickets = [new TicketDto { IdTicket = 7, Descripcion = "Red" }];

        var resultado = await servicio.GenerarExcelAsync(new ReporteKpisDto(), tickets, DateTime.Today.AddDays(-7), DateTime.Today);

        manejador.UltimaRuta.Should().Be("/api/ReportExport/excel");
        resultado.Should().Equal(esperado);
    }

    [Fact]
    public async Task GenerarPdfAsyncConTokenCanceladoDebePropagarOperationCanceledException()
    {
        var manejador = new ManejadorReporteStub(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var cliente = new HttpClient(manejador) { BaseAddress = new Uri("https://localhost/") };
        var servicio = new ReportExportApiClientService(cliente);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Func<Task> accion = () => servicio.GenerarPdfAsync(
            new ReporteKpisDto(),
            Array.Empty<TicketDto>(),
            DateTime.Today,
            DateTime.Today,
            cts.Token);

        await accion.Should().ThrowAsync<OperationCanceledException>();
    }

    private sealed class ManejadorReporteStub(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public string? UltimaRuta { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            UltimaRuta = request.RequestUri?.AbsolutePath;
            return Task.FromResult(responder(request));
        }
    }
}
