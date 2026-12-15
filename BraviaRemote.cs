using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BraviaRemote
{
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(18, 18, 20);
        public static readonly Color Surface = Color.FromArgb(32, 32, 36);
        public static readonly Color Hover = Color.FromArgb(44, 44, 50);
        public static readonly Color Pressed = Color.FromArgb(58, 58, 66);
        public static readonly Color Ink = Color.FromArgb(240, 240, 242);
        public static readonly Color Muted = Color.FromArgb(132, 132, 140);
        public static readonly Color Red = Color.FromArgb(235, 77, 75);
        public static readonly Color Green = Color.FromArgb(70, 200, 120);
        public static readonly Color Amber = Color.FromArgb(230, 170, 60);

        public static float K = 1f;
        public static int S(float v) { return (int)Math.Round(v * K); }

        static string iconFamily;
        public static Font Icon(float pt)
        {
            if (iconFamily == null)
            {
                var names = new InstalledFontCollection().Families.Select(f => f.Name).ToList();
                iconFamily = names.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
            }
            return new Font(iconFamily, pt);
        }

        public static Font Text(float pt, FontStyle style = FontStyle.Regular)
        {
            return new Font(style == FontStyle.Bold ? "Segoe UI Semibold" : "Segoe UI", pt, FontStyle.Regular);
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            radius = Math.Min(radius, Math.Min(r.Width, r.Height) / 2f);
            var d = radius * 2;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Prepare(Graphics g, Control c)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(c.Parent != null ? c.Parent.BackColor : Bg);
        }

        public static void Center(Graphics g, string text, Font f, Color c, RectangleF r)
        {
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(text, f, b, r, sf);
        }
    }

    static class Glyph
    {
        public const string Power = "", Home = "", Back = "", More = "";
        public const string Mute = "", Input = "", Play = "", Rewind = "", Forward = "";
        public const string Up = "", Down = "", Left = "", Right = "";
        public const string Plus = "", Minus = "", Keyboard = "", Chevron = "";
    }

    class FlatControl : Control
    {
        protected bool hover, down;
        public FlatControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Cursor = Cursors.Hand;
            BackColor = Theme.Bg;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected Color StateFill(Color normal) { return down ? Theme.Pressed : hover ? Theme.Hover : normal; }
    }

    class RoundButton : FlatControl
    {
        public string Icon, Caption;
        public Color IconColor = Theme.Ink;
        public float IconSize = 13f;
        public bool Pill;
        public bool Chevron;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Prepare(g, this);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var b = new SolidBrush(StateFill(Theme.Surface)))
            {
                if (Pill) using (var p = Theme.Round(r, r.Height / 2f)) g.FillPath(b, p);
                else g.FillEllipse(b, r);
            }
            if (Caption == null)
            {
                using (var f = Theme.Icon(IconSize)) Theme.Center(g, Icon, f, IconColor, new RectangleF(0, 1, Width, Height));
                return;
            }
            using (var f = Theme.Text(9.5f))
            {
                if (!Chevron) { Theme.Center(g, Caption, f, Theme.Ink, new RectangleF(0, 0, Width, Height)); return; }
                var w = g.MeasureString(Caption, f).Width;
                var gap = Theme.S(16);
                var x = (Width - w - gap) / 2f;
                using (var b = new SolidBrush(Theme.Ink)) g.DrawString(Caption, f, b, x, (Height - f.GetHeight(g)) / 2f);
                using (var fi = Theme.Icon(7.5f)) Theme.Center(g, Glyph.Chevron, fi, Theme.Muted, new RectangleF(x + w, 1, gap, Height));
            }
        }
    }

    class DPad : FlatControl
    {
        public Action<string> Press;
        string hot, pressed;

        string Part(Point p)
        {
            float cx = Width / 2f, cy = Height / 2f, dx = p.X - cx, dy = p.Y - cy;
            var dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist > Width / 2f) return null;
            if (dist < Width * 0.2f) return "Confirm";
            var a = Math.Atan2(dy, dx) * 180 / Math.PI;
            if (a >= -45 && a < 45) return "Right";
            if (a >= 45 && a < 135) return "Down";
            if (a >= -135 && a < -45) return "Up";
            return "Left";
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = Part(e.Location);
            if (p != hot) { hot = p; Invalidate(); }
            Cursor = p == null ? Cursors.Default : Cursors.Hand;
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hot = null; pressed = null; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = Part(e.Location); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            var p = Part(e.Location);
            if (p != null && p == pressed && Press != null) Press(p);
            pressed = null;
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Prepare(g, this);
            float size = Width - 1.5f, c = Width / 2f, inner = Width * 0.2f;
            var outer = new RectangleF(0.5f, 0.5f, size, size);
            using (var b = new SolidBrush(Theme.Surface)) g.FillEllipse(b, outer);

            var dirs = new[] { "Right", "Down", "Left", "Up" };
            for (int i = 0; i < 4; i++)
            {
                if (dirs[i] != hot && dirs[i] != pressed) continue;
                using (var b = new SolidBrush(dirs[i] == pressed ? Theme.Pressed : Theme.Hover))
                    g.FillPie(b, outer.X, outer.Y, outer.Width, outer.Height, -45 + i * 90, 90);
            }

            var okFill = pressed == "Confirm" ? Theme.Pressed : hot == "Confirm" ? Color.FromArgb(62, 62, 70) : Color.FromArgb(50, 50, 56);
            using (var ring = new SolidBrush(Theme.Bg)) g.FillEllipse(ring, c - inner - Theme.S(4), c - inner - Theme.S(4), (inner + Theme.S(4)) * 2, (inner + Theme.S(4)) * 2);
            using (var b = new SolidBrush(okFill)) g.FillEllipse(b, c - inner, c - inner, inner * 2, inner * 2);
            using (var f = Theme.Text(10f, FontStyle.Bold)) Theme.Center(g, "OK", f, Theme.Ink, new RectangleF(c - inner, c - inner, inner * 2, inner * 2));

            var mid = (c + inner) / 2f + Theme.S(4);
            var box = Theme.S(28);
            using (var f = Theme.Icon(11f))
            {
                Theme.Center(g, Glyph.Up, f, Theme.Ink, new RectangleF(c - box / 2f, c - mid - box / 2f, box, box));
                Theme.Center(g, Glyph.Down, f, Theme.Ink, new RectangleF(c - box / 2f, c + mid - box / 2f, box, box));
                Theme.Center(g, Glyph.Left, f, Theme.Ink, new RectangleF(c - mid - box / 2f, c - box / 2f, box, box));
                Theme.Center(g, Glyph.Right, f, Theme.Ink, new RectangleF(c + mid - box / 2f, c - box / 2f, box, box));
            }
        }
    }

    class Rocker : FlatControl
    {
        public string Caption;
        public Action OnUp, OnDown;
        int hot, pressed;
        readonly Timer repeat = new Timer();

        public Rocker()
        {
            repeat.Tick += (s, e) => { repeat.Interval = 140; Fire(pressed); };
        }

        int Part(Point p) { return p.Y < Height / 2 ? 1 : -1; }
        void Fire(int part) { if (part == 1 && OnUp != null) OnUp(); else if (part == -1 && OnDown != null) OnDown(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = Part(e.Location);
            if (p != hot) { hot = p; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hot = 0; pressed = 0; repeat.Stop(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            pressed = Part(e.Location);
            Fire(pressed);
            repeat.Interval = 450;
            repeat.Start();
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { repeat.Stop(); pressed = 0; base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Prepare(g, this);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.Round(r, r.Width / 2f))
            {
                using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, path);
                var active = pressed != 0 ? pressed : hot;
                if (active != 0)
                {
                    var state = g.Save();
                    g.SetClip(path);
                    g.IntersectClip(active == 1 ? new RectangleF(0, 0, Width, Height / 2f) : new RectangleF(0, Height / 2f, Width, Height / 2f));
                    using (var b = new SolidBrush(pressed != 0 ? Theme.Pressed : Theme.Hover)) g.FillRectangle(b, 0, 0, Width, Height);
                    g.Restore(state);
                }
            }
            using (var f = Theme.Icon(11f))
            {
                Theme.Center(g, Glyph.Plus, f, Theme.Ink, new RectangleF(0, 0, Width, Height * 0.36f));
                Theme.Center(g, Glyph.Minus, f, Theme.Ink, new RectangleF(0, Height * 0.64f, Width, Height * 0.36f));
            }
            using (var f = Theme.Text(8f)) Theme.Center(g, Caption, f, Theme.Muted, new RectangleF(0, 0, Width, Height));
        }
    }

    // Horizontal slider: fires Changed while dragging / scrolling; caller debounces writes.
    class Slider : FlatControl
    {
        public int Min, Max = 50, Value;
        public Action<int> Changed;
        public bool Dragging;

        void Set(int v)
        {
            v = Math.Max(Min, Math.Min(Max, v));
            if (v == Value) return;
            Value = v;
            Invalidate();
            if (Changed != null) Changed(v);
        }

        void Apply(int x)
        {
            float pad = Theme.S(10), t = (x - pad) / Math.Max(1f, Width - 2 * pad);
            t = Math.Max(0f, Math.Min(1f, t));
            Set(Min + (int)Math.Round(t * (Max - Min)));
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (Enabled) { Dragging = true; Capture = true; Apply(e.X); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (Dragging) Apply(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Dragging = false; Capture = false; base.OnMouseUp(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { if (Enabled) Set(Value + Math.Sign(e.Delta)); base.OnMouseWheel(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        public void Step(int d) { if (Enabled) Set(Value + d); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Prepare(g, this);
            float pad = Theme.S(10), cy = Height / 2f, th = Theme.S(4);
            float t = Max > Min ? (Value - Min) / (float)(Max - Min) : 0f;
            float x = pad + t * (Width - 2 * pad);
            using (var p = Theme.Round(new RectangleF(pad, cy - th / 2, Width - 2 * pad, th), th / 2))
            using (var b = new SolidBrush(Theme.Hover)) g.FillPath(b, p);
            var ink = Enabled ? Theme.Ink : Theme.Muted;
            if (x > pad)
                using (var p = Theme.Round(new RectangleF(pad, cy - th / 2, x - pad, th), th / 2))
                using (var b = new SolidBrush(ink)) g.FillPath(b, p);
            float r = (hover || Dragging) ? Theme.S(8) : Theme.S(7);
            using (var b = new SolidBrush(ink)) g.FillEllipse(b, x - r, cy - r, 2 * r, 2 * r);
        }
    }

    class Overlay : Control
    {
        public string Title = "Connecting to your TV", Detail = "";
        public bool Spinning = true;
        public readonly RoundButton Retry = new RoundButton { Caption = "Retry", Pill = true };
        public readonly RoundButton Wake = new RoundButton { Caption = "Wake TV", Pill = true };
        readonly Timer spin = new Timer { Interval = 16 };
        float angle;

        public Overlay()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            spin.Tick += (s, e) => { angle = (angle + 7) % 360; Invalidate(SpinnerRect()); };
            spin.Start();
            Controls.Add(Retry);
            Controls.Add(Wake);
        }

        Rectangle SpinnerRect()
        {
            var d = Theme.S(44);
            return new Rectangle((Width - d) / 2 - 2, Height / 2 - Theme.S(80) - 2, d + 4, d + 4);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int w = Theme.S(112), h = Theme.S(36), y = Height / 2 + Theme.S(40), gap = Theme.S(12);
            Retry.SetBounds(Width / 2 - w - gap / 2, y, w, h);
            Wake.SetBounds(Width / 2 + gap / 2, y, w, h);
        }

        public void Show(string title, string detail, bool spinning)
        {
            Title = title; Detail = detail; Spinning = spinning;
            Retry.Visible = Wake.Visible = !spinning;
            if (spinning) spin.Start(); else spin.Stop();
            Visible = true;
            BringToFront();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Theme.Bg);
            var sr = SpinnerRect();
            var circle = new RectangleF(sr.X + 4, sr.Y + 4, sr.Width - 8, sr.Height - 8);
            if (Spinning)
            {
                using (var track = new Pen(Theme.Surface, Theme.S(3))) g.DrawEllipse(track, circle);
                using (var arc = new Pen(Theme.Ink, Theme.S(3)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(arc, circle, angle, 90);
            }
            else
            {
                using (var f = Theme.Icon(22f)) Theme.Center(g, Glyph.Input, f, Theme.Muted, circle);
            }
            using (var f = Theme.Text(12f, FontStyle.Bold))
                Theme.Center(g, Title, f, Theme.Ink, new RectangleF(0, Height / 2f - Theme.S(20), Width, Theme.S(28)));
            using (var f = Theme.Text(9f))
            using (var b = new SolidBrush(Theme.Muted))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                g.DrawString(Detail, f, b, new RectangleF(Theme.S(30), Height / 2f + Theme.S(8), Width - Theme.S(60), Theme.S(36)), sf);
        }
    }

    class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Surface; } }
        public override Color MenuBorder { get { return Theme.Hover; } }
        public override Color MenuItemBorder { get { return Theme.Hover; } }
        public override Color MenuItemSelected { get { return Theme.Hover; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Surface; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Surface; } }
        public override Color SeparatorDark { get { return Theme.Hover; } }
    }

    // Live view of the TV: H.264 stream via adb screenrecord + ffmpeg (~0.3 s delay).
    // Falls back to repeated screenshots if ffmpeg is not available.
    class ScreenForm : Form
    {
        readonly Tv tv;
        readonly Func<bool> ready;
        readonly Timer tick = new Timer { Interval = 15 };
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly byte[] pixels = new byte[TvStream.FrameBytes];
        TvStream stream;
        bool snapshotMode, starting;
        Image frame;
        string error;
        bool paused, looksBlack;
        volatile bool busy;
        long shownFrame;
        int fps, fpsCount;
        DateTime lastFrame = DateTime.MinValue, lastTry = DateTime.MinValue, fpsSince = DateTime.Now, lastBlackCheck = DateTime.MinValue;

        static int S(float v) { return Theme.S(v); }

        public ScreenForm(Tv tv, Func<bool> ready)
        {
            this.tv = tv;
            this.ready = ready;
            Text = "TV screen";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(640), S(360) + S(34));
            MinimumSize = new Size(S(320), S(240));
            BackColor = Theme.Bg;
            ForeColor = Theme.Ink;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            menu.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
            menu.BackColor = Theme.Surface;
            menu.ForeColor = Theme.Ink;
            menu.Font = Theme.Text(9.5f);
            menu.ShowImageMargin = false;
            menu.Items.Add("Pause / resume   (Space)", null, (s, e) => TogglePause());
            menu.Items.Add("Restart stream   (F5)", null, (s, e) => Restart());
            menu.Items.Add("Copy image", null, (s, e) => { if (frame != null) Clipboard.SetImage(frame); });
            menu.Items.Add("Save image...", null, (s, e) => SaveFrame());
            foreach (ToolStripItem i in menu.Items) { i.ForeColor = Theme.Ink; i.Padding = new Padding(S(4), S(3), S(4), S(3)); }
            ContextMenuStrip = menu;

            MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) TogglePause(); };
            tick.Tick += (s, e) => Tick();
            Shown += (s, e) => tick.Start();
            FormClosed += (s, e) => { tick.Stop(); StopStream(); if (frame != null) frame.Dispose(); };
            Resize += (s, e) => { if (WindowState == FormWindowState.Minimized) StopStream(); };
        }

        Rectangle BarRect() { return new Rectangle(0, ClientSize.Height - S(34), ClientSize.Width, S(34)); }

        void TogglePause()
        {
            paused = !paused;
            if (paused) StopStream();
            Invalidate();
        }

        void Restart() { StopStream(); paused = false; snapshotMode = false; error = null; Invalidate(); }

        void StopStream()
        {
            if (stream != null) { stream.Stop(); stream = null; }
        }

        void Tick()
        {
            if (paused || WindowState == FormWindowState.Minimized) { Invalidate(BarRect()); return; }
            if (!ready()) { error = "Waiting for the remote to connect"; StopStream(); Invalidate(); return; }

            if (snapshotMode) { Grab(); Invalidate(BarRect()); return; }

            if (stream == null)
            {
                if (starting || (DateTime.Now - lastTry).TotalSeconds < 3) return;
                starting = true;
                lastTry = DateTime.Now;
                Task.Run(() =>
                {
                    try
                    {
                        var s = tv.CreateStream();
                        Ui(() =>
                        {
                            starting = false;
                            if (IsDisposed || paused) { if (s != null) s.Stop(); return; }
                            if (s == null) { snapshotMode = true; return; }
                            stream = s;
                            shownFrame = 0;
                            stream.Start();
                        });
                    }
                    catch (Exception ex) { Ui(() => { starting = false; error = ex.Message; Invalidate(); }); }
                });
                return;
            }

            var n = stream.FrameNo;
            if (n != shownFrame && n > 0)
            {
                stream.CopyLatest(pixels);
                shownFrame = n;
                ShowPixels();
                error = null;
                fpsCount++;
            }
            else if (stream.Error != null) error = stream.Error;

            if ((DateTime.Now - fpsSince).TotalSeconds >= 1) { fps = fpsCount; fpsCount = 0; fpsSince = DateTime.Now; Invalidate(BarRect()); }
        }

        void ShowPixels()
        {
            var bmp = frame as Bitmap;
            if (bmp == null || bmp.Width != TvStream.W || bmp.Height != TvStream.H)
            {
                if (frame != null) frame.Dispose();
                bmp = new Bitmap(TvStream.W, TvStream.H, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                frame = bmp;
            }
            var data = bmp.LockBits(new Rectangle(0, 0, TvStream.W, TvStream.H), System.Drawing.Imaging.ImageLockMode.WriteOnly, bmp.PixelFormat);
            try
            {
                for (int y = 0; y < TvStream.H; y++)
                    Marshal.Copy(pixels, y * TvStream.W * 4, data.Scan0 + y * data.Stride, TvStream.W * 4);
            }
            finally { bmp.UnlockBits(data); }
            lastFrame = DateTime.Now;
            if ((DateTime.Now - lastBlackCheck).TotalSeconds >= 1) { lastBlackCheck = DateTime.Now; looksBlack = IsBlack(bmp); }
            Invalidate();
        }

        // Fallback when ffmpeg is missing: one screenshot at a time (slow).
        void Grab()
        {
            if (busy || (DateTime.Now - lastTry).TotalMilliseconds < (error != null ? 5000 : 300)) return;
            busy = true;
            lastTry = DateTime.Now;
            Task.Run(() =>
            {
                try
                {
                    var img = Image.FromStream(new System.IO.MemoryStream(tv.Screenshot()));
                    var black = IsBlack(img);
                    Ui(() =>
                    {
                        var old = frame;
                        frame = img; looksBlack = black; error = null; lastFrame = DateTime.Now;
                        if (old != null) old.Dispose();
                        Invalidate();
                    });
                }
                catch (Exception ex) { Ui(() => { error = ex.Message; Invalidate(); }); }
                finally { busy = false; lastTry = DateTime.Now; }
            });
        }

        static bool IsBlack(Image img)
        {
            using (var small = new Bitmap(32, 18))
            {
                using (var g = Graphics.FromImage(small)) g.DrawImage(img, 0, 0, 32, 18);
                for (int y = 0; y < 18; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        var c = small.GetPixel(x, y);
                        if (c.R > 12 || c.G > 12 || c.B > 12) return false;
                    }
            }
            return true;
        }

        void Ui(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        void SaveFrame()
        {
            if (frame == null) return;
            using (var copy = new Bitmap(frame))
            using (var d = new SaveFileDialog { Filter = "PNG image|*.png", FileName = "TV " + lastFrame.ToString("yyyy-MM-dd HH.mm.ss") + ".png" })
                if (d.ShowDialog(this) == DialogResult.OK) copy.Save(d.FileName, System.Drawing.Imaging.ImageFormat.Png);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5) { Restart(); return true; }
            if (keyData == Keys.Space) { TogglePause(); return true; }
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Bg);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var bar = BarRect();
            var view = new Rectangle(0, 0, ClientSize.Width, bar.Y);

            if (frame != null)
            {
                float k = Math.Min((float)view.Width / frame.Width, (float)view.Height / frame.Height);
                int w = (int)(frame.Width * k), h = (int)(frame.Height * k);
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.DrawImage(frame, (view.Width - w) / 2, (view.Height - h) / 2, w, h);
                if (paused)
                    using (var shade = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillRectangle(shade, view);
            }
            string center = null;
            if (paused) center = "Paused  ·  click to resume";
            else if (frame == null) center = error ?? "Starting live view...";
            else if (looksBlack) center = "Screen looks black. Netflix, Prime Video and other\nprotected apps block screen capture, so this is expected there.";
            if (center != null)
                using (var f = Theme.Text(10.5f))
                using (var b = new SolidBrush(frame == null || paused ? Theme.Muted : Theme.Ink))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(center, f, b, view, sf);

            using (var b = new SolidBrush(Theme.Surface)) g.FillRectangle(b, bar);
            Color dot; string text;
            if (paused) { dot = Theme.Amber; text = "Paused"; }
            else if (error != null) { dot = Theme.Red; text = error; }
            else if (frame == null) { dot = Theme.Amber; text = "Connecting"; }
            else if (snapshotMode)
            {
                var age = (int)(DateTime.Now - lastFrame).TotalSeconds;
                dot = Theme.Amber;
                text = "Snapshot mode (install ffmpeg for live)  ·  " + (age < 1 ? "just now" : age + "s ago");
            }
            else
            {
                dot = Theme.Green;
                text = "Live  ·  " + fps + " fps";
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, S(14), bar.Y + (bar.Height - S(7)) / 2f, S(7), S(7));
            using (var f = Theme.Text(8.5f))
            {
                using (var b = new SolidBrush(Theme.Muted))
                using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.DrawString(text, f, b, new RectangleF(S(28), bar.Y, bar.Width - S(240), bar.Height), sf);
                    sf.Alignment = StringAlignment.Far;
                    g.DrawString("Click: pause   ·   Right-click: save", f, b, new RectangleF(0, bar.Y, bar.Width - S(14), bar.Height), sf);
                }
            }
        }
    }

    class RemoteForm : Form
    {
        const int W = 340, H = 812;
        static readonly string[] Kids = { "Hill Climb Racing", "Crossy Road", "Red Ball 4", "Subway Surfers", "BADLAND" };

        readonly Tv tv = new Tv();
        readonly Overlay overlay = new Overlay();
        readonly Label statusText = new Label();
        readonly Panel statusDot = new Panel();
        readonly TextBox input = new TextBox();
        readonly ContextMenuStrip kidsMenu = new ContextMenuStrip(), appsMenu = new ContextMenuStrip();
        readonly List<RoundButton> appChips = new List<RoundButton>();
        readonly Timer poll = new Timer { Interval = 4000 };
        readonly ToolTip tips = new ToolTip();
        volatile bool connected, connecting, polling;
        readonly Slider bright = new Slider();
        readonly Label brightValue = new Label();
        readonly object brightLock = new object();
        int brightPending = -1;
        DateTime brightTouched = DateTime.MinValue;

        // Coalesces slider moves: at most one setPictureQualitySettings in flight, always ending on the latest value.
        void QueueBrightness(int v)
        {
            brightTouched = DateTime.Now;
            lock (brightLock)
            {
                var idle = brightPending < 0;
                brightPending = v;
                if (!idle) return;
            }
            Run(() =>
            {
                while (true)
                {
                    int value;
                    lock (brightLock)
                    {
                        if (brightPending < 0) return;
                        value = brightPending;
                    }
                    try { tv.SetBrightness(value); }
                    catch { SetStatus("TV didn't accept brightness (try another picture mode)", Theme.Amber); }
                    lock (brightLock)
                    {
                        if (brightPending == value) { brightPending = -1; return; }
                    }
                }
            });
        }

        void UpdateBrightness()
        {
            int v, min, max;
            try
            {
                if (!tv.Brightness(out v, out min, out max)) { Ui(() => { bright.Enabled = false; brightValue.Text = "–"; }); return; }
            }
            catch { return; }
            Ui(() =>
            {
                if (bright.Dragging || brightPending >= 0 || (DateTime.Now - brightTouched).TotalSeconds < 3) return;
                bright.Min = min; bright.Max = max; bright.Value = v;
                bright.Enabled = true;
                bright.Invalidate();
                brightValue.Text = v.ToString();
            });
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        static int S(float v) { return Theme.S(v); }

        public RemoteForm()
        {
            Text = "Bravia Remote";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(W), S(H));
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Theme.Bg;
            ForeColor = Theme.Ink;
            KeyPreview = true;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            overlay.SetBounds(0, 0, S(W), S(H));
            overlay.Retry.Click += (s, e) => Connect();
            overlay.Wake.Click += (s, e) => WakeTv();
            Controls.Add(overlay);

            var title = new Label { Text = "BRAVIA", ForeColor = Theme.Ink, Font = Theme.Text(13f, FontStyle.Bold), AutoSize = true, BackColor = Theme.Bg };
            title.Location = new Point(S(24), S(18));
            Controls.Add(title);
            statusDot.SetBounds(S(26), S(51), S(7), S(7));
            statusDot.BackColor = Theme.Muted;
            var dotPath = new GraphicsPath(); dotPath.AddEllipse(0, 0, S(7), S(7));
            statusDot.Region = new Region(dotPath);
            Controls.Add(statusDot);
            statusText.SetBounds(S(38), S(45), S(170), S(20));
            statusText.ForeColor = Theme.Muted;
            statusText.Font = Theme.Text(8.5f);
            Controls.Add(statusText);

            var power = Circle(Glyph.Power, "Power", 272, 18, 44, TogglePower);
            power.IconColor = Theme.Red;
            Circle("", "See TV screen (S)", 220, 18, 44, ShowScreen).IconSize = 12f;

            var pad = new DPad { Press = SendKey };
            pad.SetBounds(S(60), S(84), S(220), S(220));
            Controls.Add(pad);

            Circle(Glyph.Back, "Back", 66, 322, 52, () => SendKey("Return"));
            Circle(Glyph.Home, "Home", 144, 322, 52, () => SendKey("Home"));
            Circle(Glyph.More, "Options", 222, 322, 52, () => SendKey("ActionMenu"));

            var vol = new Rocker { Caption = "VOL", OnUp = () => SendKey("VolumeUp"), OnDown = () => SendKey("VolumeDown") };
            vol.SetBounds(S(40), S(396), S(60), S(132));
            Controls.Add(vol);
            var ch = new Rocker { Caption = "CH", OnUp = () => SendKey("ChannelUp"), OnDown = () => SendKey("ChannelDown") };
            ch.SetBounds(S(240), S(396), S(60), S(132));
            Controls.Add(ch);
            Circle(Glyph.Mute, "Mute", 146, 404, 48, () => SendKey("Mute"));
            Circle(Glyph.Input, "Input", 146, 472, 48, () => SendKey("Input"));

            Circle(Glyph.Rewind, "Rewind", 90, 548, 46, () => SendKey("Rewind")).IconSize = 11f;
            Circle(Glyph.Play, "Play / Pause", 147, 548, 46, () => SendKey("PlayPause")).IconSize = 11f;
            Circle(Glyph.Forward, "Fast forward", 204, 548, 46, () => SendKey("Forward")).IconSize = 11f;

            var sun = new Label { Text = "", Font = Theme.Icon(12f), ForeColor = Theme.Muted, BackColor = Theme.Bg, TextAlign = ContentAlignment.MiddleCenter };
            sun.SetBounds(S(22), S(608), S(28), S(34));
            tips.SetToolTip(sun, "TV brightness  ( [ and ] keys )");
            Controls.Add(sun);
            bright.SetBounds(S(52), S(608), S(228), S(34));
            bright.Enabled = false;
            bright.Changed = v => { brightValue.Text = v.ToString(); QueueBrightness(v); };
            tips.SetToolTip(bright, "TV brightness  ( [ and ] keys )");
            Controls.Add(bright);
            brightValue.SetBounds(S(282), S(608), S(36), S(34));
            brightValue.Font = Theme.Text(9.5f);
            brightValue.ForeColor = Theme.Muted;
            brightValue.BackColor = Theme.Bg;
            brightValue.TextAlign = ContentAlignment.MiddleRight;
            brightValue.Text = "–";
            Controls.Add(brightValue);

            var quick = new[] { "YouTube", "Netflix", "Prime Video" };
            for (int i = 0; i < quick.Length; i++)
            {
                var name = quick[i];
                var chip = Chip(quick[i], 24 + i * 100, 662, 92, () => Launch(name));
                appChips.Add(chip);
            }
            Chip("Kids games", 24, 704, 142, null, true).Click += (s, e) => ShowMenu(kidsMenu, (Control)s);
            Chip("All apps", 174, 704, 142, null, true).Click += (s, e) => ShowMenu(appsMenu, (Control)s);
            foreach (var m in new[] { kidsMenu, appsMenu })
            {
                m.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
                m.BackColor = Theme.Surface;
                m.ForeColor = Theme.Ink;
                m.Font = Theme.Text(9.5f);
                m.ShowImageMargin = false;
            }

            var field = new FieldPanel();
            field.SetBounds(S(24), S(754), S(292), S(40));
            Controls.Add(field);
            var kb = new Label { Text = Glyph.Keyboard, Font = Theme.Icon(11f), ForeColor = Theme.Muted, BackColor = Theme.Surface, TextAlign = ContentAlignment.MiddleCenter };
            kb.SetBounds(S(10), 0, S(24), S(40));
            field.Controls.Add(kb);
            input.BorderStyle = BorderStyle.None;
            input.BackColor = Theme.Surface;
            input.ForeColor = Theme.Ink;
            input.Font = Theme.Text(10f);
            input.SetBounds(S(40), S(11), S(240), S(20));
            input.HandleCreated += (s, e) => SendMessage(input.Handle, 0x1501, (IntPtr)1, "Type on TV, press Enter");
            input.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendTyped(); }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; ActiveControl = null; }
            };
            field.Controls.Add(input);
            field.Click += (s, e) => input.Focus();

            overlay.BringToFront();
            poll.Tick += (s, e) => RefreshStatus();
            Shown += (s, e) => Connect();
        }

        class FieldPanel : Panel
        {
            public FieldPanel()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Theme.Surface;
                Cursor = Cursors.IBeam;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Theme.Bg);
                using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Height / 2f))
                using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, p);
            }
        }

        ScreenForm screen;

        void ShowScreen()
        {
            if (screen == null || screen.IsDisposed)
            {
                screen = new ScreenForm(tv, () => connected);
                screen.StartPosition = FormStartPosition.Manual;
                var area = Screen.FromControl(this).WorkingArea;
                var x = Right + S(8);
                if (x + screen.Width > area.Right) x = Math.Max(area.Left, Left - screen.Width - S(8));
                screen.Location = new Point(x, Top);
                screen.Show(this);
            }
            else { screen.WindowState = FormWindowState.Normal; screen.Activate(); }
        }

        RoundButton Circle(string icon, string tip, int x, int y, int d, Action click)
        {
            var b = new RoundButton { Icon = icon };
            b.SetBounds(S(x), S(y), S(d), S(d));
            b.Click += (s, e) => click();
            tips.SetToolTip(b, tip);
            Controls.Add(b);
            return b;
        }

        RoundButton Chip(string caption, int x, int y, int w, Action click, bool chevron = false)
        {
            var b = new RoundButton { Caption = caption, Pill = true, Chevron = chevron };
            b.SetBounds(S(x), S(y), S(w), S(34));
            if (click != null) b.Click += (s, e) => click();
            Controls.Add(b);
            return b;
        }

        void ShowMenu(ContextMenuStrip menu, Control anchor)
        {
            if (menu.Items.Count == 0) return;
            menu.Show(anchor, new Point(0, anchor.Height + S(4)));
        }

        void Ui(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        void SetStatus(string text, Color dot)
        {
            Ui(() => { statusText.Text = text; statusDot.BackColor = dot; });
        }

        void Connect()
        {
            if (connecting) return;
            connecting = true;
            connected = false;
            poll.Stop();
            overlay.Show("Connecting to your TV", "Reaching your Bravia over Wi-Fi", true);
            Task.Run(() =>
            {
                try
                {
                    tv.LoadSettings();
                    var found = tv.Discover(msg => Ui(() => overlay.Show("Connecting to your TV", msg, true)));
                    if (!found)
                    {
                        Ui(() => overlay.Show("TV not found", "Make sure the TV is on and connected to the same Wi-Fi as this PC.", false));
                        return;
                    }
                    tv.LoadCodes();
                    try { tv.LoadApps(); } catch { }
                    connected = true;
                    Ui(() =>
                    {
                        BuildMenus();
                        overlay.Visible = false;
                        poll.Start();
                    });
                    RefreshStatus();
                }
                finally { connecting = false; }
            });
        }

        void BuildMenus()
        {
            kidsMenu.Items.Clear();
            appsMenu.Items.Clear();
            foreach (var title in Kids.Where(t => FindApp(t) != null))
            {
                var t = title;
                kidsMenu.Items.Add(t == "BADLAND" ? "Badland" : t, null, (s, e) => Launch(t));
            }
            foreach (var app in tv.AppList)
            {
                var t = app.Key;
                appsMenu.Items.Add(t, null, (s, e) => Launch(t));
            }
            foreach (ToolStripItem item in kidsMenu.Items.Cast<ToolStripItem>().Concat(appsMenu.Items.Cast<ToolStripItem>()))
            {
                item.ForeColor = Theme.Ink;
                item.Padding = new Padding(S(4), S(3), S(4), S(3));
            }
            foreach (var chip in appChips) chip.Enabled = FindApp(chip.Caption) != null;
        }

        void RefreshStatus()
        {
            if (polling || !connected) return;
            polling = true;
            Task.Run(() =>
            {
                try
                {
                    if (tv.PowerStatus() != "active") { SetStatus("Standby", Theme.Amber); return; }
                    int vol; bool mute;
                    tv.Volume(out vol, out mute);
                    SetStatus(mute ? "On  ·  Muted" : "On  ·  Volume " + vol, Theme.Green);
                    UpdateBrightness();
                }
                catch
                {
                    connected = false;
                    Ui(() =>
                    {
                        poll.Stop();
                        overlay.Show("Reconnecting", "Lost contact with the TV", true);
                        Connect();
                    });
                }
                finally { polling = false; }
            });
        }

        void Run(Action work)
        {
            if (!connected) return;
            Task.Run(() =>
            {
                try { work(); }
                catch (Exception ex) { SetStatus(ex.Message, Theme.Red); }
            });
        }

        void SendKey(string name)
        {
            Run(() =>
            {
                tv.SendKey(name);
                if (name.StartsWith("Volume") || name == "Mute") { System.Threading.Thread.Sleep(300); RefreshStatus(); }
            });
        }

        void TogglePower()
        {
            Run(() =>
            {
                var on = tv.PowerStatus() == "active";
                tv.SetPower(!on);
                SetStatus(on ? "Turning off" : "Turning on", Theme.Amber);
                System.Threading.Thread.Sleep(2500);
                RefreshStatus();
            });
        }

        void WakeTv()
        {
            overlay.Show("Waking the TV", "This can take up to 20 seconds", true);
            Task.Run(() =>
            {
                try { tv.WakeOnLan(); } catch { }
                try { if (!string.IsNullOrEmpty(tv.Ip)) tv.SetPower(true); } catch { }
                System.Threading.Thread.Sleep(6000);
                Ui(Connect);
            });
        }

        string FindApp(string title)
        {
            return tv.AppList.FirstOrDefault(a => string.Equals(a.Key, title, StringComparison.OrdinalIgnoreCase)).Value;
        }

        void Launch(string title)
        {
            var uri = FindApp(title);
            if (uri == null) return;
            SetStatus("Opening " + (title == "BADLAND" ? "Badland" : title), Theme.Green);
            Run(() => { tv.LaunchApp(uri); System.Threading.Thread.Sleep(1500); RefreshStatus(); });
        }

        void SendTyped()
        {
            var text = input.Text;
            if (text.Length == 0) return;
            Run(() =>
            {
                try
                {
                    tv.SendText(text);
                    Ui(() => input.Clear());
                    SetStatus("Typed on TV", Theme.Green);
                }
                catch { SetStatus("Open a search box on the TV first", Theme.Amber); }
            });
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!connected || overlay.Visible || ActiveControl == input) return base.ProcessCmdKey(ref msg, keyData);
            string key = null;
            switch (keyData)
            {
                case Keys.Up: key = "Up"; break;
                case Keys.Down: key = "Down"; break;
                case Keys.Left: key = "Left"; break;
                case Keys.Right: key = "Right"; break;
                case Keys.Enter: key = "Confirm"; break;
                case Keys.Escape: case Keys.Back: key = "Return"; break;
                case Keys.H: key = "Home"; break;
                case Keys.Oemplus: case Keys.Add: key = "VolumeUp"; break;
                case Keys.OemMinus: case Keys.Subtract: key = "VolumeDown"; break;
                case Keys.M: key = "Mute"; break;
                case Keys.Space: key = "PlayPause"; break;
                case Keys.PageUp: key = "ChannelUp"; break;
                case Keys.PageDown: key = "ChannelDown"; break;
                case Keys.I: key = "Input"; break;
                case Keys.T: input.Focus(); return true;
                case Keys.S: ShowScreen(); return true;
                case Keys.OemOpenBrackets: bright.Step(-1); return true;
                case Keys.OemCloseBrackets: bright.Step(1); return true;
            }
            if (key == null) return base.ProcessCmdKey(ref msg, keyData);
            SendKey(key);
            return true;
        }

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Theme.K = g.DpiX / 96f;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new RemoteForm());
        }
    }
}
