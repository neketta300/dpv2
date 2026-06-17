namespace Agent.Services;

public class SettingsForm : Form
{
    private ComboBox _regionCombo = null!;
    private ComboBox _ovdCombo = null!;
    private TextBox _rdpUsernameText = null!;
    private TextBox _rdpPasswordText = null!;
    private Button _saveButton = null!;
    private Button _cancelButton = null!;

    private readonly List<RegionItem> _regions;
    private readonly List<OvdItem> _ovds;
    private readonly Guid? _currentRegionId;
    private readonly Guid? _currentOvdId;
    private readonly string? _currentRdpUsername;
    private readonly string? _currentRdpPassword;

    public Guid? SelectedRegionId { get; private set; }
    public Guid? SelectedOvdId { get; private set; }
    public string? SelectedRdpUsername { get; private set; }
    public string? SelectedRdpPassword { get; private set; }
    public bool Saved { get; private set; }

    public SettingsForm(List<RegionItem> regions, List<OvdItem> ovds, Guid? currentRegionId, Guid? currentOvdId, string? currentRdpUsername = null, string? currentRdpPassword = null)
    {
        _regions = regions;
        _ovds = ovds;
        _currentRegionId = currentRegionId;
        _currentOvdId = currentOvdId;
        _currentRdpUsername = currentRdpUsername;
        _currentRdpPassword = currentRdpPassword;
        InitializeForm();
    }

    private void InitializeForm()
    {
        Text = "Настройки агента OVD Мониторинг";
        Size = new Size(420, 340);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Padding = new Padding(15);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 6,
            ColumnStyles =
            {
                new ColumnStyle(SizeType.Absolute, 120),
                new ColumnStyle(SizeType.Percent, 100),
            },
            RowStyles =
            {
                new RowStyle(SizeType.Absolute, 35),
                new RowStyle(SizeType.Absolute, 35),
                new RowStyle(SizeType.Absolute, 35),
                new RowStyle(SizeType.Absolute, 35),
                new RowStyle(SizeType.Absolute, 25),
                new RowStyle(SizeType.Absolute, 45),
            },
        };

        // Region
        layout.Controls.Add(new Label { Text = "Регион:", Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft }, 0, 0);
        _regionCombo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
        };
        _regionCombo.Items.Add(new RegionItem { Id = Guid.Empty, Name = "— Не выбрано —" });
        foreach (var r in _regions.OrderBy(x => x.Name))
            _regionCombo.Items.Add(r);

        _regionCombo.DisplayMember = "Name";
        _regionCombo.ValueMember = "Id";
        SelectRegion(_currentRegionId);
        _regionCombo.SelectedIndexChanged += OnRegionChanged;
        layout.Controls.Add(_regionCombo, 1, 0);

        // OVD
        layout.Controls.Add(new Label { Text = "ОВД:", Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft }, 0, 1);
        _ovdCombo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
        };
        _ovdCombo.Items.Add(new OvdItem { Id = Guid.Empty, Name = "— Не выбрано —" });
        _ovdCombo.DisplayMember = "Name";
        _ovdCombo.ValueMember = "Id";
        layout.Controls.Add(_ovdCombo, 1, 1);
        RefreshOvdCombo(_currentRegionId);
        SelectOvd(_currentOvdId);

        // RDP Username
        layout.Controls.Add(new Label { Text = "RDP пользователь:", Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft }, 0, 2);
        _rdpUsernameText = new TextBox
        {
            Dock = DockStyle.Fill,
            Text = _currentRdpUsername ?? "",
        };
        layout.Controls.Add(_rdpUsernameText, 1, 2);

        // RDP Password
        layout.Controls.Add(new Label { Text = "RDP пароль:", Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft }, 0, 3);
        _rdpPasswordText = new TextBox
        {
            Dock = DockStyle.Fill,
            Text = _currentRdpPassword ?? "",
            PasswordChar = '*',
        };
        layout.Controls.Add(_rdpPasswordText, 1, 3);

        // Hint label
        layout.Controls.Add(new Label
        {
            Text = "Если не указано, используются глобальные настройки сервера.",
            Dock = DockStyle.Fill,
            TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
            Font = new Font(Font, FontStyle.Italic),
            ForeColor = System.Drawing.Color.Gray,
        }, 1, 4);

        // Buttons
        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
        };
        _saveButton = new Button { Text = "Сохранить", Width = 90, Height = 30 };
        _cancelButton = new Button { Text = "Отмена", Width = 90, Height = 30 };
        _saveButton.Click += OnSave;
        _cancelButton.Click += OnCancel;
        buttonPanel.Controls.Add(_saveButton);
        buttonPanel.Controls.Add(_cancelButton);
        layout.Controls.Add(buttonPanel, 1, 5);

        Controls.Add(layout);
    }

    private void SelectRegion(Guid? regionId)
    {
        for (int i = 0; i < _regionCombo.Items.Count; i++)
        {
            if (_regionCombo.Items[i] is RegionItem r && r.Id == regionId)
            {
                _regionCombo.SelectedIndex = i;
                return;
            }
        }
        _regionCombo.SelectedIndex = 0;
    }

    private void SelectOvd(Guid? ovdId)
    {
        for (int i = 0; i < _ovdCombo.Items.Count; i++)
        {
            if (_ovdCombo.Items[i] is OvdItem o && o.Id == ovdId)
            {
                _ovdCombo.SelectedIndex = i;
                return;
            }
        }
        _ovdCombo.SelectedIndex = 0;
    }

    private void OnRegionChanged(object? sender, EventArgs e)
    {
        var selectedRegion = _regionCombo.SelectedItem as RegionItem;
        RefreshOvdCombo(selectedRegion?.Id);
    }

    private void RefreshOvdCombo(Guid? regionId)
    {
        var previousOvd = _ovdCombo.SelectedItem as OvdItem;
        _ovdCombo.Items.Clear();
        _ovdCombo.Items.Add(new OvdItem { Id = Guid.Empty, Name = "— Не выбрано —" });

        var filtered = regionId.HasValue && regionId.Value != Guid.Empty
            ? _ovds.Where(o => o.RegionId == regionId.Value)
            : _ovds;

        foreach (var o in filtered.OrderBy(x => x.Name))
            _ovdCombo.Items.Add(o);

        SelectOvd(previousOvd?.Id);
    }

    private void OnSave(object? sender, EventArgs e)
    {
        var region = _regionCombo.SelectedItem as RegionItem;
        var ovd = _ovdCombo.SelectedItem as OvdItem;

        SelectedRegionId = region?.Id == Guid.Empty ? null : region?.Id;
        SelectedOvdId = ovd?.Id == Guid.Empty ? null : ovd?.Id;
        SelectedRdpUsername = string.IsNullOrWhiteSpace(_rdpUsernameText.Text) ? null : _rdpUsernameText.Text.Trim();
        SelectedRdpPassword = string.IsNullOrWhiteSpace(_rdpPasswordText.Text) ? null : _rdpPasswordText.Text;
        Saved = true;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void OnCancel(object? sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }
}
