using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace AsusBatteryCare
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(IntPtr h, uint code, byte[] inBuf, int inSize, byte[] outBuf, int outSize, out uint ret, IntPtr ovl);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr h);

        static readonly string BaseDir = AppDomain.CurrentDomain.BaseDirectory;
        static readonly string StatePath = Path.Combine(BaseDir, "state.ini");

        public static int SetBatteryLimit(uint percent)
        {
            IntPtr h = CreateFile(@"\\.\ATKACPI", 0xC0000000u, 3u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
            if (h == new IntPtr(-1))
                return -Marshal.GetLastWin32Error();
            try
            {
                byte[] inBuf = new byte[16];
                BitConverter.GetBytes(0x53564544u).CopyTo(inBuf, 0); // "DEVS"
                BitConverter.GetBytes(8u).CopyTo(inBuf, 4);          // payload size
                BitConverter.GetBytes(0x00120057u).CopyTo(inBuf, 8); // BatteryLimit ID
                BitConverter.GetBytes(percent).CopyTo(inBuf, 12);    // 80 or 100

                byte[] outBuf = new byte[16];
                uint ret;
                if (!DeviceIoControl(h, 0x0022240Cu, inBuf, inBuf.Length, outBuf, outBuf.Length, out ret, IntPtr.Zero))
                    return -Marshal.GetLastWin32Error();

                return BitConverter.ToInt32(outBuf, 0);
            }
            finally
            {
                CloseHandle(h);
            }
        }

        public static int SetBatteryLimitWithRetry(uint percent, int maxAttempts, int delayMs)
        {
            int res = -1;
            for (int i = 0; i < maxAttempts; i++)
            {
                res = SetBatteryLimit(percent);
                if (res == 1) return 1;
                if (i + 1 < maxAttempts) Thread.Sleep(delayMs);
            }
            return res;
        }

        public static string DefaultLanguage()
        {
            return CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "zh" : "en";
        }

        public static void LoadState(out uint bootLimit, out uint currentLimit, out string language)
        {
            bootLimit = 80;
            currentLimit = 80;
            language = DefaultLanguage();
            if (!File.Exists(StatePath)) return;
            try
            {
                foreach (string raw in File.ReadAllLines(StatePath))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("BootLimit=", StringComparison.OrdinalIgnoreCase))
                    {
                        uint v;
                        if (uint.TryParse(line.Substring(10), out v) && (v == 60 || v == 80 || v == 100))
                            bootLimit = v;
                    }
                    else if (line.StartsWith("CurrentLimit=", StringComparison.OrdinalIgnoreCase))
                    {
                        uint v;
                        if (uint.TryParse(line.Substring(13), out v) && (v == 60 || v == 80 || v == 100))
                            currentLimit = v;
                    }
                    else if (line.StartsWith("Language=", StringComparison.OrdinalIgnoreCase))
                    {
                        string v = line.Substring(9).Trim().ToLowerInvariant();
                        if (v == "zh" || v == "en")
                            language = v;
                    }
                }
            }
            catch { }
        }

        public static void SaveState(uint bootLimit, uint currentLimit, string language)
        {
            try
            {
                string lang = (language == "en") ? "en" : "zh";
                string content =
                    "BootLimit=" + bootLimit + Environment.NewLine +
                    "CurrentLimit=" + currentLimit + Environment.NewLine +
                    "Language=" + lang + Environment.NewLine +
                    "UpdatedAt=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine;
                File.WriteAllText(StatePath, content);
            }
            catch { }
        }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0)
            {
                string cmd = args[0].Trim().ToLowerInvariant();
                uint bootLimit, currentLimit;
                string language;
                LoadState(out bootLimit, out currentLimit, out language);

                if (cmd == "--apply" || cmd == "apply")
                {
                    int r = SetBatteryLimitWithRetry(bootLimit, 5, 3000);
                    if (r == 1) SaveState(bootLimit, bootLimit, language);
                    return r == 1 ? 0 : 1;
                }
                if (cmd == "80" || cmd == "on" || cmd == "care")
                {
                    int r = SetBatteryLimit(80);
                    if (r == 1) SaveState(80, 80, language);
                    return r == 1 ? 0 : 1;
                }
                if (cmd == "100" || cmd == "off" || cmd == "full")
                {
                    int r = SetBatteryLimit(100);
                    if (r == 1) SaveState(100, 100, language);
                    return r == 1 ? 0 : 1;
                }
                if (cmd == "temp100" || cmd == "once")
                {
                    int r = SetBatteryLimit(100);
                    if (r == 1) SaveState(80, 100, language);
                    return r == 1 ? 0 : 1;
                }
                if (cmd == "toggle")
                {
                    uint next = (currentLimit <= 80) ? 100u : 80u;
                    int r = SetBatteryLimit(next);
                    if (r == 1) SaveState(next, next, language);
                    return r == 1 ? 0 : 1;
                }
            }

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }

    class PillButton : Panel
    {
        private bool _hover;
        private readonly Label _label;
        private readonly float _dpi;

        private int S(int px) { return (int)Math.Round(px * _dpi); }

        public PillButton(float dpi, Action onClick)
        {
            _dpi = dpi;
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Size = new Size(S(56), S(26));

            _label = new Label
            {
                Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                AutoSize = true,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };
            Controls.Add(_label);

            EventHandler clickHandler = (s, e) => onClick();
            EventHandler enterHandler = (s, e) => { _hover = true; Invalidate(); };
            EventHandler leaveHandler = (s, e) => { _hover = false; Invalidate(); };

            Click += clickHandler;
            MouseEnter += enterHandler;
            MouseLeave += leaveHandler;
            _label.Click += clickHandler;
            _label.MouseEnter += enterHandler;
            _label.MouseLeave += leaveHandler;
            Resize += (s, e) => CenterLabel();
        }

        public void SetText(string text)
        {
            _label.Text = text;
            CenterLabel();
            Invalidate();
        }

        private void CenterLabel()
        {
            _label.Location = new Point((Width - _label.Width) / 2, (Height - _label.Height) / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            int inset = Math.Max(1, S(1));
            Rectangle rect = new Rectangle(inset, inset, Width - inset * 2 - 1, Height - inset * 2 - 1);
            Color bg = _hover ? Color.FromArgb(226, 232, 240) : Color.FromArgb(241, 245, 249);
            Color border = _hover ? Color.FromArgb(148, 163, 184) : Color.FromArgb(203, 213, 225);

            using (GraphicsPath path = RoundedRect(rect, S(6)))
            using (SolidBrush brush = new SolidBrush(bg))
            using (Pen pen = new Pen(border, Math.Max(1f, _dpi)))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    class ModeButton : Panel
    {
        public bool IsActive { get; private set; }
        private bool _hover;
        private readonly Label _titleLabel;
        private readonly Label _descLabel;
        private readonly Label _badgeLabel;
        private readonly Color _accent;
        private readonly float _dpi;

        private int S(int px) { return (int)Math.Round(px * _dpi); }

        public ModeButton(Color accent, float dpi, Action onClick)
        {
            _accent = accent;
            _dpi = dpi;
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Height = S(72);

            _titleLabel = new Label
            {
                Font = new Font("Microsoft YaHei UI", 10.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(24, 28, 36),
                AutoSize = true,
                BackColor = Color.Transparent,
                Location = new Point(S(16), S(12)),
                Cursor = Cursors.Hand
            };

            _descLabel = new Label
            {
                Font = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Regular),
                ForeColor = Color.FromArgb(100, 110, 126),
                AutoSize = true,
                BackColor = Color.Transparent,
                Location = new Point(S(16), S(40)),
                Cursor = Cursors.Hand
            };

            _badgeLabel = new Label
            {
                Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
                ForeColor = accent,
                AutoSize = true,
                BackColor = Color.Transparent,
                Visible = false,
                Cursor = Cursors.Hand
            };

            Controls.Add(_titleLabel);
            Controls.Add(_descLabel);
            Controls.Add(_badgeLabel);

            EventHandler clickHandler = (s, e) => onClick();
            EventHandler enterHandler = (s, e) => { _hover = true; Invalidate(); };
            EventHandler leaveHandler = (s, e) => { _hover = false; Invalidate(); };

            Click += clickHandler;
            MouseEnter += enterHandler;
            MouseLeave += leaveHandler;
            foreach (Control c in Controls)
            {
                c.Click += clickHandler;
                c.MouseEnter += enterHandler;
                c.MouseLeave += leaveHandler;
            }

            Resize += (s, e) => PositionBadge();
        }

        public void SetText(string title, string desc, string badge)
        {
            _titleLabel.Text = title;
            _descLabel.Text = desc;
            _badgeLabel.Text = badge;
            PositionBadge();
        }

        private void PositionBadge()
        {
            _badgeLabel.Location = new Point(Width - _badgeLabel.Width - S(16), (Height - _badgeLabel.Height) / 2);
        }

        public void SetActive(bool active)
        {
            IsActive = active;
            _badgeLabel.Visible = active;
            PositionBadge();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            int inset = Math.Max(1, S(1));
            Rectangle rect = new Rectangle(inset, inset, Width - inset * 2 - 1, Height - inset * 2 - 1);
            Color bg = IsActive
                ? Color.FromArgb(238, 246, 255)
                : (_hover ? Color.FromArgb(245, 247, 250) : Color.White);

            if (IsActive && _accent.G > 140 && _accent.R < 100)
                bg = Color.FromArgb(236, 251, 243);
            else if (IsActive && _accent.R > 190)
                bg = Color.FromArgb(255, 247, 237);

            Color border = IsActive
                ? _accent
                : (_hover ? Color.FromArgb(180, 190, 205) : Color.FromArgb(222, 228, 236));

            using (GraphicsPath path = RoundedRect(rect, S(10)))
            using (SolidBrush brush = new SolidBrush(bg))
            using (Pen pen = new Pen(border, IsActive ? 1.8f * _dpi : 1f * _dpi))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    class MainForm : Form
    {
        private readonly float _dpi;
        private readonly Label _batteryLabel;
        private readonly Label _modeLabel;
        private readonly Label _feedbackLabel;
        private readonly PillButton _langBtn;
        private readonly ModeButton _btnCare;
        private readonly ModeButton _btnTemp;
        private readonly ModeButton _btnFull;
        private readonly System.Windows.Forms.Timer _timer;

        private string _lang;
        private string _feedbackKey = "hint";
        private int _lastErrorCode;

        private bool IsZh { get { return _lang == "zh"; } }
        private int S(int px) { return (int)Math.Round(px * _dpi); }

        public MainForm()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                _dpi = g.DpiX / 96f;

            uint bootLimit, currentLimit;
            Program.LoadState(out bootLimit, out currentLimit, out _lang);

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(248, 250, 252);
            ClientSize = new Size(S(460), S(416));
            Font = new Font("Microsoft YaHei UI", 9.5f);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

            Panel header = new Panel
            {
                Location = new Point(S(20), S(18)),
                Size = new Size(S(420), S(86)),
                BackColor = Color.White
            };
            header.Paint += (s, e) =>
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240), Math.Max(1f, _dpi)))
                    e.Graphics.DrawRectangle(p, 0, 0, header.Width - 1, header.Height - 1);
            };

            _langBtn = new PillButton(_dpi, ToggleLanguage);
            _langBtn.Location = new Point(S(420 - 56 - 14), S(14));

            _batteryLabel = new Label
            {
                Location = new Point(S(16), S(14)),
                Size = new Size(S(332), S(28)),
                Font = new Font("Microsoft YaHei UI", 10.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(20, 24, 31)
            };

            _modeLabel = new Label
            {
                Location = new Point(S(16), S(48)),
                Size = new Size(S(388), S(24)),
                Font = new Font("Microsoft YaHei UI", 8.8f),
                ForeColor = Color.FromArgb(90, 100, 116)
            };

            header.Controls.Add(_langBtn);
            header.Controls.Add(_batteryLabel);
            header.Controls.Add(_modeLabel);
            Controls.Add(header);

            _btnCare = new ModeButton(Color.FromArgb(22, 163, 74), _dpi, () => ApplyMode(80, 80, "care"));
            _btnCare.Location = new Point(S(20), S(122));
            _btnCare.Width = S(420);

            _btnTemp = new ModeButton(Color.FromArgb(217, 119, 6), _dpi, () => ApplyMode(80, 100, "temp"));
            _btnTemp.Location = new Point(S(20), S(206));
            _btnTemp.Width = S(420);

            _btnFull = new ModeButton(Color.FromArgb(37, 99, 235), _dpi, () => ApplyMode(100, 100, "full"));
            _btnFull.Location = new Point(S(20), S(290));
            _btnFull.Width = S(420);

            Controls.Add(_btnCare);
            Controls.Add(_btnTemp);
            Controls.Add(_btnFull);

            _feedbackLabel = new Label
            {
                Location = new Point(S(22), S(376)),
                Size = new Size(S(416), S(26)),
                Font = new Font("Microsoft YaHei UI", 8.6f),
                ForeColor = Color.FromArgb(100, 110, 126)
            };
            Controls.Add(_feedbackLabel);

            RefreshUI();

            _timer = new System.Windows.Forms.Timer { Interval = 2000 };
            _timer.Tick += (s, e) => RefreshBatteryText();
            _timer.Start();
        }

        private void ToggleLanguage()
        {
            _lang = IsZh ? "en" : "zh";
            uint bootLimit, currentLimit;
            string ignored;
            Program.LoadState(out bootLimit, out currentLimit, out ignored);
            Program.SaveState(bootLimit, currentLimit, _lang);
            RefreshUI();
        }

        private void ApplyMode(uint bootLimit, uint currentLimit, string feedbackKey)
        {
            int res = Program.SetBatteryLimit(currentLimit);
            if (res == 1)
            {
                Program.SaveState(bootLimit, currentLimit, _lang);
                _feedbackKey = feedbackKey;
                RefreshUI();
            }
            else
            {
                _feedbackKey = "error";
                _lastErrorCode = res;
                RefreshFeedback();
            }
        }

        private void RefreshUI()
        {
            Text = IsZh ? "ASUS 电池保养模式" : "ASUS Battery Care";
            _langBtn.SetText(IsZh ? "EN" : "中文");

            string badge = IsZh ? "当前" : "Active";
            _btnCare.SetText(
                IsZh ? "开启保养模式 (80%)" : "Battery Care Mode (80%)",
                IsZh ? "日常插电使用，充到 80% 自动停充，开机自动保持" : "Stop charging at 80% on AC; auto-applied on logon",
                badge);
            _btnTemp.SetText(
                IsZh ? "临时充满一次 (100%)" : "One-Time Full Charge (100%)",
                IsZh ? "出门前临时充满到 100%，下次开机自动恢复 80%" : "Charge to 100% now; restores 80% on next boot",
                badge);
            _btnFull.SetText(
                IsZh ? "关闭保养模式 (100%)" : "Full Capacity Mode (100%)",
                IsZh ? "持续允许充到 100%，开机不再限制" : "Always charge to 100%; no limit on logon",
                badge);

            uint bootLimit, currentLimit;
            string ignored;
            Program.LoadState(out bootLimit, out currentLimit, out ignored);

            _btnCare.SetActive(bootLimit == 80 && currentLimit == 80);
            _btnTemp.SetActive(bootLimit == 80 && currentLimit == 100);
            _btnFull.SetActive(bootLimit == 100 && currentLimit == 100);

            if (bootLimit == 80 && currentLimit == 80)
                _modeLabel.Text = IsZh ? "记录状态：80% 保养模式 · 开机自动保持" : "Saved mode: 80% Battery Care · Auto on logon";
            else if (bootLimit == 80 && currentLimit == 100)
                _modeLabel.Text = IsZh ? "记录状态：临时满充 100% · 下次开机恢复 80%" : "Saved mode: 100% Once · Restores 80% next boot";
            else
                _modeLabel.Text = IsZh ? "记录状态：已关闭保养（100% 满充）" : "Saved mode: Disabled (100% Full Capacity)";

            RefreshFeedback();
            RefreshBatteryText();
        }

        private void RefreshFeedback()
        {
            if (_feedbackKey == "care")
            {
                _feedbackLabel.ForeColor = Color.FromArgb(22, 128, 61);
                _feedbackLabel.Text = IsZh
                    ? "✓ 已开启 80% 电池保养模式（开机自动保持）"
                    : "✓ Battery Care enabled (80% limit, kept on logon)";
            }
            else if (_feedbackKey == "temp")
            {
                _feedbackLabel.ForeColor = Color.FromArgb(180, 83, 9);
                _feedbackLabel.Text = IsZh
                    ? "✓ 已临时解除限制，可充至 100%（下次开机恢复 80%）"
                    : "✓ One-time 100% enabled (reverts to 80% next boot)";
            }
            else if (_feedbackKey == "full")
            {
                _feedbackLabel.ForeColor = Color.FromArgb(29, 78, 216);
                _feedbackLabel.Text = IsZh
                    ? "✓ 已关闭保养模式（允许充至 100%）"
                    : "✓ Battery Care disabled (100% full capacity)";
            }
            else if (_feedbackKey == "error")
            {
                _feedbackLabel.ForeColor = Color.FromArgb(220, 38, 38);
                _feedbackLabel.Text = IsZh
                    ? "× 设置失败（错误码：" + _lastErrorCode + "），请确认 ATKACPI 驱动正常"
                    : "× Failed (error " + _lastErrorCode + "). Check ASUS ATKACPI driver.";
            }
            else
            {
                _feedbackLabel.ForeColor = Color.FromArgb(100, 110, 126);
                _feedbackLabel.Text = IsZh
                    ? "点击上方模式立即切换 · 按 Esc 关闭"
                    : "Click a mode to apply immediately · Press Esc to close";
            }
        }

        private void RefreshBatteryText()
        {
            PowerStatus ps = SystemInformation.PowerStatus;
            int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
            bool online = ps.PowerLineStatus == PowerLineStatus.Online;
            bool charging = (ps.BatteryChargeStatus & BatteryChargeStatus.Charging) != 0;

            string stateText;
            if (!online)
                stateText = IsZh ? "使用电池中" : "On battery";
            else if (charging)
                stateText = IsZh ? "已插电 · 正在充电" : "Plugged in · Charging";
            else
                stateText = IsZh ? "已插电 · 未充电（电源直供）" : "Plugged in · Not charging";

            _batteryLabel.Text = (IsZh ? "当前电量 " : "Battery ") + pct + "% · " + stateText;
        }
    }
}
