// =====================================================================
//  AutoDialer - Windows tray app
//  Dial-up / PPPoE connection PC start hole auto connect kore,
//  connection drop hole ba internet stuck hole abar reconnect kore.
//
//  Build (Windows, kichu install lagbe na): build.bat run korun
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("AutoDialer")]
[assembly: AssemblyProduct("AutoDialer")]
[assembly: AssemblyDescription("Auto connect & reconnect dial-up / PPPoE connection")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace AutoDialer
{
    static class Program
    {
        public static bool LaunchedAtStartup;

        [STAThread]
        static void Main(string[] args)
        {
            foreach (string a in args)
                if (a.Equals("--startup", StringComparison.OrdinalIgnoreCase)) LaunchedAtStartup = true;

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\AutoDialer_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    if (!LaunchedAtStartup)
                        MessageBox.Show("AutoDialer already cholche. System tray (ghorir pashe) e icon ta dekhun.",
                            "AutoDialer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayContext());
            }
        }
    }

    // ------------------------------------------------------------------
    //  Paths
    // ------------------------------------------------------------------
    static class AppPaths
    {
        public static string Dir
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoDialer");
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                return d;
            }
        }
        public static string SettingsFile { get { return Path.Combine(Dir, "settings.ini"); } }
        public static string LogFile { get { return Path.Combine(Dir, "autodialer.log"); } }
    }

    // ------------------------------------------------------------------
    //  Logger
    // ------------------------------------------------------------------
    static class Log
    {
        static readonly object Sync = new object();

        public static void Write(string msg)
        {
            try
            {
                lock (Sync)
                {
                    string f = AppPaths.LogFile;
                    if (File.Exists(f) && new FileInfo(f).Length > 2 * 1024 * 1024)
                    {
                        string old = f + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(f, old);
                    }
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
                }
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------
    //  Settings (password DPAPI diye encrypt kore save hoy)
    // ------------------------------------------------------------------
    class Settings
    {
        public string ConnectionName = "";
        public string Username = "";
        public string Password = "";
        public int CheckIntervalSec = 15;
        public int FailThreshold = 3;
        public int StartupDelaySec = 10;
        public string PingHosts = "8.8.8.8, 1.1.1.1";
        public bool AutoReconnect = true;
        public bool Notifications = true;

        public bool IsConfigured { get { return !string.IsNullOrEmpty(ConnectionName.Trim()); } }

        public string[] GetPingHosts()
        {
            List<string> list = new List<string>();
            foreach (string h in PingHosts.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                list.Add(h.Trim());
            if (list.Count == 0) { list.Add("8.8.8.8"); list.Add("1.1.1.1"); }
            return list.ToArray();
        }

        public Settings Clone() { return (Settings)MemberwiseClone(); }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (!File.Exists(AppPaths.SettingsFile)) return s;
                foreach (string line in File.ReadAllLines(AppPaths.SettingsFile, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim();
                    string v = line.Substring(i + 1);
                    switch (k)
                    {
                        case "ConnectionName": s.ConnectionName = v; break;
                        case "Username": s.Username = v; break;
                        case "Password": s.Password = Unprotect(v); break;
                        case "CheckIntervalSec": s.CheckIntervalSec = ToInt(v, 15, 5, 3600); break;
                        case "FailThreshold": s.FailThreshold = ToInt(v, 3, 1, 50); break;
                        case "StartupDelaySec": s.StartupDelaySec = ToInt(v, 10, 0, 600); break;
                        case "PingHosts": s.PingHosts = v; break;
                        case "AutoReconnect": s.AutoReconnect = v.Trim() == "1"; break;
                        case "Notifications": s.Notifications = v.Trim() == "1"; break;
                    }
                }
            }
            catch (Exception ex) { Log.Write("Settings load error: " + ex.Message); }
            return s;
        }

        public void Save()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("ConnectionName=" + ConnectionName);
            sb.AppendLine("Username=" + Username);
            sb.AppendLine("Password=" + Protect(Password));
            sb.AppendLine("CheckIntervalSec=" + CheckIntervalSec);
            sb.AppendLine("FailThreshold=" + FailThreshold);
            sb.AppendLine("StartupDelaySec=" + StartupDelaySec);
            sb.AppendLine("PingHosts=" + PingHosts);
            sb.AppendLine("AutoReconnect=" + (AutoReconnect ? "1" : "0"));
            sb.AppendLine("Notifications=" + (Notifications ? "1" : "0"));
            File.WriteAllText(AppPaths.SettingsFile, sb.ToString(), Encoding.UTF8);
        }

        static int ToInt(string v, int def, int min, int max)
        {
            int r;
            if (!int.TryParse(v.Trim(), out r)) return def;
            return Math.Max(min, Math.Min(max, r));
        }

        static string Protect(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return "";
            byte[] enc = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(enc);
        }

        static string Unprotect(string b64)
        {
            if (string.IsNullOrEmpty(b64.Trim())) return "";
            try
            {
                byte[] dec = ProtectedData.Unprotect(Convert.FromBase64String(b64.Trim()), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(dec);
            }
            catch { return ""; }
        }
    }

    // ------------------------------------------------------------------
    //  Windows startup (HKCU Run key) - admin lage na
    // ------------------------------------------------------------------
    static class AutoStart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "AutoDialer";

        static string Command { get { return "\"" + Application.ExecutablePath + "\" --startup"; } }

        public static bool IsEnabled
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (k == null) return false;
                    object v = k.GetValue(ValueName);
                    return v != null && string.Equals(v.ToString(), Command, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        public static void Set(bool enable)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enable) k.SetValue(ValueName, Command);
                else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName, false);
            }
        }
    }

    // ------------------------------------------------------------------
    //  rasdial wrapper
    // ------------------------------------------------------------------
    static class Ras
    {
        public static int Run(string args, out string output)
        {
            output = "";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("rasdial.exe", args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    string e = p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(120000)) { try { p.Kill(); } catch { } output = "rasdial timeout"; return -1; }
                    output = (o + " " + e).Trim();
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { output = ex.Message; return -1; }
        }

        static string Q(string s) { return "\"" + s.Replace("\"", "\\\"") + "\""; }

        public static bool IsConnected(string name)
        {
            string o;
            Run("", out o);
            foreach (string line in o.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                if (line.Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static int Connect(Settings s, out string output)
        {
            string args = Q(s.ConnectionName);
            if (!string.IsNullOrEmpty(s.Username))
                args += " " + Q(s.Username) + " " + Q(s.Password);
            return Run(args, out output);
        }

        public static void Disconnect(string name)
        {
            string o;
            Run(Q(name) + " /disconnect", out o);
        }

        // rasphone.pbk theke connection er naam gulo pore
        public static List<string> ListEntries()
        {
            List<string> names = new List<string>();
            string[] pbks = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Network\Connections\Pbk\rasphone.pbk"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Network\Connections\Pbk\rasphone.pbk")
            };
            foreach (string pbk in pbks)
            {
                try
                {
                    if (!File.Exists(pbk)) continue;
                    foreach (string line in File.ReadAllLines(pbk))
                    {
                        string t = line.Trim();
                        if (t.StartsWith("[") && t.EndsWith("]") && t.Length > 2)
                        {
                            string n = t.Substring(1, t.Length - 2);
                            if (!names.Contains(n)) names.Add(n);
                        }
                    }
                }
                catch { }
            }
            return names;
        }

        public static string ErrorHint(int code)
        {
            switch (code)
            {
                case 623: return "Connection er naam khuje pawa jayni - Settings e naam check korun.";
                case 651: return "Modem/device error - cable ba router check korun.";
                case 678: return "Remote computer response dey nai - ISP line check korun.";
                case 691: return "Username/password vul (ba ISP account problem).";
                case 718: return "Server response dey nai (timeout).";
                case 720: return "PPP config error.";
                case 815: return "Modem/line connected na - cable check korun.";
                case 797: return "Modem/device pawa jayni.";
                default: return "";
            }
        }
    }

    // ------------------------------------------------------------------
    //  Monitor - background thread e cole
    // ------------------------------------------------------------------
    enum NetState { Starting, Paused, NotConfigured, Disconnected, Connecting, Connected, NoInternet }

    class ConnectionMonitor
    {
        public event Action<NetState, string> StateChanged;
        public event Action<string, string, bool> Notify; // title, text, isError

        volatile Settings settings;
        volatile bool paused;
        volatile bool stop;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly object connectLock = new object();
        Thread thread;
        NetState state = NetState.Starting;

        public bool Paused { get { return paused; } }
        public NetState State { get { return state; } }

        public ConnectionMonitor(Settings s) { settings = s; }

        public void UpdateSettings(Settings s) { settings = s; wake.Set(); }

        public void Start()
        {
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Name = "AutoDialerMonitor";
            thread.Start();
        }

        public void Stop()
        {
            stop = true;
            wake.Set();
            if (thread != null) thread.Join(3000);
        }

        public void SetPaused(bool p)
        {
            paused = p;
            Log.Write(p ? "Auto-reconnect paused by user." : "Auto-reconnect resumed by user.");
            if (p) SetState(NetState.Paused, "Auto-reconnect paused");
            wake.Set();
        }

        public void ConnectNow()
        {
            paused = false;
            ThreadPool.QueueUserWorkItem(delegate { DoConnect(settings, true); });
        }

        public void DisconnectNow()
        {
            paused = true; // user nije disconnect korle auto-reconnect bondho thakbe
            Settings s = settings;
            ThreadPool.QueueUserWorkItem(delegate
            {
                lock (connectLock) { Ras.Disconnect(s.ConnectionName); }
                Log.Write("Disconnected by user. Auto-reconnect paused.");
                SetState(NetState.Paused, "Disconnected (paused)");
            });
        }

        void SetState(NetState st, string detail)
        {
            state = st;
            Action<NetState, string> h = StateChanged;
            if (h != null) h(st, detail);
        }

        void Raise(string title, string text, bool err)
        {
            Action<string, string, bool> h = Notify;
            if (h != null) h(title, text, err);
        }

        bool DoConnect(Settings s, bool manual)
        {
            lock (connectLock)
            {
                if (Ras.IsConnected(s.ConnectionName))
                {
                    SetState(NetState.Connected, "Connected");
                    return true;
                }
                SetState(NetState.Connecting, "Connecting...");
                Log.Write("Connecting to '" + s.ConnectionName + "'" + (manual ? " (manual)" : "") + "...");
                string output;
                int code = Ras.Connect(s, out output);
                if (code == 0)
                {
                    Log.Write("Connected successfully.");
                    SetState(NetState.Connected, "Connected");
                    Raise("Connected", s.ConnectionName + " connected.", false);
                    return true;
                }
                string hint = Ras.ErrorHint(code);
                Log.Write("Connect failed (code " + code + "): " + output);
                SetState(NetState.Disconnected, "Connect failed (" + code + ")");
                Raise("Connect failed (error " + code + ")", hint != "" ? hint : "Log file dekhun.", true);
                return false;
            }
        }

        void Loop()
        {
            Settings s0 = settings;
            int delay = Program.LaunchedAtStartup ? s0.StartupDelaySec : 1;
            if (delay > 0)
            {
                SetState(NetState.Starting, "Starting in " + delay + "s...");
                wake.WaitOne(delay * 1000);
            }
            Log.Write("Monitor started.");

            int noNetCount = 0;
            bool wasConnected = false;
            int lastFailNotify = 0;

            while (!stop)
            {
                Settings s = settings;
                try
                {
                    if (!s.IsConfigured)
                    {
                        SetState(NetState.NotConfigured, "Settings e connection select korun");
                    }
                    else if (paused || !s.AutoReconnect)
                    {
                        bool c = Ras.IsConnected(s.ConnectionName);
                        SetState(c ? NetState.Connected : NetState.Paused, c ? "Connected (auto-reconnect off)" : "Auto-reconnect off");
                    }
                    else if (!Ras.IsConnected(s.ConnectionName))
                    {
                        noNetCount = 0;
                        if (wasConnected)
                        {
                            Log.Write("Connection lost.");
                            Raise("Connection lost", "Reconnect kora hocche...", true);
                        }
                        wasConnected = false;
                        SetState(NetState.Disconnected, "Disconnected");
                        bool ok = DoConnect(s, false);
                        wasConnected = ok;
                        // bar bar fail hole notification spam na kore
                        if (!ok) lastFailNotify++; else lastFailNotify = 0;
                    }
                    else if (!HasInternet(s))
                    {
                        noNetCount++;
                        SetState(NetState.NoInternet, "Connected but no internet (" + noNetCount + "/" + s.FailThreshold + ")");
                        Log.Write("Connected but no internet (" + noNetCount + "/" + s.FailThreshold + ").");
                        if (noNetCount >= s.FailThreshold)
                        {
                            Log.Write("Stuck session - redialing.");
                            Raise("No internet", "Connection reset kora hocche...", true);
                            lock (connectLock) { Ras.Disconnect(s.ConnectionName); }
                            wake.WaitOne(3000);
                            noNetCount = 0;
                            wasConnected = DoConnect(s, false);
                        }
                    }
                    else
                    {
                        if (state != NetState.Connected) Log.Write("Online.");
                        noNetCount = 0;
                        wasConnected = true;
                        SetState(NetState.Connected, "Connected - online");
                    }
                }
                catch (Exception ex)
                {
                    Log.Write("Monitor error: " + ex.Message);
                }

                int wait = s.CheckIntervalSec;
                if (lastFailNotify > 3) wait = Math.Max(wait, 30); // bar bar fail hole ektu dhire try
                wake.WaitOne(wait * 1000);
            }
            Log.Write("Monitor stopped.");
        }

        static bool HasInternet(Settings s)
        {
            foreach (string host in s.GetPingHosts())
            {
                try
                {
                    using (Ping p = new Ping())
                    {
                        PingReply r = p.Send(host, 2500);
                        if (r != null && r.Status == IPStatus.Success) return true;
                    }
                }
                catch { }
            }
            return false;
        }
    }

    // ------------------------------------------------------------------
    //  Tray icon + menu
    // ------------------------------------------------------------------
    class TrayContext : ApplicationContext
    {
        readonly NotifyIcon tray;
        readonly Control invoker;
        readonly ConnectionMonitor monitor;
        Settings settings;
        readonly ToolStripMenuItem miStatus, miPause, miAutoStart;
        readonly Dictionary<NetState, Icon> icons = new Dictionary<NetState, Icon>();
        SettingsForm openForm;

        public TrayContext()
        {
            invoker = new Control();
            invoker.CreateControl();

            settings = Settings.Load();

            icons[NetState.Connected] = MakeIcon(Color.FromArgb(34, 177, 76));
            icons[NetState.Connecting] = MakeIcon(Color.FromArgb(255, 170, 0));
            icons[NetState.Starting] = icons[NetState.Connecting];
            icons[NetState.NoInternet] = MakeIcon(Color.FromArgb(255, 120, 0));
            icons[NetState.Disconnected] = MakeIcon(Color.FromArgb(220, 40, 40));
            icons[NetState.Paused] = MakeIcon(Color.Gray);
            icons[NetState.NotConfigured] = icons[NetState.Paused];

            ContextMenuStrip menu = new ContextMenuStrip();
            miStatus = new ToolStripMenuItem("Starting...");
            miStatus.Enabled = false;
            menu.Items.Add(miStatus);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Connect now", null, delegate { monitor.ConnectNow(); });
            menu.Items.Add("Disconnect", null, delegate { monitor.DisconnectNow(); });
            miPause = new ToolStripMenuItem("Pause auto-reconnect", null, delegate { monitor.SetPaused(!monitor.Paused); });
            menu.Items.Add(miPause);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Settings...", null, delegate { ShowSettings(); });
            menu.Items.Add("Open log", null, delegate { OpenLog(); });
            miAutoStart = new ToolStripMenuItem("Start with Windows", null, delegate { ToggleAutoStart(); });
            menu.Items.Add(miAutoStart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { ExitApp(); });
            menu.Opening += delegate
            {
                miPause.Checked = monitor.Paused;
                miAutoStart.Checked = SafeAutoStartEnabled();
            };

            tray = new NotifyIcon();
            tray.Icon = icons[NetState.Connecting];
            tray.Text = "AutoDialer";
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.DoubleClick += delegate { ShowSettings(); };

            monitor = new ConnectionMonitor(settings);
            monitor.StateChanged += OnStateChanged;
            monitor.Notify += OnNotify;
            monitor.Start();

            Log.Write("AutoDialer started" + (Program.LaunchedAtStartup ? " (Windows startup)." : "."));

            if (!settings.IsConfigured)
            {
                // prothom bar: settings form dekhao, auto-start default on
                try { AutoStart.Set(true); } catch { }
                invoker.BeginInvoke((MethodInvoker)delegate { ShowSettings(); });
            }
        }

        static bool SafeAutoStartEnabled()
        {
            try { return AutoStart.IsEnabled; } catch { return false; }
        }

        static Icon MakeIcon(Color c)
        {
            using (Bitmap bmp = new Bitmap(16, 16))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, 1, 1, 14, 14);
                    using (Pen p = new Pen(Color.FromArgb(160, 0, 0, 0), 1)) g.DrawEllipse(p, 1, 1, 14, 14);
                    using (Pen w = new Pen(Color.White, 1.6f))
                    {
                        // chhoto signal/globe mark
                        g.DrawArc(w, 4.5f, 4.5f, 7, 7, 200, 140);
                        g.FillEllipse(Brushes.White, 7, 9, 2.4f, 2.4f);
                    }
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        void OnStateChanged(NetState st, string detail)
        {
            if (invoker.IsDisposed) return;
            invoker.BeginInvoke((MethodInvoker)delegate
            {
                Icon ic;
                if (icons.TryGetValue(st, out ic)) tray.Icon = ic;
                string tip = "AutoDialer - " + detail;
                tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
                miStatus.Text = "Status: " + detail;
            });
        }

        void OnNotify(string title, string text, bool err)
        {
            if (!settings.Notifications || invoker.IsDisposed) return;
            invoker.BeginInvoke((MethodInvoker)delegate
            {
                tray.ShowBalloonTip(3000, title, text, err ? ToolTipIcon.Warning : ToolTipIcon.Info);
            });
        }

        void ShowSettings()
        {
            if (openForm != null && !openForm.IsDisposed) { openForm.Activate(); return; }
            openForm = new SettingsForm(settings.Clone(), SafeAutoStartEnabled());
            openForm.Saved += delegate(Settings s, bool autoStart)
            {
                settings = s;
                try { s.Save(); } catch (Exception ex) { MessageBox.Show("Save failed: " + ex.Message); }
                try { AutoStart.Set(autoStart); } catch (Exception ex) { Log.Write("AutoStart error: " + ex.Message); }
                monitor.UpdateSettings(s);
                Log.Write("Settings saved. Connection='" + s.ConnectionName + "'");
            };
            openForm.TestConnect += delegate(Settings s)
            {
                settings = s;
                monitor.UpdateSettings(s);
                monitor.ConnectNow();
            };
            openForm.Show();
            openForm.Activate();
        }

        void ToggleAutoStart()
        {
            try { AutoStart.Set(!SafeAutoStartEnabled()); }
            catch (Exception ex) { MessageBox.Show("Startup setting change kora jayni: " + ex.Message); }
        }

        static void OpenLog()
        {
            try
            {
                if (!File.Exists(AppPaths.LogFile)) File.AppendAllText(AppPaths.LogFile, "");
                Process.Start("notepad.exe", "\"" + AppPaths.LogFile + "\"");
            }
            catch { }
        }

        void ExitApp()
        {
            monitor.Stop();
            Log.Write("AutoDialer exited.");
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }
    }

    // ------------------------------------------------------------------
    //  Settings window
    // ------------------------------------------------------------------
    class SettingsForm : Form
    {
        public event Action<Settings, bool> Saved;
        public event Action<Settings> TestConnect;

        readonly Settings s;
        readonly ComboBox cbConn;
        readonly TextBox tbUser, tbPass, tbHosts;
        readonly CheckBox chkShow, chkAuto, chkStartup, chkNotify;
        readonly NumericUpDown nInterval, nFail, nDelay;

        public SettingsForm(Settings settings, bool autoStartEnabled)
        {
            s = settings;
            Text = "AutoDialer - Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(12);
            ShowInTaskbar = true;

            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 2;
            t.AutoSize = true;
            t.Dock = DockStyle.Fill;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));

            cbConn = new ComboBox();
            cbConn.DropDownStyle = ComboBoxStyle.DropDown;
            cbConn.Width = 250;
            foreach (string n in Ras.ListEntries()) cbConn.Items.Add(n);
            cbConn.Text = s.ConnectionName;
            if (cbConn.Text == "" && cbConn.Items.Count > 0) cbConn.SelectedIndex = 0;

            tbUser = new TextBox(); tbUser.Width = 250; tbUser.Text = s.Username;
            tbPass = new TextBox(); tbPass.Width = 250; tbPass.Text = s.Password; tbPass.UseSystemPasswordChar = true;
            chkShow = new CheckBox(); chkShow.Text = "Password dekhao"; chkShow.AutoSize = true;
            chkShow.CheckedChanged += delegate { tbPass.UseSystemPasswordChar = !chkShow.Checked; };

            nInterval = Num(5, 3600, s.CheckIntervalSec);
            nFail = Num(1, 50, s.FailThreshold);
            nDelay = Num(0, 600, s.StartupDelaySec);
            tbHosts = new TextBox(); tbHosts.Width = 250; tbHosts.Text = s.PingHosts;

            chkAuto = Chk("Connection drop hole auto reconnect", s.AutoReconnect);
            chkStartup = Chk("Windows start hole auto chalu hobe", autoStartEnabled);
            chkNotify = Chk("Notification dekhao", s.Notifications);

            AddRow(t, "Connection:", cbConn);
            Label hint = new Label();
            hint.Text = "Network Connections e je naam ache (list e na thakle type korun)";
            hint.ForeColor = Color.DimGray; hint.AutoSize = true; hint.MaximumSize = new Size(260, 0);
            AddRow(t, "", hint);
            AddRow(t, "Username:", tbUser);
            AddRow(t, "Password:", tbPass);
            AddRow(t, "", chkShow);
            Label hint2 = new Label();
            hint2.Text = "Connection e password save kora thakle username/password khali rakhte paren";
            hint2.ForeColor = Color.DimGray; hint2.AutoSize = true; hint2.MaximumSize = new Size(260, 0);
            AddRow(t, "", hint2);
            AddRow(t, "Check interval (sec):", nInterval);
            AddRow(t, "No-internet retry:", nFail);
            AddRow(t, "Startup delay (sec):", nDelay);
            AddRow(t, "Ping hosts:", tbHosts);
            AddRow(t, "", chkAuto);
            AddRow(t, "", chkStartup);
            AddRow(t, "", chkNotify);

            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.FlowDirection = FlowDirection.RightToLeft;
            btns.AutoSize = true;
            btns.Dock = DockStyle.Fill;
            btns.Padding = new Padding(0, 10, 0, 0);

            Button bSave = new Button(); bSave.Text = "Save"; bSave.Width = 85;
            Button bCancel = new Button(); bCancel.Text = "Cancel"; bCancel.Width = 85;
            Button bTest = new Button(); bTest.Text = "Save && Connect"; bTest.AutoSize = true;
            bSave.Click += delegate { if (Collect()) { FireSaved(); Close(); } };
            bCancel.Click += delegate { Close(); };
            bTest.Click += delegate
            {
                if (!Collect()) return;
                FireSaved();
                Action<Settings> h = TestConnect;
                if (h != null) h(s.Clone());
                Close();
            };
            btns.Controls.Add(bSave);
            btns.Controls.Add(bCancel);
            btns.Controls.Add(bTest);
            AcceptButton = bSave;
            CancelButton = bCancel;

            t.Controls.Add(btns, 0, t.RowCount);
            t.SetColumnSpan(btns, 2);
            t.RowCount++;

            Controls.Add(t);
        }

        static NumericUpDown Num(int min, int max, int val)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min; n.Maximum = max; n.Value = Math.Max(min, Math.Min(max, val)); n.Width = 80;
            return n;
        }

        static CheckBox Chk(string text, bool val)
        {
            CheckBox c = new CheckBox(); c.Text = text; c.Checked = val; c.AutoSize = true;
            return c;
        }

        static void AddRow(TableLayoutPanel t, string label, Control c)
        {
            Label l = new Label();
            l.Text = label; l.AutoSize = true; l.Anchor = AnchorStyles.Left; l.Margin = new Padding(0, 6, 10, 0);
            c.Margin = new Padding(0, 3, 0, 3);
            t.Controls.Add(l, 0, t.RowCount);
            t.Controls.Add(c, 1, t.RowCount);
            t.RowCount++;
        }

        bool Collect()
        {
            if (cbConn.Text.Trim() == "")
            {
                MessageBox.Show(this, "Connection er naam din.", "AutoDialer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cbConn.Focus();
                return false;
            }
            s.ConnectionName = cbConn.Text.Trim();
            s.Username = tbUser.Text.Trim();
            s.Password = tbPass.Text;
            s.CheckIntervalSec = (int)nInterval.Value;
            s.FailThreshold = (int)nFail.Value;
            s.StartupDelaySec = (int)nDelay.Value;
            s.PingHosts = tbHosts.Text.Trim();
            s.AutoReconnect = chkAuto.Checked;
            s.Notifications = chkNotify.Checked;
            return true;
        }

        void FireSaved()
        {
            Action<Settings, bool> h = Saved;
            if (h != null) h(s.Clone(), chkStartup.Checked);
        }
    }
}
