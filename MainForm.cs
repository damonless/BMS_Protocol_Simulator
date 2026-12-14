using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("BMS 协议仿真工具")]
[assembly: AssemblyProduct("BMS 协议仿真工具")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace BMS_Protocol_Simulator
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) {
                MessageBox.Show("程序发生未捕获异常:\n" + (e.ExceptionObject != null ? e.ExceptionObject.ToString() : "未知错误"), "严重错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e) {
                MessageBox.Show("UI线程异常:\n" + (e.Exception != null ? e.Exception.ToString() : "未知错误"), "错误提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };

            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show("启动异常:\n" + ex.ToString(), "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    // ── 应用程序图标辅助加载器 ──
    public static class AppIconHelper
    {
        private static Icon _cachedIcon;

        public static Icon GetAppIcon()
        {
            if (_cachedIcon != null) return _cachedIcon;

            // 1. 优先尝试从本地 app.ico 文件加载
            try
            {
                string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                if (File.Exists(iconPath))
                {
                    _cachedIcon = new Icon(iconPath);
                    return _cachedIcon;
                }
            }
            catch { }

            // 2. 尝试从当前可执行文件嵌入的 Win32 PE 资源中提取
            try
            {
                Icon assoc = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (assoc != null)
                {
                    _cachedIcon = assoc;
                    return _cachedIcon;
                }
            }
            catch { }

            return null;
        }
    }

    // ── 在线从机扫描进度提示弹窗 ──
    public class ScanProgressDialog : Form
    {
        private SerialCommManager _comm;
        private Label lblTitle;
        private ProgressBar pbProgress;
        private Label lblCurrent;
        private Label lblFound;
        private Label lblPickId;
        private ComboBox cboFoundIds;
        private Button btnSwitchAndClose;
        private Button btnCancel;
        private bool _isCompleted = false;
        private List<byte> _foundPackIds = new List<byte>();
        private Font _fontRegular;
        private Font _fontTitle;
        private Font _fontSmall;

        public byte? SelectedSlaveId { get; private set; }

        public ScanProgressDialog(SerialCommManager comm)
        {
            _comm = comm;
            BuildUI();
            if (_comm != null)
            {
                _comm.OnScanProgress += Comm_OnScanProgress;
                _comm.OnScanPacksCompleted += Comm_OnScanPacksCompleted;
                _comm.OnPortDisconnected += Comm_OnPortDisconnected;
            }
        }

        private void BuildUI()
        {
            this.Text = "扫描从机";
            this.ClientSize = new Size(416, 198);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            _fontRegular = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
            _fontTitle = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            _fontSmall = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular);
            this.Font = _fontRegular;
            this.BackColor = Color.White;

            try
            {
                Icon icon = AppIconHelper.GetAppIcon();
                if (icon != null) this.Icon = icon;
            }
            catch { }

            lblTitle = new Label
            {
                Text = "正在扫描总线在线电池包...",
                Font = _fontTitle,
                ForeColor = Color.FromArgb(30, 41, 59),
                Location = new Point(22, 16),
                AutoSize = true
            };

            lblCurrent = new Label
            {
                Text = "准备扫描 (ID 1 ~ 15, 0)...",
                Font = _fontSmall,
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(22, 42),
                Size = new Size(372, 18),
                AutoEllipsis = true
            };

            pbProgress = new ProgressBar
            {
                Location = new Point(22, 66),
                Size = new Size(372, 18),
                Minimum = 0,
                Maximum = 16,
                Value = 0,
                Style = ProgressBarStyle.Continuous
            };

            lblFound = new Label
            {
                Text = "已发现从机: 暂无",
                Font = _fontSmall,
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(22, 92),
                Size = new Size(372, 18),
                AutoEllipsis = true
            };

            lblPickId = new Label
            {
                Text = "目标从机 ID:",
                Font = _fontRegular,
                ForeColor = Color.FromArgb(30, 41, 59),
                Location = new Point(22, 122),
                AutoSize = true,
                Visible = false
            };

            cboFoundIds = new ComboBox
            {
                Location = new Point(108, 119),
                Width = 100,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Visible = false
            };

            btnSwitchAndClose = new Button
            {
                Text = "切换至所选 ID 并关闭",
                Font = _fontRegular,
                Size = new Size(156, 28),
                Location = new Point(142, 156),
                UseVisualStyleBackColor = true,
                Visible = false,
                Enabled = false
            };
            btnSwitchAndClose.Click += delegate(object s, EventArgs e) {
                if (cboFoundIds != null && cboFoundIds.SelectedIndex >= 0 && cboFoundIds.SelectedIndex < _foundPackIds.Count)
                {
                    SelectedSlaveId = _foundPackIds[cboFoundIds.SelectedIndex];
                    this.DialogResult = DialogResult.OK;
                }
                else
                {
                    this.DialogResult = DialogResult.Cancel;
                }
                this.Close();
            };

            btnCancel = new Button
            {
                Text = "取消",
                Font = _fontRegular,
                Size = new Size(88, 28),
                Location = new Point(306, 156),
                UseVisualStyleBackColor = true
            };
            btnCancel.Click += delegate(object s, EventArgs e) {
                if (!_isCompleted && _comm != null) _comm.CancelScan();
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            this.CancelButton = btnCancel;
            this.Controls.Add(lblTitle);
            this.Controls.Add(lblCurrent);
            this.Controls.Add(pbProgress);
            this.Controls.Add(lblFound);
            this.Controls.Add(lblPickId);
            this.Controls.Add(cboFoundIds);
            this.Controls.Add(btnSwitchAndClose);
            this.Controls.Add(btnCancel);
        }

        private void SafeBeginInvoke(Action action)
        {
            if (action == null || this.IsDisposed || this.Disposing || !this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke(action);
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void Comm_OnScanProgress(object sender, ScanProgressEventArgs e)
        {
            SafeBeginInvoke(delegate()
            {
                if (this.IsDisposed || _isCompleted) return;
                if (e.TotalSteps > 0 && pbProgress.Maximum != e.TotalSteps)
                {
                    pbProgress.Maximum = e.TotalSteps;
                }
                pbProgress.Value = Math.Max(0, Math.Min(pbProgress.Maximum, e.CurrentStep));
                lblCurrent.Text = string.Format("正在探测从机 ID: {0} (进度: {1}/{2})", e.CurrentId, e.CurrentStep, e.TotalSteps);
                if (e.FoundPacks != null && e.FoundPacks.Count > 0)
                {
                    lblFound.Text = string.Format("已发现从机: ID {0}", string.Join(", ", e.FoundPacks.ConvertAll<string>(delegate(byte b) { return b.ToString(); }).ToArray()));
                    lblFound.ForeColor = Color.FromArgb(22, 101, 52);
                }
            });
        }

        private void Comm_OnScanPacksCompleted(object sender, List<byte> foundPacks)
        {
            SafeBeginInvoke(delegate()
            {
                if (this.IsDisposed) return;
                _isCompleted = true;
                pbProgress.Value = pbProgress.Maximum;

                if (_comm != null && _comm.WasScanAbortedByDisconnect)
                {
                    this.DialogResult = DialogResult.Abort;
                    this.Close();
                    return;
                }
                if (_comm != null && _comm.WasScanCancelled)
                {
                    this.DialogResult = DialogResult.Cancel;
                    this.Close();
                    return;
                }

                _foundPackIds.Clear();
                cboFoundIds.Items.Clear();

                if (foundPacks != null && foundPacks.Count > 0)
                {
                    lblTitle.Text = "总线扫描完成";
                    lblCurrent.Text = string.Format("共探测到 {0} 个在线从机，请选择目标 ID：", foundPacks.Count);
                    lblCurrent.ForeColor = Color.FromArgb(22, 101, 52);
                    lblFound.Text = string.Format("已发现从机: ID {0}", string.Join(", ", foundPacks.ConvertAll<string>(delegate(byte b) { return b.ToString(); }).ToArray()));
                    lblFound.ForeColor = Color.FromArgb(22, 101, 52);

                    int preferredIdx = 0;
                    for (int i = 0; i < foundPacks.Count; i++)
                    {
                        byte id = foundPacks[i];
                        _foundPackIds.Add(id);
                        cboFoundIds.Items.Add(string.Format("ID {0}", id));
                        if (_comm != null && id == _comm.TargetSlaveId)
                        {
                            preferredIdx = i;
                        }
                    }
                    cboFoundIds.SelectedIndex = preferredIdx;
                    lblPickId.Visible = true;
                    cboFoundIds.Visible = true;
                    btnSwitchAndClose.Visible = true;
                    btnSwitchAndClose.Enabled = true;
                    this.AcceptButton = btnSwitchAndClose;
                }
                else
                {
                    lblTitle.Text = "总线扫描完成";
                    lblCurrent.Text = "未探测到在线从机，请检查接线或波特率";
                    lblCurrent.ForeColor = Color.FromArgb(180, 83, 9);
                    lblFound.Text = "已发现从机: 无";
                    lblFound.ForeColor = Color.FromArgb(100, 116, 139);
                    lblPickId.Visible = false;
                    cboFoundIds.Visible = false;
                    btnSwitchAndClose.Visible = false;
                    btnSwitchAndClose.Enabled = false;
                }

                btnCancel.Text = "仅关闭";
            });
        }

        private void Comm_OnPortDisconnected(object sender, PortDisconnectedEventArgs e)
        {
            SafeBeginInvoke(delegate()
            {
                if (this.IsDisposed) return;
                _isCompleted = true;
                this.DialogResult = DialogResult.Abort;
                this.Close();
            });
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_comm != null)
            {
                _comm.StartScanOnlinePacks();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_isCompleted && _comm != null)
            {
                _comm.CancelScan();
            }
            if (_comm != null)
            {
                _comm.OnScanProgress -= Comm_OnScanProgress;
                _comm.OnScanPacksCompleted -= Comm_OnScanPacksCompleted;
                _comm.OnPortDisconnected -= Comm_OnPortDisconnected;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                if (_fontRegular != null) { _fontRegular.Dispose(); _fontRegular = null; }
                if (_fontTitle != null) { _fontTitle.Dispose(); _fontTitle = null; }
                if (_fontSmall != null) { _fontSmall.Dispose(); _fontSmall = null; }
            }
        }
    }

    // ── 报文深度解剖弹窗 (双击实时监视器任意报文行触发) ──
    public class FrameInspectorDialog : Form
    {
        private Font _uiFont;
        private Font _rtbFont;
        private Timer _copyStatusTimer;

        public FrameInspectorDialog(string reportText)
        {
            this.Text = "报文深度解剖器 (Protocol Dissector)";
            this.MinimumSize = new Size(680, 420);
            this.StartPosition = FormStartPosition.CenterParent;
            _uiFont = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
            this.Font = _uiFont;
            this.MinimizeBox = false;
            this.KeyPreview = true;

            try
            {
                Icon icon = AppIconHelper.GetAppIcon();
                if (icon != null) this.Icon = icon;
            }
            catch { }

            Panel pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(16, 12, 16, 12)
            };

            RichTextBox rtb = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(226, 232, 240),
                WordWrap = false,
                BorderStyle = BorderStyle.None,
                DetectUrls = false
            };

            pnlBody.Controls.Add(rtb);

            Panel pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Size = new Size(780, 44),
                BackColor = Color.FromArgb(241, 245, 249)
            };

            Button btnCopy = new Button
            {
                Text = "复制报告",
                Width = 100,
                Height = 28,
                Location = new Point(16, 8),
                UseVisualStyleBackColor = true
            };

            _copyStatusTimer = new Timer { Interval = 1500 };
            _copyStatusTimer.Tick += delegate(object s, EventArgs e) {
                _copyStatusTimer.Stop();
                if (!btnCopy.IsDisposed) btnCopy.Text = "复制报告";
            };

            btnCopy.Click += delegate(object s, EventArgs e) {
                try
                {
                    Clipboard.SetText(rtb.Text);
                    btnCopy.Text = "✓ 已复制";
                }
                catch
                {
                    btnCopy.Text = "复制失败";
                }
                if (_copyStatusTimer != null)
                {
                    _copyStatusTimer.Stop();
                    _copyStatusTimer.Start();
                }
            };

            Button btnClose = new Button
            {
                Text = "关闭 (Esc)",
                Width = 90,
                Height = 28,
                Location = new Point(pnlBottom.Width - 90 - 16, 8),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                DialogResult = DialogResult.OK,
                UseVisualStyleBackColor = true
            };
            pnlBottom.Resize += delegate(object s, EventArgs e) {
                btnClose.Location = new Point(Math.Max(130, pnlBottom.ClientSize.Width - btnClose.Width - 16), 8);
            };

            pnlBottom.Controls.Add(btnCopy);
            pnlBottom.Controls.Add(btnClose);

            this.CancelButton = btnClose;
            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlBottom);

            // 强制先创建 RichTextBox 原生句柄并关闭 AutoFont/DualFont，防止 CJK 与制表符触发非等宽字体回退
            IntPtr h = rtb.Handle;
            rtb.LanguageOption = (RichTextBoxLanguageOptions)0;
            _rtbFont = new Font("Consolas", 10F, FontStyle.Regular);
            rtb.Font = _rtbFont;
            rtb.Text = reportText ?? "";
            rtb.SelectionStart = 0;
            rtb.SelectionLength = 0;

            // 根据实际渲染像素尺寸与当前屏幕工作区动态计算弹窗最佳大小，免去手动全屏
            AdjustDialogSizeToContent(rtb, pnlBody, pnlBottom);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                if (_copyStatusTimer != null) { _copyStatusTimer.Stop(); _copyStatusTimer.Dispose(); _copyStatusTimer = null; }
                if (_uiFont != null) { _uiFont.Dispose(); _uiFont = null; }
                if (_rtbFont != null) { _rtbFont.Dispose(); _rtbFont = null; }
            }
        }

        private void AdjustDialogSizeToContent(RichTextBox rtb, Panel pnlBody, Panel pnlBottom)
        {
            try
            {
                Rectangle workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
                string[] lines = rtb.Lines;
                int lineCount = (lines != null && lines.Length > 0) ? lines.Length : 1;

                int maxLinePixelX = 0;
                int maxCols = 0;
                for (int i = 0; i < lineCount; i++)
                {
                    string line = lines[i] ?? "";
                    int cols = FrameAnatomyInspector.GetDisplayWidth(line);
                    if (cols > maxCols) maxCols = cols;

                    int firstChar = rtb.GetFirstCharIndexFromLine(i);
                    if (firstChar >= 0)
                    {
                        Point ptEnd = rtb.GetPositionFromCharIndex(firstChar + line.Length);
                        if (ptEnd.X > maxLinePixelX) maxLinePixelX = ptEnd.X;
                    }
                }

                int fontHeight = rtb.Font.Height;
                int lastCharIdx = Math.Max(0, rtb.TextLength - 1);
                Point ptBottom = rtb.GetPositionFromCharIndex(lastCharIdx);
                int measuredContentHeight = Math.Max(lineCount * (fontHeight + 2), ptBottom.Y + fontHeight + 16);
                int measuredContentWidth = Math.Max(maxCols * 8, maxLinePixelX + 20);

                int padH = pnlBody.Padding.Left + pnlBody.Padding.Right + 24;
                int padV = pnlBody.Padding.Top + pnlBody.Padding.Bottom + pnlBottom.Height + 24;

                int maxAllowedClientW = (int)(workArea.Width * 0.90);
                int maxAllowedClientH = (int)(workArea.Height * 0.90);

                int targetClientW = Math.Max(780, Math.Min(measuredContentWidth + padH, maxAllowedClientW));
                int targetClientH = Math.Max(420, Math.Min(measuredContentHeight + padV, maxAllowedClientH));

                this.ClientSize = new Size(targetClientW, targetClientH);
            }
            catch
            {
                this.Size = new Size(820, 680);
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                Rectangle workArea = Screen.FromControl(this).WorkingArea;
                int newX = this.Left;
                int newY = this.Top;
                if (this.Right > workArea.Right) newX = Math.Max(workArea.Left, workArea.Right - this.Width);
                if (this.Bottom > workArea.Bottom) newY = Math.Max(workArea.Top, workArea.Bottom - this.Height);
                if (newX < workArea.Left) newX = workArea.Left;
                if (newY < workArea.Top) newY = workArea.Top;
                this.Location = new Point(newX, newY);
            }
            catch { }
        }
    }

    public class MainForm : Form
    {
        private class TelemetryNumericUpDown : NumericUpDown
        {
            public override void UpButton()
            {
                if (this.ReadOnly) return;
                base.UpButton();
            }

            public override void DownButton()
            {
                if (this.ReadOnly) return;
                base.DownButton();
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if (this.ReadOnly) return;
                base.OnMouseWheel(e);
            }
        }

        private class NoWheelComboBox : ComboBox
        {
            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if (!this.DroppedDown)
                {
                    HandledMouseEventArgs hme = e as HandledMouseEventArgs;
                    if (hme != null) hme.Handled = true;
                    return;
                }
                base.OnMouseWheel(e);
            }
        }

        // ── Win32 API 锁定、热插拔监听与双向防闪烁滚动 ──
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref POINT lParam);
        private const int WM_SETREDRAW = 0x000B;
        private const int EM_GETSCROLLPOS = 0x04DD;
        private const int EM_SETSCROLLPOS = 0x04DE;
        private const int EM_GETLINECOUNT = 0x00BA;
        private const int WM_DEVICECHANGE = 0x0219;
        private const int DBT_DEVNODES_CHANGED = 0x0007;
        private const int DBT_DEVICEARRIVAL = 0x8000;
        private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;

        private BmsDataModel _model;
        private SerialCommManager _comm;
        private SplitContainer splitMain;
        private Button btnProfile3KU;
        private Button btnProfile6KU;

        // ── 顶部配置栏控件 ──
        private ComboBox cboPort;
        private Button btnRefresh;
        private ComboBox cboBaud;
        private ComboBox cboLineFormat;
        private ComboBox cboProtocol;
        private ComboBox cboWorkMode;
        private CheckBox chkReplyAllIds;
        private Label lblIdTag;
        private NumericUpDown numSpecificId;
        private Button btnConnect;
        private Label lblPortStatus;

        // ── 主机与从机模式专属控制栏控件 ──
        private Label lblPollInterval;
        private CheckBox chkSimSilence;
        private CheckBox chkSimCrcErr;
        private Label lblSimDelay;
        private ComboBox cboSimDelay;
        private Label lblCellDelta;
        private ComboBox cboCellDelta;
        private Button btnScanPacks;
        private ComboBox cboPollInterval;
        private Button btnPollPause;
        private Button btnSinglePoll;
        private Label lblPollProfile;
        private ComboBox cboPollProfile;
        private Button btnExportReport;
        private Label lblHint;
        private FlowLayoutPanel flpQuickPresets;

        // ── 模拟量控件 ──
        private NumericUpDown numVoltage, numCurrent, numTemp, numSoc, numSoh;
        private NumericUpDown numRemCap, numFullCap, numMaxChgI, numMaxDisI, numCvVolt, numCutoffVolt, numCycleCount;

        // ── 模拟量确认与回滚状态映射 ──
        private Dictionary<NumericUpDown, decimal> _committedValues = new Dictionary<NumericUpDown, decimal>();
        private Dictionary<NumericUpDown, bool> _isDirty = new Dictionary<NumericUpDown, bool>();
        private Dictionary<Control, Timer> _flashTimers = new Dictionary<Control, Timer>();
        private NumericUpDown _currentFocusedControl = null;

        // ── 标志位控件 ──
        private CheckBox chkChgEn, chkDisEn, chkForceChg, chkFullChg, chkBalance, chkSleep;
        private CheckBox chkWarnSingleOv, chkWarnSingleUv, chkWarnGlobalOv, chkWarnGlobalUv;
        private CheckBox chkWarnOc, chkWarnHt, chkWarnLt, chkWarnVoltDiff, chkWarnLowCap;
        private CheckBox chkProtOv, chkProtUv, chkProtOc, chkProtSc, chkProtHt, chkProtLt, chkProtSys, chkProtSoftStart;

        // 用户主动配置的最大充放电电流记忆缓存
        private double _userConfiguredMaxChgI = 100.0;
        private double _userConfiguredMaxDisI = 100.0;
        private BmsSlaveSnapshot _slaveModelSnapshot = null;
        private double _savedSlaveMaxChgI = 100.0;
        private double _savedSlaveMaxDisI = 100.0;

        // ── 监视器控件 ──
        private GroupBox gbMonitor;
        private RichTextBox rtbLog;
        private Label lblRxCount, lblTxCount, lblErrCount, lblLatency;
        private CheckBox chkAutoScroll, chkShowTime, chkShowHex, chkFilterAlarmOnly;
        private TextBox txtLogFilter;
        private Button btnClearLog, btnExportLog;
        private readonly List<LogEventArgs> _slaveLogCache = new List<LogEventArgs>();
        private Timer _logFilterDebounceTimer;
        private bool _clearLogArmed = false;
        private Timer _clearLogConfirmTimer;
        private ContextMenuStrip _logContextMenu;

        // ── 主机右半区多 Tab 看板与抓包流控件 ──
        private TabControl tabMasterRight;
        private MasterDashboardControl _masterDashboard;
        private DataGridView dgvCapture;
        private Label lblCaptureStats;
        private CheckBox chkCaptureErrOnly;
        private ComboBox cboCaptureProtoFilter;
        private TextBox txtCaptureFilter;
        private CheckBox chkCaptureAutoScroll;
        private Button btnClearCapture;
        private bool _clearCaptureArmed = false;
        private Timer _clearCaptureConfirmTimer;
        private ContextMenuStrip _captureContextMenu;
        private Timer _masterUiTimer;
        private long _lastCaptureSeqId = 0;
        private long _lastDashVersion = -1;
        private long _lastSyncedSuccessFrames = -1;
        private long _lastSyncedExceptionFrames = 0;
        private DateTime? _lastSyncedUpdatedUtc = null;
        private Font _captureGridFont;

        // ── 状态栏 ──
        private StatusStrip statusStrip;
        private ToolStripStatusLabel lblStatusText, lblProtocolBadge;
        private DateTime _statusHoldUntilUtc = DateTime.MinValue;
        private static readonly Color BmsLostBackColor = Color.FromArgb(254, 240, 138);
        private static readonly Color BmsLostForeColor = Color.FromArgb(146, 64, 14);
        private bool _wasBmsLostBannerActive = false;
        private DateTime _suppressBmsLostUntilUtc = DateTime.MinValue;

        // ── 智能协议自适应识别与扩展设定 ──
        private CheckBox chkAutoAdapt;
        private Label lblCellCount;
        private ComboBox cboCellCount;

        // ── UX 辅助状态与工具 ──
        private ToolTip _toolTip;
        private string _lastExportDir = "";
        private bool _hasUnexportedCaptures = false;
        private bool _portsInitialized = false;
        private BmsSlaveSnapshot _lastPresetUndo = null;
        private double _lastPresetUndoMaxChgI = 100.0;
        private double _lastPresetUndoMaxDisI = 100.0;
        private Button btnUndoReset;

        private Font _flagFontRegular;
        private Font _flagFontBold;
        private Font _uiFont85;
        private Font _uiFont8;
        private Font _logFont;
        private Timer _deviceChangeTimer;

        private int _uiUpdateDepth = 0;
        private bool _isUpdatingUi { get { return _uiUpdateDepth > 0; } }
        private void BeginUiUpdate() { _uiUpdateDepth++; }
        private void EndUiUpdate() { if (_uiUpdateDepth > 0) _uiUpdateDepth--; }
        private int _savedSlaveSpecificId = 1;
        private bool _isConfigInitialized = false;
        private bool _hasMasterTelemetryReceived = false;
        private int _persistedProtocolIndex = 0;
        private double _splitterRatio = 0.52;
        private bool _splitterInitialized = false;
        private bool _isProgrammaticSplitterMove = false;

        private void SafeBeginInvoke(Action action)
        {
            if (action == null || this.IsDisposed || this.Disposing || !this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke(action);
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        public MainForm()
        {
            this.KeyPreview = true;
            this.KeyDown += MainForm_KeyDown;

            _flagFontRegular = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
            _flagFontBold = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            _uiFont85 = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular);
            _uiFont8 = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular);
            _logFont = new Font("Consolas", 9F, FontStyle.Regular);

            _deviceChangeTimer = new Timer { Interval = 250 };
            _deviceChangeTimer.Tick += DeviceChangeTimer_Tick;

            _masterUiTimer = new Timer { Interval = 50 };
            _masterUiTimer.Tick += MasterUiTimer_Tick;

            _logFilterDebounceTimer = new Timer { Interval = 150 };
            _logFilterDebounceTimer.Tick += delegate(object s, EventArgs e) {
                if (_logFilterDebounceTimer != null) _logFilterDebounceTimer.Stop();
                RebuildSlaveLogFromCache();
            };

            _clearLogConfirmTimer = new Timer { Interval = 3000 };
            _clearLogConfirmTimer.Tick += delegate(object s, EventArgs e) {
                DisarmClearLogButton();
            };

            _clearCaptureConfirmTimer = new Timer { Interval = 3000 };
            _clearCaptureConfirmTimer.Tick += delegate(object s, EventArgs e) {
                DisarmClearCaptureButton();
            };

            _model = new BmsDataModel();
            _comm = new SerialCommManager(_model);
            _comm.OnLogEvent += Comm_OnLogEvent;
            _comm.OnStatusChanged += Comm_OnStatusChanged;
            _comm.OnMasterTelemetryUpdated += Comm_OnMasterTelemetryUpdated;
            _comm.OnScanPacksCompleted += Comm_OnScanPacksCompleted;
            _comm.OnAutoAdapted += Comm_OnAutoAdapted;
            _comm.OnPortDisconnected += Comm_OnPortDisconnected;

            BuildUI();
            SetupToolTips();
            RefreshPorts(true);
            _portsInitialized = true;
            ApplyLoadedStartupConfig();
            SyncModelToUI();
            UpdateWorkModeUI();
            UpdateProtocolControlStates();
            UpdateProtocolBadge();
            UpdateActionButtonsState();
            _isConfigInitialized = true;
        }

        private void BuildUI()
        {
            this.Text = "BMS 协议仿真工具 V1.1";
            this.Size = new Size(1200, 740);
            this.MinimumSize = new Size(1060, 640);
            this.Font = _flagFontRegular;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = SystemColors.Control;

            try
            {
                Icon icon = AppIconHelper.GetAppIcon();
                if (icon != null) this.Icon = icon;
            }
            catch { }

            // ══ 状态栏 ══
            statusStrip = new StatusStrip();
            statusStrip.Dock = DockStyle.Bottom;
            lblStatusText = new ToolStripStatusLabel("就绪");
            lblStatusText.BorderSides = ToolStripStatusLabelBorderSides.Right;
            lblProtocolBadge = new ToolStripStatusLabel("协议: CVTE (Modbus RTU)");
            statusStrip.Items.AddRange(new ToolStripItem[] { lblStatusText, lblProtocolBadge });

            // ══ 主分割布局 ══
            TableLayoutPanel mainLayout = new TableLayoutPanel();
            mainLayout.Dock = DockStyle.Fill;
            mainLayout.RowCount = 2;
            mainLayout.ColumnCount = 1;
            mainLayout.Padding = new Padding(6, 6, 6, 2);
            mainLayout.Margin = new Padding(0);
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 95f));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            this.Controls.Add(mainLayout);
            this.Controls.Add(statusStrip);
            statusStrip.SendToBack();

            // ══════════════════════════════════════════════════════════
            // 1. 顶部串口与协议控制条 (两行规范化布局，杜绝遮挡与截断)
            // ══════════════════════════════════════════════════════════
            GroupBox gbTop = new GroupBox();
            gbTop.Text = "通信链路与协议设定";
            gbTop.Dock = DockStyle.Fill;
            gbTop.Font = _flagFontRegular;

            TableLayoutPanel tlpTop = new TableLayoutPanel();
            tlpTop.Dock = DockStyle.Fill;
            tlpTop.RowCount = 2;
            tlpTop.ColumnCount = 1;
            tlpTop.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            tlpTop.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            tlpTop.Padding = new Padding(2, 0, 2, 2);
            tlpTop.Margin = new Padding(0);

            // ── 第 1 行：基础通信配置与连接 ──
            FlowLayoutPanel flpTopRow1 = new FlowLayoutPanel();
            flpTopRow1.Dock = DockStyle.Fill;
            flpTopRow1.Margin = new Padding(0);
            flpTopRow1.Padding = new Padding(2, 2, 2, 0);
            flpTopRow1.WrapContents = false;
            flpTopRow1.AutoScroll = false;

            Label lblPort = new Label { Text = "端口:", AutoSize = true, Margin = new Padding(2, 6, 2, 0) };
            flpTopRow1.Controls.Add(lblPort);

            cboPort = new NoWheelComboBox { Width = 98, DropDownStyle = ComboBoxStyle.DropDownList };
            flpTopRow1.Controls.Add(cboPort);

            btnRefresh = new Button { Text = "刷新", Width = 44, Height = 25, Margin = new Padding(2, 2, 6, 0) };
            btnRefresh.Click += delegate(object s, EventArgs e) { RefreshPorts(true); };
            flpTopRow1.Controls.Add(btnRefresh);

            Label lblBaud = new Label { Text = "波特率:", AutoSize = true, Margin = new Padding(4, 6, 2, 0) };
            flpTopRow1.Controls.Add(lblBaud);

            cboBaud = new NoWheelComboBox { Width = 72, DropDownStyle = ComboBoxStyle.DropDownList };
            cboBaud.Items.AddRange(new object[] { "9600", "2400", "4800", "19200", "38400", "57600", "115200" });
            cboBaud.SelectedIndex = 0;
            cboBaud.SelectedIndexChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) SavePersistentConfig();
            };
            flpTopRow1.Controls.Add(cboBaud);

            cboLineFormat = new NoWheelComboBox { Width = 64, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(3, 3, 2, 0) };
            cboLineFormat.Items.AddRange(new object[] { "8-N-1", "8-E-1", "8-O-1" });
            cboLineFormat.SelectedIndex = 0;
            flpTopRow1.Controls.Add(cboLineFormat);

            Label lblProt = new Label { Text = "协议:", AutoSize = true, Margin = new Padding(6, 6, 2, 0) };
            flpTopRow1.Controls.Add(lblProt);

            cboProtocol = new NoWheelComboBox { Width = 98, DropDownStyle = ComboBoxStyle.DropDownList };
            cboProtocol.Items.AddRange(new object[] {
                "CVTE",
                "GROWATT",
                "VOLTRONIC",
                "PYLONTECH",
                "SHENGYANG",
                "JBD"
            });
            cboProtocol.SelectedIndex = 0;
            cboProtocol.SelectedIndexChanged += CboProtocol_SelectedIndexChanged;
            flpTopRow1.Controls.Add(cboProtocol);

            Label lblMode = new Label { Text = "工作模式:", AutoSize = true, Margin = new Padding(6, 6, 2, 0) };
            flpTopRow1.Controls.Add(lblMode);

            cboWorkMode = new NoWheelComboBox { Width = 92, DropDownStyle = ComboBoxStyle.DropDownList };
            cboWorkMode.Items.AddRange(new object[] { "从机模拟", "主机轮询" });
            cboWorkMode.SelectedIndex = 0;
            cboWorkMode.SelectedIndexChanged += delegate(object s, EventArgs e) {
                UpdateWorkModeUI();
            };
            flpTopRow1.Controls.Add(cboWorkMode);

            btnConnect = new Button { Text = "打开串口", Width = 85, Height = 25, Margin = new Padding(8, 2, 6, 0) };
            btnConnect.Click += BtnConnect_Click;
            flpTopRow1.Controls.Add(btnConnect);

            lblPortStatus = new Label
            {
                Text = "未连接",
                AutoSize = false,
                Width = 70,
                Height = 22,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.Gray,
                Margin = new Padding(2, 5, 2, 0)
            };
            flpTopRow1.Controls.Add(lblPortStatus);

            tlpTop.Controls.Add(flpTopRow1, 0, 0);

            // ── 第 2 行：模式专属参数与控制动作 ──
            FlowLayoutPanel flpTopRow2 = new FlowLayoutPanel();
            flpTopRow2.Dock = DockStyle.Fill;
            flpTopRow2.Margin = new Padding(0);
            flpTopRow2.Padding = new Padding(2, 2, 2, 0);
            flpTopRow2.WrapContents = false;
            flpTopRow2.AutoScroll = false;

            chkReplyAllIds = new CheckBox { Text = "全ID应答", AutoSize = true, Checked = true, Margin = new Padding(2, 6, 4, 0) };
            chkReplyAllIds.CheckedChanged += delegate(object s, EventArgs e) {
                _comm.ReplyAllIds = chkReplyAllIds.Checked;
                numSpecificId.Enabled = !chkReplyAllIds.Checked;
                if (!_isUpdatingUi) SavePersistentConfig();
            };
            flpTopRow2.Controls.Add(chkReplyAllIds);

            lblIdTag = new Label { Text = "从机ID:", AutoSize = true, Margin = new Padding(2, 6, 2, 0) };
            flpTopRow2.Controls.Add(lblIdTag);

            numSpecificId = new NumericUpDown { Minimum = 0, Maximum = 247, Value = 1, Width = 50, Enabled = false, Margin = new Padding(0, 3, 8, 0) };
            numSpecificId.ValueChanged += delegate(object s, EventArgs e) {
                int newId = (int)numSpecificId.Value;
                bool isMaster = (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller);
                int idx = (cboProtocol != null && cboProtocol.SelectedIndex >= 0) ? cboProtocol.SelectedIndex : 0;
                if (isMaster)
                {
                    if (idx == 3 && newId < 2) newId = 2;
                    bool idChanged = (_comm.TargetSlaveId != (byte)newId);
                    _comm.TargetSlaveId = (byte)newId;
                    if (!_isUpdatingUi && idChanged)
                    {
                        _hasMasterTelemetryReceived = false;
                        ClearMasterTelemetryDisplay();
                        ResetCommContextWithBannerGuard();
                    }
                    return;
                }
                _savedSlaveSpecificId = newId;
                _comm.SpecificId = newId;
                _comm.TargetSlaveId = (byte)newId;
                if (!_isUpdatingUi) SavePersistentConfig();
            };
            numSpecificId.Validating += delegate(object s, System.ComponentModel.CancelEventArgs e) { WarnIfPylonMasterIdClamped(); };
            numSpecificId.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) WarnIfPylonMasterIdClamped(); };
            flpTopRow2.Controls.Add(numSpecificId);

            // 从机通信层故障注入与单芯压差模拟控件 (激活态醒目高亮)
            chkSimSilence = new CheckBox { Text = "模拟断线", AutoSize = true, Margin = new Padding(4, 6, 6, 0) };
            chkSimSilence.CheckedChanged += delegate(object s, EventArgs e) {
                _comm.SimulateSilence = chkSimSilence.Checked;
                chkSimSilence.ForeColor = chkSimSilence.Checked ? Color.FromArgb(185, 28, 28) : SystemColors.ControlText;
                chkSimSilence.Font = chkSimSilence.Checked ? _flagFontBold : _flagFontRegular;
                SetStatusMessage(chkSimSilence.Checked
                    ? "已开启 [模拟断线]：从机不回传应答帧，用于验证逆变器通信失联故障"
                    : "已关闭 [模拟断线]：从机恢复正常应答", false);
            };
            flpTopRow2.Controls.Add(chkSimSilence);

            chkSimCrcErr = new CheckBox { Text = "校验错包", AutoSize = true, Margin = new Padding(4, 6, 6, 0) };
            chkSimCrcErr.CheckedChanged += delegate(object s, EventArgs e) {
                _comm.SimulateCorruptChecksum = chkSimCrcErr.Checked;
                chkSimCrcErr.ForeColor = chkSimCrcErr.Checked ? Color.FromArgb(185, 28, 28) : SystemColors.ControlText;
                chkSimCrcErr.Font = chkSimCrcErr.Checked ? _flagFontBold : _flagFontRegular;
                SetStatusMessage(chkSimCrcErr.Checked
                    ? "已开启 [校验错包]：从机应答帧注入 CRC/Checksum 错误，用于验证防误码容错"
                    : "已关闭 [校验错包]：从机恢复正常校验码", false);
            };
            flpTopRow2.Controls.Add(chkSimCrcErr);

            lblSimDelay = new Label { Text = "延时:", AutoSize = true, Margin = new Padding(4, 6, 2, 0) };
            flpTopRow2.Controls.Add(lblSimDelay);

            cboSimDelay = new NoWheelComboBox { Width = 76, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 3, 6, 0) };
            cboSimDelay.Items.AddRange(new object[] { "正常", "+100ms", "+300ms", "+800ms" });
            cboSimDelay.SelectedIndex = 0;
            cboSimDelay.SelectedIndexChanged += delegate(object s, EventArgs e) {
                switch (cboSimDelay.SelectedIndex)
                {
                    case 0: _comm.ExtraResponseDelayMs = 0; break;
                    case 1: _comm.ExtraResponseDelayMs = 100; break;
                    case 2: _comm.ExtraResponseDelayMs = 300; break;
                    case 3: _comm.ExtraResponseDelayMs = 800; break;
                }
                bool delayActive = (cboSimDelay.SelectedIndex > 0);
                cboSimDelay.ForeColor = delayActive ? Color.FromArgb(180, 83, 9) : SystemColors.WindowText;
                cboSimDelay.Font = delayActive ? _flagFontBold : _flagFontRegular;
                if (lblSimDelay != null)
                {
                    lblSimDelay.ForeColor = delayActive ? Color.FromArgb(180, 83, 9) : SystemColors.ControlText;
                    lblSimDelay.Font = delayActive ? _flagFontBold : _flagFontRegular;
                }
            };
            flpTopRow2.Controls.Add(cboSimDelay);

            lblCellDelta = new Label { Text = "压差:", AutoSize = true, Margin = new Padding(4, 6, 2, 0) };
            flpTopRow2.Controls.Add(lblCellDelta);

            cboCellDelta = new NoWheelComboBox { Width = 124, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 3, 4, 0) };
            cboCellDelta.Items.AddRange(new object[] { "自动(20/240mV)", "20mV", "50mV", "150mV", "300mV" });
            cboCellDelta.SelectedIndex = 0;
            cboCellDelta.SelectedIndexChanged += delegate(object s, EventArgs e) {
                if (_isUpdatingUi) return;
                int deltaMv = 0;
                switch (cboCellDelta.SelectedIndex)
                {
                    case 1: deltaMv = 20; break;
                    case 2: deltaMv = 50; break;
                    case 3: deltaMv = 150; break;
                    case 4: deltaMv = 300; break;
                    default: deltaMv = 0; break;
                }
                lock (_model.SyncRoot) { _model.CellImbalanceMv = deltaMv; }
                if (deltaMv == 0)
                {
                    SetStatusMessage("单芯压差已设为 自动(常态20mV / 压差告警自动注入240mV)", false);
                }
                else
                {
                    SetStatusMessage(string.Format("单芯压差已设为 {0}mV", deltaMv), false);
                }
            };
            flpTopRow2.Controls.Add(cboCellDelta);

            btnScanPacks = new Button { Text = "扫描从机", Width = 72, Height = 25, Margin = new Padding(4, 2, 6, 0), Visible = false };
            btnScanPacks.Click += delegate(object s, EventArgs e) {
                if (_comm.IsRunning && !_comm.IsPhysicalPortOpen)
                {
                    _comm.NotifyExternalPortLost("检测到串口物理连接已断开");
                    return;
                }
                if (!_comm.IsOpen)
                {
                    SetStatusMessage("⚠️ 请先打开串口再执行扫描", true);
                    FlashControlColor(btnConnect, Color.FromArgb(254, 243, 199), 1200);
                    return;
                }
                btnScanPacks.Enabled = false;
                try
                {
                    using (ScanProgressDialog dlg = new ScanProgressDialog(_comm))
                    {
                        DialogResult dr = dlg.ShowDialog(this);
                        if (dr == DialogResult.OK && dlg.SelectedSlaveId.HasValue)
                        {
                            byte selectedId = dlg.SelectedSlaveId.Value;
                            int idx = (cboProtocol != null && cboProtocol.SelectedIndex >= 0) ? cboProtocol.SelectedIndex : 0;
                            if (idx == 3 && selectedId < 2) selectedId = 2;
                            if (_comm.TargetSlaveId != selectedId)
                            {
                                _hasMasterTelemetryReceived = false;
                                ClearMasterTelemetryDisplay();
                                ResetCommContextWithBannerGuard();
                            }
                            BeginUiUpdate();
                            try
                            {
                                numSpecificId.Value = selectedId;
                            }
                            finally
                            {
                                EndUiUpdate();
                            }
                            _comm.TargetSlaveId = selectedId;
                            SetStatusMessage(string.Format("✓ 已切换至目标从机 ID: {0}", selectedId), true);
                            if (_comm.PollIntervalMs == 0 && _comm.IsOpen)
                            {
                                _comm.TriggerSinglePoll();
                            }
                        }
                    }
                }
                finally
                {
                    UpdateActionButtonsState();
                }
            };
            flpTopRow2.Controls.Add(btnScanPacks);

            lblPollInterval = new Label { Text = "轮询周期:", AutoSize = true, Margin = new Padding(4, 6, 2, 0), Visible = false };
            flpTopRow2.Controls.Add(lblPollInterval);

            cboPollInterval = new NoWheelComboBox { Width = 78, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(2, 3, 6, 0), Visible = false };
            cboPollInterval.Items.AddRange(new object[] { "100ms", "200ms", "500ms", "1000ms", "2000ms", "手动单步" });
            cboPollInterval.SelectedIndex = 2; // 默认 500ms
            cboPollInterval.SelectedIndexChanged += delegate(object s, EventArgs e) {
                switch (cboPollInterval.SelectedIndex)
                {
                    case 0: _comm.PollIntervalMs = 100; break;
                    case 1: _comm.PollIntervalMs = 200; break;
                    case 2: _comm.PollIntervalMs = 500; break;
                    case 3: _comm.PollIntervalMs = 1000; break;
                    case 4: _comm.PollIntervalMs = 2000; break;
                    case 5: _comm.PollIntervalMs = 0; break; // 手动单步
                }
                ResetCommContextWithBannerGuard();
                UpdateActionButtonsState();
            };
            flpTopRow2.Controls.Add(cboPollInterval);

            btnPollPause = new Button { Text = "暂停轮询", Width = 72, Height = 25, Margin = new Padding(4, 2, 6, 0), Visible = false };
            btnPollPause.Click += delegate(object s, EventArgs e) {
                _comm.IsPollingPaused = !_comm.IsPollingPaused;
                if (!_comm.IsPollingPaused)
                {
                    ResetCommContextWithBannerGuard();
                }
                ApplyPollPauseUiState();
                SetStatusMessage(_comm.IsPollingPaused ? "⏸ 主机轮询已暂停" : "▶ 主机轮询已恢复运行", true);
            };
            flpTopRow2.Controls.Add(btnPollPause);

            btnSinglePoll = new Button { Text = "单步轮询", Width = 72, Height = 25, Margin = new Padding(2, 2, 6, 0), Visible = false };
            btnSinglePoll.Click += delegate(object s, EventArgs e) {
                this.Validate();
                if (_comm.IsRunning && !_comm.IsPhysicalPortOpen)
                {
                    _comm.NotifyExternalPortLost("检测到串口物理连接已断开");
                    return;
                }
                if (!_comm.IsOpen)
                {
                    SetStatusMessage("⚠️ 请先打开串口再执行单步轮询", true);
                    FlashControlColor(btnConnect, Color.FromArgb(254, 243, 199), 1200);
                    return;
                }
                _comm.TriggerSinglePoll();
                SetStatusMessage(string.Format("▶ 已触发单步轮询 (目标从机 ID:{0})", _comm.TargetSlaveId), true);
                FlashControlColor(btnSinglePoll, Color.FromArgb(209, 250, 229), 600);
            };
            flpTopRow2.Controls.Add(btnSinglePoll);

            lblPollProfile = new Label { Text = "档位:", AutoSize = true, Margin = new Padding(2, 6, 2, 0), Visible = false };
            flpTopRow2.Controls.Add(lblPollProfile);

            cboPollProfile = new NoWheelComboBox { Width = 64, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(2, 3, 6, 0), Visible = false };
            cboPollProfile.Items.AddRange(new object[] { "标准", "全量" });
            cboPollProfile.SelectedIndex = 0;
            cboPollProfile.SelectedIndexChanged += delegate(object s, EventArgs e) {
                if (_comm != null && cboPollProfile.SelectedIndex >= 0)
                {
                    _comm.MasterPollProfile = (PollProfile)cboPollProfile.SelectedIndex;
                    if (!_isUpdatingUi)
                    {
                        ResetCommContextWithBannerGuard();
                        SetStatusMessage((_comm.MasterPollProfile == PollProfile.Full)
                            ? "轮询档位已切换为 [全量]（包含身份/全量寄存器/扩展诊断）"
                            : "轮询档位已切换为 [标准]（高频核心遥测与电芯电压）", false);
                    }
                }
            };
            flpTopRow2.Controls.Add(cboPollProfile);

            btnExportReport = new Button { Text = "导出报告", Width = 74, Height = 25, Margin = new Padding(2, 2, 4, 0), Visible = false };
            btnExportReport.Click += delegate(object s, EventArgs e) { ExportMasterReport(); };
            flpTopRow2.Controls.Add(btnExportReport);

            tlpTop.Controls.Add(flpTopRow2, 0, 1);

            gbTop.Controls.Add(tlpTop);
            mainLayout.Controls.Add(gbTop, 0, 0);

            // ══════════════════════════════════════════════════════════
            // 2. 核心工作区
            // ══════════════════════════════════════════════════════════
            splitMain = new SplitContainer();
            splitMain.Dock = DockStyle.Fill;
            splitMain.Orientation = Orientation.Vertical;
            splitMain.SplitterWidth = 8;
            splitMain.BackColor = SystemColors.Control;
            splitMain.SplitterMoved += delegate(object s, SplitterEventArgs e) {
                if (_splitterInitialized && !_isProgrammaticSplitterMove &&
                    this.WindowState != FormWindowState.Minimized &&
                    splitMain.Width > (splitMain.Panel1MinSize + splitMain.Panel2MinSize + 20))
                {
                    double ratio = (double)splitMain.SplitterDistance / splitMain.Width;
                    _splitterRatio = Math.Max(0.10, Math.Min(0.90, ratio));
                }
            };
            mainLayout.Controls.Add(splitMain, 0, 1);

            // ── 左半区：TabControl 参数与位设定 ──
            TabControl tabParams = new TabControl();
            tabParams.Dock = DockStyle.Fill;
            splitMain.Panel1.Controls.Add(tabParams);

            TabPage tabAnalog = new TabPage("电池模拟量设定");
            tabAnalog.Padding = new Padding(8);
            tabAnalog.BackColor = SystemColors.Window;
            tabAnalog.AutoScroll = true;

            TabPage tabFlags = new TabPage("状态位与告警/保护");
            tabFlags.Padding = new Padding(8);
            tabFlags.BackColor = SystemColors.Window;
            tabFlags.AutoScroll = true;

            tabParams.TabPages.AddRange(new TabPage[] { tabAnalog, tabFlags });

            BuildAnalogTab(tabAnalog);
            BuildFlagsTab(tabFlags);

            // ── 右半区：实时报文监视器 & 主机多 Tab 看板 ──
            BuildMonitorPanel(splitMain.Panel2);
            BuildMasterRightPanel(splitMain.Panel2);
        }

        // ══════════════════════════════════════════════════════════
        // 3. 模拟量参数设定面板构建
        // ══════════════════════════════════════════════════════════
        private void BuildAnalogTab(TabPage parent)
        {
            MouseEventHandler onBlankMouseDown = delegate(object s, MouseEventArgs e) {
                if (_currentFocusedControl != null)
                {
                    if (_isDirty.ContainsKey(_currentFocusedControl) && _isDirty[_currentFocusedControl])
                    {
                        CommitSingleControl(_currentFocusedControl);
                    }
                    _currentFocusedControl = null;
                }
                statusStrip.Focus();
            };

            TableLayoutPanel pnlTab = new TableLayoutPanel();
            pnlTab.Dock = DockStyle.Fill;
            pnlTab.RowCount = 2;
            pnlTab.ColumnCount = 1;
            pnlTab.RowStyles.Add(new RowStyle(SizeType.Absolute, 226f));
            pnlTab.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            pnlTab.MouseDown += onBlankMouseDown;
            parent.MouseDown += onBlankMouseDown;

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.RowCount = 6;
            grid.ColumnCount = 4;
            grid.Padding = new Padding(4, 4, 4, 4);
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.MouseDown += onBlankMouseDown;

            for (int i = 0; i < 6; i++)
            {
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
            }

            Func<string, Label> createLbl = delegate(string txt) {
                Label l = new Label { Text = txt, Anchor = AnchorStyles.Left, AutoSize = true };
                l.MouseDown += onBlankMouseDown;
                return l;
            };

            // 行 0: 电压 (V) / 电流 (A)
            grid.Controls.Add(createLbl("电池总电压 (V):"), 0, 0);
            numVoltage = CreateBoundNumeric(2, 0, 1000, 0.1M, 28.00M);
            grid.Controls.Add(numVoltage, 1, 0);

            grid.Controls.Add(createLbl("充放电流 (A):"), 2, 0);
            numCurrent = CreateBoundNumeric(2, -1000, 1000, 1.0M, 0.00M);
            grid.Controls.Add(numCurrent, 3, 0);

            // 行 1: SOC (%) / SOH (%)
            grid.Controls.Add(createLbl("电池 SOC (%):"), 0, 1);
            numSoc = CreateBoundNumeric(1, 0, 100, 1M, 100M);
            grid.Controls.Add(numSoc, 1, 1);

            grid.Controls.Add(createLbl("健康度 SOH (%):"), 2, 1);
            numSoh = CreateBoundNumeric(0, 0, 100, 1M, 100M);
            grid.Controls.Add(numSoh, 3, 1);

            // 行 2: CV 恒压点 (V) / 放电截止点 (V)
            grid.Controls.Add(createLbl("CV 恒压点 (V):"), 0, 2);
            numCvVolt = CreateBoundNumeric(2, 0, 1000, 0.1M, 28.80M);
            grid.Controls.Add(numCvVolt, 1, 2);

            grid.Controls.Add(createLbl("放电截止点 (V):"), 2, 2);
            numCutoffVolt = CreateBoundNumeric(2, 0, 1000, 0.1M, 21.00M);
            grid.Controls.Add(numCutoffVolt, 3, 2);

            // 行 3: 剩余容量 (Ah) / 满充容量 (Ah)
            grid.Controls.Add(createLbl("剩余容量 (Ah):"), 0, 3);
            numRemCap = CreateBoundNumeric(1, 0, 10000, 5M, 100M);
            grid.Controls.Add(numRemCap, 1, 3);

            grid.Controls.Add(createLbl("满充容量 (Ah):"), 2, 3);
            numFullCap = CreateBoundNumeric(1, 0, 10000, 5M, 100M);
            grid.Controls.Add(numFullCap, 3, 3);

            // 行 4: 最大充电电流 (A) / 最大放电电流 (A)
            grid.Controls.Add(createLbl("最大充电电流 (A):"), 0, 4);
            numMaxChgI = CreateBoundNumeric(1, 0, 1000, 5M, 100M);
            grid.Controls.Add(numMaxChgI, 1, 4);

            grid.Controls.Add(createLbl("最大放电电流 (A):"), 2, 4);
            numMaxDisI = CreateBoundNumeric(1, 0, 1000, 5M, 100M);
            grid.Controls.Add(numMaxDisI, 3, 4);

            // 行 5: 最高温度 (℃) / 循环次数 (次)
            grid.Controls.Add(createLbl("最高温度 (℃):"), 0, 5);
            numTemp = CreateBoundNumeric(1, -50, 150, 1M, 28M);
            grid.Controls.Add(numTemp, 1, 5);

            grid.Controls.Add(createLbl("循环次数 (次):"), 2, 5);
            numCycleCount = CreateBoundNumeric(0, 0, 65535, 10M, 50M);
            grid.Controls.Add(numCycleCount, 3, 5);

            pnlTab.Controls.Add(grid, 0, 0);

            // ── 行 1: 24V / 48V 一键基准与串数设定栏 ──
            FlowLayoutPanel flpActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(4, 4, 4, 4),
                WrapContents = true
            };
            flpActions.MouseDown += onBlankMouseDown;

            btnProfile3KU = new Button
            {
                Text = "24V (3KU)",
                Width = 92,
                Height = 26,
                Margin = new Padding(2, 2, 4, 2)
            };
            btnProfile3KU.Click += delegate(object s, EventArgs e) {
                SaveUndoResetSnapshot();
                _model.ApplyProfile("3KU");
                SyncModelToUI();
                CommitAllControls();
                SetStatusMessage("已应用 [24V (3KU) / 8S] 基准参数套系", true);
                SavePersistentConfig();
            };

            btnProfile6KU = new Button
            {
                Text = "48V (6KU)",
                Width = 92,
                Height = 26,
                Margin = new Padding(2, 2, 6, 2)
            };
            btnProfile6KU.Click += delegate(object s, EventArgs e) {
                SaveUndoResetSnapshot();
                _model.ApplyProfile("6KU");
                SyncModelToUI();
                CommitAllControls();
                SetStatusMessage("已应用 [48V (6KU) / 16S] 基准参数套系", true);
                SavePersistentConfig();
            };

            lblCellCount = new Label
            {
                Text = "串数:",
                AutoSize = true,
                Margin = new Padding(4, 6, 2, 2)
            };
            lblCellCount.MouseDown += onBlankMouseDown;

            cboCellCount = new NoWheelComboBox
            {
                Width = 88,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 3, 6, 2)
            };
            cboCellCount.Items.AddRange(new object[] { "8S (24V)", "15S (48V)", "16S (48V)" });
            cboCellCount.SelectedIndex = 2;
            cboCellCount.SelectedIndexChanged += delegate(object s, EventArgs e) {
                if (_isUpdatingUi) return;
                int cells = 16;
                if (cboCellCount.SelectedIndex == 0) cells = 8;
                else if (cboCellCount.SelectedIndex == 1) cells = 15;
                double vPack;
                lock (_model.SyncRoot)
                {
                    _model.CellCount = cells;
                    vPack = _model.Voltage;
                }
                lblStatusText.Text = string.Format("模拟串数已设为 {0} (当前总压 {1:F2}V)", cboCellCount.SelectedItem, vPack);
                SavePersistentConfig();
            };

            chkAutoAdapt = new CheckBox
            {
                Text = "自适应识别",
                AutoSize = true,
                Checked = false,
                Margin = new Padding(4, 5, 4, 2),
                Font = _flagFontRegular
            };
            chkAutoAdapt.CheckedChanged += delegate(object s, EventArgs e) {
                _comm.AutoAdaptEnabled = chkAutoAdapt.Checked;
                if (!_isUpdatingUi)
                {
                    lblStatusText.Text = chkAutoAdapt.Checked
                        ? "智能自适应已开启：收到逆变器报文时将自动匹配通信协议（保持当前电压与串数）"
                        : "智能自适应已关闭：保持当前手动协议与参数配置";
                    SavePersistentConfig();
                }
            };

            lblHint = new Label
            {
                Text = "按 Enter 或失焦自动生效",
                AutoSize = true,
                ForeColor = Color.DimGray,
                Font = _uiFont85,
                Margin = new Padding(6, 6, 2, 2)
            };
            lblHint.MouseDown += onBlankMouseDown;

            flpActions.Controls.Add(btnProfile3KU);
            flpActions.Controls.Add(btnProfile6KU);
            flpActions.Controls.Add(lblCellCount);
            flpActions.Controls.Add(cboCellCount);
            flpActions.Controls.Add(chkAutoAdapt);
            flpActions.Controls.Add(lblHint);

            pnlTab.Controls.Add(flpActions, 0, 1);

            parent.Controls.Add(pnlTab);
        }

        // ══════════════════════════════════════════════════════════
        // 核心 NumericUpDown 交互行为与参数校验
        // ══════════════════════════════════════════════════════════
        private static TextBox GetInnerTextBox(NumericUpDown num)
        {
            if (num == null) return null;
            for (int i = 0; i < num.Controls.Count; i++)
            {
                if (num.Controls[i] is TextBox)
                    return (TextBox)num.Controls[i];
            }
            return null;
        }

        private NumericUpDown CreateBoundNumeric(int decimals, decimal min, decimal max, decimal increment, decimal initVal)
        {
            TelemetryNumericUpDown num = new TelemetryNumericUpDown
            {
                DecimalPlaces = decimals,
                Minimum = min,
                Maximum = max,
                Increment = increment,
                Value = initVal,
                Width = 110,
                Anchor = AnchorStyles.Left | AnchorStyles.Right
            };

            _committedValues[num] = initVal;
            _isDirty[num] = false;

            TextBox innerTb = GetInnerTextBox(num);

            num.Enter += delegate(object s, EventArgs e) {
                _currentFocusedControl = num;
            };

            if (innerTb != null)
            {
                innerTb.Enter += delegate(object s, EventArgs e) {
                    _currentFocusedControl = num;
                };

                innerTb.TextChanged += delegate(object s, EventArgs e) {
                    if (!_isUpdatingUi && !num.ReadOnly)
                    {
                        SetNumericDirtyState(num, true);
                    }
                };

                innerTb.KeyDown += delegate(object s, KeyEventArgs e) {
                    HandleNumericKeyDown(num, e);
                };

                innerTb.Leave += delegate(object s, EventArgs e) {
                    if (_isDirty.ContainsKey(num) && _isDirty[num])
                    {
                        CommitSingleControl(num);
                    }
                    if (_currentFocusedControl == num)
                    {
                        _currentFocusedControl = null;
                    }
                };
            }

            num.ValueChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi && !num.ReadOnly)
                {
                    SetNumericDirtyState(num, true);
                }
            };

            num.KeyDown += delegate(object s, KeyEventArgs e) {
                HandleNumericKeyDown(num, e);
            };

            num.Leave += delegate(object s, EventArgs e) {
                if (_isDirty.ContainsKey(num) && _isDirty[num])
                {
                    CommitSingleControl(num);
                }
                if (_currentFocusedControl == num)
                {
                    _currentFocusedControl = null;
                }
            };

            return num;
        }

        private static string FormatNumericValue(decimal val, int decimalPlaces)
        {
            string fmt = (decimalPlaces > 0) ? ("F" + decimalPlaces.ToString(CultureInfo.InvariantCulture)) : "F0";
            return val.ToString(fmt, CultureInfo.InvariantCulture);
        }

        private void RollbackNumeric(NumericUpDown num)
        {
            if (num == null) return;
            BeginUiUpdate();
            try
            {
                decimal committed = _committedValues.ContainsKey(num) ? _committedValues[num] : num.Value;
                decimal rounded = ParameterValidator.RoundToPrecision(committed, num.DecimalPlaces);
                decimal clamped = Math.Max(num.Minimum, Math.Min(num.Maximum, rounded));
                num.Value = clamped;
                TextBox tb = GetInnerTextBox(num);
                if (tb != null)
                {
                    if (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller && !_hasMasterTelemetryReceived)
                    {
                        tb.Text = "";
                    }
                    else
                    {
                        tb.Text = FormatNumericValue(clamped, num.DecimalPlaces);
                    }
                    tb.SelectionLength = 0;
                }
                SetNumericDirtyState(num, false);
            }
            finally
            {
                EndUiUpdate();
            }
        }

        private void CancelAndRollbackCurrentEdit()
        {
            if (_currentFocusedControl != null)
            {
                RollbackNumeric(_currentFocusedControl);
                _currentFocusedControl = null;
            }
            statusStrip.Focus();
        }

        private void HandleNumericKeyDown(NumericUpDown num, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || (e.Control && e.KeyCode == Keys.S))
            {
                CommitSingleControl(num);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                RollbackNumeric(num);
                CancelAndRollbackCurrentEdit();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private bool TryGetNumericParamKind(NumericUpDown num, out NumericParamKind kind)
        {
            if (num == numVoltage) { kind = NumericParamKind.Voltage; return true; }
            if (num == numCurrent) { kind = NumericParamKind.Current; return true; }
            if (num == numTemp) { kind = NumericParamKind.Temperature; return true; }
            if (num == numSoc) { kind = NumericParamKind.SOC; return true; }
            if (num == numSoh) { kind = NumericParamKind.SOH; return true; }
            if (num == numRemCap) { kind = NumericParamKind.RemainingCapacity; return true; }
            if (num == numFullCap) { kind = NumericParamKind.FullCapacity; return true; }
            if (num == numMaxChgI) { kind = NumericParamKind.MaxChargeCurrent; return true; }
            if (num == numMaxDisI) { kind = NumericParamKind.MaxDischargeCurrent; return true; }
            if (num == numCvVolt) { kind = NumericParamKind.CVVoltage; return true; }
            if (num == numCutoffVolt) { kind = NumericParamKind.CutoffVoltage; return true; }
            if (num == numCycleCount) { kind = NumericParamKind.CycleCount; return true; }
            kind = NumericParamKind.Voltage;
            return false;
        }

        private BmsProtocolType GetSelectedProtocolType()
        {
            int protIdx = (cboProtocol != null && cboProtocol.SelectedIndex >= 0) ? cboProtocol.SelectedIndex : 0;
            switch (protIdx)
            {
                case 1: return BmsProtocolType.GROWATT_MODBUS;
                case 2: return BmsProtocolType.VOLTRONIC_MODBUS;
                case 3: return BmsProtocolType.PYLONTECH_ASCII;
                case 4: return BmsProtocolType.LIB_MODBUS;
                case 5: return BmsProtocolType.JBD;
                default: return BmsProtocolType.CVTE;
            }
        }

        // ── 参数非法边界拦截校验 ──
        private bool ValidateNumeric(NumericUpDown num, decimal value, out string message)
        {
            message = string.Empty;
            NumericParamKind kind;
            if (!TryGetNumericParamKind(num, out kind)) return true;

            ValidationContext ctx = new ValidationContext();
            ctx.CurrentFullCap = (numFullCap != null)
                ? (_committedValues.ContainsKey(numFullCap) ? _committedValues[numFullCap] : numFullCap.Value)
                : 0M;
            ctx.CurrentRemCap = (numRemCap != null)
                ? (_committedValues.ContainsKey(numRemCap) ? _committedValues[numRemCap] : numRemCap.Value)
                : 0M;
            ctx.CurrentCvVolt = (numCvVolt != null)
                ? (_committedValues.ContainsKey(numCvVolt) ? _committedValues[numCvVolt] : numCvVolt.Value)
                : 0M;
            ctx.CurrentCutoffVolt = (numCutoffVolt != null)
                ? (_committedValues.ContainsKey(numCutoffVolt) ? _committedValues[numCutoffVolt] : numCutoffVolt.Value)
                : 0M;
            ctx.IsCutoffEnabled = (numCutoffVolt != null && numCutoffVolt.Enabled);
            ctx.ProtocolType = GetSelectedProtocolType();
            ctx.WorkMode = (_comm != null) ? _comm.CurrentWorkMode : WorkMode.SlaveSimulator;

            return ParameterValidator.ValidateNumericValue(kind, value, ctx, out message);
        }

        private bool TryCommitNumeric(NumericUpDown num, bool updateStatusOnSuccess, out string errorMsg)
        {
            bool blockedByProtection;
            return TryCommitNumeric(num, updateStatusOnSuccess, out errorMsg, out blockedByProtection);
        }

        private bool TryCommitNumeric(NumericUpDown num, bool updateStatusOnSuccess, out string errorMsg, out bool blockedByProtection)
        {
            errorMsg = string.Empty;
            blockedByProtection = false;
            if (num == null) return false;

            if (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller)
            {
                RollbackNumeric(num);
                return false;
            }

            decimal targetVal;
            TextBox tb = GetInnerTextBox(num);
            if (tb != null)
            {
                decimal parsed;
                if (ParameterValidator.TryParseNumericText(tb.Text, num.DecimalPlaces, out parsed))
                {
                    if (parsed < num.Minimum || parsed > num.Maximum)
                    {
                        FlashControlColor(num, Color.FromArgb(254, 202, 202));
                        RollbackNumeric(num);
                        errorMsg = string.Format(CultureInfo.InvariantCulture,
                            "⛔ 非法输入: 数值 ({0}) 超出允许量程 [{1} ~ {2}]，已自动拦截回滚！",
                            parsed, num.Minimum, num.Maximum);
                        lblStatusText.Text = errorMsg;
                        return false;
                    }

                    string validationMsg;
                    if (!ValidateNumeric(num, parsed, out validationMsg))
                    {
                        FlashControlColor(num, Color.FromArgb(254, 202, 202));
                        RollbackNumeric(num);
                        errorMsg = "⛔ " + validationMsg;
                        lblStatusText.Text = errorMsg;
                        return false;
                    }

                    targetVal = parsed;
                    BeginUiUpdate();
                    try
                    {
                        num.Value = targetVal;
                        tb.Text = FormatNumericValue(targetVal, num.DecimalPlaces);
                        tb.SelectionLength = 0;
                    }
                    finally
                    {
                        EndUiUpdate();
                    }
                }
                else
                {
                    FlashControlColor(num, Color.FromArgb(254, 202, 202));
                    RollbackNumeric(num);
                    errorMsg = "⛔ 非法输入: 格式解析失败，已自动拦截回滚！";
                    lblStatusText.Text = errorMsg;
                    return false;
                }
            }
            else
            {
                decimal rounded = ParameterValidator.RoundToPrecision(num.Value, num.DecimalPlaces);
                if (rounded < num.Minimum || rounded > num.Maximum)
                {
                    FlashControlColor(num, Color.FromArgb(254, 202, 202));
                    RollbackNumeric(num);
                    errorMsg = string.Format(CultureInfo.InvariantCulture,
                        "⛔ 非法输入: 数值 ({0}) 超出允许量程 [{1} ~ {2}]，已自动拦截回滚！",
                        rounded, num.Minimum, num.Maximum);
                    lblStatusText.Text = errorMsg;
                    return false;
                }

                string validationMsg;
                if (!ValidateNumeric(num, rounded, out validationMsg))
                {
                    FlashControlColor(num, Color.FromArgb(254, 202, 202));
                    RollbackNumeric(num);
                    errorMsg = "⛔ " + validationMsg;
                    lblStatusText.Text = errorMsg;
                    return false;
                }

                targetVal = rounded;
                BeginUiUpdate();
                try
                {
                    num.Value = targetVal;
                }
                finally
                {
                    EndUiUpdate();
                }
            }

            _committedValues[num] = targetVal;
            blockedByProtection = ApplyCommittedValueToModel(num);
            if (!blockedByProtection)
            {
                FlashControlColor(num, Color.FromArgb(198, 246, 213));
                SetNumericDirtyState(num, false);
                if (updateStatusOnSuccess)
                {
                    lblStatusText.Text = "✓ 数值已提交生效";
                }
            }
            else
            {
                SetNumericDirtyState(num, false);
            }
            return true;
        }

        private void CommitSingleControl(NumericUpDown num)
        {
            string err;
            TryCommitNumeric(num, true, out err);
        }

        private void CommitAllControls()
        {
            if (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller) return;

            NumericUpDown[] controls = new NumericUpDown[] {
                numVoltage, numCurrent, numTemp, numSoc, numSoh,
                numFullCap, numRemCap, numMaxChgI, numMaxDisI, numCvVolt, numCutoffVolt, numCycleCount
            };

            bool hasError = false;
            string firstError = null;
            bool anyBlockedByProtection = false;

            foreach (NumericUpDown num in controls)
            {
                if (num == null) continue;
                if (!num.Enabled)
                {
                    SetNumericDirtyState(num, false);
                    continue;
                }

                string err;
                bool blocked;
                if (!TryCommitNumeric(num, false, out err, out blocked))
                {
                    if (!hasError)
                    {
                        hasError = true;
                        firstError = err;
                    }
                }
                else if (blocked)
                {
                    anyBlockedByProtection = true;
                }
            }

            if (hasError)
            {
                if (!string.IsNullOrEmpty(firstError)) lblStatusText.Text = firstError;
            }
            else if (!anyBlockedByProtection)
            {
                lblStatusText.Text = "✓ 默认参数已全部提交生效";
            }
        }

        private bool ApplyCommittedValueToModel(NumericUpDown num)
        {
            if (num == null) return false;
            decimal val = _committedValues.ContainsKey(num) ? _committedValues[num] : num.Value;

            if (num == numMaxChgI || num == numMaxDisI)
            {
                bool isCharge = (num == numMaxChgI);
                double requested = (double)val;
                if (requested > 0.0)
                {
                    if (isCharge) _userConfiguredMaxChgI = requested;
                    else _userConfiguredMaxDisI = requested;
                }
                else
                {
                    bool canFlowNow;
                    lock (_model.SyncRoot)
                    {
                        canFlowNow = isCharge ? _model.CanCharge : _model.CanDischarge;
                    }
                    if (canFlowNow)
                    {
                        if (isCharge) _userConfiguredMaxChgI = 0.0;
                        else _userConfiguredMaxDisI = 0.0;
                    }
                }

                bool autoEnabled;
                double effectiveLimit;
                bool blockedByProtection = ParameterValidator.ApplyConfiguredCurrentLimit(
                    _model, isCharge, requested, out autoEnabled, out effectiveLimit);

                if (autoEnabled)
                {
                    BeginUiUpdate();
                    try
                    {
                        if (isCharge && chkChgEn != null) chkChgEn.Checked = true;
                        else if (!isCharge && chkDisEn != null) chkDisEn.Checked = true;
                    }
                    finally
                    {
                        EndUiUpdate();
                    }
                    UpdateAlarmProtectionVisualStyles();
                }

                if (blockedByProtection)
                {
                    BeginUiUpdate();
                    try
                    {
                        UpdateNumericCommitted(num, (decimal)effectiveLimit);
                    }
                    finally
                    {
                        EndUiUpdate();
                    }
                    FlashControlColor(num, Color.FromArgb(254, 240, 138));
                    double remembered = isCharge ? _userConfiguredMaxChgI : _userConfiguredMaxDisI;
                    lblStatusText.Text = string.Format(CultureInfo.InvariantCulture,
                        "⚠️ 当前存在{0}保护跳闸：已拦截输出并将{1}强制置 {2:F1}A（已记忆目标上限 {3:F1}A，全清恢复后自动还原）",
                        isCharge ? "充电" : "放电",
                        isCharge ? "最大充电电流" : "最大放电电流",
                        effectiveLimit,
                        remembered);
                    return true;
                }

                return false;
            }

            lock (_model.SyncRoot)
            {
                if (num == numVoltage) _model.Voltage = (double)val;
                else if (num == numCurrent) _model.Current = (double)val;
                else if (num == numTemp) _model.Temperature = (double)val;
                else if (num == numSoc) _model.SOC = (double)val;
                else if (num == numSoh) _model.SOH = (double)val;
                else if (num == numRemCap) _model.RemainingCapacity = (double)val;
                else if (num == numFullCap) _model.FullCapacity = (double)val;
                else if (num == numCvVolt) _model.CVVoltage = (double)val;
                else if (num == numCutoffVolt) _model.CutoffVoltage = (double)val;
                else if (num == numCycleCount) _model.CycleCount = (int)val;
            }
            return false;
        }

        private void SetNumericDirtyState(NumericUpDown num, bool dirty)
        {
            if (num == null) return;
            _isDirty[num] = dirty;
            if (dirty)
            {
                Color dirtyBg = Color.FromArgb(254, 249, 195);
                Timer tmr;
                if (_flashTimers.TryGetValue(num, out tmr) && tmr != null)
                {
                    tmr.Stop();
                }
                num.BackColor = dirtyBg;
                TextBox tb = GetInnerTextBox(num);
                if (tb != null) tb.BackColor = dirtyBg;
            }
            else
            {
                Timer tmr;
                bool flashing = (_flashTimers.TryGetValue(num, out tmr) && tmr != null && tmr.Enabled);
                if (!flashing)
                {
                    num.BackColor = SystemColors.Window;
                    TextBox tb = GetInnerTextBox(num);
                    if (tb != null) tb.BackColor = SystemColors.Window;
                }
            }
        }

        private void FlashControlColor(Control ctrl, Color color, int intervalMs = 1200)
        {
            if (ctrl == null || ctrl.IsDisposed) return;

            Color defaultBg = (ctrl is NumericUpDown || ctrl is TextBox || ctrl is ComboBox) ? SystemColors.Window : SystemColors.Control;

            if (ctrl is Button)
            {
                ((Button)ctrl).UseVisualStyleBackColor = false;
            }
            ctrl.BackColor = color;
            if (ctrl is NumericUpDown)
            {
                TextBox tb = GetInnerTextBox((NumericUpDown)ctrl);
                if (tb != null) tb.BackColor = color;
            }

            if (!_flashTimers.ContainsKey(ctrl))
            {
                Timer tmr = new Timer { Interval = intervalMs };
                tmr.Tick += delegate(object s, EventArgs e) {
                    tmr.Stop();
                    if (!ctrl.IsDisposed)
                    {
                        if (ctrl is NumericUpDown && _isDirty.ContainsKey((NumericUpDown)ctrl) && _isDirty[(NumericUpDown)ctrl])
                        {
                            return;
                        }
                        ctrl.BackColor = defaultBg;
                        if (ctrl is Button)
                        {
                            ((Button)ctrl).UseVisualStyleBackColor = true;
                        }
                        if (ctrl is NumericUpDown)
                        {
                            TextBox tb = GetInnerTextBox((NumericUpDown)ctrl);
                            if (tb != null) tb.BackColor = defaultBg;
                        }
                    }
                };
                _flashTimers[ctrl] = tmr;
            }

            _flashTimers[ctrl].Interval = intervalMs;
            _flashTimers[ctrl].Stop();
            _flashTimers[ctrl].Start();
        }

        private bool IsEditableTextFocused()
        {
            Control active = this.ActiveControl;
            if (active is ContainerControl)
            {
                Control inner = ((ContainerControl)active).ActiveControl;
                if (inner != null) active = inner;
            }
            if (active is TextBoxBase)
            {
                return !((TextBoxBase)active).ReadOnly;
            }
            if (active is NumericUpDown)
            {
                return !((NumericUpDown)active).ReadOnly;
            }
            return false;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_currentFocusedControl != null && _committedValues.ContainsKey(_currentFocusedControl))
            {
                if (keyData == Keys.Enter || keyData == (Keys.Control | Keys.S))
                {
                    CommitSingleControl(_currentFocusedControl);
                    return true;
                }
                if (keyData == Keys.Escape)
                {
                    RollbackNumeric(_currentFocusedControl);
                    CancelAndRollbackCurrentEdit();
                    return true;
                }
            }

            if (!IsEditableTextFocused())
            {
                if (keyData == Keys.F5)
                {
                    BtnConnect_Click(this, EventArgs.Empty);
                    return true;
                }
                if (keyData == Keys.F6)
                {
                    if (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller && btnPollPause != null && btnPollPause.Enabled)
                    {
                        btnPollPause.PerformClick();
                    }
                    return true;
                }
                if (keyData == Keys.F7)
                {
                    if (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller && btnSinglePoll != null)
                    {
                        btnSinglePoll.PerformClick();
                    }
                    return true;
                }
                if (keyData == (Keys.Control | Keys.E))
                {
                    if (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller)
                    {
                        if (btnExportReport != null && btnExportReport.Enabled)
                        {
                            ExportMasterReport();
                        }
                        else
                        {
                            SetStatusMessage("暂无可导出的抓包数据", true);
                        }
                    }
                    else
                    {
                        BtnExportLog_Click(this, EventArgs.Empty);
                    }
                    return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.S)
            {
                if (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }
                if (_currentFocusedControl != null)
                {
                    CommitSingleControl(_currentFocusedControl);
                }
                else
                {
                    CommitAllControls();
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        // ══════════════════════════════════════════════════════════
        // 4. 状态位与告警/保护矩阵面板构建
        // ══════════════════════════════════════════════════════════
        private void BuildFlagsTab(TabPage parent)
        {
            TableLayoutPanel mainFlags = new TableLayoutPanel();
            mainFlags.Dock = DockStyle.Fill;
            mainFlags.RowCount = 4;
            mainFlags.ColumnCount = 1;
            mainFlags.AutoScroll = true;
            mainFlags.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
            mainFlags.RowStyles.Add(new RowStyle(SizeType.Absolute, 100f));
            mainFlags.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            mainFlags.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            // ── 0. 告警与保护一键复位栏 ──
            flpQuickPresets = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(2, 3, 2, 1),
                WrapContents = false
            };

            Button btnPresetClear = new Button
            {
                Text = "全清恢复 (清除所有告警与保护)",
                Width = 210,
                Height = 25,
                Margin = new Padding(2, 1, 4, 1)
            };
            btnPresetClear.Click += delegate(object s, EventArgs e) {
                SaveUndoResetSnapshot();
                _model.RestoreNormalOperation(
                    _userConfiguredMaxChgI > 0 ? _userConfiguredMaxChgI : 100.0,
                    _userConfiguredMaxDisI > 0 ? _userConfiguredMaxDisI : 100.0);
                SyncModelToUI();
                SetStatusMessage("已清除所有告警与保护跳闸标志，并恢复充放电使能与限流", true);
            };

            btnUndoReset = new Button
            {
                Text = "撤销重置",
                Width = 84,
                Height = 25,
                Margin = new Padding(4, 1, 4, 1),
                Enabled = false
            };
            btnUndoReset.Click += delegate(object s, EventArgs e) {
                if (_lastPresetUndo == null) return;
                _model.RestoreSnapshot(_lastPresetUndo);
                _userConfiguredMaxChgI = _lastPresetUndoMaxChgI;
                _userConfiguredMaxDisI = _lastPresetUndoMaxDisI;
                _lastPresetUndo = null;
                btnUndoReset.Enabled = false;
                SyncModelToUI();
                SavePersistentConfig();
                SetStatusMessage("✓ 已撤销上次参数重置并还原状态", true);
            };

            flpQuickPresets.Controls.Add(btnPresetClear);
            flpQuickPresets.Controls.Add(btnUndoReset);
            mainFlags.Controls.Add(flpQuickPresets, 0, 0);

            // ── 1. 状态位 ──
            GroupBox gbStatus = new GroupBox();
            gbStatus.Text = "系统状态标志位";
            gbStatus.Dock = DockStyle.Fill;

            FlowLayoutPanel flpStatus = new FlowLayoutPanel();
            flpStatus.Dock = DockStyle.Fill;
            flpStatus.AutoScroll = true;

            Action refreshChargeDischargeLimits = delegate() {
                if (_isUpdatingUi) return;

                double effectiveMaxChg;
                double effectiveMaxDis;
                lock (_model.SyncRoot)
                {
                    if (_model.MaxChargeCurrent > 0) _userConfiguredMaxChgI = _model.MaxChargeCurrent;
                    if (_model.MaxDischargeCurrent > 0) _userConfiguredMaxDisI = _model.MaxDischargeCurrent;

                    double cfgChg = (_userConfiguredMaxChgI >= 0.0) ? _userConfiguredMaxChgI : 100.0;
                    double cfgDis = (_userConfiguredMaxDisI >= 0.0) ? _userConfiguredMaxDisI : 100.0;

                    bool canCharge;
                    bool canDischarge;
                    ParameterValidator.ComputeEffectiveLimits(
                        _model, cfgChg, cfgDis, out canCharge, out canDischarge, out effectiveMaxChg, out effectiveMaxDis);

                    _model.MaxChargeCurrent = effectiveMaxChg;
                    _model.MaxDischargeCurrent = effectiveMaxDis;
                }

                BeginUiUpdate();
                try
                {
                    UpdateNumericCommitted(numMaxChgI, (decimal)effectiveMaxChg);
                    UpdateNumericCommitted(numMaxDisI, (decimal)effectiveMaxDis);
                }
                finally
                {
                    EndUiUpdate();
                }
            };

            chkChgEn = new CheckBox(); chkChgEn.Text = "充电使能"; chkChgEn.Checked = true; chkChgEn.AutoSize = true; chkChgEn.Margin = new Padding(6);
            chkChgEn.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi)
                {
                    bool v = chkChgEn.Checked;
                    lock (_model.SyncRoot) { _model.StatusChargeEnable = v; }
                    refreshChargeDischargeLimits();
                }
            };

            chkDisEn = new CheckBox(); chkDisEn.Text = "放电使能"; chkDisEn.Checked = true; chkDisEn.AutoSize = true; chkDisEn.Margin = new Padding(6);
            chkDisEn.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi)
                {
                    bool v = chkDisEn.Checked;
                    lock (_model.SyncRoot) { _model.StatusDischargeEnable = v; }
                    refreshChargeDischargeLimits();
                }
            };

            chkForceChg = new CheckBox(); chkForceChg.Text = "请求强制充电"; chkForceChg.AutoSize = true; chkForceChg.Margin = new Padding(6);
            chkForceChg.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi)
                {
                    bool v = chkForceChg.Checked;
                    lock (_model.SyncRoot) { _model.StatusForceCharge = v; }
                }
            };

            chkFullChg = new CheckBox(); chkFullChg.Text = "请求满充"; chkFullChg.AutoSize = true; chkFullChg.Margin = new Padding(6);
            chkFullChg.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkFullChg.Checked;
                    lock (_model.SyncRoot) { _model.StatusFullCharge = v; }
                }
            };

            chkBalance = new CheckBox(); chkBalance.Text = "电芯均衡中"; chkBalance.AutoSize = true; chkBalance.Margin = new Padding(6);
            chkBalance.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkBalance.Checked;
                    lock (_model.SyncRoot) { _model.StatusBalancing = v; }
                }
            };

            chkSleep = new CheckBox(); chkSleep.Text = "休眠状态"; chkSleep.AutoSize = true; chkSleep.Margin = new Padding(6);
            chkSleep.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkSleep.Checked;
                    lock (_model.SyncRoot) { _model.StatusSleep = v; }
                }
            };

            flpStatus.Controls.AddRange(new Control[] { chkChgEn, chkDisEn, chkForceChg, chkFullChg, chkBalance, chkSleep });
            gbStatus.Controls.Add(flpStatus);
            mainFlags.Controls.Add(gbStatus, 0, 1);

            // ── 2. 告警位 ──
            GroupBox gbWarn = new GroupBox();
            gbWarn.Text = "告警状态";
            gbWarn.Dock = DockStyle.Fill;

            FlowLayoutPanel flpWarn = new FlowLayoutPanel();
            flpWarn.Dock = DockStyle.Fill;
            flpWarn.AutoScroll = true;

            chkWarnSingleOv = new CheckBox(); chkWarnSingleOv.Text = "单体过压告警"; chkWarnSingleOv.AutoSize = true; chkWarnSingleOv.Margin = new Padding(6);
            chkWarnSingleOv.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) { bool v = chkWarnSingleOv.Checked; lock (_model.SyncRoot) { _model.WarnSingleOverVolt = v; } }
            };

            chkWarnSingleUv = new CheckBox(); chkWarnSingleUv.Text = "单体欠压告警"; chkWarnSingleUv.AutoSize = true; chkWarnSingleUv.Margin = new Padding(6);
            chkWarnSingleUv.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) { bool v = chkWarnSingleUv.Checked; lock (_model.SyncRoot) { _model.WarnSingleUnderVolt = v; } }
            };

            chkWarnGlobalOv = new CheckBox(); chkWarnGlobalOv.Text = "组端过压告警"; chkWarnGlobalOv.AutoSize = true; chkWarnGlobalOv.Margin = new Padding(6);
            chkWarnGlobalOv.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) { bool v = chkWarnGlobalOv.Checked; lock (_model.SyncRoot) { _model.WarnGlobalOverVolt = v; } }
            };

            chkWarnGlobalUv = new CheckBox(); chkWarnGlobalUv.Text = "组端欠压告警"; chkWarnGlobalUv.AutoSize = true; chkWarnGlobalUv.Margin = new Padding(6);
            chkWarnGlobalUv.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) { bool v = chkWarnGlobalUv.Checked; lock (_model.SyncRoot) { _model.WarnGlobalUnderVolt = v; } }
            };

            chkWarnOc = new CheckBox(); chkWarnOc.Text = "充放电过流告警"; chkWarnOc.AutoSize = true; chkWarnOc.Margin = new Padding(6);
            chkWarnOc.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) { bool v = chkWarnOc.Checked; lock (_model.SyncRoot) { _model.WarnOverCurrent = v; } }
            };

            chkWarnHt = new CheckBox(); chkWarnHt.Text = "高温告警"; chkWarnHt.AutoSize = true; chkWarnHt.Margin = new Padding(6);
            chkWarnHt.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) { bool v = chkWarnHt.Checked; lock (_model.SyncRoot) { _model.WarnHighTemp = v; } }
            };

            chkWarnLt = new CheckBox(); chkWarnLt.Text = "低温告警"; chkWarnLt.AutoSize = true; chkWarnLt.Margin = new Padding(6);
            chkWarnLt.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) { bool v = chkWarnLt.Checked; lock (_model.SyncRoot) { _model.WarnLowTemp = v; } }
            };

            chkWarnVoltDiff = new CheckBox(); chkWarnVoltDiff.Text = "电芯压差过大告警"; chkWarnVoltDiff.AutoSize = true; chkWarnVoltDiff.Margin = new Padding(6);
            chkWarnVoltDiff.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkWarnVoltDiff.Checked;
                    lock (_model.SyncRoot) { _model.WarnVoltDiff = v; }
                }
            };

            chkWarnLowCap = new CheckBox(); chkWarnLowCap.Text = "电池低电量告警"; chkWarnLowCap.AutoSize = true; chkWarnLowCap.Margin = new Padding(6);
            chkWarnLowCap.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkWarnLowCap.Checked;
                    lock (_model.SyncRoot) { _model.WarnLowCapacity = v; }
                }
            };

            flpWarn.Controls.AddRange(new Control[] {
                chkWarnSingleOv, chkWarnSingleUv, chkWarnGlobalOv, chkWarnGlobalUv,
                chkWarnOc, chkWarnHt, chkWarnLt, chkWarnVoltDiff, chkWarnLowCap
            });
            gbWarn.Controls.Add(flpWarn);
            mainFlags.Controls.Add(gbWarn, 0, 2);

            // ── 3. 故障保护位 ──
            GroupBox gbProt = new GroupBox();
            gbProt.Text = "故障与保护跳闸";
            gbProt.Dock = DockStyle.Fill;

            FlowLayoutPanel flpProt = new FlowLayoutPanel();
            flpProt.Dock = DockStyle.Fill;
            flpProt.AutoScroll = true;

            chkProtOv = new CheckBox(); chkProtOv.Text = "总压/单体过压保护"; chkProtOv.AutoSize = true; chkProtOv.Margin = new Padding(6);
            chkProtOv.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkProtOv.Checked;
                    lock (_model.SyncRoot) { _model.ProtOverVolt = v; }
                    refreshChargeDischargeLimits();
                }
            };

            chkProtUv = new CheckBox(); chkProtUv.Text = "总压/单体欠压保护"; chkProtUv.AutoSize = true; chkProtUv.Margin = new Padding(6);
            chkProtUv.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkProtUv.Checked;
                    lock (_model.SyncRoot) { _model.ProtUnderVolt = v; }
                    refreshChargeDischargeLimits();
                }
            };

            chkProtOc = new CheckBox(); chkProtOc.Text = "过流保护"; chkProtOc.AutoSize = true; chkProtOc.Margin = new Padding(6);
            chkProtOc.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkProtOc.Checked;
                    lock (_model.SyncRoot) { _model.ProtOverCurrent = v; }
                    refreshChargeDischargeLimits();
                }
            };

            chkProtSc = new CheckBox(); chkProtSc.Text = "输出短路保护"; chkProtSc.AutoSize = true; chkProtSc.Margin = new Padding(6);
            chkProtSc.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkProtSc.Checked;
                    lock (_model.SyncRoot) { _model.ProtShortCircuit = v; }
                    refreshChargeDischargeLimits();
                }
            };

            chkProtHt = new CheckBox(); chkProtHt.Text = "电芯过温保护"; chkProtHt.AutoSize = true; chkProtHt.Margin = new Padding(6);
            chkProtHt.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkProtHt.Checked;
                    lock (_model.SyncRoot) { _model.ProtHighTemp = v; }
                    refreshChargeDischargeLimits();
                }
            };

            chkProtLt = new CheckBox(); chkProtLt.Text = "电芯低温保护"; chkProtLt.AutoSize = true; chkProtLt.Margin = new Padding(6);
            chkProtLt.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkProtLt.Checked;
                    lock (_model.SyncRoot) { _model.ProtUnderTemp = v; }
                    refreshChargeDischargeLimits();
                }
            };

            chkProtSys = new CheckBox(); chkProtSys.Text = "BMS系统故障"; chkProtSys.AutoSize = true; chkProtSys.Margin = new Padding(6);
            chkProtSys.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkProtSys.Checked;
                    lock (_model.SyncRoot) { _model.ProtSystemFault = v; }
                    refreshChargeDischargeLimits();
                }
            };

            chkProtSoftStart = new CheckBox(); chkProtSoftStart.Text = "软起动失败"; chkProtSoftStart.AutoSize = true; chkProtSoftStart.Margin = new Padding(6);
            chkProtSoftStart.CheckedChanged += delegate(object s, EventArgs e) {
                if (!_isUpdatingUi) {
                    bool v = chkProtSoftStart.Checked;
                    lock (_model.SyncRoot) { _model.ProtSoftStart = v; }
                    refreshChargeDischargeLimits();
                }
            };

            flpProt.Controls.AddRange(new Control[] {
                chkProtOv, chkProtUv, chkProtOc, chkProtSc,
                chkProtHt, chkProtLt, chkProtSys, chkProtSoftStart
            });
            gbProt.Controls.Add(flpProt);
            mainFlags.Controls.Add(gbProt, 0, 3);

            CheckBox[] allFlagChks = new CheckBox[] {
                chkChgEn, chkDisEn, chkForceChg, chkFullChg, chkBalance, chkSleep,
                chkWarnSingleOv, chkWarnSingleUv, chkWarnGlobalOv, chkWarnGlobalUv,
                chkWarnOc, chkWarnHt, chkWarnLt, chkWarnVoltDiff, chkWarnLowCap,
                chkProtOv, chkProtUv, chkProtOc, chkProtSc, chkProtHt, chkProtLt, chkProtSys, chkProtSoftStart
            };
            for (int i = 0; i < allFlagChks.Length; i++)
            {
                if (allFlagChks[i] != null)
                {
                    allFlagChks[i].CheckedChanged += delegate(object s, EventArgs e) {
                        if (!_isUpdatingUi) UpdateAlarmProtectionVisualStyles();
                    };
                }
            }

            parent.Controls.Add(mainFlags);
        }

        // ══════════════════════════════════════════════════════════
        // 5. 报文监视器与日志面板构建 (实时监视 & 告警/保护摘要颜色高亮)
        // ══════════════════════════════════════════════════════════
        private sealed class BufferedCaptureGridView : DataGridView
        {
            public BufferedCaptureGridView()
            {
                this.DoubleBuffered = true;
            }
        }

        private void BuildMonitorPanel(Panel parent)
        {
            gbMonitor = new GroupBox();
            gbMonitor.Text = "实时监视 (双击报文行可查看详情)";
            gbMonitor.Dock = DockStyle.Fill;
            gbMonitor.Font = _flagFontRegular;

            TableLayoutPanel pnlMon = new TableLayoutPanel();
            pnlMon.Dock = DockStyle.Fill;
            pnlMon.RowCount = 3;
            pnlMon.ColumnCount = 1;
            pnlMon.Padding = new Padding(4, 4, 4, 4);
            pnlMon.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
            pnlMon.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            pnlMon.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));

            // 统计栏 + 过滤栏
            FlowLayoutPanel flpStats = new FlowLayoutPanel();
            flpStats.Dock = DockStyle.Fill;
            flpStats.WrapContents = false;
            flpStats.Font = _uiFont85;

            lblRxCount = new Label(); lblRxCount.Text = "RX: 0"; lblRxCount.AutoSize = true; lblRxCount.Margin = new Padding(2, 4, 6, 0);
            lblTxCount = new Label(); lblTxCount.Text = "TX: 0"; lblTxCount.AutoSize = true; lblTxCount.Margin = new Padding(2, 4, 6, 0);
            lblErrCount = new Label(); lblErrCount.Text = "错误: 0"; lblErrCount.AutoSize = true; lblErrCount.Margin = new Padding(2, 4, 6, 0);
            lblLatency = new Label(); lblLatency.Text = "时延: -- ms"; lblLatency.AutoSize = true; lblLatency.Margin = new Padding(2, 4, 8, 0);

            chkFilterAlarmOnly = new CheckBox
            {
                Text = "仅看告警",
                AutoSize = true,
                Margin = new Padding(4, 3, 4, 0)
            };
            chkFilterAlarmOnly.CheckedChanged += delegate(object s, EventArgs e) { RebuildSlaveLogFromCache(); };

            Label lblFilterKw = new Label
            {
                Text = "过滤:",
                AutoSize = true,
                Margin = new Padding(2, 4, 0, 0),
                ForeColor = Color.DimGray
            };
            txtLogFilter = new TextBox
            {
                Width = 90,
                Margin = new Padding(2, 1, 2, 0),
                Font = _uiFont8
            };
            txtLogFilter.TextChanged += delegate(object s, EventArgs e) {
                if (_logFilterDebounceTimer != null)
                {
                    _logFilterDebounceTimer.Stop();
                    _logFilterDebounceTimer.Start();
                }
            };

            flpStats.Controls.AddRange(new Control[] {
                lblRxCount, lblTxCount, lblErrCount, lblLatency, chkFilterAlarmOnly, lblFilterKw, txtLogFilter
            });
            pnlMon.Controls.Add(flpStats, 0, 0);

            // 日志文本框
            rtbLog = new RichTextBox();
            rtbLog.Dock = DockStyle.Fill;
            rtbLog.BackColor = Color.FromArgb(20, 24, 30);
            rtbLog.ForeColor = Color.FromArgb(220, 225, 230);
            rtbLog.Font = _logFont;
            rtbLog.ReadOnly = true;
            rtbLog.WordWrap = false;
            rtbLog.HideSelection = false;
            rtbLog.MouseDoubleClick += RtbLog_MouseDoubleClick;
            rtbLog.MouseDown += RtbLog_MouseDown;

            _logContextMenu = new ContextMenuStrip();
            ToolStripMenuItem mnuLogDissect = new ToolStripMenuItem("深度解剖此帧");
            mnuLogDissect.Click += delegate(object s, EventArgs e) { DissectLogLineAtSelection(); };
            ToolStripMenuItem mnuLogCopyHex = new ToolStripMenuItem("复制完整 HEX");
            mnuLogCopyHex.Click += delegate(object s, EventArgs e) { CopyLogLineHexAtSelection(); };
            ToolStripMenuItem mnuLogCopyText = new ToolStripMenuItem("复制文本/摘要");
            mnuLogCopyText.Click += delegate(object s, EventArgs e) { CopyLogTextAtSelection(); };
            _logContextMenu.Items.AddRange(new ToolStripItem[] { mnuLogDissect, mnuLogCopyHex, mnuLogCopyText });
            _logContextMenu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) {
                string line = GetLogLineAtSelection();
                bool hasLine = !string.IsNullOrEmpty(line);
                mnuLogDissect.Enabled = hasLine;
                mnuLogCopyHex.Enabled = hasLine && ExtractHexFromLogLine(line).Length > 0;
                mnuLogCopyText.Enabled = (rtbLog != null && (rtbLog.SelectionLength > 0 || hasLine));
            };
            rtbLog.ContextMenuStrip = _logContextMenu;
            pnlMon.Controls.Add(rtbLog, 0, 1);

            // 底部操作栏
            FlowLayoutPanel flpLogTools = new FlowLayoutPanel();
            flpLogTools.Dock = DockStyle.Fill;
            flpLogTools.WrapContents = false;
            flpLogTools.Font = _uiFont85;
            flpLogTools.Padding = new Padding(2, 3, 2, 2);

            chkAutoScroll = new CheckBox(); chkAutoScroll.Text = "自动滚屏"; chkAutoScroll.Checked = true; chkAutoScroll.AutoSize = true; chkAutoScroll.Margin = new Padding(2, 5, 6, 0);
            chkShowTime = new CheckBox(); chkShowTime.Text = "显示时间"; chkShowTime.Checked = true; chkShowTime.AutoSize = true; chkShowTime.Margin = new Padding(2, 5, 6, 0);
            chkShowTime.CheckedChanged += delegate(object s, EventArgs e) { RebuildSlaveLogFromCache(); };
            chkShowHex = new CheckBox(); chkShowHex.Text = "显示HEX"; chkShowHex.Checked = true; chkShowHex.AutoSize = true; chkShowHex.Margin = new Padding(2, 5, 6, 0);
            chkShowHex.CheckedChanged += delegate(object s, EventArgs e) { RebuildSlaveLogFromCache(); };

            btnExportLog = new Button(); btnExportLog.Text = "导出日志"; btnExportLog.Width = 70; btnExportLog.Height = 25; btnExportLog.Margin = new Padding(2, 1, 4, 0);
            btnExportLog.Click += BtnExportLog_Click;

            btnClearLog = new Button(); btnClearLog.Text = "清空"; btnClearLog.Width = 54; btnClearLog.Height = 25; btnClearLog.Margin = new Padding(14, 1, 4, 0);
            btnClearLog.Click += delegate(object s, EventArgs e) {
                bool hasData = (rtbLog != null && rtbLog.TextLength > 0) ||
                               (_slaveLogCache.Count > 0) ||
                               (_comm != null && (_comm.RxCount > 0 || _comm.TxCount > 0 || _comm.ErrorCount > 0));
                if (!hasData)
                {
                    SetStatusMessage("当前监视日志已为空", false);
                    return;
                }
                if (!_clearLogArmed)
                {
                    _clearLogArmed = true;
                    btnClearLog.Text = "确认清空?";
                    btnClearLog.Width = 76;
                    btnClearLog.UseVisualStyleBackColor = false;
                    btnClearLog.BackColor = Color.FromArgb(254, 202, 202);
                    if (_clearLogConfirmTimer != null)
                    {
                        _clearLogConfirmTimer.Stop();
                        _clearLogConfirmTimer.Start();
                    }
                    return;
                }
                DisarmClearLogButton();
                _slaveLogCache.Clear();
                rtbLog.Clear();
                _comm.ResetStatistics();
                UpdateStatsLabels();
                SetStatusMessage("已清空从机通信日志与统计计数", false);
            };

            flpLogTools.Controls.AddRange(new Control[] {
                chkAutoScroll, chkShowTime, chkShowHex, btnExportLog, btnClearLog
            });
            pnlMon.Controls.Add(flpLogTools, 0, 2);

            gbMonitor.Controls.Add(pnlMon);
            parent.Controls.Add(gbMonitor);
        }

        private void BuildMasterRightPanel(Panel parent)
        {
            tabMasterRight = new TabControl();
            tabMasterRight.Dock = DockStyle.Fill;
            tabMasterRight.Font = _flagFontRegular;
            tabMasterRight.Visible = false;

            // ── Tab 1: 实时抓包流 ──
            TabPage tabCapture = new TabPage("实时抓包流 (双击行深度解剖)");
            TableLayoutPanel pnlCap = new TableLayoutPanel();
            pnlCap.Dock = DockStyle.Fill;
            pnlCap.RowCount = 2;
            pnlCap.ColumnCount = 1;
            pnlCap.Padding = new Padding(2);
            pnlCap.RowStyles.Add(new RowStyle(SizeType.Absolute, 56f));
            pnlCap.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            TableLayoutPanel tlpCapBar = new TableLayoutPanel();
            tlpCapBar.Dock = DockStyle.Fill;
            tlpCapBar.RowCount = 2;
            tlpCapBar.ColumnCount = 1;
            tlpCapBar.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            tlpCapBar.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            FlowLayoutPanel flpCapRow1 = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Font = _uiFont85, Margin = new Padding(0), Padding = new Padding(2, 2, 2, 0) };
            lblCaptureStats = new Label { Text = "总帧:0 | 异常:0 | 丢弃:0", AutoSize = true, Margin = new Padding(2, 4, 8, 0) };
            chkCaptureAutoScroll = new CheckBox { Text = "自动滚屏", AutoSize = true, Checked = true, Margin = new Padding(4, 3, 6, 0) };
            chkCaptureAutoScroll.CheckedChanged += delegate(object s, EventArgs e) {
                if (chkCaptureAutoScroll.Checked && dgvCapture != null && !dgvCapture.IsDisposed)
                {
                    bool needRedraw = dgvCapture.Rows.Count > 2000;
                    if (needRedraw && dgvCapture.IsHandleCreated)
                    {
                        SendMessage(dgvCapture.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
                    }
                    try
                    {
                        while (dgvCapture.Rows.Count > 2000)
                        {
                            dgvCapture.Rows.RemoveAt(0);
                        }
                        if (dgvCapture.Rows.Count > 0)
                        {
                            dgvCapture.FirstDisplayedScrollingRowIndex = dgvCapture.Rows.Count - 1;
                        }
                    }
                    finally
                    {
                        if (needRedraw && dgvCapture.IsHandleCreated)
                        {
                            SendMessage(dgvCapture.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                            dgvCapture.Invalidate();
                        }
                    }
                }
            };
            btnClearCapture = new Button { Text = "清空", Width = 50, Height = 23, Margin = new Padding(16, 0, 4, 0) };
            btnClearCapture.Click += delegate(object s, EventArgs e) {
                bool hasData = (_comm != null && _comm.CaptureBuffer.TotalWritten > 0) || (dgvCapture != null && dgvCapture.Rows.Count > 0);
                if (!hasData)
                {
                    SetStatusMessage("当前抓包流已为空", false);
                    return;
                }
                if (!_clearCaptureArmed)
                {
                    _clearCaptureArmed = true;
                    btnClearCapture.Text = "确认清空?";
                    btnClearCapture.Width = 76;
                    btnClearCapture.UseVisualStyleBackColor = false;
                    btnClearCapture.BackColor = Color.FromArgb(254, 202, 202);
                    if (_clearCaptureConfirmTimer != null)
                    {
                        _clearCaptureConfirmTimer.Stop();
                        _clearCaptureConfirmTimer.Start();
                    }
                    return;
                }
                DisarmClearCaptureButton();
                if (_comm != null)
                {
                    _comm.ClearMasterCapture();
                    _comm.ResetStatistics();
                }
                _lastCaptureSeqId = 0;
                _lastDashVersion = -1;
                _lastSyncedExceptionFrames = 0;
                _hasUnexportedCaptures = false;
                if (dgvCapture != null) dgvCapture.Rows.Clear();
                UpdateCaptureStatsLabels();
                UpdateStatsLabels();
                UpdateActionButtonsState();
                SetStatusMessage("已清空主机抓包记录与统计计数", false);
            };
            flpCapRow1.Controls.AddRange(new Control[] { lblCaptureStats, chkCaptureAutoScroll, btnClearCapture });

            FlowLayoutPanel flpCapRow2 = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Font = _uiFont85, Margin = new Padding(0), Padding = new Padding(2, 2, 2, 0) };
            chkCaptureErrOnly = new CheckBox { Text = "仅看异常", AutoSize = true, Margin = new Padding(2, 3, 6, 0) };
            chkCaptureErrOnly.CheckedChanged += delegate(object s, EventArgs e) { RebuildCaptureGridFromBuffer(); };

            cboCaptureProtoFilter = new NoWheelComboBox { Width = 98, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(2, 0, 6, 0) };
            cboCaptureProtoFilter.Items.AddRange(new object[] { "全部", "CVTE", "GROWATT", "VOLTRONIC", "PYLONTECH", "SHENGYANG", "JBD" });
            cboCaptureProtoFilter.SelectedIndex = 0;
            cboCaptureProtoFilter.SelectedIndexChanged += delegate(object s, EventArgs e) { RebuildCaptureGridFromBuffer(); };

            Label lblCapKw = new Label { Text = "过滤:", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(2, 4, 2, 0) };
            txtCaptureFilter = new TextBox { Width = 110, Font = _uiFont8, Margin = new Padding(2, 0, 2, 0) };
            txtCaptureFilter.TextChanged += delegate(object s, EventArgs e) { RebuildCaptureGridFromBuffer(); };
            flpCapRow2.Controls.AddRange(new Control[] { chkCaptureErrOnly, cboCaptureProtoFilter, lblCapKw, txtCaptureFilter });

            tlpCapBar.Controls.Add(flpCapRow1, 0, 0);
            tlpCapBar.Controls.Add(flpCapRow2, 0, 1);
            pnlCap.Controls.Add(tlpCapBar, 0, 0);

            _captureGridFont = new Font("Consolas", 8.5F, FontStyle.Regular);
            dgvCapture = new BufferedCaptureGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = SystemColors.Window,
                Font = _captureGridFont,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 24
            };
            dgvCapture.RowTemplate.Height = 21;
            dgvCapture.ColumnHeadersDefaultCellStyle.Font = _uiFont8;
            dgvCapture.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvCapture.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
            AddCaptureColumn("#", 7f);
            AddCaptureColumn("时间", 12f);
            AddCaptureColumn("分类", 14f);
            AddCaptureColumn("协议", 12f);
            AddCaptureColumn("ID", 5f);
            AddCaptureColumn("RTT(ms)", 9f);
            AddCaptureColumn("HEX", 20f);
            AddCaptureColumn("摘要/异常", 21f);
            dgvCapture.CellDoubleClick += DgvCapture_CellDoubleClick;
            dgvCapture.KeyDown += DgvCapture_KeyDown;
            dgvCapture.CellMouseDown += DgvCapture_CellMouseDown;

            _captureContextMenu = new ContextMenuStrip();
            ToolStripMenuItem mnuCapDissect = new ToolStripMenuItem("深度解剖此帧 (Enter)");
            mnuCapDissect.Click += delegate(object s, EventArgs e) { DissectSelectedCaptureRow(); };
            ToolStripMenuItem mnuCapCopyHex = new ToolStripMenuItem("复制完整 HEX (Ctrl+C)");
            mnuCapCopyHex.Click += delegate(object s, EventArgs e) { CopySelectedCaptureHex(); };
            ToolStripMenuItem mnuCapCopySum = new ToolStripMenuItem("复制摘要");
            mnuCapCopySum.Click += delegate(object s, EventArgs e) { CopySelectedCaptureSummary(); };
            _captureContextMenu.Items.AddRange(new ToolStripItem[] { mnuCapDissect, mnuCapCopyHex, mnuCapCopySum });
            _captureContextMenu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) {
                CaptureRecord rec = GetSelectedCaptureRecord();
                mnuCapDissect.Enabled = (rec != null);
                mnuCapCopyHex.Enabled = (rec != null && rec.RawBytes != null && rec.RawBytes.Length > 0);
                mnuCapCopySum.Enabled = (rec != null);
            };
            dgvCapture.ContextMenuStrip = _captureContextMenu;

            pnlCap.Controls.Add(dgvCapture, 0, 1);
            tabCapture.Controls.Add(pnlCap);

            // ── Tab 2: 电池全量看板 ──
            TabPage tabBoard = new TabPage("电池全量看板");
            _masterDashboard = new MasterDashboardControl { Dock = DockStyle.Fill };
            tabBoard.Controls.Add(_masterDashboard);

            tabMasterRight.TabPages.AddRange(new TabPage[] { tabCapture, tabBoard });
            parent.Controls.Add(tabMasterRight);
        }

        private void SetupToolTips()
        {
            _toolTip = new ToolTip
            {
                AutoPopDelay = 12000,
                InitialDelay = 400,
                ReshowDelay = 200,
                ShowAlways = true
            };
            if (cboLineFormat != null) _toolTip.SetToolTip(cboLineFormat, "串口线规（数据位-校验位-停止位），例如 8-N-1 / 8-E-1 / 8-O-1");
            if (cboPollProfile != null) _toolTip.SetToolTip(cboPollProfile, "主机轮询档位：标准（高频核心遥测）/ 全量（含身份/电芯/扩展诊断）；圣阳协议无差异");
            if (btnProfile3KU != null) _toolTip.SetToolTip(btnProfile3KU, "一键应用 24V (3KU / 8S) 基准参数套系");
            if (btnProfile6KU != null) _toolTip.SetToolTip(btnProfile6KU, "一键应用 48V (6KU / 16S) 基准参数套系");
            if (chkAutoAdapt != null) _toolTip.SetToolTip(chkAutoAdapt, "从机模式下收到外部逆变器报文时自动匹配通信协议（保持当前电压与串数）");
            if (txtLogFilter != null) _toolTip.SetToolTip(txtLogFilter, "输入关键字过滤从机日志（150ms 防抖无损重绘）");
            if (txtCaptureFilter != null) _toolTip.SetToolTip(txtCaptureFilter, "输入关键字过滤主机抓包流（支持协议、HEX、摘要与异常原因）");
            if (btnClearLog != null) _toolTip.SetToolTip(btnClearLog, "两步点击清空从机日志与 RX/TX/错误计数");
            if (btnClearCapture != null) _toolTip.SetToolTip(btnClearCapture, "两步点击清空主机抓包记录与统计计数");
            if (chkReplyAllIds != null) _toolTip.SetToolTip(chkReplyAllIds, "勾选后从机将应答总线上任意地址的查询帧");
            if (numSpecificId != null) _toolTip.SetToolTip(numSpecificId, "从机本机地址（未勾选全ID应答时精确匹配线缆地址，如 PYLONTECH 0x02 填 2、0x12 填 18）或主机轮询目标 ID（Modbus 0~247；PYLONTECH 主机 2~247）");
            if (chkSimSilence != null) _toolTip.SetToolTip(chkSimSilence, "故障注入：开启后从机静默不回传任何应答帧");
            if (chkSimCrcErr != null) _toolTip.SetToolTip(chkSimCrcErr, "故障注入：在从机应答帧中故意注入校验错误");
            if (cboSimDelay != null) _toolTip.SetToolTip(cboSimDelay, "故障注入：附加从机应答延时，用于测试主机超时容限");
            if (cboCellDelta != null) _toolTip.SetToolTip(cboCellDelta, "设定电芯最高/最低压差拉偏（自动模式常态 20mV，勾选压差告警注入 240mV）");
            if (btnScanPacks != null) _toolTip.SetToolTip(btnScanPacks, "扫描总线在线从机地址并在弹窗内选择切换");
            if (cboPollInterval != null) _toolTip.SetToolTip(cboPollInterval, "设定主机轮询周期，或切换为手动单步模式");
            if (btnPollPause != null) _toolTip.SetToolTip(btnPollPause, "暂停或恢复周期轮询 (快捷键 F6)");
            if (btnSinglePoll != null) _toolTip.SetToolTip(btnSinglePoll, "立即发送一帧单步轮询查询 (快捷键 F7)");
            if (btnExportReport != null) _toolTip.SetToolTip(btnExportReport, "导出主机轮询遥测与抓包诊断报告 (快捷键 Ctrl+E)");
            if (cboCellCount != null) _toolTip.SetToolTip(cboCellCount, "设定电芯串联节数 (8S / 15S / 16S)，不强制改动总电压");
            if (chkFilterAlarmOnly != null) _toolTip.SetToolTip(chkFilterAlarmOnly, "仅显示包含告警提示或保护跳闸的报文日志");
            if (chkCaptureErrOnly != null) _toolTip.SetToolTip(chkCaptureErrOnly, "仅显示超时、校验错误、异常码或解码失败记录");
            if (cboCaptureProtoFilter != null) _toolTip.SetToolTip(cboCaptureProtoFilter, "按协议筛选抓包流记录");
            if (btnExportLog != null) _toolTip.SetToolTip(btnExportLog, "导出当前从机监视日志文本 (快捷键 Ctrl+E)");
            if (btnUndoReset != null) _toolTip.SetToolTip(btnUndoReset, "撤销最近一次 3KU / 6KU / 全清恢复 参数重置");
        }

        private void AddCaptureColumn(string header, float weight)
        {
            DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn();
            col.HeaderText = header;
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
            col.FillWeight = weight;
            dgvCapture.Columns.Add(col);
        }

        private CaptureRecord GetSelectedCaptureRecord()
        {
            if (dgvCapture == null || dgvCapture.SelectedRows.Count == 0) return null;
            return dgvCapture.SelectedRows[0].Tag as CaptureRecord;
        }

        private void DissectSelectedCaptureRow()
        {
            CaptureRecord rec = GetSelectedCaptureRecord();
            if (rec == null) return;
            string report = ProtocolDissector.DissectCaptureRecord(rec);
            using (FrameInspectorDialog dlg = new FrameInspectorDialog(report))
            {
                dlg.ShowDialog(this);
            }
        }

        private void CopySelectedCaptureHex()
        {
            CaptureRecord rec = GetSelectedCaptureRecord();
            if (rec == null) return;
            string hex = CaptureReportExporter.FormatBytesHex(rec.RawBytes);
            if (string.IsNullOrEmpty(hex))
            {
                SetStatusMessage("当前帧无原始 HEX 字节可复制", true);
                return;
            }
            TrySetClipboardText(hex, "✓ 已复制完整 HEX 到剪贴板");
        }

        private void CopySelectedCaptureSummary()
        {
            CaptureRecord rec = GetSelectedCaptureRecord();
            if (rec == null) return;
            string sum = string.IsNullOrEmpty(rec.ErrorReason)
                ? (rec.Summary ?? "")
                : ((rec.Summary ?? "") + " [" + rec.ErrorReason + "]").Trim();
            if (string.IsNullOrEmpty(sum)) sum = CaptureReportExporter.FormatBytesHex(rec.RawBytes);
            TrySetClipboardText(sum, "✓ 已复制摘要到剪贴板");
        }

        private void DgvCapture_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (dgvCapture == null || e.RowIndex < 0 || e.RowIndex >= dgvCapture.Rows.Count) return;
            dgvCapture.Rows[e.RowIndex].Selected = true;
            DissectSelectedCaptureRow();
        }

        private void DgvCapture_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                DissectSelectedCaptureRow();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.C)
            {
                CopySelectedCaptureHex();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void DgvCapture_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && e.RowIndex < dgvCapture.Rows.Count)
            {
                dgvCapture.ClearSelection();
                dgvCapture.Rows[e.RowIndex].Selected = true;
                if (e.ColumnIndex >= 0 && e.ColumnIndex < dgvCapture.Columns.Count)
                {
                    dgvCapture.CurrentCell = dgvCapture.Rows[e.RowIndex].Cells[e.ColumnIndex];
                }
            }
        }

        private void RtbLog_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && rtbLog != null && rtbLog.TextLength > 0 && rtbLog.SelectionLength == 0)
            {
                int charIdx = rtbLog.GetCharIndexFromPosition(e.Location);
                if (charIdx >= 0 && charIdx <= rtbLog.TextLength)
                {
                    rtbLog.SelectionStart = charIdx;
                    rtbLog.SelectionLength = 0;
                }
            }
        }

        private string GetLogLineAtSelection()
        {
            if (rtbLog == null || rtbLog.TextLength == 0) return "";
            int lineIdx = rtbLog.GetLineFromCharIndex(rtbLog.SelectionStart);
            string[] lines = rtbLog.Lines;
            if (lines == null || lineIdx < 0 || lineIdx >= lines.Length) return "";
            return lines[lineIdx] ?? "";
        }

        private static string ExtractHexFromLogLine(string lineText)
        {
            if (string.IsNullOrEmpty(lineText)) return "";
            string trimmed = lineText.Trim();
            int txIdx = trimmed.IndexOf("TX:");
            int rxIdx = trimmed.IndexOf("RX:");
            int hexStartIdx = -1;
            if (txIdx >= 0 && (rxIdx < 0 || txIdx < rxIdx)) hexStartIdx = txIdx + 3;
            else if (rxIdx >= 0) hexStartIdx = rxIdx + 3;
            if (hexStartIdx < 0 || hexStartIdx >= trimmed.Length) return "";

            string rest = trimmed.Substring(hexStartIdx).TrimStart();
            string[] tokens = rest.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> hexTokens = new List<string>();
            for (int i = 0; i < tokens.Length; i++)
            {
                byte b;
                if (tokens[i].Length == 2 && byte.TryParse(tokens[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b))
                {
                    hexTokens.Add(tokens[i].ToUpperInvariant());
                }
                else
                {
                    break;
                }
            }
            return string.Join(" ", hexTokens.ToArray());
        }

        private void DissectLogLineAtSelection()
        {
            string lineText = GetLogLineAtSelection();
            if (string.IsNullOrEmpty(lineText) || lineText.Trim().Length == 0) return;
            string protName = (_comm != null && _comm.ProtocolHandler != null) ? _comm.ProtocolHandler.ProtocolName : "CVTE";
            string report = FrameAnatomyInspector.DissectLogLine(lineText, protName);
            using (FrameInspectorDialog dlg = new FrameInspectorDialog(report))
            {
                dlg.ShowDialog(this);
            }
        }

        private void CopyLogLineHexAtSelection()
        {
            string lineText = GetLogLineAtSelection();
            string hex = ExtractHexFromLogLine(lineText);
            if (string.IsNullOrEmpty(hex))
            {
                SetStatusMessage("当前日志行无 HEX 字节可复制", true);
                return;
            }
            TrySetClipboardText(hex, "✓ 已复制日志帧 HEX 到剪贴板");
        }

        private void CopyLogTextAtSelection()
        {
            if (rtbLog == null) return;
            string text = (rtbLog.SelectionLength > 0) ? rtbLog.SelectedText : GetLogLineAtSelection();
            if (string.IsNullOrEmpty(text)) return;
            TrySetClipboardText(text, "✓ 已复制日志文本到剪贴板");
        }

        private void TrySetClipboardText(string text, string successMsg)
        {
            try
            {
                Clipboard.SetText(text);
                SetStatusMessage(successMsg, true);
            }
            catch (Exception ex)
            {
                SetStatusMessage("⚠️ 剪贴板写入失败: " + ex.Message, true);
            }
        }

        private void SetStatusMessage(string msg, bool hold3s)
        {
            if (lblStatusText == null) return;
            _statusHoldUntilUtc = hold3s ? DateTime.UtcNow.AddSeconds(3) : DateTime.MinValue;
            lblStatusText.Text = msg ?? "";
            SyncBmsLostStatusBar();
        }

        private bool IsMasterBmsLostActive()
        {
            return (_comm != null &&
                    _comm.IsRunning &&
                    !_comm.IsPollingPaused &&
                    _comm.CurrentWorkMode == WorkMode.MasterPoller &&
                    _comm.IsBmsLost &&
                    DateTime.UtcNow >= _suppressBmsLostUntilUtc);
        }

        private void ResetCommContextWithBannerGuard()
        {
            _suppressBmsLostUntilUtc = DateTime.UtcNow.AddMilliseconds(200);
            if (_comm != null) _comm.NotifyContextReset();
            SyncBmsLostStatusBar();
        }

        private void SyncBmsLostStatusBar()
        {
            if (lblStatusText == null) return;
            bool lost = IsMasterBmsLostActive();
            if (lost)
            {
                if (lblStatusText.BackColor != BmsLostBackColor)
                {
                    lblStatusText.BackColor = BmsLostBackColor;
                }
                if (lblStatusText.ForeColor != BmsLostForeColor)
                {
                    lblStatusText.ForeColor = BmsLostForeColor;
                }
                if (DateTime.UtcNow >= _statusHoldUntilUtc)
                {
                    string lostMsg = string.Format("⚠️ [主机轮询模式] BMS 失联告警: 目标从机 ID:{0} 超过 3.0s 无应答", _comm.TargetSlaveId);
                    if (!string.Equals(lblStatusText.Text, lostMsg, StringComparison.Ordinal))
                    {
                        lblStatusText.Text = lostMsg;
                    }
                }
                _wasBmsLostBannerActive = true;
            }
            else
            {
                if (lblStatusText.BackColor != Color.Empty)
                {
                    lblStatusText.BackColor = Color.Empty;
                }
                if (lblStatusText.ForeColor != SystemColors.ControlText)
                {
                    lblStatusText.ForeColor = SystemColors.ControlText;
                }
                if (_wasBmsLostBannerActive)
                {
                    _wasBmsLostBannerActive = false;
                    if (lblStatusText.Text != null && lblStatusText.Text.IndexOf("BMS 失联", StringComparison.Ordinal) >= 0)
                    {
                        _statusHoldUntilUtc = DateTime.MinValue;
                        if (_comm != null && _comm.IsRunning && !_comm.IsPollingPaused && _comm.CurrentWorkMode == WorkMode.MasterPoller)
                        {
                            lblStatusText.Text = string.Format("✓ [主机轮询模式] 已恢复应答，目标从机 ID:{0}", _comm.TargetSlaveId);
                        }
                    }
                }
            }
        }

        private void DisarmClearLogButton()
        {
            _clearLogArmed = false;
            if (_clearLogConfirmTimer != null) _clearLogConfirmTimer.Stop();
            if (btnClearLog != null && !btnClearLog.IsDisposed)
            {
                btnClearLog.Text = "清空";
                btnClearLog.Width = 54;
                btnClearLog.BackColor = SystemColors.Control;
                btnClearLog.UseVisualStyleBackColor = true;
            }
        }

        private void DisarmClearCaptureButton()
        {
            _clearCaptureArmed = false;
            if (_clearCaptureConfirmTimer != null) _clearCaptureConfirmTimer.Stop();
            if (btnClearCapture != null && !btnClearCapture.IsDisposed)
            {
                btnClearCapture.Text = "清空";
                btnClearCapture.Width = 50;
                btnClearCapture.BackColor = SystemColors.Control;
                btnClearCapture.UseVisualStyleBackColor = true;
            }
        }

        private void SaveUndoResetSnapshot()
        {
            if (_model == null) return;
            _lastPresetUndo = _model.CaptureSnapshot();
            _lastPresetUndoMaxChgI = _userConfiguredMaxChgI;
            _lastPresetUndoMaxDisI = _userConfiguredMaxDisI;
            if (btnUndoReset != null) btnUndoReset.Enabled = true;
        }

        private void UpdateProfileButtonsHighlight()
        {
            if (_model == null) return;
            string active;
            lock (_model.SyncRoot) { active = _model.ActiveProfileName; }
            bool is3Ku = string.Equals(active, "3KU", StringComparison.OrdinalIgnoreCase);
            bool is6Ku = string.Equals(active, "6KU", StringComparison.OrdinalIgnoreCase);

            if (btnProfile3KU != null)
            {
                btnProfile3KU.UseVisualStyleBackColor = !is3Ku;
                btnProfile3KU.BackColor = is3Ku ? Color.FromArgb(219, 234, 254) : SystemColors.Control;
                btnProfile3KU.Font = is3Ku ? _flagFontBold : _flagFontRegular;
            }
            if (btnProfile6KU != null)
            {
                btnProfile6KU.UseVisualStyleBackColor = !is6Ku;
                btnProfile6KU.BackColor = is6Ku ? Color.FromArgb(219, 234, 254) : SystemColors.Control;
                btnProfile6KU.Font = is6Ku ? _flagFontBold : _flagFontRegular;
            }
        }

        private void ApplyPollPauseUiState()
        {
            bool paused = (_comm != null && _comm.IsPollingPaused);
            if (btnPollPause != null)
            {
                btnPollPause.Text = paused ? "恢复轮询" : "暂停轮询";
                if (paused)
                {
                    btnPollPause.UseVisualStyleBackColor = false;
                    btnPollPause.BackColor = Color.FromArgb(254, 243, 199);
                }
                else
                {
                    btnPollPause.BackColor = SystemColors.Control;
                    btnPollPause.UseVisualStyleBackColor = true;
                }
            }
            if (lblPortStatus != null)
            {
                if (_comm != null && _comm.IsOpen)
                {
                    if (_comm.CurrentWorkMode == WorkMode.MasterPoller && paused)
                    {
                        lblPortStatus.Text = "⏸ 已暂停";
                        lblPortStatus.ForeColor = Color.FromArgb(180, 83, 9);
                    }
                    else
                    {
                        lblPortStatus.Text = "● 运行中";
                        lblPortStatus.ForeColor = Color.Green;
                    }
                }
                else
                {
                    lblPortStatus.Text = "未连接";
                    lblPortStatus.ForeColor = Color.Gray;
                }
            }
            SyncBmsLostStatusBar();
        }

        private void UpdateActionButtonsState()
        {
            bool isOpen = (_comm != null && _comm.IsOpen);
            bool isMaster = (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller);
            int protIdx = (cboProtocol != null && cboProtocol.SelectedIndex >= 0) ? cboProtocol.SelectedIndex : 0;
            bool isManualStep = (_comm != null && _comm.PollIntervalMs == 0);
            bool hasCaptures = (_comm != null && _comm.CaptureBuffer.TotalWritten > 0);

            if (btnScanPacks != null)
            {
                bool targetEn = isMaster && isOpen && (protIdx != 5);
                if (btnScanPacks.Enabled != targetEn) btnScanPacks.Enabled = targetEn;
            }
            if (btnSinglePoll != null)
            {
                bool targetEn = isMaster && isOpen;
                if (btnSinglePoll.Enabled != targetEn) btnSinglePoll.Enabled = targetEn;
            }
            if (btnPollPause != null)
            {
                bool targetEn = isMaster && isOpen && !isManualStep;
                if (btnPollPause.Enabled != targetEn) btnPollPause.Enabled = targetEn;
            }
            if (btnExportReport != null)
            {
                if (btnExportReport.Enabled != hasCaptures) btnExportReport.Enabled = hasCaptures;
            }
        }

        // ══════════════════════════════════════════════════════════
        // 6. UI 事件处理与数据同步
        // ══════════════════════════════════════════════════════════
        private void RefreshPorts()
        {
            RefreshPorts(true);
        }

        private void RefreshPorts(bool preserveSelection)
        {
            if (_comm != null && _comm.IsRunning) return;

            List<string> prevPorts = new List<string>();
            for (int i = 0; i < cboPort.Items.Count; i++)
            {
                string itemStr = cboPort.Items[i] != null ? cboPort.Items[i].ToString() : "";
                if (!string.IsNullOrEmpty(itemStr) &&
                    !string.Equals(itemStr, "None", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(itemStr, "无可用串口", StringComparison.OrdinalIgnoreCase))
                {
                    prevPorts.Add(itemStr);
                }
            }

            string prevSelected = (preserveSelection && cboPort.SelectedItem != null)
                ? cboPort.SelectedItem.ToString()
                : null;
            if (string.Equals(prevSelected, "None", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(prevSelected, "无可用串口", StringComparison.OrdinalIgnoreCase))
            {
                prevSelected = null;
            }

            cboPort.Items.Clear();
            string[] ports = SerialPort.GetPortNames();
            if (ports != null && ports.Length > 0)
            {
                Array.Sort(ports, delegate(string a, string b)
                {
                    int na = 0, nb = 0;
                    bool pa = a != null && a.StartsWith("COM", StringComparison.OrdinalIgnoreCase) && int.TryParse(a.Substring(3), out na);
                    bool pb = b != null && b.StartsWith("COM", StringComparison.OrdinalIgnoreCase) && int.TryParse(b.Substring(3), out nb);
                    if (pa && pb) return na.CompareTo(nb);
                    return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
                });
                cboPort.Items.AddRange(ports);

                List<string> addedPorts = new List<string>();
                if (_portsInitialized)
                {
                    for (int i = 0; i < ports.Length; i++)
                    {
                        bool found = false;
                        for (int j = 0; j < prevPorts.Count; j++)
                        {
                            if (string.Equals(ports[i], prevPorts[j], StringComparison.OrdinalIgnoreCase))
                            {
                                found = true;
                                break;
                            }
                        }
                        if (!found) addedPorts.Add(ports[i]);
                    }
                }

                if (_portsInitialized && addedPorts.Count == 1)
                {
                    for (int i = 0; i < cboPort.Items.Count; i++)
                    {
                        if (string.Equals(cboPort.Items[i].ToString(), addedPorts[0], StringComparison.OrdinalIgnoreCase))
                        {
                            cboPort.SelectedIndex = i;
                            break;
                        }
                    }
                    SetStatusMessage(string.Format("检测到新串口 {0}，已自动选中", addedPorts[0]), true);
                }
                else
                {
                    int matchIdx = 0;
                    if (!string.IsNullOrEmpty(prevSelected))
                    {
                        for (int i = 0; i < cboPort.Items.Count; i++)
                        {
                            if (string.Equals(cboPort.Items[i].ToString(), prevSelected, StringComparison.OrdinalIgnoreCase))
                            {
                                matchIdx = i;
                                break;
                            }
                        }
                    }
                    cboPort.SelectedIndex = matchIdx;
                }
            }
            else
            {
                cboPort.Items.Add("无可用串口");
                cboPort.SelectedIndex = 0;
            }
        }

        private void UpdateProtocolBadge()
        {
            if (_comm == null || lblProtocolBadge == null) return;
            string modeStr = _comm.CurrentWorkMode == WorkMode.MasterPoller ? "[主机轮询模式]" : "[从机模拟模式]";
            lblProtocolBadge.Text = string.Format("协议: {0} {1}", _comm.ProtocolHandler.ProtocolName, modeStr);
        }

        private void ClearMasterTelemetryDisplay()
        {
            BeginUiUpdate();
            try
            {
                lock (_model.SyncRoot)
                {
                    _model.ClearAllAlarmsAndProtections();
                    _model.StatusChargeEnable = false;
                    _model.StatusDischargeEnable = false;
                    _model.StatusForceCharge = false;
                    _model.StatusFullCharge = false;
                    _model.StatusBalancing = false;
                    _model.StatusSleep = false;
                }

                NumericUpDown[] allNums = new NumericUpDown[] {
                    numVoltage, numCurrent, numTemp, numSoc, numSoh,
                    numRemCap, numFullCap, numMaxChgI, numMaxDisI, numCvVolt, numCutoffVolt, numCycleCount
                };
                for (int i = 0; i < allNums.Length; i++)
                {
                    if (allNums[i] != null)
                    {
                        TextBox tb = GetInnerTextBox(allNums[i]);
                        if (tb != null && tb.SelectionLength == 0 && tb.Text != "")
                        {
                            tb.Text = "";
                        }
                        SetNumericDirtyState(allNums[i], false);
                    }
                }

                CheckBox[] allChks = new CheckBox[] {
                    chkChgEn, chkDisEn, chkForceChg, chkFullChg, chkBalance, chkSleep,
                    chkWarnSingleOv, chkWarnSingleUv, chkWarnGlobalOv, chkWarnGlobalUv,
                    chkWarnOc, chkWarnHt, chkWarnLt, chkWarnVoltDiff, chkWarnLowCap,
                    chkProtOv, chkProtUv, chkProtOc, chkProtSc, chkProtHt, chkProtLt, chkProtSys, chkProtSoftStart
                };
                for (int i = 0; i < allChks.Length; i++)
                {
                    if (allChks[i] != null)
                    {
                        allChks[i].Checked = false;
                    }
                }

                UpdateAlarmProtectionVisualStyles();
                if (_comm != null && _comm.MasterEngine != null)
                {
                    _comm.MasterEngine.ResetTelemetryAndStats();
                }
                _lastDashVersion = -1;
                _lastSyncedSuccessFrames = 0;
                _lastSyncedExceptionFrames = 0;
                _lastSyncedUpdatedUtc = null;
                if (_masterDashboard != null)
                {
                    _masterDashboard.ClearDisplay();
                }
            }
            finally
            {
                EndUiUpdate();
            }
        }

        private void ApplyFlagVisualStyle(CheckBox[] boxes, Color activeColor)
        {
            if (boxes == null) return;
            Font regFont = _flagFontRegular ?? this.Font;
            Font boldFont = _flagFontBold ?? this.Font;
            for (int i = 0; i < boxes.Length; i++)
            {
                CheckBox chk = boxes[i];
                if (chk == null) continue;
                bool active = chk.Checked;
                Color targetColor = active ? activeColor : SystemColors.ControlText;
                Font targetFont = active ? boldFont : regFont;
                if (chk.ForeColor != targetColor) chk.ForeColor = targetColor;
                if (!object.ReferenceEquals(chk.Font, targetFont)) chk.Font = targetFont;
            }
        }

        private void UpdateAlarmProtectionVisualStyles()
        {
            ApplyFlagVisualStyle(new CheckBox[] {
                chkChgEn, chkDisEn, chkForceChg, chkFullChg, chkBalance, chkSleep
            }, Color.FromArgb(21, 128, 61));

            ApplyFlagVisualStyle(new CheckBox[] {
                chkWarnSingleOv, chkWarnSingleUv, chkWarnGlobalOv, chkWarnGlobalUv,
                chkWarnOc, chkWarnHt, chkWarnLt, chkWarnVoltDiff, chkWarnLowCap
            }, Color.FromArgb(180, 83, 9));

            ApplyFlagVisualStyle(new CheckBox[] {
                chkProtOv, chkProtUv, chkProtOc, chkProtSc, chkProtHt, chkProtLt, chkProtSys, chkProtSoftStart
            }, Color.FromArgb(185, 28, 28));
        }

        // 根据当前选定的协议直接置灰当前协议不支持的模拟量与标志位控件 (主从模式均按协议支持矩阵置灰不支持项；主机模式下支持项保持只读回显)
        private void UpdateProtocolControlStates()
        {
            bool isMaster = (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller);
            int idx = (cboProtocol != null && cboProtocol.SelectedIndex >= 0) ? cboProtocol.SelectedIndex : 0;
            // idx: 0=CVTE, 1=GROWATT, 2=VOLTRONIC, 3=PYLONTECH, 4=SHENGYANG, 5=JBD

            if (chkProtSoftStart != null)
            {
                chkProtSoftStart.Text = (idx == 5) ? "软件锁MOS(Bit12)" : "软起动失败";
            }

            // UX-01: 协议与 ID / 扫描 / 档位联动
            if (idx == 5) // JBD 无从机地址寻址
            {
                if (chkReplyAllIds != null) chkReplyAllIds.Visible = false;
                if (lblIdTag != null) lblIdTag.Visible = false;
                if (numSpecificId != null) numSpecificId.Visible = false;
                if (isMaster && btnScanPacks != null)
                {
                    btnScanPacks.Visible = false;
                    btnScanPacks.Enabled = false;
                }
            }
            else
            {
                if (lblIdTag != null) lblIdTag.Visible = true;
                if (numSpecificId != null) numSpecificId.Visible = true;
                if (isMaster)
                {
                    if (chkReplyAllIds != null) chkReplyAllIds.Visible = false;
                    if (numSpecificId != null) numSpecificId.Enabled = true;
                    if (btnScanPacks != null) btnScanPacks.Visible = true;
                }
                else
                {
                    if (chkReplyAllIds != null) chkReplyAllIds.Visible = true;
                    if (numSpecificId != null) numSpecificId.Enabled = (chkReplyAllIds == null || !chkReplyAllIds.Checked);
                    if (btnScanPacks != null) btnScanPacks.Visible = false;
                }
            }

            if (cboPollProfile != null)
            {
                cboPollProfile.Enabled = isMaster && (idx != 4); // 圣阳无标准/全量档位差异
            }
            if (lblPollProfile != null)
            {
                lblPollProfile.Enabled = isMaster && (idx != 4);
            }

            // 先按协议支持矩阵设置所有模拟量与标志位的 Enabled（主从一致，不支持项置灰禁用）
            if (numVoltage != null) numVoltage.Enabled = true;
            if (numCurrent != null) numCurrent.Enabled = true;
            if (numSoc != null) numSoc.Enabled = true;
            if (numCvVolt != null) numCvVolt.Enabled = (idx != 5);
            if (numFullCap != null) numFullCap.Enabled = true;
            if (numMaxChgI != null) numMaxChgI.Enabled = (idx != 5);
            if (numTemp != null) numTemp.Enabled = true;

            if (numCutoffVolt != null) numCutoffVolt.Enabled = (idx == 2 || idx == 3);
            if (numMaxDisI != null) numMaxDisI.Enabled = (idx == 1 || idx == 2 || idx == 3);
            if (numCycleCount != null) numCycleCount.Enabled = (idx != 2);
            if (numRemCap != null) numRemCap.Enabled = (idx != 2);
            if (numSoh != null) numSoh.Enabled = (idx == 0 || idx == 1 || idx == 3 || idx == 4);

            CheckBox[] baselineChks = new CheckBox[] {
                chkChgEn, chkDisEn,
                chkWarnSingleOv, chkWarnSingleUv, chkWarnGlobalOv, chkWarnGlobalUv,
                chkWarnOc, chkWarnHt, chkWarnLt,
                chkProtOv, chkProtUv, chkProtOc, chkProtSc, chkProtHt, chkProtLt, chkProtSys
            };
            for (int i = 0; i < baselineChks.Length; i++)
            {
                if (baselineChks[i] != null) baselineChks[i].Enabled = true;
            }

            if (chkForceChg != null) chkForceChg.Enabled = (idx == 0 || idx == 1 || idx == 2 || idx == 3);
            if (chkFullChg != null) chkFullChg.Enabled = (idx == 2 || idx == 3);
            if (chkBalance != null) chkBalance.Enabled = (idx == 0 || idx == 1 || idx == 5);
            if (chkSleep != null) chkSleep.Enabled = (idx == 0 || idx == 1);
            if (chkWarnVoltDiff != null) chkWarnVoltDiff.Enabled = (idx == 0 || idx == 1 || idx == 3 || idx == 5);
            if (chkWarnLowCap != null) chkWarnLowCap.Enabled = (idx == 1 || idx == 4 || idx == 5);
            if (chkProtSoftStart != null) chkProtSoftStart.Enabled = (idx == 0 || idx == 1 || idx == 5);

            NumericUpDown[] allNums = new NumericUpDown[] {
                numVoltage, numCurrent, numTemp, numSoc, numSoh,
                numRemCap, numFullCap, numMaxChgI, numMaxDisI, numCvVolt, numCutoffVolt, numCycleCount
            };
            CheckBox[] allChks = new CheckBox[] {
                chkChgEn, chkDisEn, chkForceChg, chkFullChg, chkBalance, chkSleep,
                chkWarnSingleOv, chkWarnSingleUv, chkWarnGlobalOv, chkWarnGlobalUv,
                chkWarnOc, chkWarnHt, chkWarnLt, chkWarnVoltDiff, chkWarnLowCap,
                chkProtOv, chkProtUv, chkProtOc, chkProtSc, chkProtHt, chkProtLt, chkProtSys, chkProtSoftStart
            };

            if (isMaster)
            {
                // UX-03: 仅对协议支持且启用的控件设为只读回显，不支持字段维持 Enabled=false 置灰不可聚焦
                for (int i = 0; i < allNums.Length; i++)
                {
                    if (allNums[i] != null)
                    {
                        if (allNums[i].Enabled)
                        {
                            allNums[i].ReadOnly = true;
                        }
                        if (allNums[i].Controls.Count > 0) allNums[i].Controls[0].Enabled = false;
                    }
                }
                for (int i = 0; i < allChks.Length; i++)
                {
                    if (allChks[i] != null && allChks[i].Enabled)
                    {
                        allChks[i].AutoCheck = false;
                    }
                }
            }
            else
            {
                for (int i = 0; i < allNums.Length; i++)
                {
                    if (allNums[i] != null)
                    {
                        allNums[i].ReadOnly = false;
                        if (allNums[i].Controls.Count > 0) allNums[i].Controls[0].Enabled = allNums[i].Enabled;
                    }
                }
                for (int i = 0; i < allChks.Length; i++)
                {
                    if (allChks[i] != null)
                    {
                        allChks[i].AutoCheck = true;
                    }
                }
            }

            UpdateActionButtonsState();
        }

        private void SyncSpecificIdBoundsForCurrentMode(bool restoreSlaveValue)
        {
            if (numSpecificId == null) return;
            bool isMaster = (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller);
            int idx = (cboProtocol != null && cboProtocol.SelectedIndex >= 0) ? cboProtocol.SelectedIndex : 0;
            if (isMaster && idx == 3)
            {
                if (numSpecificId.Value < 2)
                {
                    BeginUiUpdate();
                    try { numSpecificId.Value = 2; }
                    finally { EndUiUpdate(); }
                }
                if (numSpecificId.Minimum != 2) numSpecificId.Minimum = 2;
                if (_comm != null) _comm.TargetSlaveId = (byte)Math.Max(2, (int)numSpecificId.Value);
                return;
            }
            if (numSpecificId.Minimum != 0) numSpecificId.Minimum = 0;
            if (restoreSlaveValue)
            {
                int restored = Math.Max(0, Math.Min(247, _savedSlaveSpecificId));
                BeginUiUpdate();
                try { numSpecificId.Value = restored; }
                finally { EndUiUpdate(); }
                if (_comm != null) { _comm.SpecificId = restored; _comm.TargetSlaveId = (byte)restored; }
            }
            else if (isMaster && _comm != null)
            {
                _comm.TargetSlaveId = (byte)Math.Max(0, Math.Min(247, (int)numSpecificId.Value));
            }
        }

        private void WarnIfPylonMasterIdClamped()
        {
            if (numSpecificId == null || _comm == null || _comm.CurrentWorkMode != WorkMode.MasterPoller) return;
            int idx = (cboProtocol != null && cboProtocol.SelectedIndex >= 0) ? cboProtocol.SelectedIndex : 0;
            if (idx != 3) return;
            int raw;
            if (int.TryParse(numSpecificId.Text.Trim(), out raw) && raw < 2)
            {
                SetStatusMessage("PYLONTECH 主机协议保留地址 0/1，目标 ID 已自动限幅为 2 (范围 2~247)", true);
            }
        }

        private void UpdateWorkModeUI()
        {
            bool isMaster = (cboWorkMode.SelectedIndex == 1);
            bool wasMaster = (_comm.CurrentWorkMode == WorkMode.MasterPoller);
            if (!wasMaster && isMaster)
            {
                _savedSlaveSpecificId = (int)numSpecificId.Value;
                _slaveModelSnapshot = _model.CaptureSnapshot();
                _savedSlaveMaxChgI = _userConfiguredMaxChgI;
                _savedSlaveMaxDisI = _userConfiguredMaxDisI;
            }
            _comm.CurrentWorkMode = isMaster ? WorkMode.MasterPoller : WorkMode.SlaveSimulator;
            if (isMaster)
            {
                SyncSpecificIdBoundsForCurrentMode(false);
            }
            else
            {
                SyncSpecificIdBoundsForCurrentMode(wasMaster);
            }
            if (wasMaster != isMaster)
            {
                ResetCommContextWithBannerGuard();
            }

            if (isMaster)
            {
                chkReplyAllIds.Visible = false;
                if (chkSimSilence != null) chkSimSilence.Visible = false;
                if (chkSimCrcErr != null) chkSimCrcErr.Visible = false;
                if (lblSimDelay != null) lblSimDelay.Visible = false;
                if (cboSimDelay != null) cboSimDelay.Visible = false;
                if (lblCellDelta != null) lblCellDelta.Visible = false;
                if (cboCellDelta != null) cboCellDelta.Visible = false;

                lblIdTag.Text = "目标ID:";
                numSpecificId.Enabled = true;

                btnScanPacks.Visible = true;
                if (lblPollInterval != null) lblPollInterval.Visible = true;
                cboPollInterval.Visible = true;
                btnPollPause.Visible = true;
                if (btnSinglePoll != null) btnSinglePoll.Visible = true;
                if (lblPollProfile != null) lblPollProfile.Visible = true;
                if (cboPollProfile != null) cboPollProfile.Visible = true;
                if (btnExportReport != null) btnExportReport.Visible = true;
                if (gbMonitor != null) gbMonitor.Visible = false;
                if (tabMasterRight != null)
                {
                    tabMasterRight.Visible = true;
                    tabMasterRight.BringToFront();
                }

                if (btnProfile3KU != null) btnProfile3KU.Visible = false;
                if (btnProfile6KU != null) btnProfile6KU.Visible = false;
                if (lblCellCount != null) lblCellCount.Visible = false;
                if (cboCellCount != null) cboCellCount.Visible = false;
                if (chkAutoAdapt != null) chkAutoAdapt.Visible = false;
                if (flpQuickPresets != null)
                {
                    flpQuickPresets.Visible = false;
                    flpQuickPresets.Enabled = false;
                }
                if (lblHint != null)
                {
                    lblHint.Text = "主机轮询模式：只读回显从机遥测（不可手动编辑）";
                    lblHint.ForeColor = Color.DimGray;
                }

                _hasMasterTelemetryReceived = false;
                ClearMasterTelemetryDisplay();
                if (!wasMaster)
                {
                    RebuildCaptureGridFromBuffer();
                }
                if (_masterUiTimer != null && !_masterUiTimer.Enabled)
                {
                    _masterUiTimer.Start();
                }

                ApplyPollPauseUiState();
                if (_comm != null && _comm.IsOpen)
                {
                    SetStatusMessage(string.Format("主机轮询模式：正在采集目标从机 ID:{0} 遥测数据", _comm.TargetSlaveId), false);
                }
                else
                {
                    SetStatusMessage("未连接：请选择串口并点击【打开串口】，然后点击【扫描从机】或开始轮询 (F5 连接)", false);
                }
            }
            else
            {
                chkReplyAllIds.Visible = true;
                if (chkSimSilence != null) chkSimSilence.Visible = true;
                if (chkSimCrcErr != null) chkSimCrcErr.Visible = true;
                if (lblSimDelay != null) lblSimDelay.Visible = true;
                if (cboSimDelay != null) cboSimDelay.Visible = true;
                if (lblCellDelta != null) lblCellDelta.Visible = true;
                if (cboCellDelta != null) cboCellDelta.Visible = true;

                lblIdTag.Text = "从机ID:";
                numSpecificId.Enabled = !chkReplyAllIds.Checked;

                btnScanPacks.Visible = false;
                if (lblPollInterval != null) lblPollInterval.Visible = false;
                cboPollInterval.Visible = false;
                btnPollPause.Visible = false;
                if (btnSinglePoll != null) btnSinglePoll.Visible = false;
                if (lblPollProfile != null) lblPollProfile.Visible = false;
                if (cboPollProfile != null) cboPollProfile.Visible = false;
                if (btnExportReport != null) btnExportReport.Visible = false;
                if (_masterUiTimer != null && _masterUiTimer.Enabled)
                {
                    _masterUiTimer.Stop();
                }
                if (tabMasterRight != null) tabMasterRight.Visible = false;
                if (gbMonitor != null)
                {
                    gbMonitor.Visible = true;
                    gbMonitor.BringToFront();
                }

                if (btnProfile3KU != null) btnProfile3KU.Visible = true;
                if (btnProfile6KU != null) btnProfile6KU.Visible = true;
                if (lblCellCount != null) lblCellCount.Visible = true;
                if (cboCellCount != null) cboCellCount.Visible = true;
                if (chkAutoAdapt != null) chkAutoAdapt.Visible = true;
                if (flpQuickPresets != null)
                {
                    flpQuickPresets.Visible = true;
                    flpQuickPresets.Enabled = true;
                }
                if (lblHint != null)
                {
                    lblHint.Text = "按 Enter 或失焦自动生效";
                    lblHint.ForeColor = Color.DimGray;
                }

                if (wasMaster)
                {
                    if (_slaveModelSnapshot != null)
                    {
                        _model.RestoreSnapshot(_slaveModelSnapshot);
                        _userConfiguredMaxChgI = _savedSlaveMaxChgI;
                        _userConfiguredMaxDisI = _savedSlaveMaxDisI;
                        _slaveModelSnapshot = null;
                    }
                    else
                    {
                        int preservedCells;
                        lock (_model.SyncRoot)
                        {
                            preservedCells = _model.GetEffectiveCellCount();
                        }
                        _model.ApplyProfile(_model.ActiveProfileName);
                        lock (_model.SyncRoot)
                        {
                            _model.CellCount = preservedCells;
                        }
                    }
                    SyncModelToUI();
                }

                ApplyPollPauseUiState();
                if (_comm != null && _comm.IsOpen)
                {
                    SetStatusMessage("从机模拟模式：正在监听总线，等待外部逆变器查询...", false);
                }
                else
                {
                    SetStatusMessage("未连接：请选择串口与协议后点击【打开串口】，等待逆变器查询 (F5 连接)", false);
                }
            }

            UpdateProtocolControlStates();
            UpdateProtocolBadge();
            UpdateActionButtonsState();
        }

        private void Comm_OnMasterTelemetryUpdated(object sender, BmsDataModel model)
        {
            if (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller)
            {
                return;
            }
        }

        private void MasterUiTimer_Tick(object sender, EventArgs e)
        {
            if (this.IsDisposed || this.Disposing || _comm == null || _comm.CurrentWorkMode != WorkMode.MasterPoller) return;

            try
            {
                long latestSeq;
                CaptureRecord[] newRecs = _comm.CaptureBuffer.SnapshotSince(_lastCaptureSeqId, out latestSeq);
                if (latestSeq > _lastCaptureSeqId) _lastCaptureSeqId = latestSeq;
                if (newRecs != null && newRecs.Length > 0)
                {
                    _hasUnexportedCaptures = true;
                    AppendFilteredCaptureRecords(newRecs);
                    UpdateActionButtonsState();
                }

                long curVer = (_comm.MasterEngine != null) ? _comm.MasterEngine.TelemetryVersion : -1;
                MasterTelemetrySnapshot snap = null;
                if (curVer != _lastDashVersion)
                {
                    snap = _comm.GetMasterSnapshot();
                    LatencyStatsSnapshot stats = _comm.GetMasterLatencyStats();
                    _lastSyncedExceptionFrames = snap.ExceptionFrames;
                    if (_masterDashboard != null && !_masterDashboard.IsDisposed)
                    {
                        _masterDashboard.UpdateData(snap, stats);
                    }

                    bool telemetryChanged = (snap.SuccessfulFrames != _lastSyncedSuccessFrames) ||
                                            (snap.LastUpdatedUtc != _lastSyncedUpdatedUtc);
                    if (telemetryChanged)
                    {
                        if (snap.HasAnyTelemetry)
                        {
                            _hasMasterTelemetryReceived = true;
                            ProjectMasterSnapshotToLeftControls(snap);
                            if (!IsMasterBmsLostActive() && snap.SuccessfulFrames > 0 && DateTime.UtcNow >= _statusHoldUntilUtc)
                            {
                                lblStatusText.Text = string.Format("✓ [主机遥测回显] 目标从机ID:{0} 遥测已更新 (成功帧: {1} | {2:HH:mm:ss})",
                                    _comm.TargetSlaveId, snap.SuccessfulFrames, DateTime.Now);
                            }
                        }
                        else
                        {
                            _hasMasterTelemetryReceived = false;
                            ClearMasterTelemetryDisplay();
                        }
                        _lastSyncedSuccessFrames = snap.SuccessfulFrames;
                        _lastSyncedUpdatedUtc = snap.LastUpdatedUtc;
                    }
                    _lastDashVersion = (!snap.HasAnyTelemetry && _comm.MasterEngine != null) ? _comm.MasterEngine.TelemetryVersion : curVer;
                }

                UpdateCaptureStatsLabels(snap);
                UpdateStatsLabels();
                SyncBmsLostStatusBar();
            }
            catch { }
        }

        private void GetCaptureFilters(out bool errorsOnly, out string protoFilter, out string keyword)
        {
            errorsOnly = (chkCaptureErrOnly != null && chkCaptureErrOnly.Checked);
            protoFilter = (cboCaptureProtoFilter != null && cboCaptureProtoFilter.SelectedItem != null)
                ? cboCaptureProtoFilter.SelectedItem.ToString() : "全部";
            keyword = (txtCaptureFilter != null) ? txtCaptureFilter.Text : "";
        }

        private void AppendFilteredCaptureRecords(CaptureRecord[] records)
        {
            if (dgvCapture == null || dgvCapture.IsDisposed || records == null || records.Length == 0) return;
            bool errorsOnly;
            string protoFilter;
            string keyword;
            GetCaptureFilters(out errorsOnly, out protoFilter, out keyword);

            List<CaptureRecord> matched = new List<CaptureRecord>();
            for (int i = 0; i < records.Length; i++)
            {
                if (CaptureReportExporter.MatchesCaptureFilter(records[i], errorsOnly, protoFilter, keyword))
                {
                    matched.Add(records[i]);
                }
            }
            if (matched.Count == 0) return;

            int startIdx = Math.Max(0, matched.Count - 2000);
            bool batch = (matched.Count - startIdx) > 4;
            if (batch && dgvCapture.IsHandleCreated) SendMessage(dgvCapture.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                for (int i = startIdx; i < matched.Count; i++)
                {
                    AddCaptureRow(matched[i]);
                }
                bool autoScroll = (chkCaptureAutoScroll == null || chkCaptureAutoScroll.Checked);
                if (autoScroll)
                {
                    while (dgvCapture.Rows.Count > 2000)
                    {
                        dgvCapture.Rows.RemoveAt(0);
                    }
                    if (dgvCapture.Rows.Count > 0)
                    {
                        dgvCapture.FirstDisplayedScrollingRowIndex = dgvCapture.Rows.Count - 1;
                    }
                }
            }
            finally
            {
                if (batch && dgvCapture.IsHandleCreated)
                {
                    SendMessage(dgvCapture.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                    dgvCapture.Invalidate();
                }
            }
        }

        private void AddCaptureRow(CaptureRecord rec)
        {
            if (rec == null || dgvCapture == null) return;
            string dirKind = (rec.IsTx ? "TX " : "RX ") + rec.Kind.ToString();
            string rttStr = (!rec.IsTx && rec.Timing.HasResponse)
                ? rec.Timing.RttTotalMs.ToString("F2", CultureInfo.InvariantCulture) : "--";
            string hexStr = CaptureReportExporter.FormatBytesHex(rec.RawBytes);
            string sumText = string.IsNullOrEmpty(rec.ErrorReason)
                ? (rec.Summary ?? "")
                : ((rec.Summary ?? "") + " [" + rec.ErrorReason + "]").Trim();

            int rowIdx = dgvCapture.Rows.Add(new object[]
            {
                rec.SequenceId.ToString(CultureInfo.InvariantCulture),
                rec.Timestamp.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture),
                dirKind,
                rec.ProtocolName ?? "",
                rec.TargetId.ToString(CultureInfo.InvariantCulture),
                rttStr,
                hexStr,
                sumText
            });
            DataGridViewRow row = dgvCapture.Rows[rowIdx];
            row.Tag = rec;
            if (rec.IsErrorOrAnomaly)
            {
                row.DefaultCellStyle.ForeColor = Color.FromArgb(185, 28, 28);
            }
            else if (rec.IsTx)
            {
                row.DefaultCellStyle.ForeColor = Color.FromArgb(29, 78, 216);
            }
            else
            {
                row.DefaultCellStyle.ForeColor = Color.FromArgb(21, 128, 61);
            }
        }

        private void RebuildCaptureGridFromBuffer()
        {
            if (dgvCapture == null || dgvCapture.IsDisposed || _comm == null) return;
            CaptureRecord[] all = _comm.CaptureBuffer.SnapshotAll();
            if (all.Length > 0)
            {
                long maxSeq = all[all.Length - 1].SequenceId;
                if (maxSeq > _lastCaptureSeqId) _lastCaptureSeqId = maxSeq;
            }

            bool errorsOnly;
            string protoFilter;
            string keyword;
            GetCaptureFilters(out errorsOnly, out protoFilter, out keyword);

            List<CaptureRecord> matched = new List<CaptureRecord>();
            for (int i = 0; i < all.Length; i++)
            {
                if (CaptureReportExporter.MatchesCaptureFilter(all[i], errorsOnly, protoFilter, keyword))
                {
                    matched.Add(all[i]);
                }
            }

            if (dgvCapture.IsHandleCreated) SendMessage(dgvCapture.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                dgvCapture.Rows.Clear();
                int startIdx = Math.Max(0, matched.Count - 2000);
                for (int i = startIdx; i < matched.Count; i++)
                {
                    AddCaptureRow(matched[i]);
                }
                if (chkCaptureAutoScroll != null && chkCaptureAutoScroll.Checked && dgvCapture.Rows.Count > 0)
                {
                    dgvCapture.FirstDisplayedScrollingRowIndex = dgvCapture.Rows.Count - 1;
                }
            }
            finally
            {
                if (dgvCapture.IsHandleCreated)
                {
                    SendMessage(dgvCapture.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                    dgvCapture.Invalidate();
                }
            }
            UpdateCaptureStatsLabels();
        }

        private void UpdateCaptureStatsLabels()
        {
            UpdateCaptureStatsLabels(_comm != null ? _comm.GetMasterSnapshot() : null);
        }

        private void UpdateCaptureStatsLabels(MasterTelemetrySnapshot snap)
        {
            if (lblCaptureStats == null || _comm == null) return;
            long total = _comm.CaptureBuffer.TotalWritten;
            long errCount = snap != null ? Math.Max(snap.ExceptionFrames, _comm.ErrorCount) : Math.Max(_lastSyncedExceptionFrames, _comm.ErrorCount);
            long dropped = _comm.CaptureBuffer.DroppedCount;
            lblCaptureStats.Text = string.Format(CultureInfo.InvariantCulture,
                "总帧:{0} | 异常:{1} | 丢弃:{2}", total, errCount, dropped);
        }

        private void SetLeftNullableNumeric(NumericUpDown num, double? val)
        {
            if (num == null) return;
            if (!val.HasValue || double.IsNaN(val.Value) || double.IsInfinity(val.Value))
            {
                TextBox tb = GetInnerTextBox(num);
                if (tb != null && tb.SelectionLength == 0 && !string.Equals(tb.Text, "", StringComparison.Ordinal))
                {
                    tb.Text = "";
                }
                SetNumericDirtyState(num, false);
                return;
            }
            double clamped = Math.Max((double)num.Minimum, Math.Min((double)num.Maximum, val.Value));
            UpdateNumericCommitted(num, (decimal)clamped);
        }

        private void ProjectMasterSnapshotToLeftControls(MasterTelemetrySnapshot snap)
        {
            if (snap == null) return;
            BeginUiUpdate();
            try
            {
                SetLeftNullableNumeric(numVoltage, snap.Voltage);
                SetLeftNullableNumeric(numCurrent, snap.Current);
                SetLeftNullableNumeric(numTemp, snap.Temperature);
                SetLeftNullableNumeric(numSoc, snap.SOC);
                SetLeftNullableNumeric(numSoh, snap.SOH);
                SetLeftNullableNumeric(numRemCap, snap.RemainingCapacity);
                SetLeftNullableNumeric(numFullCap, snap.FullCapacity);
                SetLeftNullableNumeric(numMaxChgI, snap.MaxChargeCurrent);
                SetLeftNullableNumeric(numMaxDisI, snap.MaxDischargeCurrent);
                SetLeftNullableNumeric(numCvVolt, snap.CVVoltage);
                SetLeftNullableNumeric(numCutoffVolt, snap.CutoffVoltage);
                SetLeftNullableNumeric(numCycleCount, snap.CycleCount.HasValue ? (double?)snap.CycleCount.Value : null);

                chkChgEn.Checked = snap.StatusChargeEnable.HasValue && snap.StatusChargeEnable.Value;
                chkDisEn.Checked = snap.StatusDischargeEnable.HasValue && snap.StatusDischargeEnable.Value;
                chkForceChg.Checked = snap.StatusForceCharge.HasValue && snap.StatusForceCharge.Value;
                chkFullChg.Checked = snap.StatusFullCharge.HasValue && snap.StatusFullCharge.Value;
                chkBalance.Checked = snap.StatusBalancing.HasValue && snap.StatusBalancing.Value;
                chkSleep.Checked = snap.StatusSleep.HasValue && snap.StatusSleep.Value;

                chkWarnSingleOv.Checked = snap.WarnSingleOverVolt.HasValue && snap.WarnSingleOverVolt.Value;
                chkWarnSingleUv.Checked = snap.WarnSingleUnderVolt.HasValue && snap.WarnSingleUnderVolt.Value;
                chkWarnGlobalOv.Checked = snap.WarnGlobalOverVolt.HasValue && snap.WarnGlobalOverVolt.Value;
                chkWarnGlobalUv.Checked = snap.WarnGlobalUnderVolt.HasValue && snap.WarnGlobalUnderVolt.Value;
                chkWarnOc.Checked = snap.WarnOverCurrent.HasValue && snap.WarnOverCurrent.Value;
                chkWarnHt.Checked = snap.WarnHighTemp.HasValue && snap.WarnHighTemp.Value;
                chkWarnLt.Checked = snap.WarnLowTemp.HasValue && snap.WarnLowTemp.Value;
                chkWarnVoltDiff.Checked = snap.WarnVoltDiff.HasValue && snap.WarnVoltDiff.Value;
                chkWarnLowCap.Checked = snap.WarnLowCapacity.HasValue && snap.WarnLowCapacity.Value;

                chkProtOv.Checked = snap.ProtOverVolt.HasValue && snap.ProtOverVolt.Value;
                chkProtUv.Checked = snap.ProtUnderVolt.HasValue && snap.ProtUnderVolt.Value;
                chkProtOc.Checked = snap.ProtOverCurrent.HasValue && snap.ProtOverCurrent.Value;
                chkProtSc.Checked = snap.ProtShortCircuit.HasValue && snap.ProtShortCircuit.Value;
                chkProtHt.Checked = snap.ProtHighTemp.HasValue && snap.ProtHighTemp.Value;
                chkProtLt.Checked = snap.ProtUnderTemp.HasValue && snap.ProtUnderTemp.Value;
                chkProtSys.Checked = snap.ProtSystemFault.HasValue && snap.ProtSystemFault.Value;
                chkProtSoftStart.Checked = snap.ProtSoftStart.HasValue && snap.ProtSoftStart.Value;

                UpdateAlarmProtectionVisualStyles();
            }
            finally
            {
                EndUiUpdate();
            }
        }

        private string GetSafeProtocolFileToken()
        {
            string raw = (cboProtocol != null && cboProtocol.SelectedItem != null)
                ? cboProtocol.SelectedItem.ToString()
                : ((_comm != null && _comm.ProtocolHandler != null) ? _comm.ProtocolHandler.ProtocolName : "BMS");
            if (string.IsNullOrEmpty(raw)) return "BMS";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (ch == ' ' || ch == '(' || ch == ')' || ch == '/' || ch == '\\') continue;
                bool isBad = false;
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (ch == invalid[j]) { isBad = true; break; }
                }
                if (!isBad) sb.Append(ch);
            }
            string token = sb.ToString();
            return string.IsNullOrEmpty(token) ? "BMS" : token;
        }

        private void ExportMasterReport()
        {
            this.Validate();
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                byte targetId = _comm != null ? _comm.TargetSlaveId : (byte)numSpecificId.Value;
                sfd.Filter = "Markdown (*.md)|*.md|CSV (*.csv)|*.csv|JSON (*.json)|*.json";
                sfd.FileName = string.Format("BMS_{0}_ID{1}_{2:yyyyMMdd_HHmmss}.md", GetSafeProtocolFileToken(), targetId, DateTime.Now);
                if (!string.IsNullOrEmpty(_lastExportDir) && Directory.Exists(_lastExportDir))
                {
                    sfd.InitialDirectory = _lastExportDir;
                }
                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    string chosenDir = Path.GetDirectoryName(sfd.FileName);
                    if (!string.IsNullOrEmpty(chosenDir)) _lastExportDir = chosenDir;

                    int baud = 9600;
                    if (cboBaud != null && cboBaud.SelectedItem != null)
                    {
                        int parsedBaud;
                        if (int.TryParse(cboBaud.SelectedItem.ToString(), out parsedBaud)) baud = parsedBaud;
                    }
                    string lineCfg = (cboLineFormat != null && cboLineFormat.SelectedItem != null) ? cboLineFormat.SelectedItem.ToString() : "8-N-1";
                    string portName = (_comm != null && !string.IsNullOrEmpty(_comm.CurrentPortName))
                        ? _comm.CurrentPortName
                        : ((cboPort != null && cboPort.SelectedItem != null) ? cboPort.SelectedItem.ToString() : "--");
                    string protoName = (_comm != null && _comm.ProtocolHandler != null)
                        ? _comm.ProtocolHandler.ProtocolName
                        : ((cboProtocol != null && cboProtocol.SelectedItem != null) ? cboProtocol.SelectedItem.ToString() : "");

                    CaptureReportContext ctx = new CaptureReportContext
                    {
                        GeneratedAt = DateTime.Now,
                        PortName = portName,
                        BaudRate = baud,
                        LineConfig = lineCfg,
                        ProtocolName = protoName,
                        TargetId = targetId,
                        Profile = _comm != null ? _comm.MasterPollProfile : PollProfile.Standard,
                        Snapshot = _comm != null ? _comm.GetMasterSnapshot() : new MasterTelemetrySnapshot(),
                        Latency = _comm != null ? _comm.GetMasterLatencyStats() : new LatencyStatsSnapshot(),
                        Records = _comm != null ? _comm.CaptureBuffer.SnapshotAll() : new CaptureRecord[0],
                        TotalWritten = _comm != null ? _comm.CaptureBuffer.TotalWritten : 0,
                        DroppedCount = _comm != null ? _comm.CaptureBuffer.DroppedCount : 0
                    };

                    string ext = (Path.GetExtension(sfd.FileName) ?? "").ToLowerInvariant();
                    string content;
                    if (ext == ".csv" || (string.IsNullOrEmpty(ext) && sfd.FilterIndex == 2))
                    {
                        content = CaptureReportExporter.ExportCsv(ctx);
                    }
                    else if (ext == ".json" || (string.IsNullOrEmpty(ext) && sfd.FilterIndex == 3))
                    {
                        content = CaptureReportExporter.ExportJson(ctx);
                    }
                    else
                    {
                        content = CaptureReportExporter.ExportMarkdown(ctx);
                    }

                    CaptureReportExporter.SaveToFile(sfd.FileName, content);
                    _hasUnexportedCaptures = false;
                    SetStatusMessage("✓ 主机诊断报告已导出: " + sfd.FileName, true);
                    FlashControlColor(btnExportReport, Color.FromArgb(209, 250, 229), 1200);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出报告失败:\n" + ex.Message, "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void Comm_OnScanPacksCompleted(object sender, List<byte> foundPacks)
        {
            SafeBeginInvoke(delegate()
            {
                if (this.IsDisposed) return;
                UpdateActionButtonsState();
                if (_comm != null && _comm.WasScanAbortedByDisconnect)
                {
                    return;
                }
                if (_comm != null && _comm.WasScanCancelled)
                {
                    SetStatusMessage("扫描已由用户手动取消", true);
                    return;
                }

                if (foundPacks != null && foundPacks.Count > 0)
                {
                    SetStatusMessage(string.Format("✓ 扫描完成，探测到 {0} 个在线从机: ID {1}（请在扫描弹窗中选择目标 ID 切换）",
                        foundPacks.Count,
                        string.Join(", ", foundPacks.ConvertAll<string>(delegate(byte b) { return b.ToString(); }).ToArray())), true);
                }
                else
                {
                    SetStatusMessage("⚠️ 总线扫描完成，未探测到在线从机，请检查接线或波特率", true);
                }
            });
        }

        private void ApplyProtocolHandlerByIndex(int idx)
        {
            switch (idx)
            {
                case 0:
                    _comm.SetProtocolHandlerManual(new CvteModbusHandler());
                    break;
                case 1:
                    _comm.SetProtocolHandlerManual(new GrowattModbusHandler());
                    break;
                case 2:
                    _comm.SetProtocolHandlerManual(new VoltronicModbusHandler());
                    break;
                case 3:
                    _comm.SetProtocolHandlerManual(new PylontechAsciiHandler());
                    break;
                case 4:
                    _comm.SetProtocolHandlerManual(new LibModbusHandler());
                    break;
                case 5:
                    _comm.SetProtocolHandlerManual(new JbdBinaryHandler());
                    break;
            }
        }

        private void ApplyLoadedStartupConfig()
        {
            SimulatorDefaultsConfig cfg = SimulatorDefaultsConfig.Load(SimulatorDefaultsConfig.DefaultFilePath);

            BeginUiUpdate();
            try
            {
                string targetBaud = cfg.BaudRate.ToString();
                for (int i = 0; i < cboBaud.Items.Count; i++)
                {
                    if (string.Equals(cboBaud.Items[i].ToString(), targetBaud, StringComparison.Ordinal))
                    {
                        cboBaud.SelectedIndex = i;
                        break;
                    }
                }

                int protIdx = SimulatorDefaultsConfig.IndexFromProtocolName(cfg.Protocol);
                if (protIdx >= 0 && protIdx < cboProtocol.Items.Count)
                {
                    _persistedProtocolIndex = protIdx;
                    cboProtocol.SelectedIndex = protIdx;
                    ApplyProtocolHandlerByIndex(protIdx);
                }

                _model.ApplyProfile(cfg.Profile);
                lock (_model.SyncRoot)
                {
                    _model.CellCount = cfg.CellCount;
                }

                chkAutoAdapt.Checked = cfg.AutoAdapt;
                _comm.AutoAdaptEnabled = cfg.AutoAdapt;

                chkReplyAllIds.Checked = cfg.ReplyAllIds;
                _comm.ReplyAllIds = cfg.ReplyAllIds;

                int clampedId = Math.Max(0, Math.Min(247, cfg.SpecificId));
                _savedSlaveSpecificId = clampedId;
                numSpecificId.Minimum = 0;
                numSpecificId.Value = clampedId;
                numSpecificId.Enabled = !cfg.ReplyAllIds;
                _comm.SpecificId = clampedId;
                _comm.TargetSlaveId = (byte)clampedId;
            }
            finally
            {
                EndUiUpdate();
            }
        }

        private void SavePersistentConfig()
        {
            if (!_isConfigInitialized) return;
            SimulatorDefaultsConfig cfg = new SimulatorDefaultsConfig();
            int protIdx = (_persistedProtocolIndex >= 0 && cboProtocol != null && _persistedProtocolIndex < cboProtocol.Items.Count)
                ? _persistedProtocolIndex
                : ((cboProtocol != null && cboProtocol.SelectedIndex >= 0) ? cboProtocol.SelectedIndex : 0);
            cfg.Protocol = SimulatorDefaultsConfig.ProtocolNameFromIndex(protIdx);

            int baud = 9600;
            if (cboBaud != null && cboBaud.SelectedItem != null)
            {
                int parsedBaud;
                if (int.TryParse(cboBaud.SelectedItem.ToString(), out parsedBaud)) baud = parsedBaud;
            }
            cfg.BaudRate = baud;
            cfg.AutoAdapt = (chkAutoAdapt != null && chkAutoAdapt.Checked);
            cfg.ReplyAllIds = (chkReplyAllIds == null || chkReplyAllIds.Checked);
            cfg.SpecificId = (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller)
                ? Math.Max(0, Math.Min(247, _savedSlaveSpecificId))
                : ((numSpecificId != null) ? (int)numSpecificId.Value : 1);

            lock (_model.SyncRoot)
            {
                cfg.Profile = string.Equals(_model.ActiveProfileName, "3KU", StringComparison.OrdinalIgnoreCase) ? "3KU" : "6KU";
                cfg.CellCount = _model.GetEffectiveCellCount();
            }

            SimulatorDefaultsConfig.Save(SimulatorDefaultsConfig.DefaultFilePath, cfg);
        }

        private void CboProtocol_SelectedIndexChanged(object sender, EventArgs e)
        {
            int idx = cboProtocol.SelectedIndex;
            if (!_isUpdatingUi)
            {
                _persistedProtocolIndex = idx;
                bool isMaster = (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller);
                if (isMaster)
                {
                    SyncSpecificIdBoundsForCurrentMode(false);
                    ApplyProtocolHandlerByIndex(idx);
                }
                else
                {
                    ApplyProtocolHandlerByIndex(idx);
                    SyncSpecificIdBoundsForCurrentMode(false);
                }

                if (cboCaptureProtoFilter != null && cboCaptureProtoFilter.SelectedIndex != 0)
                {
                    cboCaptureProtoFilter.SelectedIndex = 0;
                }

                if (isMaster)
                {
                    _hasMasterTelemetryReceived = false;
                    ClearMasterTelemetryDisplay();
                }
                ResetCommContextWithBannerGuard();
            }

            UpdateProtocolControlStates();
            UpdateProtocolBadge();

            if (!_isUpdatingUi)
            {
                if (_comm.CurrentWorkMode == WorkMode.SlaveSimulator)
                {
                    if (idx == 5)
                    {
                        SetStatusMessage("JBD 模式：0x03/0x04/0x05 不传输 CV/截止电压/限流（已置灰），软件锁MOS 对应 Bit12", false);
                    }
                    else if (idx == 4)
                    {
                        bool outOfRange = false;
                        lock (_model.SyncRoot)
                        {
                            outOfRange = (_model.Current < -327.68 || _model.Current > 327.67 ||
                                          _model.MaxChargeCurrent < 0 || _model.MaxChargeCurrent > 327.67 ||
                                          _model.RemainingCapacity > 655.35 || _model.FullCapacity > 655.35 ||
                                          _model.Voltage > 655.35 || _model.CVVoltage > 655.35);
                        }
                        if (outOfRange)
                        {
                            SetStatusMessage("告警: 当前模型参数超出圣阳协议范围 (电流±327.67A / 容量≤655.35Ah / 电压≤655.35V)，将按边界限幅编码", false);
                        }
                    }
                }
                SavePersistentConfig();
            }
        }

        private void SetConnectionUiState(bool connected, string statusMsg)
        {
            btnConnect.Text = connected ? "关闭串口" : "打开串口";
            cboPort.Enabled = !connected;
            cboBaud.Enabled = !connected;
            if (cboLineFormat != null) cboLineFormat.Enabled = !connected;
            if (btnRefresh != null) btnRefresh.Enabled = !connected;
            if (cboWorkMode != null) cboWorkMode.Enabled = !connected;
            ApplyPollPauseUiState();
            UpdateActionButtonsState();
            if (!string.IsNullOrEmpty(statusMsg))
            {
                SetStatusMessage(statusMsg, true);
            }
        }

        private void BtnConnect_Click(object sender, EventArgs e)
        {
            if (_comm.IsRunning || btnConnect.Text == "关闭串口")
            {
                _comm.Close();
                _comm.IsPollingPaused = false;
                RefreshPorts(true);
                SetConnectionUiState(false, _comm.CurrentWorkMode == WorkMode.MasterPoller
                    ? "串口已关闭，主机轮询已停止（可重新选择串口并按 F5 打开）"
                    : "串口已关闭，从机模拟已停止（可重新选择串口并按 F5 打开）");
            }
            else
            {
                string selPort = (cboPort.SelectedItem != null) ? cboPort.SelectedItem.ToString() : "";
                if (string.IsNullOrEmpty(selPort) ||
                    selPort.Contains("无") ||
                    string.Equals(selPort, "无可用串口", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(selPort, "None", StringComparison.OrdinalIgnoreCase))
                {
                    SetStatusMessage("⚠️ 请先插入 USB-485 转换器并点击【刷新】选择有效串口", true);
                    FlashControlColor(cboPort, Color.FromArgb(254, 202, 202), 1200);
                    FlashControlColor(btnRefresh, Color.FromArgb(254, 243, 199), 1200);
                    return;
                }

                string portName = selPort;
                int baud = 9600;
                if (cboBaud.SelectedItem == null || !int.TryParse(cboBaud.SelectedItem.ToString(), out baud))
                {
                    baud = 9600;
                }

                int dataBits = 8;
                Parity parity = Parity.None;
                StopBits stopBits = StopBits.One;
                string lineFmt = (cboLineFormat != null && cboLineFormat.SelectedItem != null) ? cboLineFormat.SelectedItem.ToString() : "8-N-1";
                if (string.Equals(lineFmt, "8-E-1", StringComparison.OrdinalIgnoreCase) || string.Equals(lineFmt, "8E1", StringComparison.OrdinalIgnoreCase)) parity = Parity.Even;
                else if (string.Equals(lineFmt, "8-O-1", StringComparison.OrdinalIgnoreCase) || string.Equals(lineFmt, "8O1", StringComparison.OrdinalIgnoreCase)) parity = Parity.Odd;

                if (_comm.Open(portName, baud, parity, dataBits, stopBits))
                {
                    _comm.IsPollingPaused = false;
                    string lineCfg = SerialCommManager.FormatLineConfig(dataBits, parity, stopBits);
                    string runningMsg = _comm.CurrentWorkMode == WorkMode.MasterPoller
                        ? string.Format("✓ 串口已打开 [{0}: {1} {2}]，主机轮询模式运行中，正在采集从机 ID:{3} 遥测数据...", portName, baud, lineCfg, _comm.TargetSlaveId)
                        : string.Format("✓ 串口已打开 [{0}: {1} {2}]，正在监听总线，等待外部逆变器查询...", portName, baud, lineCfg);
                    SetConnectionUiState(true, runningMsg);
                }
                else
                {
                    RefreshPorts(true);
                    SetConnectionUiState(false, null);
                }
            }
        }

        private void Comm_OnPortDisconnected(object sender, PortDisconnectedEventArgs e)
        {
            SafeBeginInvoke(delegate()
            {
                if (this.IsDisposed || _comm.IsRunning) return;
                RefreshPorts(true);
                SetConnectionUiState(false, "⚠️ " + e.Reason + "（已自动关闭串口）");
                AppendSystemNoticeToLog("⚠️ [链路断开] " + e.Reason + "，已自动关闭串口并恢复就绪状态。");
            });
        }

        private void AppendSystemNoticeToLog(string notice)
        {
            if (rtbLog == null || rtbLog.IsDisposed || !rtbLog.IsHandleCreated) return;
            string line = string.Format("[{0:HH:mm:ss}] SYS: {1}{2}", DateTime.Now, notice, Environment.NewLine);
            rtbLog.SelectionStart = rtbLog.TextLength;
            rtbLog.SelectionLength = 0;
            rtbLog.SelectionColor = Color.FromArgb(248, 113, 113);
            rtbLog.AppendText(line);
            if (chkAutoScroll != null && chkAutoScroll.Checked)
            {
                rtbLog.ScrollToCaret();
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_DEVICECHANGE && _deviceChangeTimer != null)
            {
                int wp = (int)(m.WParam.ToInt64() & 0xFFFF);
                if (wp == DBT_DEVNODES_CHANGED || wp == DBT_DEVICEARRIVAL || wp == DBT_DEVICEREMOVECOMPLETE)
                {
                    _deviceChangeTimer.Stop();
                    _deviceChangeTimer.Start();
                }
            }
        }

        private void DeviceChangeTimer_Tick(object sender, EventArgs e)
        {
            if (_deviceChangeTimer != null) _deviceChangeTimer.Stop();
            if (this.IsDisposed) return;

            if (_comm != null && _comm.IsRunning)
            {
                string activePort = _comm.CurrentPortName;
                bool stillPresent = false;
                if (!string.IsNullOrEmpty(activePort))
                {
                    string[] currentPorts = SerialPort.GetPortNames();
                    for (int i = 0; i < currentPorts.Length; i++)
                    {
                        if (string.Equals(currentPorts[i], activePort, StringComparison.OrdinalIgnoreCase))
                        {
                            stillPresent = true;
                            break;
                        }
                    }
                }
                if (!stillPresent || !_comm.IsPhysicalPortOpen)
                {
                    _comm.NotifyExternalPortLost(string.Format("串口 {0} 已拔出或发生变化", activePort ?? ""));
                }
            }
            else
            {
                RefreshPorts(true);
            }
        }

        private void Comm_OnAutoAdapted(object sender, AutoAdaptEventArgs e)
        {
            SafeBeginInvoke(delegate()
            {
                if (this.IsDisposed || _comm == null || _comm.CurrentWorkMode != WorkMode.SlaveSimulator ||
                    !_comm.AutoAdaptEnabled || chkAutoAdapt == null || !chkAutoAdapt.Checked ||
                    e.ProtocolVersion != _comm.ProtocolVersion)
                {
                    return;
                }

                string targetProtName = e.Protocol == DetectedProtocolType.LibModbus ? "SHENGYANG" : (e.Protocol == DetectedProtocolType.Jbd ? "JBD" : e.Protocol.ToString().ToUpper());
                for (int i = 0; i < cboProtocol.Items.Count; i++)
                {
                    if (cboProtocol.Items[i].ToString().Equals(targetProtName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (cboProtocol.SelectedIndex != i)
                        {
                            BeginUiUpdate();
                            try
                            {
                                cboProtocol.SelectedIndex = i;
                            }
                            finally
                            {
                                EndUiUpdate();
                            }
                        }
                        break;
                    }
                }

                UpdateProtocolControlStates();
                UpdateProtocolBadge();
                lblStatusText.Text = string.Format("自适应生效：已切换为 [{0}] 协议（保持当前电压与串数设定）", targetProtName);
            });
        }

        private void SyncModelToUI()
        {
            BmsSlaveSnapshot snap = _model.CaptureSnapshot();
            if (snap.MaxChargeCurrent > 0) _userConfiguredMaxChgI = snap.MaxChargeCurrent;
            if (snap.MaxDischargeCurrent > 0) _userConfiguredMaxDisI = snap.MaxDischargeCurrent;

            BeginUiUpdate();
            try
            {
                UpdateNumericCommitted(numVoltage, (decimal)snap.Voltage);
                UpdateNumericCommitted(numCurrent, (decimal)snap.Current);
                UpdateNumericCommitted(numTemp, (decimal)snap.Temperature);
                UpdateNumericCommitted(numSoc, (decimal)snap.SOC);
                UpdateNumericCommitted(numSoh, (decimal)snap.SOH);
                UpdateNumericCommitted(numRemCap, (decimal)snap.RemainingCapacity);
                UpdateNumericCommitted(numFullCap, (decimal)snap.FullCapacity);
                UpdateNumericCommitted(numMaxChgI, (decimal)snap.MaxChargeCurrent);
                UpdateNumericCommitted(numMaxDisI, (decimal)snap.MaxDischargeCurrent);
                UpdateNumericCommitted(numCvVolt, (decimal)snap.CVVoltage);
                UpdateNumericCommitted(numCutoffVolt, (decimal)snap.CutoffVoltage);
                UpdateNumericCommitted(numCycleCount, (decimal)snap.CycleCount);

                chkChgEn.Checked = snap.StatusChargeEnable;
                chkDisEn.Checked = snap.StatusDischargeEnable;
                chkForceChg.Checked = snap.StatusForceCharge;
                chkFullChg.Checked = snap.StatusFullCharge;
                chkBalance.Checked = snap.StatusBalancing;
                chkSleep.Checked = snap.StatusSleep;

                chkWarnSingleOv.Checked = snap.WarnSingleOverVolt;
                chkWarnSingleUv.Checked = snap.WarnSingleUnderVolt;
                chkWarnGlobalOv.Checked = snap.WarnGlobalOverVolt;
                chkWarnGlobalUv.Checked = snap.WarnGlobalUnderVolt;
                chkWarnOc.Checked = snap.WarnOverCurrent;
                chkWarnHt.Checked = snap.WarnHighTemp;
                chkWarnLt.Checked = snap.WarnLowTemp;
                chkWarnVoltDiff.Checked = snap.WarnVoltDiff;
                chkWarnLowCap.Checked = snap.WarnLowCapacity;

                chkProtOv.Checked = snap.ProtOverVolt;
                chkProtUv.Checked = snap.ProtUnderVolt;
                chkProtOc.Checked = snap.ProtOverCurrent;
                chkProtSc.Checked = snap.ProtShortCircuit;
                chkProtHt.Checked = snap.ProtHighTemp;
                chkProtLt.Checked = snap.ProtUnderTemp;
                chkProtSys.Checked = snap.ProtSystemFault;
                chkProtSoftStart.Checked = snap.ProtSoftStart;

                if (cboCellCount != null)
                {
                    int cells = (snap.CellCount == 8 || snap.CellCount == 15 || snap.CellCount == 16)
                        ? snap.CellCount
                        : (string.Equals(snap.ActiveProfileName, "3KU", StringComparison.OrdinalIgnoreCase) ? 8 : 16);
                    cboCellCount.SelectedIndex = (cells == 8) ? 0 : ((cells == 15) ? 1 : 2);
                }

                if (cboCellDelta != null)
                {
                    cboCellDelta.SelectedIndex = (snap.CellImbalanceMv == 20) ? 1
                        : ((snap.CellImbalanceMv == 50) ? 2
                        : ((snap.CellImbalanceMv == 150) ? 3
                        : ((snap.CellImbalanceMv == 300) ? 4 : 0)));
                }

                UpdateAlarmProtectionVisualStyles();
                UpdateProfileButtonsHighlight();
                if (_comm != null && _comm.MasterEngine != null)
                {
                    _comm.MasterEngine.ResetTelemetryAndStats();
                }
                _lastDashVersion = -1;
                _lastSyncedSuccessFrames = 0;
                _lastSyncedExceptionFrames = 0;
                _lastSyncedUpdatedUtc = null;
                if (_masterDashboard != null)
                {
                    _masterDashboard.ClearDisplay();
                }
            }
            finally
            {
                EndUiUpdate();
            }
        }

        private void UpdateNumericCommitted(NumericUpDown num, decimal val)
        {
            if (num == null) return;
            decimal rounded = ParameterValidator.RoundToPrecision(val, num.DecimalPlaces);
            decimal clampedVal = Math.Max(num.Minimum, Math.Min(num.Maximum, rounded));
            TextBox tb = GetInnerTextBox(num);
            if (tb == null || tb.SelectionLength == 0)
            {
                if (num.Value != clampedVal)
                {
                    num.Value = clampedVal;
                }
                if (tb != null)
                {
                    string targetText;
                    if (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller && !_hasMasterTelemetryReceived)
                    {
                        targetText = "";
                    }
                    else
                    {
                        targetText = FormatNumericValue(clampedVal, num.DecimalPlaces);
                    }
                    if (!string.Equals(tb.Text, targetText, StringComparison.Ordinal))
                    {
                        tb.Text = targetText;
                    }
                }
            }
            _committedValues[num] = clampedVal;
            SetNumericDirtyState(num, false);
        }

        private bool TryFormatSlaveLogEntry(LogEventArgs e, out string logText, out Color textColor)
        {
            logText = null;
            textColor = e.IsTx ? Color.FromArgb(120, 180, 250) : Color.FromArgb(100, 220, 140);
            bool isAlarmOrFault = false;

            // 告警/保护报文摘要智能高亮 (仅在真正触发告警或保护跳闸时高亮):
            if (!string.IsNullOrEmpty(e.Summary))
            {
                if (e.Summary.Contains("保护跳闸") || e.Summary.Contains("系统故障") || e.Summary.Contains("保护触发") || e.Summary.Contains("错误码") || e.Summary.Contains("故障注入"))
                {
                    textColor = Color.FromArgb(248, 113, 113); // 亮红 (保护跳闸)
                    isAlarmOrFault = true;
                }
                else if (e.Summary.Contains("告警提示") || e.Summary.Contains("告警触发") || e.Summary.Contains("警告提示"))
                {
                    textColor = Color.FromArgb(251, 191, 36);  // 亮橙黄 (告警提示)
                    isAlarmOrFault = true;
                }
            }

            if (chkFilterAlarmOnly != null && chkFilterAlarmOnly.Checked && !isAlarmOrFault)
            {
                return false;
            }

            string timeStr = e.Timestamp.ToString("HH:mm:ss");
            string dirStr = e.IsTx ? "TX" : "RX";
            StringBuilder sb = new StringBuilder();
            if (chkShowTime != null && chkShowTime.Checked)
            {
                sb.Append(string.Format("[{0}] {1}: ", timeStr, dirStr));
            }
            else
            {
                sb.Append(string.Format("{0}: ", dirStr));
            }

            if (chkShowHex != null && chkShowHex.Checked && e.RawBytes != null && e.RawBytes.Length > 0)
            {
                sb.Append(BitConverter.ToString(e.RawBytes).Replace("-", " "));
            }

            if (!string.IsNullOrEmpty(e.Summary))
            {
                sb.Append("  " + e.Summary);
            }

            if (e.LatencyMs > 0)
            {
                sb.Append(string.Format(" (时延: {0}ms)", e.LatencyMs));
            }
            sb.AppendLine();

            string candidate = sb.ToString();
            if (txtLogFilter != null && !string.IsNullOrEmpty(txtLogFilter.Text))
            {
                string kw = txtLogFilter.Text.Trim();
                if (kw.Length > 0 && candidate.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
            }

            logText = candidate;
            return true;
        }

        private void RebuildSlaveLogFromCache()
        {
            if (this.IsDisposed || rtbLog == null || rtbLog.IsDisposed || !rtbLog.IsHandleCreated) return;
            SendMessage(rtbLog.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                rtbLog.Clear();
                StringBuilder batchSb = new StringBuilder();
                Color batchColor = Color.Empty;
                bool hasBatch = false;

                for (int i = 0; i < _slaveLogCache.Count; i++)
                {
                    string line;
                    Color lineColor;
                    if (!TryFormatSlaveLogEntry(_slaveLogCache[i], out line, out lineColor)) continue;

                    if (hasBatch && lineColor == batchColor)
                    {
                        batchSb.Append(line);
                    }
                    else
                    {
                        if (hasBatch)
                        {
                            rtbLog.SelectionStart = rtbLog.TextLength;
                            rtbLog.SelectionLength = 0;
                            rtbLog.SelectionColor = batchColor;
                            rtbLog.AppendText(batchSb.ToString());
                            batchSb.Length = 0;
                        }
                        batchColor = lineColor;
                        batchSb.Append(line);
                        hasBatch = true;
                    }
                }

                if (hasBatch && batchSb.Length > 0)
                {
                    rtbLog.SelectionStart = rtbLog.TextLength;
                    rtbLog.SelectionLength = 0;
                    rtbLog.SelectionColor = batchColor;
                    rtbLog.AppendText(batchSb.ToString());
                }

                if (chkAutoScroll != null && chkAutoScroll.Checked && rtbLog.TextLength > 0)
                {
                    rtbLog.SelectionStart = rtbLog.TextLength;
                    rtbLog.ScrollToCaret();
                }
            }
            finally
            {
                SendMessage(rtbLog.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                rtbLog.Invalidate();
            }
        }

        private void Comm_OnLogEvent(object sender, LogEventArgs e)
        {
            if (_comm != null && _comm.CurrentWorkMode == WorkMode.MasterPoller) return;
            SafeBeginInvoke(delegate()
            {
                if (this.IsDisposed || rtbLog.IsDisposed || !rtbLog.IsHandleCreated) return;

                _slaveLogCache.Add(e);
                if (_slaveLogCache.Count > 5000)
                {
                    _slaveLogCache.RemoveAt(0);
                }

                UpdateStatsLabels();
                if (e.LatencyMs > 0)
                {
                    lblLatency.Text = string.Format("时延: {0} ms", e.LatencyMs);
                }

                string logText;
                Color textColor;
                if (!TryFormatSlaveLogEntry(e, out logText, out textColor))
                {
                    return;
                }

                bool autoScroll = chkAutoScroll.Checked;

                if (autoScroll)
                {
                    // 5000 行上限截断保护 (Win32 O(1) 免 GC 查询，防止长期自动化测试 OOM)
                    int lineCount = (int)SendMessage(rtbLog.Handle, EM_GETLINECOUNT, IntPtr.Zero, IntPtr.Zero);
                    if (lineCount > 5000)
                    {
                        int cutCharIndex = rtbLog.GetFirstCharIndexFromLine(1000);
                        if (cutCharIndex > 0)
                        {
                            rtbLog.Select(0, cutCharIndex);
                            rtbLog.SelectedText = string.Empty;
                        }
                    }

                    rtbLog.SelectionStart = rtbLog.TextLength;
                    rtbLog.SelectionLength = 0;
                    rtbLog.SelectionColor = textColor;
                    rtbLog.AppendText(logText);
                    rtbLog.ScrollToCaret();
                }
                else
                {
                    SendMessage(rtbLog.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
                    try
                    {
                        // 完整记录当前的水平 (X) 与垂直 (Y) 像素滚动位置与选中范围
                        POINT scrollPos = new POINT();
                        SendMessage(rtbLog.Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref scrollPos);
                        int selStart = rtbLog.SelectionStart;
                        int selLen = rtbLog.SelectionLength;

                        int lineCount = (int)SendMessage(rtbLog.Handle, EM_GETLINECOUNT, IntPtr.Zero, IntPtr.Zero);
                        if (lineCount > 5000)
                        {
                            int cutCharIndex = rtbLog.GetFirstCharIndexFromLine(1000);
                            if (cutCharIndex > 0)
                            {
                                rtbLog.Select(0, cutCharIndex);
                                rtbLog.SelectedText = string.Empty;
                                selStart = Math.Max(0, selStart - cutCharIndex);
                            }
                        }

                        rtbLog.SelectionStart = rtbLog.TextLength;
                        rtbLog.SelectionLength = 0;
                        rtbLog.SelectionColor = textColor;
                        rtbLog.AppendText(logText);

                        rtbLog.Select(selStart, selLen);
                        // 无缝恢复 X 与 Y 双向滚动位置，彻底杜绝向右查看时向左跳动的 bug
                        SendMessage(rtbLog.Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref scrollPos);
                    }
                    finally
                    {
                        SendMessage(rtbLog.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                        rtbLog.Invalidate();
                    }
                }
            });
        }

        private void RtbLog_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (rtbLog == null || rtbLog.TextLength == 0) return;
            int charIdx = rtbLog.GetCharIndexFromPosition(e.Location);
            int lineIdx = rtbLog.GetLineFromCharIndex(charIdx);
            string[] lines = rtbLog.Lines;
            if (lineIdx < 0 || lineIdx >= lines.Length) return;

            string lineText = lines[lineIdx];
            if (string.IsNullOrEmpty(lineText) || lineText.Trim().Length == 0) return;

            string protName = (_comm != null && _comm.ProtocolHandler != null) ? _comm.ProtocolHandler.ProtocolName : "CVTE";
            string report = FrameAnatomyInspector.DissectLogLine(lineText, protName);
            using (FrameInspectorDialog dlg = new FrameInspectorDialog(report))
            {
                dlg.ShowDialog(this);
            }
        }

        private void UpdateStatsLabels()
        {
            lblRxCount.Text = string.Format("RX: {0}", _comm.RxCount);
            lblTxCount.Text = string.Format("TX: {0}", _comm.TxCount);
            lblErrCount.Text = string.Format("错误: {0}", _comm.ErrorCount);
        }

        private void Comm_OnStatusChanged(object sender, string msg)
        {
            SafeBeginInvoke(delegate()
            {
                if (this.IsDisposed) return;
                if (IsMasterBmsLostActive())
                {
                    _statusHoldUntilUtc = DateTime.MinValue;
                    SyncBmsLostStatusBar();
                    return;
                }
                if (!string.IsNullOrEmpty(msg) && msg.IndexOf("BMS 失联", StringComparison.Ordinal) >= 0)
                {
                    SyncBmsLostStatusBar();
                    return;
                }
                lblStatusText.Text = msg ?? "";
                SyncBmsLostStatusBar();
            });
        }

        private void BtnExportLog_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "文本文件 (*.txt)|*.txt|日志文件 (*.log)|*.log";
                sfd.FileName = string.Format("BMS_Log_{0}_{1:yyyyMMdd_HHmmss}.txt", GetSafeProtocolFileToken(), DateTime.Now);
                if (!string.IsNullOrEmpty(_lastExportDir) && Directory.Exists(_lastExportDir))
                {
                    sfd.InitialDirectory = _lastExportDir;
                }
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        string chosenDir = Path.GetDirectoryName(sfd.FileName);
                        if (!string.IsNullOrEmpty(chosenDir)) _lastExportDir = chosenDir;
                        File.WriteAllText(sfd.FileName, rtbLog.Text, new UTF8Encoding(true));
                        SetStatusMessage("✓ 监控日志已导出: " + sfd.FileName, true);
                        FlashControlColor(btnExportLog, Color.FromArgb(209, 250, 229), 1200);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("保存日志失败:\n" + ex.Message, "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void ApplySplitterRatio(double ratio)
        {
            if (splitMain == null) return;
            if (splitMain.Width <= (splitMain.Panel1MinSize + splitMain.Panel2MinSize + 20)) return;
            double clampedRatio = Math.Max(0.10, Math.Min(0.90, ratio));
            int targetDist = (int)Math.Round(splitMain.Width * clampedRatio);
            targetDist = Math.Max(splitMain.Panel1MinSize, Math.Min(targetDist, splitMain.Width - splitMain.Panel2MinSize));
            _isProgrammaticSplitterMove = true;
            try
            {
                splitMain.SplitterDistance = targetDist;
            }
            finally
            {
                _isProgrammaticSplitterMove = false;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                ApplySplitterRatio(_splitterRatio);
                _splitterInitialized = true;
            }
            catch { }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (this.WindowState == FormWindowState.Minimized) return;
            try
            {
                ApplySplitterRatio(_splitterInitialized ? _splitterRatio : 0.52);
            }
            catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason != CloseReason.WindowsShutDown &&
                e.CloseReason != CloseReason.TaskManagerClosing &&
                _comm != null &&
                _comm.CurrentWorkMode == WorkMode.MasterPoller &&
                _hasUnexportedCaptures &&
                _comm.CaptureBuffer.Count > 0)
            {
                DialogResult dr = MessageBox.Show(
                    "当前主机模式下有未导出的抓包数据，确定直接退出吗？\n（建议先导出诊断报告以保留现场记录）",
                    "退出确认",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2);
                if (dr != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }

            if (_deviceChangeTimer != null)
            {
                try
                {
                    _deviceChangeTimer.Stop();
                    _deviceChangeTimer.Dispose();
                }
                catch { }
                _deviceChangeTimer = null;
            }

            if (_masterUiTimer != null)
            {
                try
                {
                    _masterUiTimer.Stop();
                    _masterUiTimer.Dispose();
                }
                catch { }
                _masterUiTimer = null;
            }

            if (_logFilterDebounceTimer != null)
            {
                try
                {
                    _logFilterDebounceTimer.Stop();
                    _logFilterDebounceTimer.Dispose();
                }
                catch { }
                _logFilterDebounceTimer = null;
            }

            if (_clearLogConfirmTimer != null)
            {
                try
                {
                    _clearLogConfirmTimer.Stop();
                    _clearLogConfirmTimer.Dispose();
                }
                catch { }
                _clearLogConfirmTimer = null;
            }

            if (_clearCaptureConfirmTimer != null)
            {
                try
                {
                    _clearCaptureConfirmTimer.Stop();
                    _clearCaptureConfirmTimer.Dispose();
                }
                catch { }
                _clearCaptureConfirmTimer = null;
            }

            if (_flashTimers != null)
            {
                foreach (Timer tmr in _flashTimers.Values)
                {
                    if (tmr != null)
                    {
                        try
                        {
                            tmr.Stop();
                            tmr.Dispose();
                        }
                        catch { }
                    }
                }
                _flashTimers.Clear();
            }

            SavePersistentConfig();

            if (_comm != null)
            {
                _comm.OnLogEvent -= Comm_OnLogEvent;
                _comm.OnStatusChanged -= Comm_OnStatusChanged;
                _comm.OnMasterTelemetryUpdated -= Comm_OnMasterTelemetryUpdated;
                _comm.OnScanPacksCompleted -= Comm_OnScanPacksCompleted;
                _comm.OnAutoAdapted -= Comm_OnAutoAdapted;
                _comm.OnPortDisconnected -= Comm_OnPortDisconnected;
                _comm.Close();
            }

            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                if (_masterUiTimer != null) { _masterUiTimer.Stop(); _masterUiTimer.Dispose(); _masterUiTimer = null; }
                if (_logFilterDebounceTimer != null) { _logFilterDebounceTimer.Stop(); _logFilterDebounceTimer.Dispose(); _logFilterDebounceTimer = null; }
                if (_clearLogConfirmTimer != null) { _clearLogConfirmTimer.Stop(); _clearLogConfirmTimer.Dispose(); _clearLogConfirmTimer = null; }
                if (_clearCaptureConfirmTimer != null) { _clearCaptureConfirmTimer.Stop(); _clearCaptureConfirmTimer.Dispose(); _clearCaptureConfirmTimer = null; }
                if (_toolTip != null) { _toolTip.Dispose(); _toolTip = null; }
                if (_logContextMenu != null) { _logContextMenu.Dispose(); _logContextMenu = null; }
                if (_captureContextMenu != null) { _captureContextMenu.Dispose(); _captureContextMenu = null; }
                if (_masterDashboard != null) { _masterDashboard.Dispose(); _masterDashboard = null; }
                if (_captureGridFont != null) { _captureGridFont.Dispose(); _captureGridFont = null; }
                if (_flagFontRegular != null) { _flagFontRegular.Dispose(); _flagFontRegular = null; }
                if (_flagFontBold != null) { _flagFontBold.Dispose(); _flagFontBold = null; }
                if (_uiFont85 != null) { _uiFont85.Dispose(); _uiFont85 = null; }
                if (_uiFont8 != null) { _uiFont8.Dispose(); _uiFont8 = null; }
                if (_logFont != null) { _logFont.Dispose(); _logFont = null; }
            }
        }
    }
}
