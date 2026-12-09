using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace NosNard.Sugrob;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class AppSettings
{
    public bool DesktopSnow { get; set; } = true;
    public bool DesktopGarland { get; set; } = true;
    public int SnowAmount { get; set; } = 65;
    public int SnowSpeed { get; set; } = 50;
    public HashSet<string> SnowWindows { get; set; } = new();
    public HashSet<string> GarlandWindows { get; set; } = new();
    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "NosNard", "Sugrob", "settings.json");
    public static AppSettings Load()
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}

internal sealed class MainForm : Form
{
    readonly AppSettings settings = AppSettings.Load();
    readonly FlowLayoutPanel windowList = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    readonly System.Windows.Forms.Timer refresh = new() { Interval = 1800 };
    readonly List<OverlayForm> overlays = new();
    readonly NotifyIcon tray = new();
    CheckBox desktopSnow = new() { Text = "Снег на рабочем столе", AutoSize = true };
    CheckBox desktopGarland = new() { Text = "Гирлянда на рабочем столе", AutoSize = true };
    TrackBar amount = new() { Minimum = 5, Maximum = 180, TickFrequency = 25, Width = 310 };
    TrackBar speed = new() { Minimum = 10, Maximum = 100, TickFrequency = 10, Width = 310 };
    Label status = new() { AutoSize = true, ForeColor = Color.LightGreen };

    public MainForm()
    {
        Text = "Nos Nard — Sugrob";
        Width = 760; Height = 680; MinimumSize = new Size(650, 540);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(25, 20, 43); ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildUi();
        desktopSnow.Checked = settings.DesktopSnow;
        desktopGarland.Checked = settings.DesktopGarland;
        amount.Value = settings.SnowAmount; speed.Value = settings.SnowSpeed;
        desktopSnow.CheckedChanged += (_,_) => SaveAndApply();
        desktopGarland.CheckedChanged += (_,_) => SaveAndApply();
        amount.ValueChanged += (_,_) => SaveAndApply();
        speed.ValueChanged += (_,_) => SaveAndApply();
        refresh.Tick += (_,_) => RefreshWindows();
        refresh.Start();
        tray.Icon = SystemIcons.Application;
        tray.Text = "Nos Nard — Sugrob";
        tray.Visible = true;
        tray.DoubleClick += (_,_) => { Show(); WindowState = FormWindowState.Normal; Activate(); };
        tray.ContextMenuStrip = new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Открыть", null, (_,_) => { Show(); WindowState = FormWindowState.Normal; });
        tray.ContextMenuStrip.Items.Add("Выход", null, (_,_) => Close());
        RefreshWindows();
        ApplyOverlays();
    }

    void BuildUi()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = BackColor, Padding = new Padding(0) };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 94));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        var header = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 12, 16, 8) };
        var title = new Label { Text = "❄  NOS NARD — SUGROB", Font = new Font("Segoe UI", 19, FontStyle.Bold), AutoSize = true, ForeColor = Color.White, Location = new Point(18, 8) };
        var sub = new Label { Text = "Зимнее оформление рабочего стола и окон Windows", AutoSize = true, ForeColor = Color.Silver, Location = new Point(20, 52) };
        header.Controls.Add(title); header.Controls.Add(sub);

        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(16, 7) };
        var home = new TabPage("Рабочий стол") { BackColor = BackColor, ForeColor = ForeColor, AutoScroll = true };
        var p = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(24), AutoSize = true };
        p.Controls.Add(desktopSnow); p.Controls.Add(desktopGarland);
        p.Controls.Add(new Label { Text = "Количество снежинок", AutoSize = true, Padding = new Padding(0, 18, 0, 0) }); p.Controls.Add(amount);
        p.Controls.Add(new Label { Text = "Скорость снегопада", AutoSize = true, Padding = new Padding(0, 8, 0, 0) }); p.Controls.Add(speed);
        var actions = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Margin = new Padding(0, 18, 0, 0) };
        var enableAll = new Button { Text = "Включить зимние эффекты", AutoSize = true, BackColor = Color.FromArgb(105, 75, 170), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Padding = new Padding(8, 5, 8, 5) };
        enableAll.Click += (_, _) => { desktopSnow.Checked = true; desktopGarland.Checked = true; };
        actions.Controls.Add(enableAll);
        p.Controls.Add(actions);
        p.Controls.Add(new Label { Text = "Настройки сохраняются автоматически. Для снега на отдельных окнах открой вкладку «Окна».", AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = Color.LightGray, Padding = new Padding(0, 16, 0, 0) });
        home.Controls.Add(p);

        var windows = new TabPage("Окна") { BackColor = BackColor, ForeColor = ForeColor };
        var winRoot = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(8) };
        winRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        winRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var instruction = new Label { Text = "Выбери снег или гирлянду для нужных открытых окон:", AutoSize = true, ForeColor = Color.White, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0) };
        windowList.Dock = DockStyle.Fill;
        winRoot.Controls.Add(instruction, 0, 0); winRoot.Controls.Add(windowList, 0, 1);
        windows.Controls.Add(winRoot);

        tabs.TabPages.Add(home); tabs.TabPages.Add(windows);
        var footer = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 8, 8, 4) };
        status.Text = "● Эффекты готовы · настройки сохраняются";
        footer.Controls.Add(status);

        root.Controls.Add(header, 0, 0); root.Controls.Add(tabs, 0, 1); root.Controls.Add(footer, 0, 2);
        Controls.Add(root);
    }

    void RefreshWindows()
    {
        var found = Native.EnumAppWindows().Where(x => x.Handle != Handle && x.Title.Length > 1).ToList();
        var existing = windowList.Controls.OfType<WindowRow>().ToDictionary(x => x.Key, x => x);
        foreach (var item in found)
        {
            if (existing.ContainsKey(item.Key)) continue;
            var row = new WindowRow(item.Key, item.Title,
                settings.SnowWindows.Contains(item.Key), settings.GarlandWindows.Contains(item.Key),
                (snow, garland) => {
                    if (snow) settings.SnowWindows.Add(item.Key); else settings.SnowWindows.Remove(item.Key);
                    if (garland) settings.GarlandWindows.Add(item.Key); else settings.GarlandWindows.Remove(item.Key);
                    settings.Save(); ApplyOverlays();
                });
            windowList.Controls.Add(row);
        }
        foreach (var stale in existing.Where(x => found.All(f => f.Key != x.Key)).Select(x => x.Value).ToList())
            windowList.Controls.Remove(stale);
    }

    void SaveAndApply()
    {
        settings.DesktopSnow = desktopSnow.Checked; settings.DesktopGarland = desktopGarland.Checked;
        settings.SnowAmount = amount.Value; settings.SnowSpeed = speed.Value;
        settings.Save(); ApplyOverlays();
    }

    void ApplyOverlays()
    {
        foreach (var o in overlays) { o.Close(); o.Dispose(); }
        overlays.Clear();

        if (settings.DesktopSnow || settings.DesktopGarland)
        {
            var desktop = new OverlayForm(settings.DesktopSnow, settings.DesktopGarland, amount.Value, speed.Value, IntPtr.Zero);
            desktop.Bounds = SystemInformation.VirtualScreen;
            desktop.Show();
            if (!Native.AttachToDesktop(desktop.Handle, SystemInformation.VirtualScreen))
            {
                desktop.Close(); desktop.Dispose();
                status.Text = "Не удалось подключить эффекты к рабочему столу Windows";
            }
            else overlays.Add(desktop);
        }

        foreach (var w in Native.EnumAppWindows())
        {
            if (w.Handle == Handle) continue;
            bool snow = settings.SnowWindows.Contains(w.Key), garland = settings.GarlandWindows.Contains(w.Key);
            if (!snow && !garland) continue;
            var o = new OverlayForm(snow, garland, amount.Value, speed.Value, w.Handle);
            o.Show(); overlays.Add(o);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        refresh.Stop();
        foreach (var o in overlays) o.Close();
        tray.Visible = false;
        base.OnFormClosing(e);
    }
}

internal sealed class WindowRow : Panel
{
    public string Key { get; }
    readonly Label name;
    readonly CheckBox snowBox;
    readonly CheckBox garlandBox;
    public WindowRow(string key, string title, bool snow, bool garland, Action<bool,bool> changed)
    {
        Key = key; Height = 48; MinimumSize = new Size(400, 48); Margin = new Padding(3, 3, 3, 7);
        BackColor = Color.FromArgb(40, 34, 61);
        name = new Label { Text = title, Left = 10, Top = 14, Height = 25, ForeColor = Color.White, AutoEllipsis = true, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
        snowBox = new CheckBox { Text = "❄ Снег", Top = 12, Width = 90, Checked = snow, ForeColor = Color.White, BackColor = BackColor, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        garlandBox = new CheckBox { Text = "🎄 Гирлянда", Top = 12, Width = 125, Checked = garland, ForeColor = Color.White, BackColor = BackColor, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        snowBox.CheckedChanged += (_, _) => changed(snowBox.Checked, garlandBox.Checked);
        garlandBox.CheckedChanged += (_, _) => changed(snowBox.Checked, garlandBox.Checked);
        Controls.Add(name); Controls.Add(snowBox); Controls.Add(garlandBox);
        Resize += (_, _) => LayoutRow();
        LayoutRow();
    }
    void LayoutRow()
    {
        garlandBox.Left = Math.Max(Width - 135, 250);
        snowBox.Left = Math.Max(Width - 235, 150);
        name.Width = Math.Max(120, snowBox.Left - 22);
    }
}

internal sealed class OverlayForm : Form
{
    readonly bool snow, garland; readonly int count, speed; readonly IntPtr target;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 28 };
    readonly Random random = new();
    readonly List<PointF> flakes = new();
    public OverlayForm(bool snow, bool garland, int count, int speed, IntPtr target)
    {
        this.snow=snow; this.garland=garland; this.count=count; this.speed=speed; this.target=target;
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=target!=IntPtr.Zero; StartPosition=FormStartPosition.Manual;
        BackColor=Color.Magenta; TransparencyKey=Color.Magenta; DoubleBuffered=true;
        var r = target==IntPtr.Zero ? SystemInformation.VirtualScreen : Native.GetWindowRect(target);
        Bounds=r; if (snow) for(int i=0;i<count;i++) flakes.Add(new PointF(random.Next(Math.Max(1,Width)),random.Next(Math.Max(1,Height))));
        timer.Tick += (_,_) => {
            if (target!=IntPtr.Zero) {
                if (!Native.IsWindow(target)) { Close(); return; }
                Bounds=Native.GetWindowRect(target);
            }
            if (snow) for(int i=0;i<flakes.Count;i++) {
                var p=flakes[i]; p.Y += 1f + speed/22f; p.X += (float)Math.Sin((Environment.TickCount/500.0)+i)*0.45f;
                if(p.Y>Height) p=new PointF(random.Next(Math.Max(1,Width)), -random.Next(5,100));
                if(p.X<0)p.X=Width; if(p.X>Width)p.X=0; flakes[i]=p;
            }
            Invalidate();
        };
        timer.Start();
    }
    protected override CreateParams CreateParams {
        get { var cp=base.CreateParams; cp.ExStyle |= 0x80000 | 0x20 | 0x80; return cp; }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;

        if (snow)
        {
            for (int i = 0; i < flakes.Count; i++)
            {
                var p = flakes[i];
                float size = 1.8f + (i % 5) * 0.85f;
                int alpha = 115 + (i % 5) * 27;
                using var glow = new SolidBrush(Color.FromArgb(Math.Max(25, alpha / 4), 190, 225, 255));
                using var core = new SolidBrush(Color.FromArgb(Math.Min(245, alpha), 255, 255, 255));
                g.FillEllipse(glow, p.X - size * 1.7f, p.Y - size * 1.7f, size * 3.4f, size * 3.4f);
                g.FillEllipse(core, p.X - size / 2, p.Y - size / 2, size, size);
                if (i % 4 == 0)
                {
                    using var pen = new Pen(Color.FromArgb(alpha / 2, 255, 255, 255), 0.8f);
                    g.DrawLine(pen, p.X - size * 1.5f, p.Y, p.X + size * 1.5f, p.Y);
                    g.DrawLine(pen, p.X, p.Y - size * 1.5f, p.X, p.Y + size * 1.5f);
                }
            }
        }

        if (garland)
        {
            // Тёмный провод с мягким светлым бликом.
            using (var wireShadow = new Pen(Color.FromArgb(210, 25, 22, 38), 3.2f))
                g.DrawBezier(wireShadow, 0, 7, Width * .22f, 42, Width * .72f, 42, Width, 7);
            using (var wire = new Pen(Color.FromArgb(210, 95, 85, 115), 1.2f))
                g.DrawBezier(wire, 0, 6, Width * .22f, 41, Width * .72f, 41, Width, 6);

            Color[] colors = { Color.OrangeRed, Color.Gold, Color.Lime, Color.DeepSkyBlue, Color.HotPink, Color.MediumPurple };
            int phase = Environment.TickCount / 260;
            int index = 0;
            for (int x = 20; x < Width - 8; x += 38)
            {
                double t = x / (double)Math.Max(1, Width);
                int y = 7 + (int)(27 * Math.Sin(t * Math.PI));
                Color c = colors[index % colors.Length];
                bool bright = ((index + phase) % 7) != 0;
                int glowAlpha = bright ? 65 : 24;
                using (var glow = new SolidBrush(Color.FromArgb(glowAlpha, c)))
                    g.FillEllipse(glow, x - 11, y - 10, 22, 25);
                using (var socket = new Pen(Color.FromArgb(210, 45, 40, 55), 2))
                    g.DrawLine(socket, x, y - 5, x, y - 1);
                using (var bulb = new SolidBrush(Color.FromArgb(bright ? 245 : 115, c)))
                    g.FillEllipse(bulb, x - 4.5f, y - 1, 9, 13);
                using (var shine = new SolidBrush(Color.FromArgb(bright ? 210 : 90, Color.White)))
                    g.FillEllipse(shine, x - 2.5f, y + 1, 2.5f, 3.5f);
                index++;
            }
        }
    }
    protected override void Dispose(bool disposing) { if(disposing) timer.Dispose(); base.Dispose(disposing); }
}

internal static class Native
{
    public record Win(IntPtr Handle, string Title) { public string Key => Handle.ToInt64().ToString(); }
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lp);
    delegate bool EnumWindowsProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr FindWindow(string? c, string? t);
    [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string? c, string? t);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr wp, IntPtr lp, uint flags, uint timeout, out IntPtr result);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left,Top,Right,Bottom; }
    public static bool IsWindow(IntPtr h) => IsWindowNative(h);
    [DllImport("user32.dll", EntryPoint="IsWindow")] static extern bool IsWindowNative(IntPtr h);
    public static Rectangle GetWindowRect(IntPtr h) { GetWindowRect(h,out var r); return Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom); }
    public static List<Win> EnumAppWindows() {
        var list=new List<Win>();
        EnumWindows((h,_)=> {
            if(!IsWindowVisible(h)) return true;
            int n=GetWindowTextLength(h); if(n<=0) return true;
            var b=new System.Text.StringBuilder(n+1); GetWindowText(h,b,b.Capacity);
            var r=GetWindowRect(h); if(r.Right-r.Left<100 || r.Bottom-r.Top<70) return true;
            list.Add(new Win(h,b.ToString())); return true;
        },IntPtr.Zero);
        return list;
    }
    public static bool AttachToDesktop(IntPtr overlay, Rectangle bounds)
    {
        const uint WM_SPAWN_WORKER = 0x052C;
        IntPtr progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
            SendMessageTimeout(progman, WM_SPAWN_WORKER, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);

        IntPtr worker = IntPtr.Zero;
        EnumWindows((h, _) =>
        {
            IntPtr view = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (view != IntPtr.Zero)
            {
                // Canonical Windows desktop layer located after SHELLDLL_DefView host.
                worker = FindWindowEx(IntPtr.Zero, h, "WorkerW", null);
                return false;
            }
            return true;
        }, IntPtr.Zero);

        if (worker == IntPtr.Zero) return false;
        SetParent(overlay, worker);

        long style = GetWindowLongPtr(overlay, -16).ToInt64();
        style &= ~unchecked((long)0x80000000); // remove WS_POPUP
        style |= 0x40000000 | 0x10000000;       // WS_CHILD | WS_VISIBLE
        SetWindowLongPtr(overlay, -16, new IntPtr(style));

        RECT parentRect;
        GetWindowRect(worker, out parentRect);
        int x = bounds.Left - parentRect.Left;
        int y = bounds.Top - parentRect.Top;
        return SetWindowPos(overlay, IntPtr.Zero, x, y, bounds.Width, bounds.Height,
            0x0010 | 0x0020 | 0x0040); // NOACTIVATE | FRAMECHANGED | SHOWWINDOW
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    static extern IntPtr GetWindowLongPtr64(IntPtr h, int index);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    static extern int GetWindowLong32(IntPtr h, int index);
    static IntPtr GetWindowLongPtr(IntPtr h, int index) =>
        IntPtr.Size == 8 ? GetWindowLongPtr64(h, index) : new IntPtr(GetWindowLong32(h, index));

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    static extern IntPtr SetWindowLongPtr64(IntPtr h, int index, IntPtr value);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    static extern int SetWindowLong32(IntPtr h, int index, int value);
    static IntPtr SetWindowLongPtr(IntPtr h, int index, IntPtr value) =>
        IntPtr.Size == 8 ? SetWindowLongPtr64(h, index, value) : new IntPtr(SetWindowLong32(h, index, value.ToInt32()));

    [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

}