using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Parallox;

public partial class MainWindow : Window
{
    private readonly SettingsManager settings;
    private readonly ProfileStore profiles;
    private readonly MultiInstanceManager instances;
    private readonly LaunchService launcher;
    private readonly HandleHelper handles;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private Forms.NotifyIcon tray;
    private int second;
    private bool exiting;
    private bool showDownload;
    private Preferences Pref => settings.Options;
    private AccountItem[] Selected => Pref.Accounts.Where(a => AccountList.SelectedItems.Contains(a)).ToArray();
    private AccountItem One => Selected.Length == 1 ? Selected[0] : null;
    private static readonly Brush Mint = new SolidColorBrush(Color.FromRgb(158, 212, 190));
    private static readonly Brush RunningGreen = new SolidColorBrush(Color.FromRgb(74, 222, 128));
    private static readonly Brush IdleGray = new SolidColorBrush(Color.FromRgb(154, 154, 154));

    public MainWindow()
    {
        InitializeComponent();
        settings = new SettingsManager();
        if (Pref.WindowHeight >= MinHeight)
            Height = Math.Clamp(Pref.WindowHeight, MinHeight, Math.Max(MinHeight, SystemParameters.WorkArea.Height));
        profiles = new ProfileStore(settings);
        instances = new MultiInstanceManager(settings);
        instances.MonitorProvider = () =>
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            var area = hwnd != IntPtr.Zero ? FormsArea() : SmallWindowLayout.PrimaryWorkArea();
            return (area, SmallWindowLayout.WindowDpiScale(hwnd));
        };
        handles = new HandleHelper(settings);
        launcher = new LaunchService(settings, profiles, instances, handles);
        launcher.Status += text => { Status(text); UpdateButtons(); };
        launcher.MissingHandle += Missing;
        launcher.Finished += () => { UpdateButtons(); if (exiting) Close(); };
        instances.Restart += async request =>
        {
            await System.Threading.Tasks.Task.Delay(1500);
            if (!exiting && MultiInstanceManager.ShouldAutoRelaunch(Pref, request.Account) && Pref.Accounts.Contains(request.Account))
                await launcher.Enqueue([request]);
        };
        Topmost = Pref.AlwaysOnTop;
        SourceInitialized += (_, _) =>
        {
            DarkTitle(this);
            NativeWin32.DisableMaximizeBox(new WindowInteropHelper(this).Handle);
        };
        WireAccounts();
        WireTargets();
        Refresh();
        foreach (var a in Pref.Accounts.Where(a => Pref.LastSelected.Contains(a.Name))) AccountList.SelectedItems.Add(a);
        BtnOptions.Click += (_, _) => Options();
        BtnAll.Click += (_, _) =>
        {
            if (Selected.Length == Pref.Accounts.Count) AccountList.UnselectAll();
            else AccountList.SelectAll();
        };
        BtnSaveAcc.Click += (_, _) => SaveAccount();
        BtnNewLogin.Click += async (_, _) =>
        {
            if (!launcher.CanLaunch(1) || !Confirm("New account login",
                "This clears the active Roblox session. Save your current profile before continuing.")) return;
            await launcher.Enqueue([new Request(null, null, true)]);
        };
        BtnLaunchSelected.Click += (_, _) => LaunchSelected();
        BtnQuickOpen.Click += async (_, _) =>
        {
            if (!int.TryParse(TxtCount.Text, out int count) || count is < 1 or > 10)
            { Status("Enter a number from 1 to 10.", true); return; }
            await launcher.Enqueue(Enumerable.Repeat(new Request(null, null), count));
        };
        BtnKillAll.Click += (_, _) => CloseAll();
        ActivePanel.MouseLeftButtonUp += (_, _) => ArrangePlayers("Grid");
        ActivePanel.ToolTipOpening += (_, _) =>
        {
            var lines = MultiInstanceManager.Ids().Select(id =>
            {
                string name = instances.Active.TryGetValue(id, out var r) ? settings.DisplayName(r.Account) : $"PID {id}";
                return $"{name}   {Math.Max(0, RamHelper.GetPrivateWorkingSet(id)) / 1048576} MB";
            }).ToArray();
            ActivePanel.ToolTip = lines.Length == 0 ? "No active Roblox windows" : string.Join("\n", lines);
        };
        StatusText.MouseLeftButtonUp += (_, _) => { if (showDownload) Open(HandleHelper.DownloadUrl); };
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
            if (WindowState == WindowState.Minimized && Pref.MinimizeToTray) Hide();
        };
        Loaded += (_, _) =>
        {
            InitTray();
            if (!HandleHelper.Available) Missing();
            timer.Tick += (_, _) => Tick();
            timer.Start();
            Tick();
        };
    }

    private static void DarkTitle(Window window)
    {
        int dark = 1;
        NativeWin32.DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 20, ref dark, sizeof(int));
    }

    private void Status(string text, bool warning = false)
    {
        if (!warning && text == "Ready" && !HandleHelper.Available) { Missing(); return; }
        showDownload = false;
        StatusText.Cursor = Cursors.Arrow;
        StatusText.Text = text;
        StatusText.ToolTip = text;
        StatusText.Foreground = warning ? Brushes.BurlyWood : (text == "Ready" ? IdleGray : Mint);
    }

    private void Missing()
    {
        Status("Missing handle64.exe - click to download from Microsoft", true);
        StatusText.ToolTip = "Extract handle64.exe next to Parallox.exe. Click to open Microsoft Sysinternals.";
        StatusText.Cursor = Cursors.Hand;
        showDownload = true;
    }

    private void Tick()
    {
        if (exiting) return;
        try
        {
            int count = instances.Tick(++second);
            launcher.Tick();
            ActiveText.Text = $"{count} active";
            ActiveDot.Fill = count > 0 ? RunningGreen : Brushes.DimGray;
            BtnKillAll.Content = $"Close All ({count})";
            BtnKillAll.IsEnabled = count > 0;
            UpdateButtons();
        }
        catch (Exception ex) { settings.Log("Monitor: " + ex.GetType().Name); }
    }

    private void Refresh()
    {
        AccountList.ItemsSource = Pref.Accounts;
        settings.SyncAccountMasks();
        AccountList.Items.Refresh();
        AccountsCountRun.Text = " " + Pref.Accounts.Count;
        EmptyHint.Visibility = Pref.Accounts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool join = !string.IsNullOrWhiteSpace(TxtSvv.Text);
        var selected = Selected;
        int count = selected.Length;
        BtnAll.Content = Pref.Accounts.Count > 0 && count == Pref.Accounts.Count ? "None" : "All";
        BtnAll.IsEnabled = Pref.Accounts.Count > 0;
        BtnLaunchSelected.Content = launcher.Busy ? "Stop queue" : LaunchButtonLabel(join, selected);
        BtnLaunchSelected.ToolTip = launcher.Busy ? "Stop the current launch queue." : LaunchButtonToolTip(join, selected);
        BtnLaunchSelected.IsEnabled = launcher.Busy || join || count > 0;
        BtnLaunchSelected.Style = (Style)FindResource(launcher.Busy ? "StopBtn" : "AccentBtn");
        BtnQuickOpen.IsEnabled = BtnSaveAcc.IsEnabled = BtnNewLogin.IsEnabled = !launcher.Busy;
        TxtCount.IsEnabled = !launcher.Busy;
        SvvHint.Visibility = join ? Visibility.Collapsed : Visibility.Visible;
        BtnClearSvv.Visibility = BtnSaveServer.Visibility = join ? Visibility.Visible : Visibility.Collapsed;
        string currentInput = TxtSvv.Text.Trim();
        BtnSaveServer.Tag = currentInput.Length > 0 && settings.Servers.Values.Any(url =>
            string.Equals(currentInput, url?.Trim(), StringComparison.OrdinalIgnoreCase)) ? "Saved" : null;
    }

    internal static string LaunchButtonLabel(bool join, AccountItem[] selected)
    {
        int running = selected.Count(a => a.IsRunning);
        int pending = selected.Length - running;
        if (selected.Length == 0) return join ? "Join" : "Select Accounts";
        if (running == 1 && pending == 0) return "Focus window";
        if (pending == 0) return "Already running";
        string action = join ? "Join" : "Launch";
        return running > 0
            ? $"{action} ({pending} new)"
            : $"{action} ({selected.Length} {(selected.Length == 1 ? "Account" : "Accounts")})";
    }

    internal static string LaunchButtonToolTip(bool join, AccountItem[] selected)
    {
        int running = selected.Count(a => a.IsRunning);
        int pending = selected.Length - running;
        if (selected.Length == 1 && running == 1)
            return "Focus this account's running window. The server target is not applied to an active window.";
        if (selected.Length > 1 && pending == 0)
            return "All selected accounts are already running; no new windows will launch.";
        if (running > 0)
            return $"{(join ? "Join" : "Launch")} the {pending} selected account{(pending == 1 ? "" : "s")} that are not running. Already-running accounts are skipped.";
        if (join) return selected.Length == 0
            ? "Join the target in a new Roblox window, or select accounts to use their saved profiles."
            : "Join the target with the selected accounts.";
        return selected.Length == 0
            ? "Select accounts to launch."
            : "Launch the selected accounts with their saved profiles.";
    }

    private bool TryTarget(out string target)
    {
        try { target = LaunchService.Target(TxtSvv.Text); return true; }
        catch (FormatException ex) { target = null; Status(ex.Message, true); return false; }
    }

    private async void LaunchSelected()
    {
        if (launcher.Busy) { launcher.Stop(); return; }
        if (!TryTarget(out var target)) return;
        var selected = Selected;
        if (selected.Length == 0 && target == null) return;
        if (selected.Length == 1 && selected[0].IsRunning) { FocusPlayer(selected[0]); return; }
        if (selected.Length > 0 && selected.All(a => a.IsRunning)) { Status("Selected accounts are already running."); return; }
        Save();
        await launcher.Enqueue(selected.Length == 0 ? [new Request(null, target)] :
            selected.Where(a => !a.IsRunning).Select(a => new Request(a, target)));
    }

    private void Save()
    {
        if (WindowState == WindowState.Normal && ActualHeight >= MinHeight)
            Pref.WindowHeight = Math.Round(ActualHeight);
        Pref.LastSelected = Selected.Select(a => a.Name).ToArray();
        Guard(settings.Save);
    }

    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            settings.Log("Operation failed: " + ex.GetType().Name);
            Status("Operation failed: " + ex.GetType().Name, true);
        }
    }

    private void Open(string path) => Guard(() => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }));

    private void InitTray()
    {
        tray = new Forms.NotifyIcon
        {
            Text = "Parallox", Visible = Pref.MinimizeToTray,
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath),
            ContextMenuStrip = new Forms.ContextMenuStrip()
        };
        tray.DoubleClick += (_, _) => RestoreWindow();
        tray.ContextMenuStrip.Items.Add("Show Parallox", null, (_, _) => RestoreWindow());
        tray.ContextMenuStrip.Items.Add("Arrange windows (Grid)", null, (_, _) => ArrangePlayers("Grid"));
        tray.ContextMenuStrip.Items.Add("Minimize alts (keep Main)", null, (_, _) => ArrangePlayers("MinimizeAlts"));
        tray.ContextMenuStrip.Items.Add("Minimize all players", null, (_, _) => ArrangePlayers("Minimize"));
        tray.ContextMenuStrip.Items.Add("Close all players", null, (_, _) => CloseAll());
        tray.ContextMenuStrip.Items.Add("Exit", null, (_, _) => Close());
    }

    internal void RestoreWindow()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        exiting = true;
        timer.Stop();
        if (launcher.Busy)
        {
            e.Cancel = true;
            launcher.Stop();
            return;
        }
        Save();
        launcher.RestoreDefaults();
        tray?.Dispose();
        instances.Dispose();
        base.OnClosing(e);
    }
}
