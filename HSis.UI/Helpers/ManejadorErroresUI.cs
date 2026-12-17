#nullable enable
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Security.Authentication;
using System.Windows.Forms;
using FluentValidation;
using HSis.UI.ApiClients;
using Serilog;

namespace HSis.UI.Helpers;

/// <summary>
/// Punto único para ejecutar de forma segura operaciones asíncronas de UI y clasificar, registrar y presentar errores.
/// </summary>
[SupportedOSPlatform("windows")]
public static class ManejadorErroresUI
{
    public static async Task<bool> EjecutarSeguroAsync(
        Func<Task> operacion,
        string? contexto = null,
        IWin32Window? propietario = null,
        bool mostrarDialogo = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operacion);

        try
        {
            await operacion();
            return true;
        }
        catch (Exception ex)
        {
            Manejar(ex, contexto, propietario, mostrarDialogo, esFatal: false, cancellationToken);
            return false;
        }
    }

    public static async Task<T?> EjecutarSeguroAsync<T>(
        Func<Task<T>> operacion,
        string? contexto = null,
        IWin32Window? propietario = null,
        bool mostrarDialogo = true,
        T? valorPorDefecto = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operacion);

        try
        {
            return await operacion();
        }
        catch (Exception ex)
        {
            Manejar(ex, contexto, propietario, mostrarDialogo, esFatal: false, cancellationToken);
            return valorPorDefecto;
        }
    }

    public static void Manejar(
        Exception exception,
        string? contexto = null,
        IWin32Window? propietario = null,
        bool mostrarDialogo = true,
        bool esFatal = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var error = ObtenerExcepcionPrincipal(exception);
        var contextoNormalizado = string.IsNullOrWhiteSpace(contexto) ? "la operación" : contexto;

        switch (error)
        {
            case ValidationException validationException:
                ManejarValidacion(validationException, contextoNormalizado, propietario, mostrarDialogo);
                return;

            case ApiException apiException:
                ManejarApiException(apiException, contextoNormalizado, propietario, mostrarDialogo);
                return;

            case OperationCanceledException canceledException when EsCancelacionIntencional(canceledException, cancellationToken):
                Log.Information("Operación cancelada durante {Contexto}", contextoNormalizado);
                return;

            case TaskCanceledException timeoutException:
                ManejarTimeout(timeoutException, contextoNormalizado, propietario, mostrarDialogo);
                return;

            case OperationCanceledException:
                Log.Information("Operación cancelada durante {Contexto}", contextoNormalizado);
                return;

            case AuthenticationException or HttpRequestException or SocketException:
                ManejarErrorConectividad(error, contextoNormalizado, propietario, mostrarDialogo);
                return;

            default:
                ManejarErrorInesperado(error, contextoNormalizado, propietario, mostrarDialogo, esFatal);
                return;
        }
    }

    public static bool EsCancelacionIntencional(
        OperationCanceledException exception,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (cancellationToken.IsCancellationRequested)
        {
            return true;
        }

        if (exception.InnerException is TimeoutException)
        {
            return false;
        }

        return exception is not TaskCanceledException taskCanceled
            || taskCanceled.CancellationToken.IsCancellationRequested;
    }

    private static void ManejarValidacion(
        ValidationException validationException,
        string contextoNormalizado,
        IWin32Window? propietario,
        bool mostrarDialogo)
    {
        var validaciones = validationException.Errors
            .GroupBy(error => string.IsNullOrWhiteSpace(error.PropertyName) ? "general" : error.PropertyName)
            .ToDictionary(
                grupo => grupo.Key,
                grupo => grupo.Select(error => error.ErrorMessage).Distinct().ToArray());
        var textoValidaciones = string.Join(
            "\n",
            validaciones.SelectMany(grupo => grupo.Value.Select(mensaje => $"• {mensaje}")));

        Log.Warning(
            validationException,
            "Validación fallida durante {Contexto}. Errores: {ValidationErrors}",
            contextoNormalizado,
            textoValidaciones);

        if (mostrarDialogo)
        {
            DialogoUIHelper.MostrarAdvertencia(
                $"Por favor corrija los siguientes datos:\n\n{textoValidaciones}",
                "Validación de datos",
                propietario);
        }
    }

    private static void ManejarApiException(
        ApiException apiException,
        string contextoNormalizado,
        IWin32Window? propietario,
        bool mostrarDialogo)
    {
        var mensajeApi = apiException.UserMessage;
        var referenciaTecnica = apiException.TechnicalReference;

        if (string.IsNullOrWhiteSpace(referenciaTecnica) &&
            mensajeApi.Contains("código de seguimiento", StringComparison.OrdinalIgnoreCase))
        {
            referenciaTecnica = $"LOC-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        }

        if (!string.IsNullOrWhiteSpace(referenciaTecnica))
        {
            mensajeApi += $"\n\nCódigo de seguimiento:\n{referenciaTecnica}";
        }

        var erroresApi = apiException.ValidationErrors is null
            ? null
            : string.Join(
                "; ",
                apiException.ValidationErrors.SelectMany(
                    grupo => grupo.Value.Select(mensaje => $"{grupo.Key}: {mensaje}")));

        Log.Warning(
            apiException,
            "La API rechazó {Contexto}. Estado: {StatusCode}. Código: {ErrorCode}. TraceId: {TraceId}. Referencia: {ReferenciaTecnica}. Validaciones: {ValidationErrors}",
            contextoNormalizado,
            apiException.StatusCode,
            apiException.Code,
            apiException.TraceId,
            referenciaTecnica,
            erroresApi);

        if (!mostrarDialogo)
        {
            return;
        }

        var titulo = apiException.Title ?? "No se pudo completar la operación";
        if (apiException.StatusCode >= System.Net.HttpStatusCode.InternalServerError)
        {
            DialogoUIHelper.MostrarError(mensajeApi, titulo, propietario);
        }
        else
        {
            DialogoUIHelper.MostrarAdvertencia(mensajeApi, titulo, propietario);
        }
    }

    private static void ManejarTimeout(
        TaskCanceledException timeoutException,
        string contextoNormalizado,
        IWin32Window? propietario,
        bool mostrarDialogo)
    {
        Log.Warning(timeoutException, "Tiempo de espera agotado durante {Contexto}", contextoNormalizado);

        if (mostrarDialogo)
        {
            DialogoUIHelper.MostrarAdvertencia(
                "El servidor tardó demasiado en responder. Compruebe la conexión e inténtelo de nuevo.",
                "Tiempo de espera agotado",
                propietario);
        }
    }

    private static void ManejarErrorConectividad(
        Exception error,
        string contextoNormalizado,
        IWin32Window? propietario,
        bool mostrarDialogo)
    {
        var esFalloCertificado = error is AuthenticationException
            || (error is HttpRequestException httpEx && (
                httpEx.InnerException is AuthenticationException
                || httpEx.Message.Contains("SSL", StringComparison.OrdinalIgnoreCase)
                || httpEx.Message.Contains("certificate", StringComparison.OrdinalIgnoreCase)));

        Log.Warning(error, "Fallo de conectividad o TLS durante {Contexto}", contextoNormalizado);

        if (!mostrarDialogo)
        {
            return;
        }

        var mensaje = esFalloCertificado
            ? "No se pudo establecer una conexión segura (TLS) con el servidor. Verifique que el certificado de seguridad de HSis esté instalado y sea de confianza en este equipo."
            : "No se pudo comunicar con el servidor para completar la operación. Verifique su conexión de red y vuelva a intentarlo.";
        var titulo = esFalloCertificado ? "Error de certificado de seguridad" : "Problema de comunicación";

        DialogoUIHelper.MostrarAdvertencia(mensaje, titulo, propietario);
    }

    private static void ManejarErrorInesperado(
        Exception error,
        string contextoNormalizado,
        IWin32Window? propietario,
        bool mostrarDialogo,
        bool esFatal)
    {
        var correlationId = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        if (esFatal)
        {
            Log.Fatal(error, "[{CorrelationId}] Excepción no controlada durante {Contexto}", correlationId, contextoNormalizado);
        }
        else
        {
            Log.Error(error, "[{CorrelationId}] Error inesperado durante {Contexto}", correlationId, contextoNormalizado);
        }

        if (mostrarDialogo)
        {
            DialogoUIHelper.MostrarError(
                $"{contextoNormalizado}. No fue posible completar la operación.\n\n" +
                $"Código de seguimiento: #{correlationId}\n" +
                "Proporcione este código al equipo de soporte técnico si el problema continúa.",
                "Error del sistema",
                propietario);
        }
    }

    private static Exception ObtenerExcepcionPrincipal(Exception exception)
    {
        while (exception is AggregateException aggregateException && aggregateException.InnerExceptions.Count == 1)
        {
            exception = aggregateException.InnerExceptions[0];
        }

        return exception;
    }
}
