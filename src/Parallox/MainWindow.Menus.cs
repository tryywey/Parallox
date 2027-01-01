using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Parallox;

public partial class MainWindow
{
    private static string GraphicsLabel(int level) => level == 0 ? "Auto" : level.ToString();

    private MenuItem Add(ItemsControl parent, string label, Action action = null, bool? check = null)
    {
        var item = new MenuItem { Header = label, IsCheckable = check.HasValue, IsChecked = check == true };
        if (action != null) item.Click += (_, _) => Guard(action);
        parent.Items.Add(item);
        return item;
    }

    private ContextMenu Popup(Button target)
    {
        var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Bottom };
        menu.Resources.MergedDictionaries.Add(Resources);
        return menu;
    }

    private void WireTargets()
    {
        TxtSvv.TextChanged += (_, _) => UpdateButtons();
        TxtSvv.KeyDown += (_, e) => { if (e.Key == Key.Enter && !launcher.Busy) LaunchSelected(); };
        TxtCount.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && !launcher.Busy) BtnQuickOpen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        DataObject.AddPastingHandler(TxtSvv, (_, e) =>
        {
            if (e.DataObject.GetData(DataFormats.UnicodeText) is not string text) return;
            var m = Regex.Match(text, @"(?:https?://(?:[\w-]+\.)*roblox\.com/|roblox://)[^\s<>""']+|\b\d{5,}\s*[:/]\s*[\w-]{8,}", RegexOptions.IgnoreCase);
            if (!m.Success) return;
            e.CancelCommand();
            TxtSvv.Text = m.Value.TrimEnd('.', ',', ')', '!', ';');
        });
        BtnClearSvv.Click += (_, _) => TxtSvv.Clear();
        BtnSaveServer.Click += (_, _) =>
        {
            if (!TryTarget(out var target) || target == null) return;
            var name = Prompt("Save link", "Give this game or server a name.", "");
            if (string.IsNullOrWhiteSpace(name)) return;
            if (settings.Servers.ContainsKey(name) && !Confirm("Replace link", "Replace the saved destination?")) return;
            settings.Servers[name] = TxtSvv.Text.Trim();
            Guard(settings.SaveServers);
            UpdateButtons();
        };
        BtnSavedServers.Click += (_, _) =>
        {
            var menu = Popup(BtnSavedServers);
            if (settings.Servers.Count == 0) Add(menu, "No saved servers").IsEnabled = false;
            else
            {
                string currentInput = TxtSvv.Text.Trim();
                foreach (var (name, url) in settings.Servers)
                {
                    var item = Add(menu, name, () => TxtSvv.Text = url,
                        currentInput.Length > 0 && string.Equals(currentInput, url?.Trim(), StringComparison.OrdinalIgnoreCase));
                    item.ToolTip = url;
                }
                menu.Items.Add(new Separator());
                var copy = Add(menu, "Copy saved link");
                foreach (var (name, url) in settings.Servers)
                    Add(copy, name, () => { Clipboard.SetText(url); Status($"Copied link for {name}."); });
                var remove = Add(menu, "Remove saved");
                foreach (var name in settings.Servers.Keys)
                    Add(remove, name, () =>
                    {
                        settings.Servers.Remove(name);
                        settings.SaveServers();
                        UpdateButtons();
                    });
            }
            menu.IsOpen = true;
        };
    }

    private void Options()
    {
        var menu = Popup(BtnOptions);
        var layout = Add(menu, "Arrange windows");
        Add(layout, "Grid", () => ArrangePlayers("Grid"));
        Add(layout, "Main + alts (70/30)", () => ArrangePlayers("Main"));
        Add(layout, "Side by side", () => ArrangePlayers("Side"));
        Add(layout, "Minimize alts (keep Main)", () => ArrangePlayers("MinimizeAlts"));
        Add(layout, "Minimize all", () => ArrangePlayers("Minimize"));
        layout.Items.Add(new Separator());
        Add(layout, "Save current layout", SaveCurrentLayout);
        Add(layout, "Restore saved layout", RestoreSavedLayout).IsEnabled = Pref.SavedLayout.Count > 0;
        var smallSize = Add(menu, $"Small window size ({(Pref.TinySmallWindow ? "Tiny" : "Compact")})");
        Add(smallSize, "Compact (400×300)", () => { Pref.TinySmallWindow = false; instances.ReapplySmallWindows(); Save(); }, !Pref.TinySmallWindow);
        Add(smallSize, "Tiny (280×210)", () => { Pref.TinySmallWindow = true; instances.ReapplySmallWindows(); Save(); }, Pref.TinySmallWindow);
        Add(menu, "Always on top", () => { Topmost = Pref.AlwaysOnTop = !Pref.AlwaysOnTop; Save(); }, Pref.AlwaysOnTop);
        Add(menu, "Minimize to tray", () => { tray.Visible = Pref.MinimizeToTray = !Pref.MinimizeToTray; Save(); }, Pref.MinimizeToTray);
        Add(menu, "Hide usernames", () =>
        {
            Pref.HideUsernames = !Pref.HideUsernames;
            RefreshPreservingSelection();
            Tick();
            Save();
        }, Pref.HideUsernames);
        Add(menu, "Lower CPU priority for extra tabs", () =>
        {
            Pref.LowerCpuExtra = !Pref.LowerCpuExtra;
            instances.Priorities(MultiInstanceManager.Ids());
            Save();
        }, Pref.LowerCpuExtra);
        string relaunchState = !Pref.AutoRelaunch ? "Off" : (Pref.AutoRelaunchSkipMain ? "Alts only" : "All");
        var relaunch = Add(menu, $"Auto-relaunch ({relaunchState})");
        Add(relaunch, "Off", () => { Pref.AutoRelaunch = false; Save(); }, !Pref.AutoRelaunch);
        Add(relaunch, "All accounts", () => { Pref.AutoRelaunch = true; Pref.AutoRelaunchSkipMain = false; Save(); }, Pref.AutoRelaunch && !Pref.AutoRelaunchSkipMain);
        Add(relaunch, "Alts only (skip Main)", () => { Pref.AutoRelaunch = true; Pref.AutoRelaunchSkipMain = true; Save(); }, Pref.AutoRelaunch && Pref.AutoRelaunchSkipMain);
        menu.Items.Add(new Separator());
        Add(menu, $"Launch delay ({Pref.DelaySeconds}s)...", () =>
        {
            var s = Prompt("Launch delay", "Enter a delay in seconds (1-30).", Pref.DelaySeconds.ToString());
            if (s == null) return;
            if (int.TryParse(s, out int n) && n is >= 1 and <= 30) { Pref.DelaySeconds = n; Save(); }
            else Status("Enter a number from 1 to 30.", true);
        });
        var fps = Add(menu, $"Default FPS ({Pref.DefaultFps})");
        foreach (int value in new[] { 30, 60, 90, 120, 144, 165, 240 })
            Add(fps, value + " FPS", () => { Pref.DefaultFps = value; Save(); }, Pref.DefaultFps == value);
        Add(fps, "Custom...", () =>
        {
            var s = Prompt("Default FPS", "Enter the default cap (30-240).", Pref.DefaultFps.ToString());
            if (s == null) return;
            if (int.TryParse(s, out int n) && n is >= 30 and <= 240) { Pref.DefaultFps = n; Save(); }
            else Status("Enter a number from 30 to 240.", true);
        });
        var gfx = Add(menu, $"Default Graphics ({GraphicsLabel(Pref.DefaultGraphics)})");
        foreach (int level in Enumerable.Range(0, 11))
            Add(gfx, GraphicsLabel(level), () => { Pref.DefaultGraphics = level; Save(); }, level == Pref.DefaultGraphics);
        menu.Items.Add(new Separator());
        var tools = Add(menu, "Tools");
        Add(tools, "Unlock multi-instance handles", ManualUnlock).IsEnabled = !launcher.Busy;
        Add(tools, "Download Handle from Microsoft", () => Open(HandleHelper.DownloadUrl));
        Add(tools, "Clear Roblox logs...", ClearLogs);
        Add(tools, "Create desktop shortcut", Shortcut);
        Add(tools, "Open app folder", () => Open(AppContext.BaseDirectory));
        Add(tools, "Open data folder", () => Open(settings.Root));
        Add(menu, "About Parallox", About);
        menu.IsOpen = true;
    }

    private async void ManualUnlock()
    {
        if (!HandleHelper.Available) { Missing(); Open(HandleHelper.DownloadUrl); return; }
        try { Status($"Unlocked {await handles.Unlock("Manual", CancellationToken.None)} handle(s)."); }
        catch (Exception ex) { Status("Unlock failed: " + ex.GetType().Name, true); }
    }

    private void ClearLogs()
    {
        var folder = Path.Combine(SettingsManager.Roblox, "logs");
        if (!Directory.Exists(folder)) { Status("No Roblox logs found."); return; }
        if (!Confirm("Clear Roblox logs", "Delete Roblox .log files in the local logs folder?")) return;
        int removed = 0;
        foreach (string file in Directory.EnumerateFiles(folder, "*.log"))
        {
            try { File.Delete(file); removed++; }
            catch (IOException) { }
        }
        Status($"Removed {removed} log file(s).");
    }

    private void Shortcut()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Parallox.lnk");
        dynamic link = shell.CreateShortcut(path);
        link.TargetPath = Environment.ProcessPath;
        link.WorkingDirectory = AppContext.BaseDirectory;
        link.Save();
        Status("Desktop shortcut created.");
    }

    private void About()
    {
        var assembly = typeof(MainWindow).Assembly;
        var url = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(x => x.Key == "ProjectUrl").Value;
        string author = assembly.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company ?? "tryywey";
        string version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        Dialog("About Parallox", $"Parallox  {version}\nBy {author}\n\nPersonal Use Only\nFree for private, non-commercial use. No redistribution, resale or paid services without written permission.", null, "Close", url);
    }

    private bool Confirm(string title, string body) => Dialog(title, body, null, "Continue") != null;
    private string Prompt(string title, string body, string initial) => Dialog(title, body, initial, "Save");

    private string Dialog(string title, string body, string initial, string accept, string url = null)
    {
        var panel = new StackPanel { Margin = new Thickness(22) };
        var dialog = new Window
        {
            Title = title, Owner = this, Width = 390, Content = panel, Icon = Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            Background = Background, FontFamily = FontFamily, ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.Height
        };
        dialog.SourceInitialized += (_, _) => DarkTitle(dialog);
        panel.Children.Add(new TextBlock { Text = title, FontSize = 18, Foreground = Mint });
        panel.Children.Add(new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 14), Foreground = Brushes.Gainsboro });
        var input = new TextBox { Text = initial ?? "", MaxLength = ProfileStore.MaxProfileNameLength, Style = (Style)FindResource("WinTextBox") };
        if (initial != null)
        {
            panel.Children.Add(input);
            dialog.Loaded += (_, _) => { input.Focus(); Keyboard.Focus(input); input.SelectAll(); };
        }
        if (url != null)
        {
            var link = new Button { Content = "GitHub repository", ToolTip = url, Foreground = Mint,
                Style = (Style)FindResource("GhostBtn"), HorizontalAlignment = HorizontalAlignment.Left };
            link.Click += (_, _) => Open(url);
            panel.Children.Add(link);
        }
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        if (url == null) actions.Children.Add(new Button { Content = "Cancel", Style = (Style)FindResource("WinBtn"), Width = 90, IsCancel = true });
        var ok = new Button { Content = accept, Style = (Style)FindResource("AccentBtn"), Width = 94, IsDefault = true, Margin = new Thickness(8, 0, 0, 0) };
        ok.Click += (_, _) => dialog.DialogResult = true;
        actions.Children.Add(ok);
        panel.Children.Add(actions);
        return dialog.ShowDialog() == true ? input.Text.Trim() : null;
    }
}
