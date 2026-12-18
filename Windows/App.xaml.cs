using Forms = System.Windows.Forms;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace ChatGPTUsage.Windows;

public partial class App : System.Windows.Application
{
    private Forms.NotifyIcon? notifyIcon;
    private MainWindow? mainWindow;
    private UsageWidget? usageWidget;
    private DispatcherTimer? refreshTimer;
    private volatile bool resumed;
    private DispatcherTimer? updateCheckTimer;
    private Mutex? instanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        instanceMutex = new Mutex(initiallyOwned: true, name: @"Local\ChatGPTUsage.Windows", createdNew: out var isFirstInstance);
        if (!isFirstInstance)
        {
            instanceMutex.Dispose();
            instanceMutex = null;
            Shutdown();
            return;
        }

        base.OnStartup(e);

        var usage = new UsageViewModel();
        mainWindow = new MainWindow(usage);
        mainWindow.Show();
        mainWindow.Hide();
        usageWidget = new UsageWidget(usage, mainWindow.ShowNearBottomRight);
        usageWidget.ShowNearClock();

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Show usage", null, (_, _) => Dispatcher.Invoke(() => mainWindow.ShowFromNotificationArea()));
        menu.Items.Add("Refresh", null, async (_, _) => await Dispatcher.InvokeAsync(async () => await Task.WhenAll(usage.RefreshAsync(), usage.RefreshClaudeNowAsync())));
        menu.Items.Add("Reset widget position", null, (_, _) => Dispatcher.Invoke(usageWidget.ResetPosition));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => Dispatcher.Invoke(ExitApplication));

        notifyIcon = new Forms.NotifyIcon
        {
            Icon = TrayIcon.Create(),
            Text = usage.TrayText,
            Visible = true,
            ContextMenuStrip = menu
        };
        notifyIcon.MouseClick += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Left)
            {
                Dispatcher.Invoke(() => mainWindow.ShowFromNotificationArea());
            }
        };
        notifyIcon.BalloonTipClicked += (_, _) => Dispatcher.Invoke(() => mainWindow.ShowSettings());
        usage.CodexUpdateAvailable += version =>
        {
            if (AppSettings.LastNotifiedCodexVersion == version) return;
            notifyIcon.ShowBalloonTip(5000, "Codex CLI update available",
                $"Version {version} is available. Open LLM Usage for update options.", Forms.ToolTipIcon.Info);
            try { AppSettings.LastNotifiedCodexVersion = version; }
            catch { /* The popup still offers the update. */ }
        };

        usage.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(UsageViewModel.TrayText) && notifyIcon is not null)
            {
                notifyIcon.Text = usage.TrayText;
            }
        };

        Microsoft.Win32.SystemEvents.PowerModeChanged += PowerModeChanged;
        var lastTick = DateTimeOffset.UtcNow;
        refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        refreshTimer.Tick += (_, _) =>
        {
            // Modern Standby can pause the dispatcher without a power broadcast.
            var now = DateTimeOffset.UtcNow;
            if (resumed || now - lastTick > TimeSpan.FromSeconds(20) || now < lastTick)
            {
                resumed = false;
                usage.RequestWakeRefresh();
            }
            lastTick = now;
            _ = usage.RefreshDueAsync();
        };
        refreshTimer.Start();

        updateCheckTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromHours(12)
        };
        updateCheckTimer.Tick += (_, _) => _ = CheckForUpdatesAsync(usage);
        updateCheckTimer.Start();

        _ = usage.RefreshAsync();
        _ = usage.RefreshClaudeNowAsync();
        _ = CheckForUpdatesAsync(usage);
    }

    private void PowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.Resume) resumed = true;
    }

    private async Task CheckForUpdatesAsync(UsageViewModel usage)
    {
        await usage.CheckCodexUpdatesAsync();
        await usage.CheckForUpdatesAsync();
        if (await usage.TryAutoUpdateAppAsync()) ExitApplication();
    }

    public void ExitApplication()
    {
        mainWindow?.AllowClose();
        usageWidget?.Close();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        refreshTimer?.Stop();
        Microsoft.Win32.SystemEvents.PowerModeChanged -= PowerModeChanged;
        updateCheckTimer?.Stop();
        notifyIcon?.Dispose();
        instanceMutex?.ReleaseMutex();
        instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
