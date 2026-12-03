using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NoNoStandalone
{
    internal sealed class PanelStartupAnimation : Form
    {
        private const int Diameter = 124;
        private const int RotationMilliseconds = 1150;
        private const int ExTransparent = 0x00000020;
        private const int ExToolWindow = 0x00000080;
        private const int ExNoActivate = 0x08000000;
        private const uint GetClientAreaAnimation = 0x1042;

        private readonly Timer frameTimer = new Timer { Interval = 16 };
        private readonly Stopwatch rotation = new Stopwatch();
        private readonly bool animate;
        private readonly float scale;
        private readonly Bitmap avatar;
        private readonly Bitmap surface;
        private Point center;

        public PanelStartupAnimation(Point center, int dpi, bool animate)
        {
            this.center = center;
            this.animate = animate;
            scale = dpi / 96f;
            int size = (int)Math.Round(Diameter * scale);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(size, size);
            Location = SurfaceLocation;
            using (Stream stream = typeof(PanelStartupAnimation).Assembly
                .GetManifestResourceStream("panel.assets.pet-idle.png"))
            using (var image = new Bitmap(stream))
                avatar = new Bitmap(image);
            surface = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            frameTimer.Tick += delegate
            {
                try { PaintFrame(); }
                catch (Exception ex)
                {
                    ProgramLog.Write("Panel loading animation", ex);
                    Close();
                }
            };
        }

        public static bool MotionEnabled
        {
            get
            {
                return !SystemParametersInfo(GetClientAreaAnimation, 0, out bool enabled, 0) || enabled;
            }
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams settings = base.CreateParams;
                settings.ExStyle |= NativeMethods.WS_EX_LAYERED | ExTransparent | ExToolWindow | ExNoActivate;
                return settings;
            }
        }

        private Point SurfaceLocation => new Point(center.X - ClientSize.Width / 2, center.Y - ClientSize.Height / 2);

        public void Start()
        {
            PaintFrame();
            Show();
            if (animate)
            {
                rotation.Start();
                frameTimer.Start();
            }
        }

        public void MoveTo(Point position)
        {
            if (IsDisposed || position == center) return;
            center = position;
            Location = SurfaceLocation;
        }

        private void PaintFrame()
        {
            using (Graphics graphics = Graphics.FromImage(surface))
            {
                graphics.Clear(Color.Transparent);
                graphics.ScaleTransform(scale, scale);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                using (var track = new Pen(Color.FromArgb(0x36, 0x54, 0x5a)))
                    graphics.DrawEllipse(track, .5f, .5f, Diameter - 1, Diameter - 1);
                float phase = (float)((rotation.Elapsed.TotalMilliseconds % RotationMilliseconds) * 360 / RotationMilliseconds);
                using (var accent = new Pen(Color.FromArgb(0x72, 0xe6, 0xdb), 2f))
                    graphics.DrawArc(accent, 1, 1, Diameter - 2, Diameter - 2, 155 + phase, 180);
                // Same artwork and content box as the design's 78 脳 84 CSS pixel image.
                graphics.DrawImage(avatar, new Rectangle(23, 20, 78, 84));
            }

            IntPtr bitmap = NativeMethods.CreateLayeredBitmapHandle(surface);
            try { NativeMethods.UpdateLayeredBitmap(Handle, bitmap, surface.Size, SurfaceLocation); }
            finally { NativeMethods.DeleteLayeredBitmapHandle(bitmap); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                frameTimer.Dispose();
                surface?.Dispose();
                avatar?.Dispose();
            }
            base.Dispose(disposing);
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(uint action, uint parameter,
            [MarshalAs(UnmanagedType.Bool)] out bool value, uint flags);
    }

    internal sealed class PanelStartupHandoff : Form
    {
        private IntPtr bitmap;
        private readonly Rectangle destination;
        public PanelStartupHandoff(IntPtr frame, Rectangle destination)
        {
            this.destination = destination;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = destination;
            bitmap = frame;
        }

        public static IntPtr CreateFrame(Stream stream, Size size, int dpi)
        {
            using (var image = new Bitmap(stream))
            {
                var colors = new System.Collections.Generic.HashSet<int>();
                for (int y = 1; y < 24 && colors.Count < 12; y++)
                    for (int x = 1; x < 36 && colors.Count < 12; x++)
                        colors.Add(image.GetPixel(x * image.Width / 36, y * image.Height / 24).ToArgb());
                if (colors.Count < 12)
                    throw new InvalidDataException("The panel's first captured frame has no rendered content.");

                using (var buffer = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
                using (Graphics graphics = Graphics.FromImage(buffer))
                using (var clip = new GraphicsPath())
                {
                    int diameter = (20 * dpi + 48) / 96;
                    int right = size.Width - diameter;
                    int bottom = size.Height - diameter;
                    clip.AddArc(0, 0, diameter, diameter, 180, 90);
                    clip.AddArc(right, 0, diameter, diameter, 270, 90);
                    clip.AddArc(right, bottom, diameter, diameter, 0, 90);
                    clip.AddArc(0, bottom, diameter, diameter, 90, 90);
                    clip.CloseFigure();
                    graphics.SetClip(clip);
                    graphics.DrawImage(image, new Rectangle(Point.Empty, size));
                    return NativeMethods.CreateLayeredBitmapHandle(buffer);
                }
            }
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams settings = base.CreateParams;
                settings.ExStyle |= NativeMethods.WS_EX_LAYERED | 0x20 | 0x80 | 0x08000000;
                return settings;
            }
        }

        public void PlaceAbove(IntPtr panel)
        {
            const uint noSizeMoveOrActivation = 0x0013;
            if (!SetWindowPos(panel, Handle, 0, 0, 0, 0, noSizeMoveOrActivation))
                throw new System.ComponentModel.Win32Exception();
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        public void ShowFrame()
        {
            NativeMethods.UpdateLayeredBitmap(Handle, bitmap, destination.Size, destination.Location);
            Show();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && bitmap != IntPtr.Zero)
            {
                NativeMethods.DeleteLayeredBitmapHandle(bitmap);
                bitmap = IntPtr.Zero;
            }
            base.Dispose(disposing);
        }
    }

}
