using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Parallox;

public partial class MainWindow
{
    private ListBoxItem FindRow(DependencyObject source)
    {
        if (source == null) return null;
        return ItemsControl.ContainerFromElement(AccountList, source) as ListBoxItem;
    }

    private static bool IsInsideCheckBox(DependencyObject source)
    {
        while (source != null && source is not ListBoxItem)
        {
            if (source is CheckBox) return true;
            if (source is FrameworkContentElement content)
                source = LogicalTreeHelper.GetParent(content);
            else if (source is Visual or Visual3D)
                source = VisualTreeHelper.GetParent(source);
            else
                source = LogicalTreeHelper.GetParent(source);
        }
        return false;
    }

    private void WireAccounts()
    {
        AccountList.SelectionChanged += (_, _) => UpdateButtons();
        AccountList.PreviewMouseRightButtonDown += (_, e) =>
        {
            var row = FindRow(e.OriginalSource as DependencyObject);
            e.Handled = true; // Prevent ListBoxItem.OnMouseRightButtonDown from toggling IsSelected in SelectionMode.Multiple
            if (row?.DataContext is not AccountItem item) return;
            if (!AccountList.SelectedItems.Contains(item))
            {
                AccountList.SelectedItems.Clear();
                AccountList.SelectedItems.Add(item);
            }
            row.Focus();
        };
        AccountList.ContextMenuOpening += (_, e) =>
        {
            bool mouseTriggered = e.CursorLeft != -1 || e.CursorTop != -1;
            if ((mouseTriggered && FindRow(e.OriginalSource as DependencyObject) == null) || Selected.Length == 0)
                e.Handled = true;
        };
        AccountList.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount != 2 || IsInsideCheckBox(e.OriginalSource as DependencyObject)) return;
            var row = FindRow(e.OriginalSource as DependencyObject);
            if (row?.DataContext is not AccountItem item) return;
            e.Handled = true;
            if (item.IsRunning) FocusPlayer(item);
            else if (!launcher.Busy)
            {
                if (!AccountList.SelectedItems.Contains(item))
                {
                    AccountList.SelectedItems.Clear();
                    AccountList.SelectedItems.Add(item);
                }
                LaunchSelected();
            }
        };
        AccountList.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Up && Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (Selected.Length == 1) MoveAccount(Selected[0], -1);
                e.Handled = true;
            }
            else if (e.Key == Key.Down && Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (Selected.Length == 1) MoveAccount(Selected[0], +1);
                e.Handled = true;
            }
            else if (e.Key == Key.F2)
            {
                if (Selected.Length == 1) { RenameAccount(Selected[0]); e.Handled = true; }
            }
            else if (e.Key == Key.Delete)
            {
                if (Selected.Length == 1) { Remove(Selected[0]); e.Handled = true; }
            }
            else if (e.Key == Key.Enter)
            {
                if (Selected.Length > 0 && !launcher.Busy) { LaunchSelected(); e.Handled = true; }
            }
        };
        AccountContextMenu.Opened += (_, _) =>
        {
            var selected = Selected;
            bool any = selected.Length > 0;
            bool running = selected.Any(a => a.IsRunning);
            int runningCount = selected.Count(a => a.IsRunning);
            int pendingCount = selected.Length - runningCount;
            CtxLaunch.Header = pendingCount > 1 ? $"Launch ({pendingCount})" : "Launch";
            CtxClose.Header = runningCount > 1 ? $"Close windows ({runningCount})" : "Close window";
            CtxRelaunch.Header = runningCount > 1 ? $"Relaunch ({runningCount})" : "Relaunch";
            CtxRejoinTarget.Header = runningCount > 1 ? $"Rejoin current server ({runningCount})" : "Rejoin current server";
            foreach (var m in new[] { CtxFocus, CtxRelaunch, CtxClose })
                m.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            CtxFocus.IsEnabled = selected.Count(a => a.IsRunning) == 1;
            CtxLaunch.IsEnabled = !launcher.Busy && selected.Any(a => !a.IsRunning);
            CtxRelaunch.IsEnabled = !launcher.Busy;
            CtxSetMain.IsEnabled = CtxNote.IsEnabled = CtxRename.IsEnabled = selected.Length == 1;
            CtxDelete.IsEnabled = selected.Length == 1 && !running && !launcher.Busy;
            CtxSetMain.Header = One?.IsMain == true ? "Unset Main" : "Set as Main";
            int idx = selected.Length == 1 ? Pref.Accounts.IndexOf(selected[0]) : -1;
            CtxMoveUp.IsEnabled = idx > 0;
            CtxMoveDown.IsEnabled = idx >= 0 && idx < Pref.Accounts.Count - 1;
            bool hasTarget = !string.IsNullOrWhiteSpace(TxtSvv.Text);
            CtxRejoinTarget.Visibility = running && hasTarget ? Visibility.Visible : Visibility.Collapsed;
            CtxRejoinTarget.IsEnabled = !launcher.Busy;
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
        CtxRejoinTarget.Click += async (_, _) =>
        {
            try
            {
                if (!TryTarget(out var target) || target == null) return;
                int count = Selected.Count(a => a.IsRunning);
                if (count == 0 || !launcher.CanLaunch(count)) return;
                var closed = CloseSelected(true);
                await Task.Delay(1600);
                if (!exiting)
                    await launcher.Enqueue(closed.Where(r => Pref.Accounts.Contains(r.Account)).Select(r => new Request(r.Account, target)));
            }
            catch (Exception ex) { Status("Rejoin failed: " + ex.GetType().Name, true); }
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
        CtxMoveUp.Click += (_, _) => MoveAccount(One, -1);
        CtxMoveDown.Click += (_, _) => MoveAccount(One, +1);
        CtxRename.Click += (_, _) => RenameAccount(One);
        CtxDelete.Click += (_, _) => Remove(One);
    }

    private void RenameAccount(AccountItem item)
    {
        if (item == null) return;
        var name = Prompt("Rename account", "Choose a unique profile name.", item.Name);
        if (string.IsNullOrWhiteSpace(name)) return;
        if (Pref.Accounts.Any(a => a != item && name.Equals(a.Name, StringComparison.OrdinalIgnoreCase)))
        { Status("That name is already in use.", true); return; }
        item.Name = name;
        settings.SyncAccountMasks();
        Save();
    }

    internal void RefreshPreservingSelection()
    {
        var sel = Selected;
        Refresh();
        foreach (var item in sel)
            if (Pref.Accounts.Contains(item)) AccountList.SelectedItems.Add(item);
    }

    private void MoveAccount(AccountItem item, int delta)
    {
        if (item == null) return;
        int index = Pref.Accounts.IndexOf(item);
        int target = index + delta;
        if (index < 0 || target < 0 || target >= Pref.Accounts.Count) return;
        Pref.Accounts.RemoveAt(index);
        Pref.Accounts.Insert(target, item);
        RefreshPreservingSelection();
        AccountList.ScrollIntoView(item);
        if (item.IsSmallWindow && item.IsRunning) instances.ReapplySmallWindows();
        Save();
    }

    private void SaveAccount()
    {
        string activeUser = ProfileStore.SanitizeProfileName(profiles.TryGetActiveRobloxUsername());
        var existingMatch = activeUser == null
            ? null
            : Pref.Accounts.FirstOrDefault(a => a.Name.Equals(activeUser, StringComparison.OrdinalIgnoreCase));
        string suggested = existingMatch != null
            ? existingMatch.Name
            : ProfileStore.SuggestProfileName(activeUser, Pref.Accounts.Select(a => a.Name), Pref.Accounts.Count + 1);
        string body = !Pref.HideUsernames && activeUser != null
            ? $"Current Roblox login: {activeUser}\nChoose a profile name (use an existing name to update its login and keep settings)."
            : "Save the current Roblox login on this Windows account. Use an existing profile name to update its login and keep settings.";
        var name = Prompt("Save current account", body, suggested);
        if (string.IsNullOrWhiteSpace(name)) return;
        var item = Pref.Accounts.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        bool updating = item != null;
        if (updating && !Confirm("Update profile login", $"Replace the saved Roblox login for {settings.DisplayName(item)} and keep its settings?")) return;
        Guard(() =>
        {
            item ??= new AccountItem { Name = name };
            profiles.Save(item);
            if (!Pref.Accounts.Contains(item)) Pref.Accounts.Add(item);
            RefreshPreservingSelection();
            Status(updating ? "Profile login updated." : "Profile saved.");
            Save();
        });
    }

    private void Remove(AccountItem a)
    {
        if (a == null) return;
        if (launcher.Busy || a.IsRunning) { Status("Stop the queue and close this account first.", true); return; }
        if (!Confirm("Remove profile", $"Delete the local profile for {settings.DisplayName(a)}?")) return;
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
            : mode == "MinimizeAlts"
                ? allIds.Where(id => !IsMain(id)).ToArray()
                : SmallWindowLayout.LayoutTargets(allIds, IsSmall, IsMain);
        for (int i = 0; i < ids.Length; i++)
        {
            using var player = MultiInstanceManager.Player(ids[i]);
            if (player == null || player.MainWindowHandle == IntPtr.Zero) continue;
            var hwnd = player.MainWindowHandle;
            if (mode is "Minimize" or "MinimizeAlts") { NativeWin32.ShowWindow(hwnd, 6); continue; }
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

    internal static System.Drawing.Rectangle ClampRectToScreens(SavedWindowRect rect, IEnumerable<System.Drawing.Rectangle> workAreas)
    {
        var areas = workAreas.Where(a => a.Width > 0 && a.Height > 0).ToArray();
        if (areas.Length == 0)
            return new System.Drawing.Rectangle(rect.X, rect.Y, Math.Max(200, rect.Width), Math.Max(150, rect.Height));
        var candidate = new System.Drawing.Rectangle(rect.X, rect.Y, Math.Max(1, rect.Width), Math.Max(1, rect.Height));
        var area = areas[0];
        long best = 0;
        foreach (var a in areas)
        {
            var overlap = System.Drawing.Rectangle.Intersect(a, candidate);
            long shared = (long)overlap.Width * overlap.Height;
            if (shared > best)
            {
                best = shared;
                area = a;
            }
        }
        int w = Math.Clamp(rect.Width, Math.Min(200, area.Width), area.Width);
        int h = Math.Clamp(rect.Height, Math.Min(150, area.Height), area.Height);
        int x = Math.Clamp(rect.X, area.Left, area.Right - w);
        int y = Math.Clamp(rect.Y, area.Top, area.Bottom - h);
        return new System.Drawing.Rectangle(x, y, w, h);
    }

    private void SaveCurrentLayout()
    {
        int saved = 0;
        foreach (var (pid, req) in instances.Active)
        {
            using var player = MultiInstanceManager.Player(pid);
            if (player == null || player.MainWindowHandle == IntPtr.Zero ||
                NativeWin32.IsIconic(player.MainWindowHandle) ||
                !NativeWin32.GetWindowRect(player.MainWindowHandle, out var r)) continue;
            int w = r.Right - r.Left;
            int h = r.Bottom - r.Top;
            if (w > 0 && h > 0)
            {
                Pref.SavedLayout[req.Account.Id] = new SavedWindowRect(r.Left, r.Top, w, h);
                saved++;
            }
        }
        if (saved == 0)
        {
            Status("No visible managed windows to save.", true);
            return;
        }
        Save();
        Status($"Saved layout for {saved} window(s).");
    }

    private void RestoreSavedLayout()
    {
        var workAreas = System.Windows.Forms.Screen.AllScreens.Select(s => s.WorkingArea).ToArray();
        int restored = 0;
        foreach (var (pid, req) in instances.Active)
        {
            if (!Pref.SavedLayout.TryGetValue(req.Account.Id, out var saved)) continue;
            using var player = MultiInstanceManager.Player(pid);
            if (player == null || player.MainWindowHandle == IntPtr.Zero) continue;
            var rect = ClampRectToScreens(saved, workAreas);
            if (NativeWin32.IsIconic(player.MainWindowHandle) || NativeWin32.IsZoomed(player.MainWindowHandle))
                NativeWin32.ShowWindow(player.MainWindowHandle, 9);
            NativeWin32.MoveWindow(player.MainWindowHandle, rect.X, rect.Y, rect.Width, rect.Height, true);
            restored++;
        }
        Status(restored > 0 ? $"Restored layout for {restored} window(s)." : "No running windows match the saved layout.");
    }

    private System.Drawing.Rectangle FormsArea() => System.Windows.Forms.Screen.FromHandle(
        new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
}
