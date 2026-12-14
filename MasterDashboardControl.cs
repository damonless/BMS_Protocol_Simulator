using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace BMS_Protocol_Simulator
{
    public class MasterDashboardControl : UserControl
    {
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private const int WM_SETREDRAW = 0x000B;

        private sealed class BufferedDataGridView : DataGridView
        {
            public BufferedDataGridView()
            {
                DoubleBuffered = true; AllowUserToAddRows = false; AllowUserToDeleteRows = false;
                AllowUserToResizeRows = false; ReadOnly = true; RowHeadersVisible = false;
                MultiSelect = false; EnableHeadersVisualStyles = false;
                SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                BackgroundColor = SystemColors.Window; BorderStyle = BorderStyle.FixedSingle;
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
                ColumnHeadersHeight = 24; RowTemplate.Height = 22;
            }
        }

        private sealed class GridSyncState
        {
            public readonly Dictionary<string, DataGridViewRow> Map = new Dictionary<string, DataGridViewRow>(StringComparer.Ordinal);
            public readonly List<string> KeyOrder = new List<string>();
        }

        private static readonly Color ColorHiBack = Color.FromArgb(254, 226, 226), ColorHiFore = Color.FromArgb(185, 28, 28);
        private static readonly Color ColorLoBack = Color.FromArgb(219, 234, 254), ColorLoFore = Color.FromArgb(29, 78, 216);
        private ToolTip _toolTip; private ContextMenuStrip _gridMenu; private Font _fontRegular, _fontBold, _fontSmall, _fontMono; private TableLayoutPanel _tlpRoot;
        private Label _lblHealthTop, _lblHealthBadge, _lblHealthFrames, _lblHealthElec, _lblLatKpiTop, _lblLatKpiRtt, _lblLatKpiSub, _lblCellSummary, _lblDetailCount;
        private TextBox _txtIdentity, _txtDetailSearch; private ComboBox _cboDetailGroup; private CheckBox _chkHideUnsupported;
        private BufferedDataGridView _dgvCells, _dgvTemps, _dgvRaw, _dgvLatency;
        private readonly GridSyncState _cellSync = new GridSyncState(), _tempSync = new GridSyncState(), _rawSync = new GridSyncState(), _latSync = new GridSyncState();
        private MasterTelemetrySnapshot _lastSnapshot; private LatencyStatsSnapshot _lastLatency; private bool _suppressDetailEvents;

        public int CellRowCount { get { return _dgvCells != null ? _dgvCells.Rows.Count : 0; } }
        public int TempRowCount { get { return _dgvTemps != null ? _dgvTemps.Rows.Count : 0; } }
        public int RawRowCount { get { return _dgvRaw != null ? _dgvRaw.Rows.Count : 0; } }
        public int LatencyRowCount { get { return _dgvLatency != null ? _dgvLatency.Rows.Count : 0; } }
        public string CellSummaryText { get { return _lblCellSummary != null ? _lblCellSummary.Text : ""; } }
        public string DetailCountText { get { return _lblDetailCount != null ? _lblDetailCount.Text : ""; } }
        public string LatencySummaryText { get { return DashboardFieldCatalog.BuildCompatLatencySummary(_lastLatency); } }
        public string SummaryIdentityText { get { return DashboardFieldCatalog.BuildCompatSummaryIdentity(_lastSnapshot); } }

        public MasterDashboardControl()
        {
            this.DoubleBuffered = true;
            _fontRegular = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular);
            _fontBold = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            _fontSmall = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular);
            _fontMono = new Font("Consolas", 8.5F, FontStyle.Regular);
            this.Font = _fontRegular;
            this.BackColor = SystemColors.Control;
            BuildLayout();
            ClearDisplay();
        }

        private void BuildLayout()
        {
            _toolTip = new ToolTip { AutoPopDelay = 12000, InitialDelay = 350, ReshowDelay = 200 };
            _tlpRoot = NewColLayout(new Padding(2), new RowStyle(SizeType.Absolute, 82f), new RowStyle(SizeType.Absolute, 0f), new RowStyle(SizeType.Percent, 100f));

            TableLayoutPanel tlpCards = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
            tlpCards.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            GroupBox gbHealth = new GroupBox { Text = "链路与健康态势", Dock = DockStyle.Fill, Font = _fontRegular, Margin = new Padding(0, 0, 2, 0) };
            TableLayoutPanel tlpHealth = NewColLayout(new Padding(4, 1, 4, 1), new RowStyle(SizeType.Percent, 34f), new RowStyle(SizeType.Percent, 32f), new RowStyle(SizeType.Percent, 34f));
            TableLayoutPanel tlpH1 = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            tlpH1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f)); tlpH1.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _lblHealthTop = CreateInfoLabel(_fontBold, Color.FromArgb(15, 23, 42));
            _lblHealthBadge = new Label { AutoSize = true, Font = _fontSmall, Padding = new Padding(5, 1, 5, 1), Margin = new Padding(2, 1, 0, 1), TextAlign = ContentAlignment.MiddleCenter };
            tlpH1.Controls.Add(_lblHealthTop, 0, 0); tlpH1.Controls.Add(_lblHealthBadge, 1, 0);
            _lblHealthFrames = CreateInfoLabel(_fontSmall, Color.FromArgb(71, 85, 105));
            _lblHealthElec = CreateInfoLabel(_fontBold, Color.FromArgb(22, 101, 52));
            tlpHealth.Controls.Add(tlpH1, 0, 0); tlpHealth.Controls.Add(_lblHealthFrames, 0, 1); tlpHealth.Controls.Add(_lblHealthElec, 0, 2);
            gbHealth.Controls.Add(tlpHealth);

            GroupBox gbLat = new GroupBox { Text = "通信时延 KPI", Dock = DockStyle.Fill, Font = _fontRegular, Margin = new Padding(2, 0, 0, 0) };
            TableLayoutPanel tlpLat = NewColLayout(new Padding(4, 1, 4, 1), new RowStyle(SizeType.Percent, 34f), new RowStyle(SizeType.Percent, 33f), new RowStyle(SizeType.Percent, 33f));
            _lblLatKpiTop = CreateInfoLabel(_fontBold, Color.FromArgb(30, 41, 59));
            _lblLatKpiRtt = CreateInfoLabel(_fontMono, Color.FromArgb(15, 23, 42));
            _lblLatKpiSub = CreateInfoLabel(_fontMono, Color.FromArgb(51, 65, 85));
            tlpLat.Controls.Add(_lblLatKpiTop, 0, 0); tlpLat.Controls.Add(_lblLatKpiRtt, 0, 1); tlpLat.Controls.Add(_lblLatKpiSub, 0, 2);
            gbLat.Controls.Add(tlpLat);
            tlpCards.Controls.Add(gbHealth, 0, 0); tlpCards.Controls.Add(gbLat, 1, 0);
            _tlpRoot.Controls.Add(tlpCards, 0, 0);

            _txtIdentity = new TextBox
            {
                ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(51, 65, 85), Font = _fontSmall, Dock = DockStyle.Fill, TabStop = false, Margin = new Padding(1, 1, 1, 2)
            };
            _tlpRoot.Controls.Add(_txtIdentity, 0, 1);

            _gridMenu = new ContextMenuStrip();
            ToolStripMenuItem miCopyRow = new ToolStripMenuItem("复制选中行");
            miCopyRow.Click += delegate(object s, EventArgs e) { CopyGridText(_gridMenu.SourceControl as DataGridView, false); };
            ToolStripMenuItem miCopyAll = new ToolStripMenuItem("复制全部表格");
            miCopyAll.Click += delegate(object s, EventArgs e) { CopyGridText(_gridMenu.SourceControl as DataGridView, true); };
            _gridMenu.Items.AddRange(new ToolStripItem[] { miCopyRow, miCopyAll });

            TabControl tabs = new TabControl { Dock = DockStyle.Fill, Font = _fontRegular, Margin = new Padding(0) };
            TabPage tabCells = new TabPage("逐节电芯电压");
            TableLayoutPanel tlpCells = NewColLayout(new Padding(0), new RowStyle(SizeType.Absolute, 22f), new RowStyle(SizeType.Percent, 100f));
            _lblCellSummary = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = _fontBold, ForeColor = Color.FromArgb(30, 41, 59), Padding = new Padding(4, 0, 0, 0), AutoEllipsis = true };
            _dgvCells = CreateGrid(new string[] { "节号", "电压(mV)", "偏离均值(mV)", "极值标注" }, new float[] { 20f, 26f, 28f, 26f });
            tlpCells.Controls.Add(_lblCellSummary, 0, 0); tlpCells.Controls.Add(_dgvCells, 0, 1);
            tabCells.Controls.Add(tlpCells);

            TabPage tabTemps = new TabPage("多路温度探头");
            _dgvTemps = CreateGrid(new string[] { "探头", "温度(℃)", "状态" }, new float[] { 46f, 27f, 27f });
            tabTemps.Controls.Add(_dgvTemps);

            TabPage tabRaw = new TabPage("协议明细与寄存器");
            tabRaw.Controls.Add(BuildDetailTabContent());

            TabPage tabLat = new TabPage("通信时延详情");
            _dgvLatency = CreateGrid(new string[] { "时延维度", "最新(ms)", "平均(ms)", "P95 / 范围" }, new float[] { 36f, 16f, 16f, 32f });
            tabLat.Controls.Add(_dgvLatency);

            tabs.TabPages.AddRange(new TabPage[] { tabCells, tabTemps, tabRaw, tabLat });
            _tlpRoot.Controls.Add(tabs, 0, 2);
            this.Controls.Add(_tlpRoot);
        }

        private Control BuildDetailTabContent()
        {
            TableLayoutPanel tlp = NewColLayout(new Padding(0), new RowStyle(SizeType.Absolute, 52f), new RowStyle(SizeType.Percent, 100f));
            TableLayoutPanel bar = NewColLayout(new Padding(3, 2, 3, 2), new RowStyle(SizeType.Absolute, 24f), new RowStyle(SizeType.Absolute, 24f));

            TableLayoutPanel row1 = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            row1.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 122f)); row1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _cboDetailGroup = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = _fontSmall, Dock = DockStyle.Fill, Margin = new Padding(0, 1, 4, 1) };
            _cboDetailGroup.Items.AddRange(DashboardFieldCatalog.DetailGroups);
            _cboDetailGroup.SelectedIndex = 0;
            _cboDetailGroup.SelectedIndexChanged += delegate(object s, EventArgs e) { if (!_suppressDetailEvents) RefreshDetailGrid(); };
            _txtDetailSearch = new TextBox { Font = _fontSmall, Dock = DockStyle.Fill, Margin = new Padding(0, 1, 0, 1) };
            _toolTip.SetToolTip(_txtDetailSearch, "按项目名称、解析值或原始寄存器键名实时过滤");
            _txtDetailSearch.TextChanged += delegate(object s, EventArgs e) { if (!_suppressDetailEvents) RefreshDetailGrid(); };
            row1.Controls.Add(_cboDetailGroup, 0, 0); row1.Controls.Add(_txtDetailSearch, 1, 0);

            TableLayoutPanel row2 = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            row2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); row2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _chkHideUnsupported = new CheckBox { Text = "隐藏未支持(0xFFFF)", Checked = true, AutoSize = true, Font = _fontSmall, Margin = new Padding(0, 3, 8, 0) };
            _chkHideUnsupported.CheckedChanged += delegate(object s, EventArgs e) { if (!_suppressDetailEvents) RefreshDetailGrid(); };
            _lblDetailCount = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = _fontSmall, ForeColor = Color.FromArgb(71, 85, 105), AutoEllipsis = true };
            row2.Controls.Add(_chkHideUnsupported, 0, 0); row2.Controls.Add(_lblDetailCount, 1, 0);

            bar.Controls.Add(row1, 0, 0); bar.Controls.Add(row2, 0, 1);
            _dgvRaw = CreateGrid(new string[] { "分组", "项目", "解析值", "原始键/值" }, new float[] { 18f, 26f, 34f, 22f });
            tlp.Controls.Add(bar, 0, 0); tlp.Controls.Add(_dgvRaw, 0, 1);
            return tlp;
        }

        private static TableLayoutPanel NewColLayout(Padding pad, params RowStyle[] rows)
        {
            TableLayoutPanel tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows.Length, Padding = pad, Margin = new Padding(0) };
            for (int i = 0; i < rows.Length; i++) tlp.RowStyles.Add(rows[i]);
            return tlp;
        }

        private Label CreateInfoLabel(Font font, Color foreColor)
        {
            return new Label { Dock = DockStyle.Fill, Font = font, ForeColor = foreColor, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Margin = new Padding(0) };
        }

        private BufferedDataGridView CreateGrid(string[] headers, float[] weights)
        {
            BufferedDataGridView grid = new BufferedDataGridView { Dock = DockStyle.Fill, Font = _fontSmall, ContextMenuStrip = _gridMenu };
            grid.ColumnHeadersDefaultCellStyle.Font = _fontSmall;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
            grid.CellMouseDown += delegate(object s, DataGridViewCellMouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0) { grid.ClearSelection(); grid.Rows[e.RowIndex].Selected = true; }
            };
            for (int i = 0; i < headers.Length; i++)
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = headers[i], SortMode = DataGridViewColumnSortMode.NotSortable, FillWeight = weights[i] });
            return grid;
        }

        public static string FormatNullableDouble(double? value, string format, string suffix) { return DashboardFieldCatalog.FormatNullableDouble(value, format, suffix); }
        public static string FormatLatencyLine(LatencyStatsSnapshot latency) { return DashboardFieldCatalog.FormatLatencyLine(latency); }

        public void SetDetailFilter(string group, string keyword, bool hideUnsupported)
        {
            _suppressDetailEvents = true;
            try
            {
                if (_cboDetailGroup != null)
                {
                    int idx = string.IsNullOrEmpty(group) ? 0 : _cboDetailGroup.Items.IndexOf(group);
                    _cboDetailGroup.SelectedIndex = idx >= 0 ? idx : 0;
                }
                if (_txtDetailSearch != null) _txtDetailSearch.Text = keyword ?? "";
                if (_chkHideUnsupported != null) _chkHideUnsupported.Checked = hideUnsupported;
            }
            finally { _suppressDetailEvents = false; }
            RefreshDetailGrid();
        }

        public void UpdateData(MasterTelemetrySnapshot snapshot, LatencyStatsSnapshot latency)
        {
            _lastSnapshot = snapshot;
            _lastLatency = latency;
            UpdateLatencyCardsAndGrid(latency);
            if (snapshot == null || !snapshot.HasAnyTelemetry) { UpdateEmptyTelemetry(snapshot); return; }

            string proto = ShortProtocolName(snapshot.ProtocolName);
            string idStr = snapshot.TargetId.HasValue ? snapshot.TargetId.Value.ToString(CultureInfo.InvariantCulture) : "--";
            string cellStr = snapshot.CellCount.HasValue ? (" · " + snapshot.CellCount.Value.ToString(CultureInfo.InvariantCulture) + "S") : "";
            SetTextIfChanged(_lblHealthTop, proto + " · ID " + idStr + cellStr);

            List<string> prots, warns;
            DashboardFieldCatalog.GetActiveIssueNames(snapshot, out prots, out warns);
            Color badgeBack, badgeFore, elecFore;
            string badgeText;
            if (prots.Count > 0) { badgeText = "保护 " + prots.Count; badgeBack = ColorHiBack; badgeFore = ColorHiFore; elecFore = ColorHiFore; }
            else if (warns.Count > 0) { badgeText = "告警 " + warns.Count; badgeBack = Color.FromArgb(254, 243, 199); badgeFore = Color.FromArgb(180, 83, 9); elecFore = Color.FromArgb(180, 83, 9); }
            else { badgeText = "正常"; badgeBack = Color.FromArgb(220, 252, 231); badgeFore = Color.FromArgb(22, 101, 52); elecFore = Color.FromArgb(22, 101, 52); }

            SetTextIfChanged(_lblHealthBadge, badgeText);
            if (_lblHealthBadge.BackColor != badgeBack) _lblHealthBadge.BackColor = badgeBack;
            if (_lblHealthBadge.ForeColor != badgeFore) _lblHealthBadge.ForeColor = badgeFore;
            if (_lblHealthElec.ForeColor != elecFore) _lblHealthElec.ForeColor = elecFore;

            string tip = (prots.Count > 0 ? ("保护: " + string.Join("、", prots.ToArray())) : "") +
                         (prots.Count > 0 && warns.Count > 0 ? "\n" : "") +
                         (warns.Count > 0 ? ("告警: " + string.Join("、", warns.ToArray())) : "");
            _toolTip.SetToolTip(_lblHealthBadge, string.IsNullOrEmpty(tip) ? "当前无保护或告警触发" : tip);

            SetTextIfChanged(_lblHealthFrames, string.Format(CultureInfo.InvariantCulture,
                "帧:{0}/异常:{1}  充:{2} 放:{3}",
                snapshot.SuccessfulFrames, snapshot.ExceptionFrames, BoolText(snapshot.StatusChargeEnable), BoolText(snapshot.StatusDischargeEnable)));
            SetTextIfChanged(_lblHealthElec, string.Format(CultureInfo.InvariantCulture,
                "{0} · {1} · SOC {2} · {3}",
                FormatNullableDouble(snapshot.Voltage, "F2", "V"), FormatNullableDouble(snapshot.Current, "F2", "A"),
                FormatNullableDouble(snapshot.SOC, "F1", "%"), FormatNullableDouble(snapshot.Temperature, "F1", "℃")));

            UpdateIdentityBar(snapshot);
            UpdateCellsGrid(snapshot.CellVoltagesMv);
            UpdateTempsGrid(snapshot);
            RefreshDetailGrid();
        }

        public void ClearDisplay()
        {
            _lastSnapshot = null;
            _lastLatency = new LatencyStatsSnapshot();
            UpdateLatencyCardsAndGrid(_lastLatency);
            UpdateEmptyTelemetry(null);
        }

        private void UpdateIdentityBar(MasterTelemetrySnapshot s)
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(s.SerialNumber)) parts.Add("SN:" + s.SerialNumber);
            if (!string.IsNullOrEmpty(s.FirmwareVersion)) parts.Add("FW:" + s.FirmwareVersion);
            if (!string.IsNullOrEmpty(s.HardwareVersion)) parts.Add("HW:" + s.HardwareVersion);
            if (!string.IsNullOrEmpty(s.ManufacturerName)) parts.Add("厂商:" + s.ManufacturerName);
            if (!string.IsNullOrEmpty(s.BatteryModel)) parts.Add("型号:" + s.BatteryModel);
            if (parts.Count > 0) SetIdentityRow(24f, string.Join("  |  ", parts.ToArray()), Color.FromArgb(51, 65, 85));
            else SetIdentityRow(24f, "身份信息未采集（可切换顶部「全量」轮询档位获取 SN / FW / HW）", Color.FromArgb(148, 163, 184));
        }

        private void SetIdentityRow(float height, string text, Color foreColor)
        {
            if (_tlpRoot != null && Math.Abs(_tlpRoot.RowStyles[1].Height - height) > 0.1f) _tlpRoot.RowStyles[1].Height = height;
            if (_txtIdentity != null)
            {
                SetTextIfChanged(_txtIdentity, text);
                if (_txtIdentity.ForeColor != foreColor) _txtIdentity.ForeColor = foreColor;
            }
        }

        private void UpdateLatencyCardsAndGrid(LatencyStatsSnapshot lat)
        {
            List<string> keys = new List<string> { "RTT", "FIRST", "TURN", "FRAME" };
            List<string[]> rows = new List<string[]>();
            if (lat.SampleCount <= 0)
            {
                SetTextIfChanged(_lblLatKpiTop, "样本: 0 (窗: 0/512)");
                SetTextIfChanged(_lblLatKpiRtt, "RTT: -- ms  |  P95: -- ms");
                SetTextIfChanged(_lblLatKpiSub, "周转: -- ms (P95 --)  |  帧宽: --");
                _toolTip.SetToolTip(_lblLatKpiTop, "512 滑动窗通信时延统计");
                rows.Add(new string[] { "总往返 (RTT_total)", "--", "--", "--" });
                rows.Add(new string[] { "首字节 (T_first_raw)", "--", "--", "--" });
                rows.Add(new string[] { "从机周转 (T_turnaround_est)", "--", "--", "--" });
                rows.Add(new string[] { "帧宽 (T_frame)", "--", "--", "--" });
            }
            else
            {
                SetTextIfChanged(_lblLatKpiTop, string.Format(CultureInfo.InvariantCulture, "样本: {0} (窗: {1}/512)", lat.SampleCount, lat.WindowCount));
                SetTextIfChanged(_lblLatKpiRtt, string.Format(CultureInfo.InvariantCulture, "RTT: {0} ms  |  P95: {1} ms", DashboardFieldCatalog.FmtMs(lat.LastRttMs, "F1"), DashboardFieldCatalog.FmtMs(lat.P95RttMs, "F1")));
                SetTextIfChanged(_lblLatKpiSub, string.Format(CultureInfo.InvariantCulture, "周转: {0} ms (P95 {1})  |  帧宽: {2}", DashboardFieldCatalog.FmtMs(lat.LastTurnaroundEstMs, "F1"), DashboardFieldCatalog.FmtMs(lat.P95TurnaroundEstMs, "F1"), DashboardFieldCatalog.FmtMs(lat.LastFrameMs, "F1")));
                _toolTip.SetToolTip(_lblLatKpiTop, string.Format(CultureInfo.InvariantCulture, "RTT_total 最小/平均/最大/P95: {0}/{1}/{2}/{3} ms\n首字节: {4} ms | 周转P95: {5} ms | 帧宽: {6} ms",
                    DashboardFieldCatalog.FmtMs(lat.MinRttMs, "F2"), DashboardFieldCatalog.FmtMs(lat.AvgRttMs, "F2"), DashboardFieldCatalog.FmtMs(lat.MaxRttMs, "F2"), DashboardFieldCatalog.FmtMs(lat.P95RttMs, "F2"),
                    DashboardFieldCatalog.FmtMs(lat.LastFirstRawMs, "F2"), DashboardFieldCatalog.FmtMs(lat.P95TurnaroundEstMs, "F2"), DashboardFieldCatalog.FmtMs(lat.LastFrameMs, "F2")));
                rows.Add(new string[] { "总往返 (RTT_total)", DashboardFieldCatalog.FmtMs(lat.LastRttMs, "F2"), DashboardFieldCatalog.FmtMs(lat.AvgRttMs, "F2"),
                    string.Format(CultureInfo.InvariantCulture, "{0} ({1}~{2})", DashboardFieldCatalog.FmtMs(lat.P95RttMs, "F2"), DashboardFieldCatalog.FmtMs(lat.MinRttMs, "F2"), DashboardFieldCatalog.FmtMs(lat.MaxRttMs, "F2")) });
                rows.Add(new string[] { "首字节 (T_first_raw)", DashboardFieldCatalog.FmtMs(lat.LastFirstRawMs, "F2"), "--", "--" });
                rows.Add(new string[] { "从机周转 (T_turnaround_est)", DashboardFieldCatalog.FmtMs(lat.LastTurnaroundEstMs, "F2"), DashboardFieldCatalog.FmtMs(lat.AvgTurnaroundEstMs, "F2"), DashboardFieldCatalog.FmtMs(lat.P95TurnaroundEstMs, "F2") });
                rows.Add(new string[] { "帧宽 (T_frame)", DashboardFieldCatalog.FmtMs(lat.LastFrameMs, "F2"), "--", "--" });
            }
            SyncGridRows(_dgvLatency, _latSync, keys, rows);
        }

        private void UpdateEmptyTelemetry(MasterTelemetrySnapshot snap)
        {
            string proto = (snap != null && !string.IsNullOrEmpty(snap.ProtocolName)) ? ShortProtocolName(snap.ProtocolName) : "--";
            string idStr = (snap != null && snap.TargetId.HasValue) ? snap.TargetId.Value.ToString(CultureInfo.InvariantCulture) : "--";
            SetTextIfChanged(_lblHealthTop, proto + " · ID " + idStr);
            SetTextIfChanged(_lblHealthBadge, "待机");
            Color idleBg = Color.FromArgb(226, 232, 240), idleFg = Color.FromArgb(100, 116, 139);
            if (_lblHealthBadge.BackColor != idleBg) _lblHealthBadge.BackColor = idleBg;
            if (_lblHealthBadge.ForeColor != idleFg) _lblHealthBadge.ForeColor = idleFg;
            if (_lblHealthElec.ForeColor != idleFg) _lblHealthElec.ForeColor = idleFg;
            SetTextIfChanged(_lblHealthFrames, string.Format(CultureInfo.InvariantCulture, "帧:{0}/异常:{1}  充:-- 放:--", snap != null ? snap.SuccessfulFrames : 0, snap != null ? snap.ExceptionFrames : 0));
            SetTextIfChanged(_lblHealthElec, "-- V · -- A · SOC --% · -- ℃");
            _toolTip.SetToolTip(_lblHealthBadge, "尚未收到有效遥测");
            SetIdentityRow(0f, "", idleFg);
            UpdateCellsGrid(null);
            UpdateTempsGrid(null);
            RefreshDetailGrid();
        }

        private void UpdateCellsGrid(ushort[] cells)
        {
            List<string> keys = new List<string>();
            List<string[]> rows = new List<string[]>();
            if (cells == null || cells.Length == 0)
            {
                SetTextIfChanged(_lblCellSummary, "Max: -- mV  |  Min: -- mV  |  ΔV: -- mV");
                SyncGridRows(_dgvCells, _cellSync, keys, rows);
                return;
            }
            ushort minMv = ushort.MaxValue, maxMv = ushort.MinValue;
            long sum = 0; int validCnt = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                ushort mv = cells[i];
                if (mv == 0 || mv == 0xFFFF) continue;
                validCnt++; sum += mv;
                if (mv < minMv) minMv = mv;
                if (mv > maxMv) maxMv = mv;
            }
            double avgMv = validCnt > 0 ? (double)sum / validCnt : 0.0;
            SetTextIfChanged(_lblCellSummary, validCnt > 0
                ? string.Format(CultureInfo.InvariantCulture, "Max: {0} mV  |  Min: {1} mV  |  ΔV: {2} mV  |  均值: {3:F0} mV  ({4} 串)", maxMv, minMv, maxMv - minMv, avgMv, cells.Length)
                : string.Format(CultureInfo.InvariantCulture, "Max: -- mV  |  Min: -- mV  |  ΔV: -- mV  ({0} 串)", cells.Length));

            for (int i = 0; i < cells.Length; i++)
            {
                ushort mv = cells[i];
                keys.Add(string.Format(CultureInfo.InvariantCulture, "C{0:D3}", i + 1));
                if (mv == 0 || mv == 0xFFFF)
                {
                    rows.Add(new string[] { "#" + (i + 1).ToString(CultureInfo.InvariantCulture), "--", "--", "未支持" });
                }
                else
                {
                    int delta = (int)Math.Round(mv - avgMv);
                    string deltaStr = delta == 0 ? "0" : (delta > 0 ? "+" + delta.ToString(CultureInfo.InvariantCulture) : delta.ToString(CultureInfo.InvariantCulture));
                    string tag = (mv == maxMv && mv == minMv) ? "Max / Min" : (mv == maxMv ? "Max" : (mv == minMv ? "Min" : ""));
                    rows.Add(new string[] { "#" + (i + 1).ToString(CultureInfo.InvariantCulture), mv.ToString(CultureInfo.InvariantCulture), deltaStr, tag });
                }
            }
            SyncGridRows(_dgvCells, _cellSync, keys, rows);
            ApplyGridHighlights(keys, _cellSync.Map, rows, 3, "Max", "Min");
        }

        private void UpdateTempsGrid(MasterTelemetrySnapshot snap)
        {
            List<DashboardTempEntry> entries = DashboardFieldCatalog.BuildTemperatureEntries(snap);
            List<string> keys = new List<string>(entries.Count);
            List<string[]> rows = new List<string[]>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                keys.Add(entries[i].RowKey);
                rows.Add(new string[] { entries[i].ProbeName, entries[i].DisplayValue, entries[i].StateText });
            }
            SyncGridRows(_dgvTemps, _tempSync, keys, rows);
            ApplyGridHighlights(keys, _tempSync.Map, rows, 2, "偏高", "偏低");
        }

        private void RefreshDetailGrid()
        {
            List<DashboardDetailRow> all = DashboardFieldCatalog.BuildDetailRows(_lastSnapshot);
            string grp = (_cboDetailGroup != null && _cboDetailGroup.SelectedItem != null) ? _cboDetailGroup.SelectedItem.ToString() : "全部分组";
            string kw = (_txtDetailSearch != null) ? _txtDetailSearch.Text.Trim() : "";
            bool hideUnsup = (_chkHideUnsupported == null || _chkHideUnsupported.Checked);

            List<string> keys = new List<string>();
            List<string[]> rows = new List<string[]>();
            int hiddenCnt = 0;
            for (int i = 0; i < all.Count; i++)
            {
                DashboardDetailRow r = all[i];
                if (hideUnsup && r.IsUnsupported) { hiddenCnt++; continue; }
                if (!string.Equals(grp, "全部分组", StringComparison.Ordinal) && !string.Equals(r.Group, grp, StringComparison.Ordinal)) continue;
                if (kw.Length > 0 && !ContainsCI(r.DisplayName, kw) && !ContainsCI(r.DisplayValue, kw) && !ContainsCI(r.RawRef, kw) && !ContainsCI(r.Group, kw)) continue;
                keys.Add(r.RowKey);
                rows.Add(new string[] { r.Group, r.DisplayName, r.DisplayValue, r.RawRef });
            }
            SyncGridRows(_dgvRaw, _rawSync, keys, rows);
            SetTextIfChanged(_lblDetailCount, string.Format(CultureInfo.InvariantCulture, "显示 {0}/{1} 项 (已隐藏 {2} 项)", keys.Count, all.Count, hiddenCnt));
        }

        private static bool ContainsCI(string s, string kw) { return !string.IsNullOrEmpty(s) && s.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0; }

        private static void ApplyGridHighlights(List<string> keys, Dictionary<string, DataGridViewRow> map, List<string[]> rows, int colIdx, string hiTag, string loTag)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                DataGridViewRow row;
                if (!map.TryGetValue(keys[i], out row) || row == null) continue;
                string tag = rows[i][colIdx];
                Color back = SystemColors.Window, fore = SystemColors.ControlText;
                if (tag == hiTag) { back = ColorHiBack; fore = ColorHiFore; }
                else if (tag == loTag) { back = ColorLoBack; fore = ColorLoFore; }
                DataGridViewCellStyle st = row.DefaultCellStyle;
                if (st.BackColor != back) st.BackColor = back;
                if (st.ForeColor != fore) st.ForeColor = fore;
            }
        }

        private static void SyncGridRows(DataGridView grid, GridSyncState state, List<string> keys, List<string[]> rowsData)
        {
            if (grid == null || grid.IsDisposed) return;
            bool sameOrder = (keys.Count == state.KeyOrder.Count);
            if (sameOrder)
            {
                for (int i = 0; i < keys.Count; i++)
                {
                    if (!string.Equals(keys[i], state.KeyOrder[i], StringComparison.Ordinal)) { sameOrder = false; break; }
                }
            }

            if (sameOrder) { for (int i = 0; i < keys.Count; i++) UpdateRowCellsInPlace(state.Map[keys[i]], rowsData[i]); return; }
            string selectedKey = grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as string : null;
            int firstVisible = grid.FirstDisplayedScrollingRowIndex;
            bool lockDraw = grid.IsHandleCreated;
            if (lockDraw) SendMessage(grid.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                HashSet<string> active = new HashSet<string>(keys, StringComparer.Ordinal);
                List<string> stale = new List<string>();
                foreach (string k in state.Map.Keys) if (!active.Contains(k)) stale.Add(k);
                for (int i = 0; i < stale.Count; i++) { DataGridViewRow oldRow = state.Map[stale[i]]; state.Map.Remove(stale[i]); if (oldRow != null && oldRow.DataGridView == grid) grid.Rows.Remove(oldRow); }
                for (int i = 0; i < keys.Count; i++)
                {
                    string k = keys[i]; string[] vals = rowsData[i]; DataGridViewRow row;
                    if (!state.Map.TryGetValue(k, out row) || row == null || row.DataGridView != grid)
                    { grid.Rows.Insert(i, vals); row = grid.Rows[i]; row.Tag = k; state.Map[k] = row; }
                    else { if (row.Index != i) { grid.Rows.Remove(row); grid.Rows.Insert(i, row); } UpdateRowCellsInPlace(row, vals); }
                }
                state.KeyOrder.Clear(); state.KeyOrder.AddRange(keys);
                if (!string.IsNullOrEmpty(selectedKey) && state.Map.ContainsKey(selectedKey)) { DataGridViewRow sel = state.Map[selectedKey]; if (sel != null && sel.DataGridView == grid) { grid.ClearSelection(); sel.Selected = true; } }
                if (firstVisible >= 0 && firstVisible < grid.Rows.Count) { try { grid.FirstDisplayedScrollingRowIndex = firstVisible; } catch { } }
            }
            finally { if (lockDraw) { SendMessage(grid.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero); grid.Invalidate(); } }
        }

        private static void UpdateRowCellsInPlace(DataGridViewRow row, string[] vals)
        {
            if (row == null || vals == null) return;
            int colCount = Math.Min(vals.Length, row.Cells.Count);
            for (int c = 0; c < colCount; c++)
            {
                string prev = row.Cells[c].Value != null ? row.Cells[c].Value.ToString() : "";
                if (!string.Equals(prev, vals[c], StringComparison.Ordinal)) row.Cells[c].Value = vals[c];
            }
        }

        private static string ShortProtocolName(string protoName)
        {
            if (string.IsNullOrEmpty(protoName)) return "--";
            int sp = protoName.IndexOf(' ');
            return sp > 0 ? protoName.Substring(0, sp) : protoName;
        }

        private static void CopyGridText(DataGridView grid, bool allRows)
        {
            if (grid == null || grid.Rows.Count == 0) return;
            StringBuilder sb = new StringBuilder();
            if (allRows)
            {
                for (int c = 0; c < grid.Columns.Count; c++) { if (c > 0) sb.Append('\t'); sb.Append(grid.Columns[c].HeaderText); }
                sb.AppendLine();
                for (int r = 0; r < grid.Rows.Count; r++) AppendRowTabs(sb, grid.Rows[r]);
            }
            else if (grid.SelectedRows.Count > 0)
            {
                for (int i = grid.SelectedRows.Count - 1; i >= 0; i--) AppendRowTabs(sb, grid.SelectedRows[i]);
            }
            else if (grid.CurrentRow != null) AppendRowTabs(sb, grid.CurrentRow);
            if (sb.Length > 0) { try { Clipboard.SetText(sb.ToString()); } catch { } }
        }

        private static void AppendRowTabs(StringBuilder sb, DataGridViewRow row)
        {
            for (int c = 0; c < row.Cells.Count; c++) { if (c > 0) sb.Append('\t'); sb.Append(row.Cells[c].Value != null ? row.Cells[c].Value.ToString() : ""); }
            sb.AppendLine();
        }

        private static string BoolText(bool? v) { return v.HasValue ? (v.Value ? "开" : "关") : "--"; }
        private static void SetTextIfChanged(Control ctrl, string text) { if (ctrl != null && !string.Equals(ctrl.Text, text, StringComparison.Ordinal)) ctrl.Text = text; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_toolTip != null) { _toolTip.Dispose(); _toolTip = null; }
                if (_gridMenu != null) { _gridMenu.Dispose(); _gridMenu = null; }
                if (_fontRegular != null) { _fontRegular.Dispose(); _fontRegular = null; }
                if (_fontBold != null) { _fontBold.Dispose(); _fontBold = null; }
                if (_fontSmall != null) { _fontSmall.Dispose(); _fontSmall = null; }
                if (_fontMono != null) { _fontMono.Dispose(); _fontMono = null; }
            }
            base.Dispose(disposing);
        }
    }
}
