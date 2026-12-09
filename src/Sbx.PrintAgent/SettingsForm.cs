namespace Sbx.PrintAgent;

public sealed class SettingsForm : Form
{
    private readonly AgentSettings _settings;
    private readonly AgentSettingsStore _store;
    private readonly RawPrintService _printer;
    private readonly ServerApiClient _client;
    private readonly ComboBox _printers = new()
    {
        Dock = DockStyle.Fill,
        DropDownStyle = ComboBoxStyle.DropDown,
        Margin = new Padding(0, 0, 4, 0)
    };
    private readonly TextBox _server = new() { Dock = DockStyle.Fill };
    private readonly TextBox _terminal = new() { Dock = DockStyle.Fill };
    private readonly TextBox _apiKey = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };
    private readonly NumericUpDown _pollSeconds = new()
    {
        Dock = DockStyle.Left,
        Minimum = 1,
        Maximum = 30,
        Width = 80
    };

    public SettingsForm(
        AgentSettings settings,
        AgentSettingsStore store,
        RawPrintService printer,
        ServerApiClient client)
    {
        _settings = settings;
        _store = store;
        _printer = printer;
        _client = client;

        Text = "Configuración - SBX Print Agent";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowIcon = false;
        ClientSize = new Size(660, 420);
        AutoScaleMode = AutoScaleMode.Dpi;

        BuildLayout();

        _server.Text = _settings.ServerUrl;
        _terminal.Text = _settings.TerminalCode;
        _apiKey.Text = _settings.ApiKey;
        _pollSeconds.Value = Math.Clamp(_settings.PollSeconds, 1, 30);
        ReloadPrinters();
        _printers.Text = _settings.PrinterName;
    }

    private void BuildLayout()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            ColumnCount = 2,
            RowCount = 7
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

        layout.Controls.Add(CreateLabel("Impresora"), 0, 0);

        var printerRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        };
        printerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        printerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        printerRow.Controls.Add(_printers, 0, 0);
        var refreshButton = new Button
        {
            Text = "Actualizar",
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };
        refreshButton.Click += (_, _) => ReloadPrinters();
        printerRow.Controls.Add(refreshButton, 1, 0);
        layout.Controls.Add(printerRow, 1, 0);

        layout.Controls.Add(CreateLabel("Servidor"), 0, 1);
        layout.Controls.Add(_server, 1, 1);

        layout.Controls.Add(CreateLabel("Código de caja"), 0, 2);
        layout.Controls.Add(_terminal, 1, 2);

        layout.Controls.Add(CreateLabel("API Key"), 0, 3);
        layout.Controls.Add(_apiKey, 1, 3);

        layout.Controls.Add(CreateLabel("Intervalo (segundos)"), 0, 4);
        layout.Controls.Add(_pollSeconds, 1, 4);

        layout.Controls.Add(new Label
        {
            Text = "Ejemplo de servidor: http://sbx.runasp.net\n" +
                   "El código de caja y la API Key se generan en Configuración → Impresión.",
            AutoSize = false,
            Dock = DockStyle.Fill,
            ForeColor = SystemColors.GrayText,
            TextAlign = ContentAlignment.MiddleLeft
        }, 1, 5);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0)
        };
        var saveButton = new Button { Text = "Guardar", Width = 90, Height = 30 };
        var cancelButton = new Button { Text = "Cancelar", Width = 90, Height = 30 };
        var printButton = new Button { Text = "Probar impresión", Width = 130, Height = 30 };
        var connectionButton = new Button { Text = "Probar conexión", Width = 130, Height = 30 };
        connectionButton.Click += async (_, _) => await TestConnectionAsync(connectionButton);
        saveButton.Click += (_, _) => Save();
        cancelButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        printButton.Click += (_, _) => TestPrint();
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(printButton);
        buttons.Controls.Add(connectionButton);
        layout.Controls.Add(buttons, 0, 6);
        layout.SetColumnSpan(buttons, 2);

        AcceptButton = saveButton;
        CancelButton = cancelButton;
        Controls.Add(layout);
    }

    private static Label CreateLabel(string text) => new()
    {
        Text = text,
        TextAlign = ContentAlignment.MiddleLeft,
        Dock = DockStyle.Fill
    };

    private void ReloadPrinters()
    {
        var current = _printers.Text;
        _printers.Items.Clear();
        foreach (var printer in PrinterCatalog.GetInstalledPrinters())
        {
            _printers.Items.Add(printer);
        }

        _printers.Text = string.IsNullOrWhiteSpace(current)
            ? _settings.PrinterName
            : current;
    }

    private AgentSettings CreateSettingsSnapshot() => new()
    {
        ServerUrl = _server.Text.Trim(),
        TerminalCode = _terminal.Text.Trim(),
        ApiKey = _apiKey.Text.Trim(),
        PrinterName = _printers.Text.Trim(),
        PollSeconds = (int)_pollSeconds.Value
    };

    private void Save()
    {
        var snapshot = CreateSettingsSnapshot();
        if (string.IsNullOrWhiteSpace(snapshot.ServerUrl)
            || string.IsNullOrWhiteSpace(snapshot.TerminalCode)
            || string.IsNullOrWhiteSpace(snapshot.ApiKey)
            || string.IsNullOrWhiteSpace(snapshot.PrinterName))
        {
            MessageBox.Show(
                "Complete el servidor, el código de caja, la API Key y la impresora.",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        _settings.ServerUrl = snapshot.ServerUrl;
        _settings.TerminalCode = snapshot.TerminalCode;
        _settings.ApiKey = snapshot.ApiKey;
        _settings.PrinterName = snapshot.PrinterName;
        _settings.PollSeconds = snapshot.PollSeconds;

        try
        {
            _store.Save(_settings);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"No se pudo guardar la configuración.\n\n{exception.Message}",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private async Task TestConnectionAsync(Button button)
    {
        var snapshot = CreateSettingsSnapshot();
        if (string.IsNullOrWhiteSpace(snapshot.ServerUrl)
            || string.IsNullOrWhiteSpace(snapshot.ApiKey))
        {
            MessageBox.Show(
                "Ingrese el servidor y la API Key.",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        button.Enabled = false;
        try
        {
            var ping = await _client.PingAsync(snapshot, CancellationToken.None);
            MessageBox.Show(
                $"Conexión correcta.\n\nCaja: {ping.Terminal ?? snapshot.TerminalCode}\n" +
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
        finally
        {
            button.Enabled = true;
        }
    }

    private void TestPrint()
    {
        var printerName = _printers.Text.Trim();
        if (string.IsNullOrWhiteSpace(printerName))
        {
            MessageBox.Show(
                "Seleccione una impresora.",
                "SBX Print Agent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        try
        {
            _printer.PrintAsync(printerName, TestPrintPayload.Create(), CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            MessageBox.Show(
                $"Prueba enviada a '{printerName}'.",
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
}
