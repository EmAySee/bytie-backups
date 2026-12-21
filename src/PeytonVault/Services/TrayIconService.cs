using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using PeytonVault.Core.Configuration;
using PeytonVault.Core.Health;
using PeytonVault.Theming;
using PeytonVault.ViewModels;

namespace PeytonVault.Services;

/// <summary>
/// Manages the Windows system tray icon, health-state icon rendering, and dark context menu.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly MainViewModel _viewModel;
    private readonly Action _openWindowAction;
    private readonly Action _exitAction;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _backUpNowItem;
    private readonly ToolStripMenuItem _ejectItem;
    private readonly ToolStripMenuItem _snoozeItem;
    private readonly DarkColorTable _colorTable;
    private readonly DarkMenuRenderer _menuRenderer;

    private Icon? _currentIcon;
    private VaultHealthState? _lastRenderedHealth;
    private VaultThemeId? _lastRenderedTheme;
    private bool _disposed;

    public TrayIconService(
        MainViewModel viewModel,
        Action openWindowAction,
        Action exitAction)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _openWindowAction = openWindowAction ?? throw new ArgumentNullException(nameof(openWindowAction));
        _exitAction = exitAction ?? throw new ArgumentNullException(nameof(exitAction));

        _colorTable = new DarkColorTable(viewModel.SelectedTheme);
        _menuRenderer = new DarkMenuRenderer(_colorTable);

        _contextMenu = new ContextMenuStrip
        {
            Renderer = _menuRenderer,
            ShowImageMargin = false
        };

        var openItem = new ToolStripMenuItem("Open Vault", null, (_, _) => _openWindowAction())
        {
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        _backUpNowItem = new ToolStripMenuItem("Back Up Now", null, (_, _) =>
        {
            if (_viewModel.BackUpNowCommand.CanExecute(null))
            {
                _viewModel.BackUpNowCommand.Execute(null);
            }
        });
        _ejectItem = new ToolStripMenuItem("Safely Eject Destination", null, (_, _) =>
        {
            if (_viewModel.EjectDestinationCommand.CanExecute(null))
            {
                _viewModel.EjectDestinationCommand.Execute(null);
            }
        });
        _snoozeItem = new ToolStripMenuItem("Snooze 24 Hours", null, (_, _) =>
        {
            if (_viewModel.Snooze24HoursCommand.CanExecute(null))
            {
                _viewModel.Snooze24HoursCommand.Execute(null);
            }
        });
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => _exitAction());

        _contextMenu.Items.Add(openItem);
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(_backUpNowItem);
        _contextMenu.Items.Add(_ejectItem);
        _contextMenu.Items.Add(_snoozeItem);
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            ContextMenuStrip = _contextMenu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => _openWindowAction();
        _notifyIcon.MouseClick += (_, args) =>
        {
            if (args.Button == MouseButtons.Left)
            {
                _openWindowAction();
            }
        };

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.StatusNotificationRequested += OnStatusNotificationRequested;

        SyncWithViewModel();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.HealthState)
            or nameof(MainViewModel.HealthBadgeText)
            or nameof(MainViewModel.LastBackupDisplay)
            or nameof(MainViewModel.IsSyncing)
            or nameof(MainViewModel.IsSourceConnected)
            or nameof(MainViewModel.IsDestinationConnected)
            or nameof(MainViewModel.SelectedTheme))
        {
            SyncWithViewModel();
        }
    }

    private void OnStatusNotificationRequested(object? sender, string message)
    {
        if (_disposed)
        {
            return;
        }

        _notifyIcon.BalloonTipTitle = "PeytonVault";
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.BalloonTipIcon = _viewModel.HealthState == VaultHealthState.Disconnected
            ? ToolTipIcon.Warning
            : ToolTipIcon.Info;
        _notifyIcon.ShowBalloonTip(3000);
    }

    private void SyncWithViewModel()
    {
        if (_disposed)
        {
            return;
        }

        var theme = _viewModel.SelectedTheme;
        _colorTable.UpdateTheme(theme);

        if (_lastRenderedHealth != _viewModel.HealthState || _lastRenderedTheme != theme.Id)
        {
            _lastRenderedHealth = _viewModel.HealthState;
            _lastRenderedTheme = theme.Id;
            var newIcon = CreateHealthIcon(_viewModel.HealthState, theme);
            var oldIcon = _currentIcon;
            _currentIcon = newIcon;
            _notifyIcon.Icon = newIcon;
            oldIcon?.Dispose();
        }

        var tooltip = $"PeytonVault — {_viewModel.HealthBadgeText} (Last: {_viewModel.LastBackupDisplay})";
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;

        _backUpNowItem.Enabled = _viewModel.BackUpNowCommand.CanExecute(null);
        _ejectItem.Enabled = _viewModel.EjectDestinationCommand.CanExecute(null);
        _snoozeItem.Enabled = _viewModel.Snooze24HoursCommand.CanExecute(null);
    }

    private static Icon CreateHealthIcon(VaultHealthState state, VaultTheme theme)
    {
        var accentColor = state switch
        {
            VaultHealthState.Healthy => Color.FromArgb(16, 185, 129),
            VaultHealthState.DueSoon => Color.FromArgb(245, 158, 11),
            VaultHealthState.Overdue => Color.FromArgb(239, 68, 68),
            VaultHealthState.Syncing => Color.FromArgb(56, 189, 248),
            VaultHealthState.Disconnected => Color.FromArgb(100, 116, 139),
            _ => Color.FromArgb(16, 185, 129)
        };

        var shieldBg = Color.FromArgb(theme.BgCard.R, theme.BgCard.G, theme.BgCard.B);

        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            // Outer Vault-Gear ring
            using var bgBrush = new SolidBrush(shieldBg);
            using var borderPen = new Pen(accentColor, 2.4f);
            g.FillEllipse(bgBrush, 3, 3, 26, 26);
            g.DrawEllipse(borderPen, 3, 3, 26, 26);

            // Mini floppy-eared dog silhouette inside the gear
            using var accentBrush = new SolidBrush(accentColor);
            g.FillPolygon(accentBrush, [new PointF(9, 12), new PointF(6, 19), new PointF(10, 20), new PointF(12, 14)]);
            g.FillPolygon(accentBrush, [new PointF(23, 12), new PointF(26, 19), new PointF(22, 20), new PointF(20, 14)]);
            g.FillEllipse(accentBrush, 10, 9.5f, 12, 11);

            using var eyeBrush = new SolidBrush(shieldBg);
            g.FillEllipse(eyeBrush, 12.5f, 12.5f, 2.4f, 2.4f);
            g.FillEllipse(eyeBrush, 17.1f, 12.5f, 2.4f, 2.4f);
            g.FillPolygon(eyeBrush, [new PointF(14.3f, 16f), new PointF(17.7f, 16f), new PointF(16f, 18.2f)]);
        }

        var hIcon = bitmap.GetHicon();
        try
        {
            using var tempIcon = Icon.FromHandle(hIcon);
            return (Icon)tempIcon.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.StatusNotificationRequested -= OnStatusNotificationRequested;

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();
        _currentIcon?.Dispose();
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly DarkColorTable _colors;

        public DarkMenuRenderer(DarkColorTable colors) : base(colors)
        {
            _colors = colors;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? _colors.TextEnabled : _colors.TextDisabled;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(_colors.MenuBorder);
            var y = e.Item.ContentRectangle.Height / 2;
            e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        }
    }

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        private Color _bg;
        private Color _border;
        private Color _hover;

        public DarkColorTable(VaultTheme initialTheme)
        {
            UpdateTheme(initialTheme);
        }

        public Color TextEnabled { get; private set; }
        public Color TextDisabled { get; private set; }

        public void UpdateTheme(VaultTheme theme)
        {
            _bg = ToDrawingColor(theme.BgCard);
            _border = ToDrawingColor(theme.BorderSubtle);
            _hover = ToDrawingColor(theme.BgElevated);
            TextEnabled = ToDrawingColor(theme.TextPrimary);
            TextDisabled = ToDrawingColor(theme.TextMuted);
        }

        public override Color ToolStripDropDownBackground => _bg;
        public override Color MenuBorder => _border;
        public override Color MenuItemBorder => _hover;
        public override Color MenuItemSelected => _hover;
        public override Color MenuItemSelectedGradientBegin => _hover;
        public override Color MenuItemSelectedGradientEnd => _hover;
        public override Color ImageMarginGradientBegin => _bg;
        public override Color ImageMarginGradientMiddle => _bg;
        public override Color ImageMarginGradientEnd => _bg;

        private static Color ToDrawingColor(System.Windows.Media.Color c) => Color.FromArgb(c.R, c.G, c.B);
    }
}
