using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using Parallox;

internal static class Program
{
    private static void Check(bool valid, string test)
    {
        if (!valid) throw new InvalidOperationException(test);
        Console.WriteLine("PASS " + test);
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
            Check(new SettingsManager(dir, dir, dir).Options.Accounts.Single().SubLabel ==
                "20 FPS \u00b7 Gfx 1 \u00b7 Muted", "Account configuration round-trip");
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
            for (int i = 0; i < 210; i++) settings.Log("test");
            Check(File.ReadLines(Path.Combine(dir, "debug.log")).Count() <= 200, "Log rotation");
        }
        finally { root.Delete(true); }

        // Load the real layout without starting the app, touching player files or opening a window.
        var xaml = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Preview.xaml"));
        xaml.Root.Attribute(XName.Get("Class", "http://schemas.microsoft.com/winfx/2006/xaml")).Remove();
        xaml.Root.Attribute("Icon").Remove();
        var window = (Window)XamlReader.Parse(xaml.ToString());
        var list = (ListBox)window.FindName("AccountList");
        Check(list.ContextMenu.Items.OfType<MenuItem>().Any(x => x.Name == "CtxGraphics"), "WPF menus");
        list.ItemsSource = new[] {
            new AccountItem { Name="Orbit", IsMain=true, FpsLimit=60, GraphicsLevel=8, IsRunning=true },
            new AccountItem { Name="Juniper", FpsLimit=20, GraphicsLevel=1, IsMuted=true },
            new AccountItem { Name="Lumen", GraphicsLevel=0 },
            new AccountItem { Name="Echo" }
        };
        ((TextBlock)window.FindName("AccountsCount")).Text = "4";
        ((TextBlock)window.FindName("ActiveText")).Text = "1 active";
        ((TextBlock)window.FindName("EmptyHint")).Visibility = Visibility.Collapsed;
        ((Button)window.FindName("BtnLaunchSelected")).Content = "Launch (2 Accounts)";
        ((Button)window.FindName("BtnKillAll")).IsEnabled = true;
        list.SelectedItems.Add(list.Items[1]);
        list.SelectedItems.Add(list.Items[2]);
        var visual = (FrameworkElement)window.Content;
        visual.Measure(new Size(560, double.PositiveInfinity));
        visual.Arrange(new Rect(0, 0, 560, visual.DesiredSize.Height));
        visual.UpdateLayout();
        Check(visual.ActualHeight > 200 && list.ActualWidth > 200, "WPF layout");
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
