#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HSis.Contracts.Constants;
using HSis.Contracts.DTOs;
using HSis.Contracts.Services;

namespace HSis.UI.ApiClients;

public sealed class TicketApiClientService(HttpClient httpClient, ILocalDataStore? localDataStore = null) : ITicketService
{
    private static bool EsFalloConexion(Exception ex, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested &&
        ex is HttpRequestException or SocketException or TaskCanceledException;

    public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var tickets = await httpClient.GetFromJsonWithDetailsAsync<List<TicketDto>>("api/Tickets", cancellationToken).ConfigureAwait(false) ?? [];
            if (localDataStore != null && tickets.Count > 0)
            {
                await localDataStore.GuardarTicketsCacheAsync(tickets, cancellationToken).ConfigureAwait(false);
            }

            return tickets;
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            return await localDataStore.ObtenerTicketsCacheAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<TicketDto?> ObtenerTicketPorIdAsync(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var ticket = await httpClient.GetFromJsonWithDetailsAsync<TicketDto>($"api/Tickets/{id}", cancellationToken).ConfigureAwait(false);
            if (localDataStore != null && ticket != null)
            {
                await localDataStore.GuardarTicketIndividualCacheAsync(ticket, cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            return ticket;
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            return await localDataStore.ObtenerTicketCachePorIdAsync(id, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsPorSLAAsync(
        bool esUrgente,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<List<TicketDto>>($"api/Tickets/sla?esUrgente={esUrgente}", cancellationToken).ConfigureAwait(false) ?? [];
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var todos = await localDataStore.ObtenerTicketsCacheAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            return esUrgente
                ? todos.Where(t => t.Prioridad == ConstantesPrioridad.URGENTE).ToList()
                : todos.Where(t => t.Prioridad != ConstantesPrioridad.URGENTE).ToList();
        }
    }

    public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsPorEstatusAsync(
        string estatus,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<List<TicketDto>>($"api/Tickets/estatus/{Uri.EscapeDataString(estatus)}", cancellationToken).ConfigureAwait(false) ?? [];
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            return await localDataStore.ObtenerTicketsCacheAsync(estatus: estatus, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<int> ObtenerCountTicketsPorSLAAsync(
        bool esUrgente,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<int>($"api/Tickets/sla/count?esUrgente={esUrgente}", cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var tickets = await ObtenerTicketsPorSLAAsync(esUrgente, cancellationToken).ConfigureAwait(false);
            return tickets.Count;
        }
    }

    public async Task<int> ObtenerCountTicketsPorEstatusAsync(
        string estatus,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<int>($"api/Tickets/estatus/{Uri.EscapeDataString(estatus)}/count", cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var tickets = await localDataStore.ObtenerTicketsCacheAsync(estatus: estatus, cancellationToken: cancellationToken).ConfigureAwait(false);
            return tickets.Count;
        }
    }

    public async Task<IReadOnlyList<HistorialCambiosDto>> ObtenerHistorialPorTicketAsync(
        int idTicket,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<List<HistorialCambiosDto>>($"api/Tickets/{idTicket}/historial", cancellationToken).ConfigureAwait(false) ?? [];
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken))
        {
            return [];
        }
    }

    public async Task ActualizarTicketAsync(TicketUpdateDto ticketDto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ticketDto);
        var idOperacion = Guid.NewGuid();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, $"api/Tickets/{ticketDto.IdTicket}")
            {
                Content = JsonContent.Create(ticketDto)
            };
            request.Headers.Add(ConstantesSincronizacion.HeaderIdempotencia, idOperacion.ToString());
            using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);

            if (localDataStore != null && !string.IsNullOrWhiteSpace(ticketDto.Estatus))
            {
                await localDataStore.ActualizarEstatusTicketCacheAsync(ticketDto.IdTicket, ticketDto.Estatus, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var payloadJson = JsonSerializer.Serialize(ticketDto);
            await localDataStore.EncolarOperacionAsync(
                "ACTUALIZAR_TICKET",
                $"api/Tickets/{ticketDto.IdTicket}",
                "PUT",
                payloadJson,
                ticketDto.IdTicket.ToString(),
                cancellationToken).ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(ticketDto.Estatus))
            {
                await localDataStore.ActualizarEstatusTicketCacheAsync(ticketDto.IdTicket, ticketDto.Estatus, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsPorUsuarioAsync(
        int idUsuario,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var tickets = await httpClient.GetFromJsonWithDetailsAsync<List<TicketDto>>($"api/Tickets/usuario/{idUsuario}", cancellationToken).ConfigureAwait(false) ?? [];
            if (localDataStore != null && tickets.Count > 0)
            {
                await localDataStore.GuardarTicketsCacheAsync(tickets, cancellationToken).ConfigureAwait(false);
            }

            return tickets;
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            return await localDataStore.ObtenerTicketsCacheAsync(idUsuario: idUsuario, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsAsignadosATecnicoAsync(
        int idTecnico,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var tickets = await httpClient.GetFromJsonWithDetailsAsync<List<TicketDto>>($"api/Tickets/tecnico/{idTecnico}/asignados", cancellationToken).ConfigureAwait(false) ?? [];
            if (localDataStore != null && tickets.Count > 0)
            {
                await localDataStore.GuardarTicketsCacheAsync(tickets, cancellationToken).ConfigureAwait(false);
            }

            return tickets;
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            return await localDataStore.ObtenerTicketsCacheAsync(idTecnico: idTecnico, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsCerradosPorTecnicoAsync(
        int idTecnico,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<List<TicketDto>>($"api/Tickets/tecnico/{idTecnico}/cerrados", cancellationToken).ConfigureAwait(false) ?? [];
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            return await localDataStore.ObtenerTicketsCacheAsync(idTecnico: idTecnico, estatus: ConstantesEstatus.CERRADO, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsDisponiblesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<List<TicketDto>>("api/Tickets/disponibles", cancellationToken).ConfigureAwait(false) ?? [];
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            return await localDataStore.ObtenerTicketsCacheAsync(estatus: ConstantesEstatus.DISPONIBLE, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<TicketDto> CrearTicketAsync(TicketCreateDto ticketDto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ticketDto);
        var idOperacion = Guid.NewGuid();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/Tickets")
            {
                Content = JsonContent.Create(ticketDto)
            };
            request.Headers.Add(ConstantesSincronizacion.HeaderIdempotencia, idOperacion.ToString());
            using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var creado = await response.ReadRequiredJsonWithDetailsAsync<TicketDto>("ticket creado", cancellationToken).ConfigureAwait(false);
            if (localDataStore != null)
            {
                await localDataStore.GuardarTicketIndividualCacheAsync(creado, cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            return creado;
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var tempId = -Math.Abs(idOperacion.GetHashCode());
            var payloadJson = JsonSerializer.Serialize(ticketDto);
            await localDataStore.EncolarOperacionAsync(
                "CREAR_TICKET",
                "api/Tickets",
                "POST",
                payloadJson,
                tempId.ToString(),
                cancellationToken).ConfigureAwait(false);

            var ticketLocal = new TicketDto
            {
                IdTicket = tempId,
                IdUsuario = ticketDto.IdUsuario,
                NombreUsuario = "Usuario (Local)",
                Descripcion = ticketDto.Descripcion,
                Estatus = ConstantesEstatus.DISPONIBLE,
                Prioridad = ticketDto.Prioridad ?? ConstantesPrioridad.MEDIA,
                FechaAlta = DateTime.Now
            };

            await localDataStore.GuardarTicketIndividualCacheAsync(ticketLocal, esOffline: true, cancellationToken: cancellationToken).ConfigureAwait(false);
            return ticketLocal;
        }
    }

    public async Task<IReadOnlyList<TicketDto>> ObtenerTicketsFiltradosAsync(
        TicketFilterDto filtros,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync("api/Tickets/filtrar/todos", filtros, cancellationToken).ConfigureAwait(false);
            return await response.ReadFromJsonWithDetailsAsync<List<TicketDto>>(cancellationToken).ConfigureAwait(false) ?? [];
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            return await localDataStore.ObtenerTicketsCacheAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<PaginatedResultDto<TicketDto>> ObtenerTicketsFiltradosPaginadosAsync(
        TicketFilterDto filtros,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync($"api/Tickets/filtrar?pageNumber={pageNumber}&pageSize={pageSize}", filtros, cancellationToken).ConfigureAwait(false);
            return await response.ReadFromJsonWithDetailsAsync<PaginatedResultDto<TicketDto>>(cancellationToken).ConfigureAwait(false) ?? new PaginatedResultDto<TicketDto>();
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var tickets = await localDataStore.ObtenerTicketsCacheAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            return new PaginatedResultDto<TicketDto>
            {
                Items = tickets.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList(),
                TotalCount = tickets.Count
            };
        }
    }

    public async Task<ReporteKpisDto> ObtenerReporteKpisAsync(
        DateTime inicio,
        DateTime fin,
        CancellationToken cancellationToken = default)
    {
        var inicioStr = Uri.EscapeDataString(inicio.ToString("o"));
        var finStr = Uri.EscapeDataString(fin.ToString("o"));
        return await httpClient.GetFromJsonWithDetailsAsync<ReporteKpisDto>($"api/Tickets/kpis?inicio={inicioStr}&fin={finStr}", cancellationToken).ConfigureAwait(false) ?? new ReporteKpisDto();
    }

    public async Task<bool> RegistrarCalificacionAsync(
        int idTicket,
        int calificacion,
        string? comentario,
        CancellationToken cancellationToken = default)
    {
        var idOperacion = Guid.NewGuid();
        var requestObj = new { Calificacion = calificacion, Comentario = comentario };
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"api/Tickets/{idTicket}/calificar")
            {
                Content = JsonContent.Create(requestObj)
            };
            request.Headers.Add(ConstantesSincronizacion.HeaderIdempotencia, idOperacion.ToString());
            using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            await response.EnsureSuccessStatusCodeWithDetailsAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var payloadJson = JsonSerializer.Serialize(requestObj);
            await localDataStore.EncolarOperacionAsync(
                "REGISTRAR_CALIFICACION",
                $"api/Tickets/{idTicket}/calificar",
                "POST",
                payloadJson,
                idTicket.ToString(),
                cancellationToken).ConfigureAwait(false);
            return true;
        }
    }

    public async Task<double> ObtenerPromedioCalificacionTecnicoAsync(
        int idTecnico,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<double>($"api/Tickets/tecnico/{idTecnico}/promedio-calificacion", cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken))
        {
            return 0.0;
        }
    }

    public async Task<IReadOnlyList<TicketDto>> ObtenerFeedbackTecnicoAsync(
        int idTecnico,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<List<TicketDto>>($"api/Tickets/tecnico/{idTecnico}/feedback", cancellationToken).ConfigureAwait(false) ?? [];
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var tickets = await localDataStore.ObtenerTicketsCacheAsync(idTecnico: idTecnico, cancellationToken: cancellationToken).ConfigureAwait(false);
            return tickets.Where(t => t.Calificacion.HasValue).ToList();
        }
    }

    public async Task<DashboardResumenDto> ObtenerResumenDashboardAsync(
        int? idTecnico = null,
        DateTime? fechaInicio = null,
        DateTime? fechaFin = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>(3);
            if (idTecnico.HasValue) query.Add($"idTecnico={idTecnico.Value}");
            if (fechaInicio.HasValue) query.Add($"fechaInicio={Uri.EscapeDataString(fechaInicio.Value.ToString("o"))}");
            if (fechaFin.HasValue) query.Add($"fechaFin={Uri.EscapeDataString(fechaFin.Value.ToString("o"))}");

            var url = query.Count > 0
                ? $"api/Tickets/dashboard-resumen?{string.Join("&", query)}"
                : "api/Tickets/dashboard-resumen";

            return await httpClient.GetFromJsonWithDetailsAsync<DashboardResumenDto>(url, cancellationToken).ConfigureAwait(false) ?? new DashboardResumenDto();
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var tickets = await localDataStore.ObtenerTicketsCacheAsync(idTecnico: idTecnico, cancellationToken: cancellationToken).ConfigureAwait(false);
            return new DashboardResumenDto
            {
                TotalNuevos = tickets.Count(t => t.Estatus == ConstantesEstatus.ABIERTO || t.Estatus == ConstantesEstatus.DISPONIBLE),
                TotalEnProceso = tickets.Count(t => t.Estatus == ConstantesEstatus.EN_PROCESO),
                TotalCerrados = tickets.Count(t => t.Estatus == ConstantesEstatus.CERRADO),
                TotalUrgentes = tickets.Count(t => t.Prioridad == ConstantesPrioridad.URGENTE),
                TotalPendientes = tickets.Count(t => t.Estatus != ConstantesEstatus.CERRADO)
            };
        }
    }

    public async Task<IndicadoresTecnicoDto> ObtenerIndicadoresTecnicoAsync(
        int idTecnico,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<IndicadoresTecnicoDto>($"api/Tickets/tecnico/{idTecnico}/indicadores", cancellationToken).ConfigureAwait(false)
                ?? new IndicadoresTecnicoDto(0, 0, 0, 0.0);
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var asignados = await localDataStore.ObtenerTicketsCacheAsync(idTecnico: idTecnico, cancellationToken: cancellationToken).ConfigureAwait(false);
            var resueltos = asignados.Count(t => t.Estatus == ConstantesEstatus.CERRADO);
            var pendientes = asignados.Count(t => t.Estatus != ConstantesEstatus.CERRADO);
            return new IndicadoresTecnicoDto(asignados.Count, resueltos, pendientes, 0.0);
        }
    }

    public async Task<ResumenClienteDto> ObtenerResumenClienteAsync(
        int idUsuario,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await httpClient.GetFromJsonWithDetailsAsync<ResumenClienteDto>($"api/Tickets/usuario/{idUsuario}/resumen", cancellationToken).ConfigureAwait(false)
                ?? new ResumenClienteDto(0, 0, []);
        }
        catch (Exception ex) when (EsFalloConexion(ex, cancellationToken) && localDataStore != null)
        {
            var tickets = await localDataStore.ObtenerTicketsCacheAsync(idUsuario: idUsuario, cancellationToken: cancellationToken).ConfigureAwait(false);
            var abiertos = tickets.Count(t => t.Estatus != ConstantesEstatus.CERRADO);
            var cerrados = tickets.Count(t => t.Estatus == ConstantesEstatus.CERRADO);
            return new ResumenClienteDto(abiertos, cerrados, tickets.Take(5).ToList());
        }
    }
}
