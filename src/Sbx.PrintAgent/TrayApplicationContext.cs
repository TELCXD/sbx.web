using System.Diagnostics;
using Microsoft.Win32;

namespace Sbx.PrintAgent;

public sealed class TrayApplicationContext : ApplicationContext
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "SbxPrintAgent";

    private readonly AgentSettingsStore _settingsStore;
    private readonly AgentSettings _settings;
    private readonly RawPrintService _printer;
    private readonly ServerApiClient _client;
    private readonly PrintJobPoller _poller;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private ToolStripMenuItem _startWithWindowsItem = null!;
    private ToolStripMenuItem _statusItem = null!;
    private bool _disposed;

    public TrayApplicationContext()
    {
        _settingsStore = new AgentSettingsStore();
        _settings = _settingsStore.Load();
        _printer = new RawPrintService();
        _client = new ServerApiClient();
        _poller = new PrintJobPoller(_settings, _client, _printer);
        _poller.StatusChanged += OnStatusChanged;

        _menu = BuildMenu();
        _notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "SBX Print Agent",
            Visible = true,
            ContextMenuStrip = _menu
        };
        _notifyIcon.DoubleClick += (_, _) => ShowSettings();
        UpdateStatusUi(_poller.Status);
        _poller.Start();

        if (!_settings.IsConfigured)
        {
            _notifyIcon.ShowBalloonTip(
                6000,
                "SBX Print Agent",
                "Configure el servidor, el código de caja, la API Key y la impresora.",
                ToolTipIcon.Warning);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (_disposed)
        {
            base.Dispose(disposing);
            return;
        }

        _disposed = true;
        if (disposing)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _menu.Dispose();
            _poller.StatusChanged -= OnStatusChanged;
            _poller.Dispose();
            _client.Dispose();
        }

        base.Dispose(disposing);
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        _statusItem = new ToolStripMenuItem("Estado: iniciando...", null, (_, _) => ShowStatus());
        menu.Items.Add(_statusItem);
        menu.Items.Add("Configurar...", null, (_, _) => ShowSettings());
        menu.Items.Add("Probar conexión", null, async (_, _) => await TestConnectionAsync());
        menu.Items.Add("Probar impresión", null, (_, _) => TestPrint());
        menu.Items.Add(new ToolStripSeparator());
        _startWithWindowsItem = new ToolStripMenuItem(
            "Iniciar con Windows",
            null,
            (_, _) => ToggleStartWithWindows())
        {
            Checked = IsStartWithWindows()
        };
        menu.Items.Add(_startWithWindowsItem);
        menu.Items.Add("Abrir carpeta de logs", null, (_, _) => OpenLogs());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Salir", null, (_, _) => ExitAgent());
        return menu;
    }

    private void OnStatusChanged(AgentStatus status)
    {
        if (_menu.IsHandleCreated && _menu.InvokeRequired)
        {
            _menu.BeginInvoke(() => UpdateStatusUi(status));
            return;
        }

        UpdateStatusUi(status);
    }

    private void UpdateStatusUi(AgentStatus status)
    {
        var label = status.State switch
        {
            AgentState.Online => "Conectado",
            AgentState.Offline => "Sin conexión",
            _ => "Sin configurar"
        };

        if (_statusItem is not null)
        {
            _statusItem.Text = $"Estado: {label}";
        }

        UpdateTooltip(label);
    }

    private void ShowStatus()
    {
        var status = _poller.Status;
        var message = status.Message ?? "Sin novedades.";
        var lastSuccess = status.LastSuccess?.ToString("yyyy-MM-dd HH:mm:ss") ?? "Nunca";
        var printer = string.IsNullOrWhiteSpace(_settings.PrinterName)
            ? "No configurada"
            : _settings.PrinterName;

        MessageBox.Show(
            $"Estado: {status.State}{Environment.NewLine}" +
            $"Servidor: {_settings.ServerUrl}{Environment.NewLine}" +
            $"Caja: {_settings.TerminalCode}{Environment.NewLine}" +
            $"Impresora: {printer}{Environment.NewLine}" +
            $"Última conexión: {lastSuccess}{Environment.NewLine}" +
            $"Detalle: {message}",
            "SBX Print Agent",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void ShowSettings()
    {
        using var form = new SettingsForm(_settings, _settingsStore, _printer, _client);
        if (form.ShowDialog() == DialogResult.OK)
        {
            UpdateStatusUi(_poller.Status);
            _notifyIcon.ShowBalloonTip(
                3000,
                "SBX Print Agent",
                "Configuración guardada.",
                ToolTipIcon.Info);
        }
    }

    private async Task TestConnectionAsync()
    {
        if (string.IsNullOrWhiteSpace(_settings.ServerUrl)
            || string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            MessageBox.Show(
                "Primero configure el servidor y la API Key.",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        try
        {
            var ping = await _client.PingAsync(_settings, CancellationToken.None);
            MessageBox.Show(
                $"Conexión correcta.\n\nCaja: {ping.Terminal ?? _settings.TerminalCode}\n" +
                $"Trabajos pendientes: {ping.Pending}",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            AgentLog.Write($"Error en prueba de conexión: {exception.Message}");
            MessageBox.Show(
                $"No se pudo conectar con el servidor.\n\n{exception.Message}",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void TestPrint()
    {
        if (string.IsNullOrWhiteSpace(_settings.PrinterName))
        {
            MessageBox.Show(
                "Primero configure una impresora.",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        try
        {
            _printer.PrintAsync(
                    _settings.PrinterName,
                    TestPrintPayload.Create(),
                    CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            MessageBox.Show(
                $"Prueba enviada a '{_settings.PrinterName}'.",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            AgentLog.Write($"Error en prueba de impresión: {exception}");
            MessageBox.Show(
                $"No se pudo imprimir.\n\n{exception.Message}",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void ToggleStartWithWindows()
    {
        var enabled = !_startWithWindowsItem.Checked;
        try
        {
            SetStartWithWindows(enabled);
            _startWithWindowsItem.Checked = enabled;
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"No se pudo cambiar el inicio automático.\n\n{exception.Message}",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void OpenLogs()
    {
        Directory.CreateDirectory(AgentLog.LogDirectory);
        Process.Start(new ProcessStartInfo
        {
            FileName = AgentLog.LogDirectory,
            UseShellExecute = true
        });
    }

    private void ExitAgent()
    {
        _notifyIcon.Visible = false;
        ExitThread();
    }

    private void UpdateTooltip(string stateLabel)
    {
        var parts = new List<string> { "SBX Print Agent", stateLabel };
        if (!string.IsNullOrWhiteSpace(_settings.TerminalCode))
        {
            parts.Add(_settings.TerminalCode);
        }

        var text = string.Join(" - ", parts);
        _notifyIcon.Text = text.Length > 63 ? text[..63] : text;
    }

    private static bool IsStartWithWindows()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(RunValueName) is string;
    }

    private static void SetStartWithWindows(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enabled)
        {
            key.SetValue(RunValueName, $"\"{Application.ExecutablePath}\"");
        }
        else
        {
            key.DeleteValue(RunValueName, throwOnMissingValue: false);
        }
    }
}
