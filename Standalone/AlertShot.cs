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
                // --lang <web code> renders the shot in that language (dev only; the real host follows the game).
                int li = Array.IndexOf(args, "--lang");
                HsbgCardLookup.Localization.Strings.SetLocale(li >= 0 && li + 1 < args.Length ? args[li + 1] : null);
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
                    case "codex-fold":
                        {
                            var codex = new CodexPanel(store, config, c => log.Add("open: " + c.DisplayName), s2 => log.Add(s2));
                            codex.Show();
                            break;
                        }
                    case "codex":
                    case "codex-trinkets":
                    case "codex-anomalies":
                    case "codex-timewarp":
                        {
                            var codex = new CodexPanel(store, config, c => log.Add("open: " + c.DisplayName), s2 => log.Add(s2));
                            codex.Show();
                            codex.OpenTab(mode == "codex" ? 0 : mode == "codex-trinkets" ? 1 : mode == "codex-anomalies" ? 2 : 3);
                            // --filter <deathrattle|battlecry|endofturn|avenge|divineshield|spellcraft>
                            int fi = Array.IndexOf(args, "--filter");
                            if (fi >= 0 && fi + 1 < args.Length) codex.SetFilter(args[fi + 1]);
                            // --turn <n>  (0 = every turn)
                            int ti = Array.IndexOf(args, "--turn");
                            if (ti >= 0 && ti + 1 < args.Length) codex.SetTurn(int.Parse(args[ti + 1], System.Globalization.CultureInfo.InvariantCulture));
                            break;
                        }
                    case "marker":
                        {
                            // The Dark Gift marker wears a real gift's art — the same card the panel
                            // lists first. Rendered away from the game to check that it lands, and
                            // that the art is cut to the disc.
                            var gift = store.All.FirstOrDefault(c => c.Categories != null && c.Categories.Contains("darkgift"));
                            log.Add("gift: " + (gift == null ? "none" : gift.DisplayName));
                            var marker = new DarkGiftMarker(s => log.Add(s));
                            marker.SetCard(gift);
                            marker.SetVisible(true);
                            break;
                        }
                }

                // Let the alert's animation/measure settle, then look at what ended up on the canvas.
                var frame = new DispatcherFrame();
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2500) };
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

                // Optional magnified crop, for looking at a 38px marker on a 1080p canvas:
                //   --zoom <x> <y> <w> <h> <factor>
                int zi = Array.IndexOf(args, "--zoom");
                if (zi > 0 && zi + 5 < args.Length)
                    try
                    {
                        double zx = double.Parse(args[zi + 1]), zy = double.Parse(args[zi + 2]);
                        double zw = double.Parse(args[zi + 3]), zh = double.Parse(args[zi + 4]);
                        double k = double.Parse(args[zi + 5]);
                        // Render at dpi*k rather than stretching a bitmap: the crop is re-rasterised from
                        // the vector tree, so a 2x shot shows what the glyphs really look like. Stretching
                        // (what this used to do) blurs every edge and made honest text look broken.
                        var dv = new DrawingVisual();
                        using (var dc = dv.RenderOpen())
                            dc.DrawRectangle(
                                new VisualBrush(canvas)
                                {
                                    Viewbox = new Rect(zx, zy, zw, zh), ViewboxUnits = BrushMappingMode.Absolute,
                                    Stretch = Stretch.Fill
                                },
                                null, new Rect(0, 0, zw, zh));
                        var zr = new RenderTargetBitmap((int)(zw * k), (int)(zh * k), 96 * k, 96 * k, PixelFormats.Pbgra32);
                        zr.Render(dv);
                        var zp = new PngBitmapEncoder();
                        zp.Frames.Add(BitmapFrame.Create(zr));
                        using (var f = File.Create(Path.Combine(Path.GetDirectoryName(outFile), Path.GetFileNameWithoutExtension(outFile) + "_zoom.png")))
                            zp.Save(f);
                        log.Add($"zoom: ({zx},{zy},{zw},{zh}) x{k}");
                    }
                    catch (Exception ex) { log.Add("zoom failed: " + ex.Message); }
                return 0;
            }
            catch (Exception ex) { log.Add(ex.ToString()); return 1; }
            finally { File.WriteAllLines(outFile + ".log", log); }
        }
    }
}
