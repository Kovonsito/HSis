#nullable enable
using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;
using Microsoft.Extensions.Logging;

namespace HSis.UI.Services;

public sealed class OutboxSyncWorker : IDisposable
{
    private readonly ILocalDataStore _localDataStore;
    private readonly HttpClient _httpClient;
    private readonly IBusEventosNotificaciones _eventBus;
    private readonly ILogger<OutboxSyncWorker> _logger;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private readonly CancellationTokenSource _disposeCts = new();
    private readonly System.Threading.Timer _timer;
    private bool _conectado;
    private bool _disposed;

    public event EventHandler? OnSincronizacionCompletada;

    public OutboxSyncWorker(
        ILocalDataStore localDataStore,
        HttpClient httpClient,
        IBusEventosNotificaciones eventBus,
        ILogger<OutboxSyncWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(localDataStore);
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(eventBus);
        ArgumentNullException.ThrowIfNull(logger);

        _localDataStore = localDataStore;
        _httpClient = httpClient;
        _eventBus = eventBus;
        _logger = logger;

        _eventBus.OnEstadoConexionCambiado += EnEstadoConexionCambiado;
        _timer = new System.Threading.Timer(AlDispararTimer, null, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30));
    }

    private void EnEstadoConexionCambiado(object? sender, EstadoConexionEventArgs e)
    {
        _conectado = e.Conectado;
        if (_conectado)
        {
            DispararSincronizacionEnSegundoPlano();
        }
    }

    private void AlDispararTimer(object? state)
    {
        if (_conectado)
        {
            DispararSincronizacionEnSegundoPlano();
        }
    }

    private void DispararSincronizacionEnSegundoPlano()
    {
        if (_disposed)
        {
            return;
        }

        _ = EjecutarSincronizacionSeguraAsync();
    }

    private async Task EjecutarSincronizacionSeguraAsync()
    {
        try
        {
            await SincronizarPendientesAsync(_disposeCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
        {
            // Cancelacion esperada al liberar el worker.
        }
        catch (ObjectDisposedException) when (_disposed)
        {
            // El worker fue liberado mientras esperaba inicio.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fallo no controlado en el ciclo en segundo plano de OutboxSyncWorker.");
        }
    }

    public async Task<int> SincronizarPendientesAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return 0;
        }

        if (!await _syncLock.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return 0; // Ya hay una sincronizacion en curso
        }

        try
        {
            var pendientes = await _localDataStore.ObtenerOperacionesPendientesAsync(cancellationToken).ConfigureAwait(false);
            if (pendientes.Count == 0)
            {
                return 0;
            }

            _logger.LogInformation("Iniciando sincronización de {Count} operaciones offline pendientes...", pendientes.Count);
            int sincronizadas = 0;

            foreach (var op in pendientes)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                var resultado = await ProcesarOperacionPendienteAsync(op, cancellationToken).ConfigureAwait(false);
                if (resultado == ResultadoSincronizacionOperacion.Sincronizada)
                {
                    sincronizadas++;
                }
                else if (resultado == ResultadoSincronizacionOperacion.DetenerLote)
                {
                    break;
                }
            }

            if (sincronizadas > 0)
            {
                OnSincronizacionCompletada?.Invoke(this, EventArgs.Empty);
            }

            return sincronizadas;
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task<ResultadoSincronizacionOperacion> ProcesarOperacionPendienteAsync(
        OperacionOutboxDto op,
        CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(new HttpMethod(op.MetodoHttp), op.RutaEndpoint);
            request.Headers.Add(ConstantesSincronizacion.HeaderIdempotencia, op.IdOperacion.ToString());

            if (!string.IsNullOrWhiteSpace(op.PayloadJson))
            {
                request.Content = new StringContent(op.PayloadJson, Encoding.UTF8, "application/json");
            }

            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                var idReal = await IntentarActualizarCacheTicketCreadoAsync(op, response, cancellationToken).ConfigureAwait(false);
                await _localDataStore.MarcarOperacionSincronizadaAsync(op.IdOperacion, idReal, cancellationToken).ConfigureAwait(false);
                _logger.LogInformation("Operación {IdOperacion} ({Tipo}) sincronizada con éxito.", op.IdOperacion, op.TipoOperacion);
                return ResultadoSincronizacionOperacion.Sincronizada;
            }

            if ((int)response.StatusCode is >= 400 and < 500 && (int)response.StatusCode is not (408 or 429))
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                _logger.LogWarning("Operación {IdOperacion} rechazada por servidor ({StatusCode}): {Error}", op.IdOperacion, response.StatusCode, errorBody);
                await _localDataStore.MarcarOperacionFallidaAsync(op.IdOperacion, $"Error {(int)response.StatusCode}: {errorBody}", cancellationToken).ConfigureAwait(false);
                return ResultadoSincronizacionOperacion.FallidaDefinitiva;
            }

            _logger.LogWarning("Error transitorio del servidor al sincronizar {IdOperacion} ({StatusCode}). Se detiene el lote.", op.IdOperacion, response.StatusCode);
            return ResultadoSincronizacionOperacion.DetenerLote;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ResultadoSincronizacionOperacion.DetenerLote;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Net.Sockets.SocketException or TaskCanceledException)
        {
            _logger.LogWarning("Pérdida de conectividad durante la sincronización: {Message}", ex.Message);
            return ResultadoSincronizacionOperacion.DetenerLote;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado al procesar operación {IdOperacion}", op.IdOperacion);
            await _localDataStore.MarcarOperacionFallidaAsync(op.IdOperacion, ex.Message, cancellationToken).ConfigureAwait(false);
            return ResultadoSincronizacionOperacion.FallidaDefinitiva;
        }
    }

    private async Task<int?> IntentarActualizarCacheTicketCreadoAsync(
        OperacionOutboxDto op,
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(op.TipoOperacion, "CREAR_TICKET", StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            var creado = await response.Content.ReadFromJsonAsync<TicketDto>(cancellationToken: cancellationToken).ConfigureAwait(false);
            if (creado is null)
            {
                return null;
            }

            await _localDataStore.GuardarTicketIndividualCacheAsync(creado, esOffline: false, cancellationToken: cancellationToken).ConfigureAwait(false);
            return creado.IdTicket;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "No se pudo deserializar el ticket creado para la operación {IdOperacion}; la operación se marcará sincronizada sin actualizar caché individual.",
                op.IdOperacion);
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _eventBus.OnEstadoConexionCambiado -= EnEstadoConexionCambiado;
        _disposeCts.Cancel();
        _timer.Dispose();
        _disposeCts.Dispose();
        _syncLock.Dispose();
    }

    private enum ResultadoSincronizacionOperacion
    {
        Sincronizada,
        FallidaDefinitiva,
        DetenerLote
    }
}
