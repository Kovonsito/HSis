#nullable enable
using System.Runtime.Versioning;

namespace HSis.UI.Helpers;

/// <summary>
/// Centraliza atajos estándar de teclado para formularios de escritorio en HSis.UI
/// (Esc cerrar, Ctrl+S guardar, F5 refrescar, Ctrl+F buscar, Ctrl+N nuevo).
/// </summary>
[SupportedOSPlatform("windows")]
public static class AtajosTecladoHelper
{
    public static void Configurar(
        Form form,
        Action? onGuardar = null,
        Action? onRefrescar = null,
        Action? onBuscar = null,
        Action? onNuevo = null,
        bool cerrarConEsc = false)
    {
        ArgumentNullException.ThrowIfNull(form);

        form.KeyPreview = true;
        form.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.S && onGuardar is not null)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                onGuardar();
            }
            else if (e.KeyCode == Keys.F5 && onRefrescar is not null)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                onRefrescar();
            }
            else if (e.Control && e.KeyCode == Keys.F && onBuscar is not null)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                onBuscar();
            }
            else if (e.Control && e.KeyCode == Keys.N && onNuevo is not null)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                onNuevo();
            }
            else if (cerrarConEsc && e.KeyCode == Keys.Escape && !e.Control && !e.Alt && !e.Shift)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                form.Close();
            }
        };
    }
}
