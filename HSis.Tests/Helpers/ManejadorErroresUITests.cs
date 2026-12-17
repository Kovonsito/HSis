#nullable enable
using System.Runtime.Versioning;
using FluentAssertions;
using HSis.UI.Helpers;
using Xunit;

namespace HSis.Tests.Helpers;

[SupportedOSPlatform("windows")]
public sealed class ManejadorErroresUITests
{
    [Fact]
    public void EsCancelacionIntencionalConTokenCanceladoPorLlamadorDebeRetornarTrue()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var exception = new TaskCanceledException("Cancelado por el usuario", null, cts.Token);

        var resultado = ManejadorErroresUI.EsCancelacionIntencional(exception, cts.Token);

        resultado.Should().BeTrue();
    }

    [Fact]
    public void EsCancelacionIntencionalConTimeoutInternoDeHttpClientDebeRetornarFalse()
    {
        var timeout = new TaskCanceledException("HttpClient.Timeout agotado", new TimeoutException("Timeout"));

        var resultado = ManejadorErroresUI.EsCancelacionIntencional(timeout, CancellationToken.None);

        resultado.Should().BeFalse();
    }

    [Fact]
    public async Task EjecutarSeguroAsyncCuandoOperacionLanzaExcepcionSinDialogoDebeRetornarFalseSinPropagar()
    {
        var exito = await ManejadorErroresUI.EjecutarSeguroAsync(
            () => Task.FromException(new InvalidOperationException("Fallo simulado")),
            contexto: "prueba unitaria",
            mostrarDialogo: false);

        exito.Should().BeFalse();
    }
}
