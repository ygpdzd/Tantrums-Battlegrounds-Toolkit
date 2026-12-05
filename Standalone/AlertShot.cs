using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HsbgCardLookup.Config;
using HsbgCardLookup.Host;
using HsbgCardLookup.Search;
using HsbgCardLookup.Ui;

namespace Toolkit.Standalone
{
    /// <summary>dev: the tracked-shop / trinket prompt as the toolkit draws it, into a picture, with
    /// Hearthstone closed.  --alert-shot &lt;output png&gt; &lt;demo|icon|strip|feedback&gt;</summary>
    internal static class AlertShot
    {
        private sealed class Surface : IOverlaySurface
        {
            public Canvas Canvas { get; set; }
            public Dispatcher Dispatcher => Canvas.Dispatcher;
            public void SetHitTestVisible(UIElement element) { }
            public BitmapSource CaptureGame() => null;
            public Rect? HearthstoneRect() => new Rect(0, 0, Canvas.ActualWidth, Canvas.ActualHeight);
        }

        private sealed class Shell : IHostShell
        {
            public bool IsHearthstoneRunning => false;
            public void BringHearthstoneToForeground() { }
            public string HostLanguage() => null;
            public bool? StartWithWindows { get { return null; } set { } }
            public string HearthstoneDataDirectory() => null;
            public string ToolkitFolder => null;
            public string MoveToolkit(string picked) => "";
        }

        public static int Run(string[] args)
        {
            int i = Array.IndexOf(args, "--alert-shot");
            if (args.Length < i + 3) return 2;
            string outFile = args[i + 1];
            string mode = args[i + 2];
            var log = new List<string>();
            try
            {
                PluginConfig.DataDirOverride = Shared.DataDir;
                var store = new HsbgCardLookup.Data.CardStore(); store.Load();
                HsbgCardLookup.Localization.Strings.SetLocale(null);
                log.Add("cards: " + store.LoadInfo);

                var config = new PluginConfig();
                var minions = store.Current.Where(c => c.CardType == "minion" && !string.IsNullOrEmpty(c.ExternalId)).Take(2).ToList();
                config.TrackedCardIds = minions.Select(c => c.Id).ToList();

                var canvas = new Canvas { Width = 1920, Height = 1080, Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x24, 0x30)), ClipToBounds = true };
                var window = new Window
                {
                    Content = canvas, Width = 1920, Height = 1080, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false, ShowActivated = false, Left = -30000, Top = -30000, WindowStartupLocation = WindowStartupLocation.Manual,
                };
                window.Show();
                HostServices.Use(null, null, new Surface { Canvas = canvas }, new Shell());
                log.Add("canvas: " + canvas.ActualWidth + "x" + canvas.ActualHeight);

                var alert = new TrackedShopAlert(config, store, c => { }, s => log.Add(s));
                var trinkets = store.Current.Where(c => c.CardType == "trinket" && !string.IsNullOrEmpty(c.ExternalId)).Take(3).ToList();
                log.Add("trinkets: " + string.Join(", ", trinkets.Select(c => c.DisplayName)));

                switch (mode)
                {
                    case "demo": alert.SetArranging(true); break;
                    case "icon": alert.ShowOffer(trinkets, "trinketOffer.alert", true); break;
                    case "strip": alert.ShowOffer(trinkets, "trinketOffer.alert", false); break;
                    case "expand":
                        alert.ShowOffer(trinkets, "trinketOffer.alert", true);
                        alert.SetOfferOpen(true);
                        break;
                    case "feedback": alert.ShowFeedback(minions.FirstOrDefault(), true); break;
                }

                // Let the alert's animation/measure settle, then look at what ended up on the canvas.
                var frame = new DispatcherFrame();
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                timer.Tick += (s, e) => { timer.Stop(); frame.Continue = false; };
                timer.Start();
                Dispatcher.PushFrame(frame);
                canvas.UpdateLayout();

                var child = canvas.Children.OfType<Border>().FirstOrDefault();
                if (child != null)
                    log.Add($"host: vis={child.Visibility} op={child.Opacity:F2} at=({Canvas.GetLeft(child):F0},{Canvas.GetTop(child):F0}) size={child.ActualWidth:F0}x{child.ActualHeight:F0} child={child.Child?.GetType().Name}");
                else log.Add("host: NOT ON THE CANVAS");
                log.Add("canvas children: " + canvas.Children.Count);

                var shot = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
                shot.Render(canvas);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(shot));
                using (var f = File.Create(outFile)) png.Save(f);
                return 0;
            }
            catch (Exception ex) { log.Add(ex.ToString()); return 1; }
            finally { File.WriteAllLines(outFile + ".log", log); }
        }
    }
}
