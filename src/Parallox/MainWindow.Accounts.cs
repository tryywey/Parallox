using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Parallox;

public partial class MainWindow
{
    private void WireAccounts()
    {
        AccountList.SelectionChanged += (_, _) => UpdateButtons();
        AccountList.PreviewMouseRightButtonDown += (_, e) =>
        {
            var row = ItemsControl.ContainerFromElement(AccountList, e.OriginalSource as DependencyObject) as ListBoxItem;
            if (row is { IsSelected: false }) AccountList.SelectedItem = row.DataContext;
        };
        AccountList.AddHandler(Button.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            var button = e.OriginalSource as Button ?? e.Source as Button;
            if (button is { Name: "BtnDeleteItem", DataContext: AccountItem a }) Remove(a);
        }));
        AccountList.MouseDoubleClick += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(AccountList, e.OriginalSource as DependencyObject) is not ListBoxItem) return;
            if (One?.IsRunning == true) FocusPlayer(One);
            else if (!launcher.Busy) LaunchSelected();
        };
        AccountContextMenu.Opened += (_, _) =>
        {
            var selected = Selected;
            bool any = selected.Length > 0;
            bool running = selected.Any(a => a.IsRunning);
            foreach (var m in new[] { CtxFocus, CtxRelaunch, CtxClose })
                m.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            CtxFocus.IsEnabled = selected.Count(a => a.IsRunning) == 1;
            CtxLaunch.IsEnabled = !launcher.Busy && selected.Any(a => !a.IsRunning);
            CtxRelaunch.IsEnabled = !launcher.Busy;
            CtxSetMain.IsEnabled = CtxNote.IsEnabled = CtxRename.IsEnabled = selected.Length == 1;
            CtxDelete.IsEnabled = selected.Length == 1 && !running && !launcher.Busy;
            CtxSetMain.Header = One?.IsMain == true ? "Unset Main" : "Set as Main";
            CtxMute.IsEnabled = CtxSmallWindow.IsEnabled = CtxFps.IsEnabled = CtxGraphics.IsEnabled = any;
            CtxMute.IsChecked = any && selected.All(a => a.IsMuted);
            CtxSmallWindow.IsChecked = any && selected.All(a => a.IsSmallWindow);
            foreach (var menu in new[] { CtxFps, CtxGraphics })
            {
                bool fps = menu == CtxFps;
                var values = selected.Select(a => fps ? a.FpsLimit : a.GraphicsLevel).Distinct().ToArray();
                int level = values.Length == 1 ? values[0] : -2;
                menu.Header = fps ? (level > 0 ? $"FPS limit ({level})" : "FPS limit") :
                    (level >= 0 ? $"Graphics ({GraphicsLabel(level)})" : "Graphics");
                foreach (var item in menu.Items.OfType<MenuItem>())
                    if (item.IsCheckable) item.IsChecked = int.TryParse(item.Tag?.ToString(), out int n) && n == level;
            }
        };
        AccountContextMenu.Closed += (_, _) =>
        {
            AccountContextMenu.PlacementTarget = null;
            AccountContextMenu.Placement = PlacementMode.MousePoint;
        };
        foreach (var menu in new[] { CtxFps, CtxGraphics })
        foreach (var item in menu.Items.OfType<MenuItem>())
            item.Click += (_, _) =>
            {
                var rows = Selected;
                if (!int.TryParse(item.Tag?.ToString(), out int value))
                {
                    var input = Prompt("Custom FPS", "Enter 5 to 240, or leave blank for Default.", One?.FpsLimit > 0 ? One.FpsLimit.ToString() : "");
                    if (input == null) return;
                    if (input == "") value = 0;
                    else if (!int.TryParse(input, out value) || value is < 5 or > 240) { Status("Enter 5 to 240.", true); return; }
                }
                foreach (var row in rows)
                    if (menu == CtxFps) row.FpsLimit = value;
                    else row.GraphicsLevel = value;
                Status("Settings apply on the next launch.");
                Save();
            };
        CtxLaunch.Click += (_, _) => LaunchSelected();
        CtxFocus.Click += (_, _) => FocusPlayer(Selected.FirstOrDefault(a => a.IsRunning));
        CtxClose.Click += (_, _) => Guard(() => CloseSelected(false));
        CtxRelaunch.Click += async (_, _) =>
        {
            if (!launcher.CanLaunch(Selected.Length)) return;
            try
            {
                var batch = CloseSelected(true);
                await Task.Delay(1600);
                if (!exiting) await launcher.Enqueue(batch.Where(r => Pref.Accounts.Contains(r.Account)));
            }
            catch (Exception ex) { Status("Relaunch failed: " + ex.GetType().Name, true); }
        };
        CtxMute.Click += (_, _) =>
        {
            foreach (var item in Selected) item.IsMuted = CtxMute.IsChecked;
            instances.RefreshMute();
            Tick();
            Save();
        };
        CtxSmallWindow.Click += (_, _) =>
        {
            instances.SetSmallWindow(Selected, CtxSmallWindow.IsChecked);
            Tick();
            Save();
        };
        CtxSetMain.Click += (_, _) =>
        {
            var target = One;
            bool enable = !target.IsMain;
            foreach (var a in Pref.Accounts) a.IsMain = enable && a == target;
            Save();
        };
        CtxNote.Click += (_, _) =>
        {
            var item = One;
            var note = Prompt("Account note", "Leave blank to remove the note.", item.Note);
            if (note != null) { item.Note = note; Save(); }
        };
        CtxRename.Click += (_, _) =>
        {
            var item = One;
            var name = Prompt("Rename account", "Choose a unique profile name.", item.Name);
            if (string.IsNullOrWhiteSpace(name)) return;
            if (Pref.Accounts.Any(a => a != item && name.Equals(a.Name, StringComparison.OrdinalIgnoreCase)))
            { Status("That name is already in use.", true); return; }
            item.Name = name;
            Save();
        };
        CtxDelete.Click += (_, _) => Remove(One);
    }

    private void SaveAccount()
    {
        string suggested = ProfileStore.SuggestProfileName(
            profiles.TryGetActiveRobloxUsername(), Pref.Accounts.Select(a => a.Name), Pref.Accounts.Count + 1);
        var name = Prompt("Save current account",
            "Save a private snapshot of the current Roblox login on this Windows account. Choose a profile name.",
            suggested);
        if (string.IsNullOrWhiteSpace(name)) return;
        var item = Pref.Accounts.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (item != null && !Confirm("Replace profile", "Replace this saved sign-in?")) return;
        Guard(() =>
        {
            item ??= new AccountItem { Name = name };
            profiles.Save(item);
            if (!Pref.Accounts.Contains(item)) Pref.Accounts.Add(item);
            Refresh();
            Status("Profile saved.");
            Save();
        });
    }

    private void Remove(AccountItem a)
    {
        if (a == null) return;
        if (launcher.Busy || a.IsRunning) { Status("Stop the queue and close this account first.", true); return; }
        if (!Confirm("Remove profile", $"Delete the local profile for {a.Name}?")) return;
        Guard(() =>
        {
            profiles.Remove(a);
            Pref.Accounts.Remove(a);
            Refresh();
            Save();
        });
    }

    private Request[] CloseSelected(bool relaunch)
    {
        var selected = Selected;
        var list = instances.Active.Where(x => selected.Contains(x.Value.Account)).ToArray();
        foreach (var entry in list) instances.Close(entry.Key);
        Status(relaunch ? "Relaunching..." : "Selected windows closed.");
        return list.Select(x => x.Value).ToArray();
    }

    private void CloseAll()
    {
        if (!Confirm("Close all", "Stop the queue and close every Roblox player, including unmanaged windows?")) return;
        launcher.Stop();
        foreach (int id in MultiInstanceManager.Ids()) Guard(() => instances.Close(id));
    }

    private void FocusPlayer(AccountItem a)
    {
        if (a == null) return;
        int id = instances.Active.FirstOrDefault(x => x.Value.Account == a).Key;
        if (id == 0) return;
        using var player = MultiInstanceManager.Player(id);
        if (player == null) return;
        IntPtr hwnd = player.MainWindowHandle;
        if (hwnd == IntPtr.Zero) return;
        if (NativeWin32.IsIconic(hwnd)) NativeWin32.ShowWindow(hwnd, 9);
        NativeWin32.SetForegroundWindow(hwnd);
    }

    private void ArrangePlayers(string mode)
    {
        var area = FormsArea();
        var allIds = MultiInstanceManager.Ids();
        bool IsMain(int id) => instances.Active.TryGetValue(id, out var r) && r.Account.IsMain;
        bool IsSmall(int id) => instances.Active.TryGetValue(id, out var r) && r.Account.IsSmallWindow;
        var ids = mode == "Minimize"
            ? allIds.OrderByDescending(IsMain).ToArray()
            : SmallWindowLayout.LayoutTargets(allIds, IsSmall, IsMain);
        for (int i = 0; i < ids.Length; i++)
        {
            using var player = MultiInstanceManager.Player(ids[i]);
            if (player == null || player.MainWindowHandle == IntPtr.Zero) continue;
            var hwnd = player.MainWindowHandle;
            if (mode == "Minimize") { NativeWin32.ShowWindow(hwnd, 6); continue; }
            int cols = mode == "Side" ? ids.Length : (int)Math.Ceiling(Math.Sqrt(ids.Length));
            int rows = (ids.Length + cols - 1) / cols;
            int w = area.Width / cols, h = area.Height / rows;
            int x = i % cols * w, y = i / cols * h;
            if (mode == "Main" && ids.Length > 1)
            {
                int split = area.Width * 7 / 10;
                w = i == 0 ? split : area.Width - split;
                h = i == 0 ? area.Height : area.Height / (ids.Length - 1);
                x = i == 0 ? 0 : split;
                y = i == 0 ? 0 : (i - 1) * h;
            }
            NativeWin32.ShowWindow(hwnd, 9);
            NativeWin32.MoveWindow(hwnd, area.Left + x, area.Top + y, w, h, true);
        }
    }

    private System.Drawing.Rectangle FormsArea() => System.Windows.Forms.Screen.FromHandle(
        new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
}
