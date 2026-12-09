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
        var header = new Panel { Dock = DockStyle.Top, Height = 105, Padding = new Padding(22,16,12,8) };
        var title = new Label { Text = "❄  NOS NARD — SUGROB", Font = new Font("Segoe UI", 19, FontStyle.Bold), AutoSize = true, ForeColor = Color.White, Location = new Point(18,12) };
        var sub = new Label { Text = "Зимнее оформление рабочего стола и отдельных окон Windows", AutoSize = true, ForeColor = Color.Silver, Location = new Point(20,54) };
        header.Controls.Add(title); header.Controls.Add(sub); Controls.Add(header);
        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(16,7) };
        var home = new TabPage("Рабочий стол") { BackColor = BackColor, ForeColor = ForeColor };
        var p = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(24), AutoSize = true };
        p.Controls.Add(desktopSnow); p.Controls.Add(desktopGarland);
        p.Controls.Add(new Label { Text = "Количество снежинок", AutoSize = true, Padding = new Padding(0,18,0,0) }); p.Controls.Add(amount);
        p.Controls.Add(new Label { Text = "Скорость снегопада", AutoSize = true }); p.Controls.Add(speed);
        p.Controls.Add(new Label { Text = "Подсказка: настройки отдельных окон находятся во вкладке «Окна».", AutoSize = true, ForeColor = Color.LightGray, Padding = new Padding(0,18,0,0) });
        home.Controls.Add(p);
        var windows = new TabPage("Окна") { BackColor = BackColor, ForeColor = ForeColor };
        var top = new Panel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(18) };
        top.Controls.Add(new Label { Text = "Выбери эффекты отдельно для каждого открытого окна:", AutoSize = true, ForeColor = Color.White });
        windows.Controls.Add(windowList); windows.Controls.Add(top);
        tabs.TabPages.Add(home); tabs.TabPages.Add(windows); Controls.Add(tabs);
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(18,8,8,4) };
        status.Text = "Работает · настройки сохраняются автоматически";
        footer.Controls.Add(status); Controls.Add(footer);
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
        foreach (var o in overlays) o.Close();
        overlays.Clear();
        foreach (var screen in Screen.AllScreens)
        {
            if (settings.DesktopSnow || settings.DesktopGarland)
            {
                var desktop = new OverlayForm(settings.DesktopSnow, settings.DesktopGarland, amount.Value, speed.Value, IntPtr.Zero);
                desktop.Bounds = screen.Bounds; desktop.Show(); Native.SendBehindDesktopIcons(desktop.Handle); overlays.Add(desktop);
            }
        }
        foreach (var w in Native.EnumAppWindows())
        {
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
    public WindowRow(string key, string title, bool snow, bool garland, Action<bool,bool> changed)
    {
        Key = key; Width = 650; Height = 48; Margin = new Padding(3,3,3,7);
        BackColor = Color.FromArgb(40,34,61);
        var name = new Label { Text = title.Length > 64 ? title[..64] + "…" : title, Left = 10, Top = 14, Width = 390, Height = 25, ForeColor = Color.White, AutoEllipsis = true };
        var s = new CheckBox { Text = "❄ Снег", Left = 410, Top = 12, Width = 90, Checked = snow, ForeColor = Color.White };
        var g = new CheckBox { Text = "🎄 Гирлянда", Left = 505, Top = 12, Width = 125, Checked = garland, ForeColor = Color.White };
        s.CheckedChanged += (_,_) => changed(s.Checked,g.Checked);
        g.CheckedChanged += (_,_) => changed(s.Checked,g.Checked);
        Controls.Add(name); Controls.Add(s); Controls.Add(g);
    }
}

internal sealed class OverlayForm : Form
{
    readonly bool snow, garland; readonly int count, speed; readonly IntPtr target;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 35 };
    readonly Random random = new();
    readonly List<PointF> flakes = new();
    public OverlayForm(bool snow, bool garland, int count, int speed, IntPtr target)
    {
        this.snow=snow; this.garland=garland; this.count=count; this.speed=speed; this.target=target;
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=target==IntPtr.Zero;
        BackColor=Color.Magenta; TransparencyKey=Color.Magenta; DoubleBuffered=true;
        var r = target==IntPtr.Zero ? Screen.PrimaryScreen!.Bounds : Native.GetWindowRect(target);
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
        base.OnPaint(e); e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if(snow) foreach(var p in flakes) { float d=2.2f+(p.X%2); using var b=new SolidBrush(Color.FromArgb(220,255,255,255)); e.Graphics.FillEllipse(b,p.X,p.Y,d,d); }
        if(garland) {
            using var pen=new Pen(Color.FromArgb(180,35,35,45),2); e.Graphics.DrawBezier(pen,0,5,Width*.25f,30,Width*.65f,30,Width,5);
            Color[] cs={Color.Red,Color.Gold,Color.Lime,Color.DeepSkyBlue,Color.HotPink};
            for(int x=18;x<Width;x+=34) { int y=7+(int)(20*Math.Sin(x/(double)Math.Max(1,Width)*Math.PI)); using var b=new SolidBrush(cs[(x/34)%cs.Length]); e.Graphics.FillEllipse(b,x-5,y-2,10,13); }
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
    public static void SendBehindDesktopIcons(IntPtr overlay) {
        const uint WM_SPAWN_WORKER=0x052C;
        var progman=FindWindow("Progman",null);
        SendMessageTimeout(progman,WM_SPAWN_WORKER,IntPtr.Zero,IntPtr.Zero,0,1000,out _);
        IntPtr worker=IntPtr.Zero;
        EnumWindows((h,_)=> {
            var view=FindWindowEx(h,IntPtr.Zero,"SHELLDLL_DefView",null);
            if(view!=IntPtr.Zero) { worker=FindWindowEx(IntPtr.Zero,h,"WorkerW",null); return false; }
            return true;
        },IntPtr.Zero);
        if(worker!=IntPtr.Zero) SetParent(overlay,worker);
        SetWindowPos(overlay,new IntPtr(1),0,0,0,0,0x0001|0x0002|0x0010);
    }
    [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x,int y,int cx,int cy,uint flags);
}