using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using Parallox;
using Rectangle = System.Drawing.Rectangle;

internal static class Program
{
    private static void Check(bool valid, string test)
    {
        if (!valid) throw new InvalidOperationException(test);
        Console.WriteLine("PASS " + test);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    [STAThread]
    private static void Main(string[] args)
    {
        Check(LaunchService.UseFish(0, "fish") && !LaunchService.UseFish(1, "fish") &&
            !LaunchService.UseFish(0, null), "Launcher selection");
        Check(LaunchService.Target("123456") == "roblox://placeId=123456" &&
            LaunchService.Target("123456:abcdefgh").EndsWith("&gameInstanceId=abcdefgh") &&
            LaunchService.Target("https://www.roblox.com/games/123456/test?privateServerLinkCode=sample")
                == "roblox://placeId=123456&linkCode=sample", "Game and server links");
        const string head = @"RobloxPlayerBeta.exe pid: 101 type: ";
        const string path = @": \Sessions\1\BaseNamedObjects\";
        Check(HandleHelper.Parse(head + "Event 00AF" + path + "ROBLOX_singletonEvent") == (101, "AF")
            && HandleHelper.Parse(head + "Mutant 11" + path + "ROBLOX_singletonMutex") != null
            && HandleHelper.Parse(head + "Section 12" + path + "RBXMAINWND-12345678-AAAA-BBBB-CCCC-000000000000") != null
            && HandleHelper.Parse(head + "Mutant 13" + path + "build_RobloxPlayerBeta.exe.mtx") != null
            && HandleHelper.Parse(head + "Section 14" + path + "build_RobloxPlayerBeta.exe.shm") != null
            && HandleHelper.Parse(head + "Event 15" + path + "build_RobloxPlayerBeta.exe.shm") == null
            && HandleHelper.Parse(head + "Section 16" + path + "Other.exe.shm") == null, "Handle allowlist");

        var root = Directory.CreateTempSubdirectory("ParalloxChecks-");
        try
        {
            string dir = root.FullName;
            var settings = new SettingsManager(dir, dir, dir);
            var row = new AccountItem { Name = "Example", FpsLimit = 20, GraphicsLevel = 1, IsMuted = true };
            settings.Options.Accounts.Add(row);
            settings.Save();
            var reloadedRow = new SettingsManager(dir, dir, dir).Options.Accounts.Single();
            Check(reloadedRow.SubLabel == "20 FPS \u00b7 Gfx 1" && reloadedRow.IsMuted && !reloadedRow.IsSmallWindow,
                "Account configuration round-trip");
            var mainRow = new AccountItem { Name = "Orbit", IsMain = true, FpsLimit = 30, GraphicsLevel = 5 };
            Check(mainRow.SubLabel == "30 FPS \u00b7 Gfx 5" && !mainRow.SubLabel.Contains("Main") &&
                mainRow.HasMainSeparator && mainRow.HasMetaText, "Main label split from metadata");
            var mainOnly = new AccountItem { Name = "Orbit" };
            mainOnly.IsMain = true;
            Check(mainOnly.SubLabel == "" && !mainOnly.HasSubLabel && !mainOnly.HasMainSeparator &&
                mainOnly.HasMetaText && mainOnly.HasRowMeta, "Main-only row metadata");

            string legacyDir = Path.Combine(dir, "Legacy");
            Directory.CreateDirectory(legacyDir);
            File.WriteAllText(Path.Combine(legacyDir, "config.json"),
                "{\"Accounts\":[{\"Name\":\"Legacy\",\"IsMuted\":true,\"FpsLimit\":30,\"GraphicsLevel\":2}]}");
            var legacyAccount = new SettingsManager(legacyDir, legacyDir, legacyDir).Options.Accounts.Single();
            Check(!legacyAccount.IsSmallWindow && legacyAccount.IsMuted &&
                legacyAccount.SubLabel == "30 FPS \u00b7 Gfx 2", "Legacy profile defaults Small Window off");

            row.IsSmallWindow = true;
            row.IsMuted = true;
            settings.Save();
            var smallRow = new SettingsManager(dir, dir, dir).Options.Accounts.Single();
            Check(smallRow.IsSmallWindow && smallRow.IsMuted &&
                smallRow.SubLabel == "20 FPS \u00b7 Gfx 1" &&
                !smallRow.SubLabel.Contains("Muted") && !smallRow.SubLabel.Contains("Small") &&
                smallRow.RowToolTip.Contains("Small Window"), "Small Window round-trip with icon-only metadata");

            var work = new Rectangle(0, 0, 1920, 1040);
            var slots = SmallWindowLayout.StackSlots(work, 4, 1.0);
            bool disjoint = true;
            for (int i = 0; i < slots.Length; i++)
                for (int j = i + 1; j < slots.Length; j++)
                    if (slots[i].IntersectsWith(slots[j])) disjoint = false;
            Check(slots.Length == 4 && slots.All(s => s.Width == 400 && s.Height == 300) &&
                slots[0].X == 1920 - 10 - 400 && slots[0].Y == 10 &&
                slots[1].X == slots[0].X && slots[1].Y == slots[0].Bottom + 10 &&
                slots[2].X == slots[0].X && slots[2].Y == slots[1].Bottom + 10 &&
                slots[3].X == slots[0].X - 400 - 10 && slots[3].Y == 10 &&
                disjoint && slots.All(work.Contains), "Small Window right-edge stacking wraps inward");

            var scaled = SmallWindowLayout.StackSlots(new Rectangle(0, 0, 3840, 2080), 2, 1.5);
            Check(scaled.Length == 2 && scaled[0].Width == 600 && scaled[0].Height == 450 &&
                scaled[1].Y == scaled[0].Bottom + 15 && scaled[0].Right == 3840 - 15,
                "Small Window slots scale with DPI");
            var clamped = SmallWindowLayout.CompactSize(new Rectangle(0, 0, 500, 400), 2.0);
            Check(clamped.Width == 500 && clamped.Height == 400, "Small Window size clamps to work area");
            var tinySlots = SmallWindowLayout.StackSlots(work, 3, 1.0,
                SmallWindowLayout.TinyLogicalWidth, SmallWindowLayout.TinyLogicalHeight);
            var defaultSlots = SmallWindowLayout.StackSlots(work, 2, 1.0);
            Check(tinySlots.Length == 3 && tinySlots.All(s => s.Width == 280 && s.Height == 210) &&
                defaultSlots.All(s => s.Width == 400 && s.Height == 300),
                "Tiny Small Window preset uses 280x210 slots");
            Rectangle[] monitors = [new Rectangle(0, 0, 1920, 1040), new Rectangle(1920, 0, 1920, 1040)];
            var kept = MainWindow.ClampRectToScreens(new SavedWindowRect(2000, 100, 800, 600), monitors);
            var moved = MainWindow.ClampRectToScreens(new SavedWindowRect(2500, 100, 800, 600), monitors.Take(1));
            Check(kept == new Rectangle(2000, 100, 800, 600) &&
                moved == new Rectangle(1120, 100, 800, 600) &&
                monitors[0].Contains(moved), "Saved layout rect clamp");

            int[] playerIds = { 10, 20, 30, 40 };
            int[] layoutIds = SmallWindowLayout.LayoutTargets(playerIds, id => id is 20 or 40, id => id == 30);
            Check(layoutIds.SequenceEqual(new[] { 30, 10 }), "Small Window profiles excluded from window layouts");
            Check(SmallWindowLayout.ShouldReapply(800, 600, TimeSpan.FromSeconds(2)) &&
                !SmallWindowLayout.ShouldReapply(400, 300, TimeSpan.FromSeconds(2)) &&
                !SmallWindowLayout.ShouldReapply(800, 600, TimeSpan.FromSeconds(9)),
                "Small Window launch grace re-applies snapped windows");
            var restored = SmallWindowLayout.RestoreRect(default, work);
            Check(restored.Width == 1024 && restored.Height == 720 &&
                restored.X == (1920 - 1024) / 2 && restored.Y == (1040 - 720) / 2,
                "Small Window restore fallback");
            string xml = Path.Combine(dir, "GlobalBasicSettings_13.xml");
            string flags = Path.Combine(dir, "ClientSettings", "ClientAppSettings.json");
            string player = Path.Combine(dir, "RobloxPlayerBeta.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(flags));
            File.WriteAllText(flags, "{\"other\":true}");
            File.WriteAllText(xml, "<roblox><Item class=\"UserGameSettings\"><Properties>" +
                "<token name=\"GraphicsMode\">4</token></Properties></Item></roblox>");
            foreach (int quality in new[] { 1, 10, 0 })
            {
                row.GraphicsLevel = quality;
                settings.Apply(player, row);
                var doc = XDocument.Load(xml);
                string Get(string name) => doc.Descendants().Single(x => (string)x.Attribute("name") == name).Value;
                Check(Get("GraphicsMode") == "4" && Get("SavedQualityLevel") == quality.ToString()
                    && Get("FramerateCap") == "20", "Quality level " + quality);
            }
            settings.Apply(player);
            var json = JsonNode.Parse(File.ReadAllText(flags));
            Check(json["DFIntTaskSchedulerTargetFps"] == null && json["other"].GetValue<bool>() &&
                XDocument.Load(xml).Descendants("int").Single().Value == "60", "Reset defaults");

            // Empty Place ID (Home) launches use the same profile override path and defer defaults restore.
            string fishstrap = Path.Combine(dir, "Fishstrap");
            string mods = Path.Combine(fishstrap, "Modifications", "ClientSettings");
            string versionDir = Path.Combine(fishstrap, "Versions", "version-check");
            string standardDir = Path.Combine(dir, "Roblox", "Versions", "version-standard");
            Directory.CreateDirectory(mods);
            Directory.CreateDirectory(Path.Combine(versionDir, "ClientSettings"));
            Directory.CreateDirectory(Path.Combine(standardDir, "ClientSettings"));
            string versionExe = Path.Combine(versionDir, "RobloxPlayerBeta.exe");
            string standardExe = Path.Combine(standardDir, "RobloxPlayerBeta.exe");
            File.WriteAllText(versionExe, "");
            File.WriteAllText(standardExe, "");
            File.WriteAllText(Path.Combine(fishstrap, "RobloxState.json"),
                "{\"Player\":{\"VersionGuid\":\"version-check\"}}");
            string modFlags = Path.Combine(mods, "ClientAppSettings.json");
            string versionFlags = Path.Combine(versionDir, "ClientSettings", "ClientAppSettings.json");
            string standardFlags = Path.Combine(standardDir, "ClientSettings", "ClientAppSettings.json");
            foreach (string file in new[] { modFlags, versionFlags, standardFlags })
            {
                File.WriteAllText(file, "{\"other\":true}");
                File.SetAttributes(file, FileAttributes.ReadOnly);
            }
            Check(SettingsManager.ActiveVersionExe(dir, "Fishstrap") == versionExe,
                "Bootstrapper active version resolution");
            var home = new AccountItem { Name = "HomeProfile", FpsLimit = 15, GraphicsLevel = 1 };
            LaunchService.ApplyProfileSettings(settings, standardExe, home);
            var homeDoc = XDocument.Load(xml);
            string HomeGet(string name) => homeDoc.Descendants().Single(x => (string)x.Attribute("name") == name).Value;
            int? Flag(string file) => JsonNode.Parse(File.ReadAllText(file))?["DFIntTaskSchedulerTargetFps"]?.GetValue<int>();
            Check(HomeGet("FramerateCap") == "15" && HomeGet("SavedQualityLevel") == "1",
                "Empty Place ID profile FPS and graphics");
            Check(Flag(modFlags) == 15 && Flag(versionFlags) == 15 && Flag(standardFlags) == 15 &&
                JsonNode.Parse(File.ReadAllText(modFlags))["other"].GetValue<bool>(),
                "Empty Place ID fast flags synced across bootstrapper and version folders");

            var guard = new LaunchSettingsGuard();
            guard.Applied(home);
            guard.HomeLaunched(4242, home);
            Check(ReferenceEquals(guard.PendingAccount(id => id == 4242), home) && guard.HasPendingHome,
                "Blank Home launch defers defaults restore while Home is open");
            Check(!guard.ShouldRestore(busy: true) && guard.ShouldRestore(busy: false),
                "Deferred restore does not interrupt an in-progress launch queue");
            Check(guard.PendingAccount(id => false) == null,
                "Blank Home launch releases settings after Home closes");

            LaunchService.ApplyProfileSettings(settings, standardExe, null);
            Check(Flag(modFlags) == null && Flag(versionFlags) == null && Flag(standardFlags) == null &&
                JsonNode.Parse(File.ReadAllText(modFlags))["other"].GetValue<bool>() &&
                XDocument.Load(xml).Descendants("token").Single(x => (string)x.Attribute("name") == "SavedQualityLevel").Value == "0",
                "Reset clears bootstrapper fast flags");
            for (int i = 0; i < 210; i++) settings.Log("test");
            Check(File.ReadLines(Path.Combine(dir, "debug.log")).Count() <= 200, "Log rotation");

            string corruptDir = Path.Combine(dir, "CorruptSettings");
            Directory.CreateDirectory(corruptDir);
            string corruptConfig = Path.Combine(corruptDir, "config.json");
            File.WriteAllText(corruptConfig, "{ not valid json");
            var recoveredSettings = new SettingsManager(corruptDir, corruptDir, corruptDir);
            Check(recoveredSettings.Options.DefaultFps == 60 && recoveredSettings.Options.DelaySeconds == 4 &&
                recoveredSettings.Options.Accounts.Count == 0 &&
                File.Exists(corruptConfig + ".corrupt") &&
                File.ReadAllText(corruptConfig + ".corrupt") == "{ not valid json" &&
                File.ReadAllText(Path.Combine(corruptDir, "debug.log")).Contains("Recovered corrupt config.json"),
                "Corrupt config recovery");

            string commentGame = Path.Combine(dir, "CommentedFastFlags");
            string commentRoot = Path.Combine(commentGame, "Parallox");
            string commentLocal = Path.Combine(commentGame, "Local");
            string commentPlayer = Path.Combine(commentGame, "RobloxPlayerBeta.exe");
            string commentFlags = Path.Combine(commentGame, "ClientSettings", "ClientAppSettings.json");
            Directory.CreateDirectory(Path.GetDirectoryName(commentFlags));
            File.WriteAllText(commentFlags,
                "{\n  // FastFlags comment\n  \"other\": true,\n  \"nested\": { \"a\": 1, },\n}");
            var commentSettings = new SettingsManager(commentRoot, commentGame, commentLocal);
            commentSettings.Apply(commentPlayer, new AccountItem { FpsLimit = 45 });
            var commented = JsonNode.Parse(File.ReadAllText(commentFlags)).AsObject();
            Check(commented["DFIntTaskSchedulerTargetFps"]?.GetValue<int>() == 45 &&
                commented["other"]?.GetValue<bool>() == true &&
                commented["nested"]?["a"]?.GetValue<int>() == 1,
                "Apply preserves commented FastFlags with trailing commas");

            // Profile naming checks use temporary files only; the real Roblox folder is never touched.
            string storage = Path.Combine(dir, "LocalStorage", "appStorage.json");
            Directory.CreateDirectory(Path.GetDirectoryName(storage));
            string Suggest(string path, string[] names, int fallback) =>
                ProfileStore.SuggestProfileName(ProfileStore.TryGetUsername(path), names, fallback);

            File.WriteAllText(storage, "{\"Username\":\"  Sample_User  \"}");
            Check(ProfileStore.TryGetUsername(storage) == "Sample_User" &&
                Suggest(storage, [], 1) == "Sample_User", "Active Roblox username");
            File.WriteAllText(storage, "{\"username\":\"Case_User\"}");
            Check(ProfileStore.TryGetUsername(storage) == "Case_User" &&
                Suggest(storage, ["case_user"], 1) == "Case_User (2)" &&
                Suggest(storage, ["Case_User", "case_user (2)"], 1) == "Case_User (3)",
                "Duplicate profile label variants");

            File.WriteAllText(storage, "{\"Username\":\"Line\\nBreak\"}");
            Check(ProfileStore.TryGetUsername(storage) == "LineBreak", "Username sanitization");
            File.WriteAllText(storage, "{\"Username\":\"" + new string('a', 140) + "\"}");
            Check(ProfileStore.TryGetUsername(storage)?.Length == ProfileStore.MaxProfileNameLength,
                "Username max length");

            string missing = Path.Combine(dir, "missing", "appStorage.json");
            Check(ProfileStore.TryGetUsername(missing) == null && Suggest(missing, [], 1) == "Account_1",
                "Missing appStorage fallback");
            File.WriteAllText(storage, "");
            Check(ProfileStore.TryGetUsername(storage) == null && Suggest(storage, [], 2) == "Account_2",
                "Empty appStorage fallback");
            File.WriteAllText(storage, "{ not valid json");
            Check(ProfileStore.TryGetUsername(storage) == null && Suggest(storage, [], 1) == "Account_1",
                "Malformed appStorage fallback");
            File.WriteAllText(storage, "{\"Username\":\"   \"}");
            Check(ProfileStore.TryGetUsername(storage) == null && Suggest(storage, [], 1) == "Account_1",
                "Blank username fallback");
            File.WriteAllText(storage, "{\"Other\":\"value\"}");
            Check(ProfileStore.TryGetUsername(storage) == null, "Missing username property");
            File.WriteAllText(storage, "{\"Username\":123}");
            Check(ProfileStore.TryGetUsername(storage) == null, "Non-string username");
            File.WriteAllText(storage, "[1,2,3]");
            Check(ProfileStore.TryGetUsername(storage) == null, "Non-object appStorage");

            File.WriteAllText(storage, "{\"Username\":\"Locked_User\"}");
            using (new FileStream(storage, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Check(ProfileStore.TryGetUsername(storage) == null, "Locked appStorage fallback");

            Check(SettingsManager.MaskUsername("RealUser", 3, true) == "Account 3" &&
                SettingsManager.MaskUsername("RealUser", 0, true) == "Account 1" &&
                SettingsManager.MaskUsername("RealUser", 2, false) == "RealUser" &&
                SettingsManager.MaskUsername(null, 1, false) == "", "Username masking helper");

            var maskedItem = new AccountItem { Name = "RealUser", IsMain = true, FpsLimit = 30 };
            bool displayChanged = false;
            maskedItem.PropertyChanged += (_, e) => { if (e.PropertyName == "DisplayName") displayChanged = true; };
            maskedItem.SetMask(true, 4);
            Check(maskedItem.Name == "RealUser" && maskedItem.DisplayName == "Account 4" &&
                displayChanged && maskedItem.RowToolTip.StartsWith("Account 4 (Main)") &&
                !maskedItem.RowToolTip.Contains("RealUser") &&
                maskedItem.SubLabel.Contains("30 FPS"), "Account mask hides display name and tooltip");
            maskedItem.SetMask(false, 4);
            Check(maskedItem.DisplayName == "RealUser" && maskedItem.RowToolTip.StartsWith("RealUser (Main)"),
                "Account mask toggles back to real name");

            string maskDir = Path.Combine(dir, "Masked");
            Directory.CreateDirectory(maskDir);
            var maskSettings = new SettingsManager(maskDir, maskDir, maskDir);
            var secret = new AccountItem { Name = "SecretAlt", IsMain = true, FpsLimit = 30 };
            maskSettings.Options.Accounts.Add(secret);
            maskSettings.Options.HideUsernames = true;
            maskSettings.SyncAccountMasks();
            Check(secret.Name == "SecretAlt" && secret.DisplayName == "Account 1" &&
                maskSettings.DisplayName(secret) == "Account 1" &&
                secret.RowToolTip.StartsWith("Account 1 (Main)") && !secret.RowToolTip.Contains("SecretAlt"),
                "Settings mask accounts in order without altering real names");
            maskSettings.Save();
            string maskConfig = File.ReadAllText(Path.Combine(maskDir, "config.json"));
            var maskReload = new SettingsManager(maskDir, maskDir, maskDir);
            var reloadedSecret = maskReload.Options.Accounts.Single();
            Check(maskConfig.Contains("\"Name\": \"SecretAlt\"") && !maskConfig.Contains("DisplayName") &&
                reloadedSecret.Name == "SecretAlt" && reloadedSecret.DisplayName == "Account 1" &&
                reloadedSecret.RowToolTip.StartsWith("Account 1 (Main)") && !reloadedSecret.RowToolTip.Contains("SecretAlt") &&
                maskReload.DisplayName(reloadedSecret) == "Account 1" && maskReload.Options.HideUsernames,
                "Hidden username preserves real name in config.json");

            var allPrefs = new Preferences { AutoRelaunch = true, AutoRelaunchSkipMain = false };
            var altsPrefs = new Preferences { AutoRelaunch = true, AutoRelaunchSkipMain = true };
            var offPrefs = new Preferences { AutoRelaunch = false };
            Check(!MultiInstanceManager.ShouldAutoRelaunch(offPrefs, maskedItem) &&
                !MultiInstanceManager.ShouldAutoRelaunch(offPrefs, new AccountItem()) &&
                MultiInstanceManager.ShouldAutoRelaunch(allPrefs, maskedItem) &&
                MultiInstanceManager.ShouldAutoRelaunch(allPrefs, new AccountItem()) &&
                !MultiInstanceManager.ShouldAutoRelaunch(altsPrefs, maskedItem) &&
                MultiInstanceManager.ShouldAutoRelaunch(altsPrefs, new AccountItem()) &&
                !MultiInstanceManager.ShouldAutoRelaunch(allPrefs, null),
                "Auto-relaunch off, all, and alts-only filters");
        }
        finally { root.Delete(true); }

        // Load the real layout without starting the app, touching player files or opening a window.
        var xaml = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Preview.xaml"));
        xaml.Root.Attribute(XName.Get("Class", "http://schemas.microsoft.com/winfx/2006/xaml")).Remove();
        xaml.Root.Attribute("Icon").Remove();
        var window = (Window)XamlReader.Parse(xaml.ToString(SaveOptions.DisableFormatting));
        var list = (ListBox)window.FindName("AccountList");
        Check(list.ContextMenu.Items.OfType<MenuItem>().Any(x => x.Name == "CtxGraphics") &&
            list.ContextMenu.Items.OfType<MenuItem>().Any(x => x.Name == "CtxSmallWindow" &&
                x.IsCheckable && (string)x.Header == "Small Window"), "WPF menus");
        var flatButtons = new[] { "BtnOptions", "BtnAll", "BtnSaveAcc", "BtnNewLogin", "BtnSaveServer", "BtnSavedServers" }
            .Select(n => (Button)window.FindName(n)).ToArray();
        Check(flatButtons.All(b => b.FocusVisualStyle == null), "Flat buttons hide focus rectangle");
        Check((string)((Button)window.FindName("BtnSaveServer")).ToolTip == "Bookmark current Place ID or server link" &&
            ((TextBlock)window.FindName("BlankWindowsHeader")).Text == "Blank windows",
            "Updated action and section labels");
        var killAll = (Button)window.FindName("BtnKillAll");
        Check((string)killAll.Content == "Close All (0)" && !killAll.IsEnabled,
            "Close All starts disabled with an active count");
        var optionGear = (System.Windows.Shapes.Path)window.FindName("OptionsGear");
        Check(optionGear.Width == 12 && optionGear.Height == 12, "Options gear icon size");
        var countBox = (TextBox)window.FindName("TxtCount");
        countBox.IsEnabled = false;
        countBox.ApplyTemplate();
        var countBoxBorder = (Border)countBox.Template.FindName("bd", countBox);
        Check(((SolidColorBrush)countBoxBorder.Background).Color == (Color)ColorConverter.ConvertFromString("#202020") &&
            ((SolidColorBrush)countBoxBorder.BorderBrush).Color == (Color)ColorConverter.ConvertFromString("#2A2A2A") &&
            ((SolidColorBrush)countBox.Foreground).Color == (Color)ColorConverter.ConvertFromString("#555555"),
            "Disabled count input matches disabled buttons");
        countBox.IsEnabled = true;
        list.ItemsSource = new[] {
            new AccountItem { Name="rip_luffy", IsMain=true, FpsLimit=120, IsRunning=true },
            new AccountItem { Name="ichigo1101", FpsLimit=20, GraphicsLevel=1, IsSmallWindow=true },
            new AccountItem { Name="FuzzyAlt_01", FpsLimit=15, GraphicsLevel=1, IsMuted=true, IsSmallWindow=true },
            new AccountItem { Name="ILoveRNG_123" },
            new AccountItem { Name="PleaseDontDisconnect" }
        };
        ((Run)window.FindName("AccountsCountRun")).Text = " 5";
        ((TextBlock)window.FindName("ActiveText")).Text = "1 active";
        ((System.Windows.Shapes.Ellipse)window.FindName("ActiveDot")).Fill =
            new SolidColorBrush(Color.FromRgb(74, 222, 128));
        ((TextBlock)window.FindName("EmptyHint")).Visibility = Visibility.Collapsed;
        ((TextBlock)window.FindName("SvvHint")).Visibility = Visibility.Collapsed;
        var sampleAccounts = list.Items.Cast<AccountItem>().ToArray();
        var launchButton = (Button)window.FindName("BtnLaunchSelected");
        launchButton.Content = MainWindow.LaunchButtonLabel(true, sampleAccounts.Take(3).ToArray());
        launchButton.ToolTip = MainWindow.LaunchButtonToolTip(true, sampleAccounts.Take(3).ToArray());
        ((TextBox)window.FindName("TxtSvv")).Text = "1537690962";
        ((Button)window.FindName("BtnSaveServer")).Visibility = Visibility.Visible;
        ((Button)window.FindName("BtnClearSvv")).Visibility = Visibility.Visible;
        killAll.Content = "Close All (1)";
        killAll.IsEnabled = true;
        list.SelectedItems.Add(list.Items[0]);
        list.SelectedItems.Add(list.Items[1]);
        list.SelectedItems.Add(list.Items[2]);
        Check((string)launchButton.Content == "Join (2 new)" &&
            MainWindow.LaunchButtonLabel(true, [sampleAccounts[0]]) == "Focus window" &&
            MainWindow.LaunchButtonLabel(true, [sampleAccounts[0], sampleAccounts[0]]) == "Already running" &&
            MainWindow.LaunchButtonToolTip(true, sampleAccounts.Take(3).ToArray()).ToString().Contains("Already-running accounts are skipped"),
            "Join label and tooltip reflect already-running profiles");
        var visual = (FrameworkElement)window.Content;
        visual.Measure(new Size(560, double.PositiveInfinity));
        visual.Arrange(new Rect(0, 0, 560, visual.DesiredSize.Height));
        visual.UpdateLayout();
        Check(visual.ActualHeight > 200 && list.ActualWidth > 200, "WPF layout");
        var icons = Descendants(list).OfType<System.Windows.Shapes.Path>()
            .Where(p => p.ToolTip is "Muted" or "Small Window").ToArray();
        Check(icons.Count(p => (string)p.ToolTip == "Muted" && p.Visibility == Visibility.Visible) == 1 &&
            icons.Count(p => (string)p.ToolTip == "Small Window" && p.Visibility == Visibility.Visible) == 2,
            "Profile metadata vector icons");
        Check(!Descendants(list).OfType<Button>().Any(b => b.Name == "BtnRowMenu"),
            "Account actions use the right-click context menu");
        var longNameBlock = Descendants(list).OfType<TextBlock>().Single(t => t.Text == "PleaseDontDisconnect");
        var nameGrid = (Grid)VisualTreeHelper.GetParent(longNameBlock);
        Check(Grid.GetColumn(longNameBlock) == 0 && nameGrid.ColumnDefinitions[0].Width.IsStar &&
            nameGrid.ColumnDefinitions[1].Width.IsAuto &&
            longNameBlock.TextTrimming == TextTrimming.CharacterEllipsis,
            "Long profile names truncate in a star column");
        if (args.Length == 1)
        {
            var canvas = new DrawingVisual();
            var rect = new Rect(visual.RenderSize);
            using (var g = canvas.RenderOpen())
            {
                g.DrawRectangle(window.Background, null, rect);
                g.DrawRectangle(new VisualBrush(visual), null, rect);
            }
            var bitmap = new RenderTargetBitmap(1120, (int)Math.Ceiling(rect.Height * 2), 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(canvas);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(args[0]);
            png.Save(file);
        }
    }
}
