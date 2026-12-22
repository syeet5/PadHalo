using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace PadHalo
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Loc.LoadExtensions();
            if (args.Length >= 2 && string.Equals(args[0], "--render-preview", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    float scale = 2f;
                    if (args.Length >= 3)
                    {
                        float.TryParse(args[2], System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out scale);
                        if (scale <= 0f) scale = 2f;
                    }
                    ControllerStyle style = ControllerStyle.Xbox;
                    if (args.Length >= 4)
                    {
                        Enum.TryParse<ControllerStyle>(args[3], true, out style);
                    }
                    HudSize size = HudSize.Medium;
                    if (args.Length >= 5)
                    {
                        Enum.TryParse<HudSize>(args[4], true, out size);
                    }
                    Color baseColor = HudPalette.DefaultBaseColor;
                    Color pressedColor = HudPalette.DefaultPressedColor;
                    if (args.Length >= 6) HudPalette.TryParseHex(args[5], out baseColor);
                    if (args.Length >= 7) HudPalette.TryParseHex(args[6], out pressedColor);
                    DpadShape dpadShape = DpadShape.Chevron;
                    if (args.Length >= 8) Enum.TryParse<DpadShape>(args[7], true, out dpadShape);
                    RenderPreview(args[1], scale, style, size, baseColor, pressedColor, dpadShape);
                    return 0;
                }
                catch (Exception ex)
                {
                    AppLog.Write("Preview render failed: " + ex);
                    return 2;
                }
            }

            bool demo = false;
            bool quiet = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--demo", StringComparison.OrdinalIgnoreCase))
                {
                    demo = true;
                }
                if (string.Equals(args[i], "--quiet", StringComparison.OrdinalIgnoreCase))
                {
                    quiet = true;
                }
            }

            string instanceBase = demo
                ? @"Local\PadHalo.ControllerHud.Demo"
                : @"Local\PadHalo.ControllerHud";
            string mutexName = instanceBase + ".SingleInstance";
            string signalName = instanceBase + ".OpenSettings";
            bool createdNew;
            using (Mutex mutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // A second launch simply brings up the already-running app's settings.
                    try
                    {
                        using (EventWaitHandle signal = EventWaitHandle.OpenExisting(signalName))
                        {
                            signal.Set();
                        }
                    }
                    catch
                    {
                    }
                    return 0;
                }

                EventWaitHandle openSettingsSignal = new EventWaitHandle(
                    false, EventResetMode.AutoReset, signalName);
                TrayApplicationContext context = null;
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    Application.ThreadException += OnThreadException;
                    context = new TrayApplicationContext(demo, openSettingsSignal, !quiet);
                    Application.Run(context);
                    return 0;
                }
                catch (Exception ex)
                {
                    AppLog.Write("Fatal error: " + ex);
                    try
                    {
                        MessageBox.Show(Loc.F("err.fatal", ex.Message, AppPaths.LogFile),
                            "PadHalo", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    catch
                    {
                    }
                    return 1;
                }
                finally
                {
                    if (context != null)
                    {
                        context.Dispose();
                    }
                    openSettingsSignal.Dispose();
                    try
                    {
                        mutex.ReleaseMutex();
                    }
                    catch
                    {
                    }
                }
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            AppLog.Write("UI exception: " + e.Exception);
            MessageBox.Show(Loc.F("err.ui", e.Exception.Message, AppPaths.LogFile),
                "PadHalo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static void RenderPreview(string filePath, float scale, ControllerStyle style, HudSize size,
            Color baseColor, Color pressedColor, DpadShape dpadShape)
        {
            using (Bitmap hud = HudRenderer.Render(HudRenderer.CreateDemoState(), style,
                       HudLayout.CreateDefault(), scale * HudGeometry.SizeFactor(size), baseColor, pressedColor,
                       TriggerDisplayMode.Percent, dpadShape))
            using (Bitmap canvas = new Bitmap(hud.Width, hud.Height, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(canvas))
            using (LinearGradientBrush backdrop = new LinearGradientBrush(
                       new RectangleF(0, 0, canvas.Width, canvas.Height),
                       Color.FromArgb(255, 38, 29, 26),
                       Color.FromArgb(255, 10, 14, 18),
                       35f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.FillRectangle(backdrop, 0, 0, canvas.Width, canvas.Height);
                g.DrawImage(hud, 0, 0, hud.Width, hud.Height);

                string directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                canvas.Save(filePath, ImageFormat.Png);
            }
        }
    }
}
