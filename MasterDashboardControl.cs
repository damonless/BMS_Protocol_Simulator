using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace BMS_Protocol_Simulator
{
    public class MasterDashboardControl : UserControl
    {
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

        private ToolTip _toolTip;
        private ContextMenuStrip _gridMenu;
        private Font _fontRegular;
        private Font _fontBold;
        private Font _fontSmall;
        private Font _fontMono;

        private Label _lblLatSamples;
        private Label _lblLatRtt;
        private Label _lblLatSub;

        private Label _lblIdLine;
        private TextBox _lblVerLine;
        private TextBox _lblVendorLine;
        private Label _lblCoreLine;
        private Label _lblStatusLine;
        private Label _lblCellSummary;

        private BufferedDataGridView _dgvCells;
        private BufferedDataGridView _dgvTemps;
        private BufferedDataGridView _dgvRaw;

        private readonly Dictionary<string, DataGridViewRow> _cellRows = new Dictionary<string, DataGridViewRow>();
        private readonly Dictionary<string, DataGridViewRow> _tempRows = new Dictionary<string, DataGridViewRow>();
        private readonly Dictionary<string, DataGridViewRow> _rawRows = new Dictionary<string, DataGridViewRow>();

        public int CellRowCount { get { return _dgvCells != null ? _dgvCells.Rows.Count : 0; } }
        public int TempRowCount { get { return _dgvTemps != null ? _dgvTemps.Rows.Count : 0; } }
        public int RawRowCount { get { return _dgvRaw != null ? _dgvRaw.Rows.Count : 0; } }
        public string CellSummaryText { get { return _lblCellSummary != null ? _lblCellSummary.Text : ""; } }

        public string LatencySummaryText
        {
            get
            {
                return string.Format("{0} | {1} | {2}",
                    _lblLatSamples != null ? _lblLatSamples.Text : "",
                    _lblLatRtt != null ? _lblLatRtt.Text : "",
                    _lblLatSub != null ? _lblLatSub.Text : "");
            }
        }

        public string SummaryIdentityText
        {
            get
            {
                return string.Format("{0} | {1} | {2} | {3} | {4}",
                    _lblIdLine != null ? _lblIdLine.Text : "",
                    _lblVerLine != null ? _lblVerLine.Text : "",
                    _lblVendorLine != null ? _lblVendorLine.Text : "",
                    _lblCoreLine != null ? _lblCoreLine.Text : "",
                    _lblStatusLine != null ? _lblStatusLine.Text : "");
            }
        }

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
            TableLayoutPanel root = NewColLayout(new Padding(2),
                new RowStyle(SizeType.Absolute, 86f), new RowStyle(SizeType.Absolute, 132f), new RowStyle(SizeType.Percent, 100f));

            GroupBox gbLat = new GroupBox { Text = "4 维通信时延统计 (512 窗)", Dock = DockStyle.Fill, Font = _fontRegular };
            TableLayoutPanel tlpLat = NewColLayout(new Padding(4, 2, 4, 2),
                new RowStyle(SizeType.Percent, 33.3f), new RowStyle(SizeType.Percent, 33.3f), new RowStyle(SizeType.Percent, 33.4f));
            _lblLatSamples = CreateInfoLabel(_fontBold, Color.FromArgb(30, 41, 59));
            _lblLatRtt = CreateInfoLabel(_fontMono, Color.FromArgb(15, 23, 42));
            _lblLatSub = CreateInfoLabel(_fontMono, Color.FromArgb(51, 65, 85));
            _toolTip = new ToolTip { AutoPopDelay = 12000, InitialDelay = 400, ReshowDelay = 200 };
            _toolTip.SetToolTip(_lblLatSamples, "512 窗：最近 512 次事务滑动窗口\n首字节 T_first_raw：主机发包完成至收到从机首字节耗时\n帧宽 T_frame：从机首字节至末字节传输耗时");
            _toolTip.SetToolTip(_lblLatRtt, "总往返 RTT_total：主机发包起至完整收包止总耗时\nP95：512 窗内 95% 分位时延（最新/最小/平均/最大/P95）");
            _toolTip.SetToolTip(_lblLatSub, "从机周转 T_turnaround_est：首字节耗时扣除 TX 线上传输后的估算响应周转\nP95：512 窗内 95% 分位时延");
            tlpLat.Controls.Add(_lblLatSamples, 0, 0);
            tlpLat.Controls.Add(_lblLatRtt, 0, 1);
            tlpLat.Controls.Add(_lblLatSub, 0, 2);
            gbLat.Controls.Add(tlpLat);
            root.Controls.Add(gbLat, 0, 0);

            GroupBox gbTel = new GroupBox { Text = "电池身份与核心遥测", Dock = DockStyle.Fill, Font = _fontRegular };
            TableLayoutPanel tlpTel = NewColLayout(new Padding(4, 2, 4, 2),
                new RowStyle(SizeType.Percent, 20f), new RowStyle(SizeType.Percent, 20f),
                new RowStyle(SizeType.Percent, 20f), new RowStyle(SizeType.Percent, 20f), new RowStyle(SizeType.Percent, 20f));
            _lblIdLine = CreateInfoLabel(_fontBold, Color.FromArgb(15, 23, 42));
            _lblVerLine = CreateCopyBox(gbTel.BackColor);
            _lblVendorLine = CreateCopyBox(gbTel.BackColor);
            _lblCoreLine = CreateInfoLabel(_fontBold, Color.FromArgb(22, 101, 52));
            _lblStatusLine = CreateInfoLabel(_fontBold, Color.FromArgb(100, 116, 139));
            tlpTel.Controls.Add(_lblIdLine, 0, 0); tlpTel.Controls.Add(_lblVerLine, 0, 1);
            tlpTel.Controls.Add(_lblVendorLine, 0, 2); tlpTel.Controls.Add(_lblCoreLine, 0, 3);
            tlpTel.Controls.Add(_lblStatusLine, 0, 4);
            gbTel.Controls.Add(tlpTel);
            root.Controls.Add(gbTel, 0, 1);

            _gridMenu = new ContextMenuStrip();
            ToolStripMenuItem miCopyRow = new ToolStripMenuItem("复制选中行");
            miCopyRow.Click += delegate(object s, EventArgs e) { CopyGridText(_gridMenu.SourceControl as DataGridView, false); };
            ToolStripMenuItem miCopyAll = new ToolStripMenuItem("复制全部表格");
            miCopyAll.Click += delegate(object s, EventArgs e) { CopyGridText(_gridMenu.SourceControl as DataGridView, true); };
            _gridMenu.Items.AddRange(new ToolStripItem[] { miCopyRow, miCopyAll });

            TabControl tabs = new TabControl { Dock = DockStyle.Fill, Font = _fontRegular };
            TabPage tabCells = new TabPage("逐节电芯电压");
            TableLayoutPanel tlpCells = NewColLayout(new Padding(0), new RowStyle(SizeType.Absolute, 24f), new RowStyle(SizeType.Percent, 100f));
            _lblCellSummary = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = _fontBold,
                ForeColor = Color.FromArgb(30, 41, 59), Padding = new Padding(4, 0, 0, 0), AutoEllipsis = true
            };
            _dgvCells = CreateGrid(new string[] { "节号", "电压(mV)", "电压(V)", "极值标注" }, new float[] { 22f, 26f, 26f, 26f });
            tlpCells.Controls.Add(_lblCellSummary, 0, 0);
            tlpCells.Controls.Add(_dgvCells, 0, 1);
            tabCells.Controls.Add(tlpCells);

            TabPage tabTemps = new TabPage("多路温度探头");
            _dgvTemps = CreateGrid(new string[] { "探头", "温度(℃)", "状态" }, new float[] { 34f, 33f, 33f });
            tabTemps.Controls.Add(_dgvTemps);

            TabPage tabRaw = new TabPage("原始寄存器与位图");
            _dgvRaw = CreateGrid(new string[] { "类别", "键名", "原始值", "说明" }, new float[] { 16f, 30f, 26f, 28f });
            tabRaw.Controls.Add(_dgvRaw);

            tabs.TabPages.AddRange(new TabPage[] { tabCells, tabTemps, tabRaw });
            root.Controls.Add(tabs, 0, 2);
            this.Controls.Add(root);
        }

        private static TableLayoutPanel NewColLayout(Padding pad, params RowStyle[] rows)
        {
            TableLayoutPanel tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows.Length, Padding = pad };
            for (int i = 0; i < rows.Length; i++) tlp.RowStyles.Add(rows[i]);
            return tlp;
        }

        private Label CreateInfoLabel(Font font, Color foreColor)
        {
            return new Label { Dock = DockStyle.Fill, Font = font, ForeColor = foreColor, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Margin = new Padding(0) };
        }

        private TextBox CreateCopyBox(Color backColor)
        {
            return new TextBox
            {
                ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = backColor,
                ForeColor = Color.FromArgb(51, 65, 85), Font = _fontRegular,
                TabStop = false, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0)
            };
        }

        private BufferedDataGridView CreateGrid(string[] headers, float[] weights)
        {
            BufferedDataGridView grid = new BufferedDataGridView();
            grid.Dock = DockStyle.Fill;
            grid.Font = _fontSmall;
            grid.ContextMenuStrip = _gridMenu;
            grid.ColumnHeadersDefaultCellStyle.Font = _fontSmall;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
            grid.CellMouseDown += delegate(object s, DataGridViewCellMouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
                {
                    grid.ClearSelection();
                    grid.Rows[e.RowIndex].Selected = true;
                }
            };
            for (int i = 0; i < headers.Length; i++)
            {
                DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn();
                col.HeaderText = headers[i];
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                col.FillWeight = weights[i];
                grid.Columns.Add(col);
            }
            return grid;
        }

        private static string FmtMs(double v) { return FmtMs(v, "F2"); }
        private static string FmtMs(double v, string fmt)
        {
            return (double.IsNaN(v) || double.IsInfinity(v)) ? "--" : v.ToString(fmt, CultureInfo.InvariantCulture);
        }

        public static string FormatNullableDouble(double? value, string format, string suffix)
        {
            if (!value.HasValue || double.IsNaN(value.Value) || double.IsInfinity(value.Value))
            {
                return "--";
            }
            string fmt = string.IsNullOrEmpty(format) ? "F2" : format;
            return value.Value.ToString(fmt, CultureInfo.InvariantCulture) + (suffix ?? "");
        }

        public static string FormatLatencyLine(LatencyStatsSnapshot latency)
        {
            if (latency.SampleCount <= 0)
            {
                return "样本: 0 | 总往返 RTT_total: -- | 首字节 T_first_raw: -- | 从机周转 T_turnaround_est: -- | 帧宽 T_frame: --";
            }
            return string.Format(CultureInfo.InvariantCulture,
                "样本:{0} | 总往返 RTT_total:{1}ms(均{2}/P95 {3}) | 首字节 T_first_raw:{4}ms | 从机周转 T_turnaround_est:{5}ms | 帧宽 T_frame:{6}ms",
                latency.SampleCount, FmtMs(latency.LastRttMs, "F1"), FmtMs(latency.AvgRttMs, "F1"), FmtMs(latency.P95RttMs, "F1"),
                FmtMs(latency.LastFirstRawMs, "F1"), FmtMs(latency.LastTurnaroundEstMs, "F1"), FmtMs(latency.LastFrameMs, "F1"));
        }

        public void UpdateData(MasterTelemetrySnapshot snapshot, LatencyStatsSnapshot latency)
        {
            UpdateLatencySection(latency);
            if (snapshot == null || !snapshot.HasAnyTelemetry)
            {
                UpdateEmptyTelemetry(snapshot);
                return;
            }

            string proto = string.IsNullOrEmpty(snapshot.ProtocolName) ? "--" : snapshot.ProtocolName;
            string idStr = snapshot.TargetId.HasValue ? snapshot.TargetId.Value.ToString(CultureInfo.InvariantCulture) : "--";
            SetTextIfChanged(_lblIdLine, string.Format(CultureInfo.InvariantCulture,
                "协议: {0}  |  ID: {1}  |  成功帧: {2}  |  异常帧: {3}",
                proto, idStr, snapshot.SuccessfulFrames, snapshot.ExceptionFrames));

            SetTextIfChanged(_lblVerLine, string.Format(CultureInfo.InvariantCulture,
                "SN: {0}  |  FW: {1}  |  HW: {2}",
                StrOrDash(snapshot.SerialNumber), StrOrDash(snapshot.FirmwareVersion), StrOrDash(snapshot.HardwareVersion)));

            SetTextIfChanged(_lblVendorLine, string.Format(CultureInfo.InvariantCulture,
                "厂商/型号: {0} / {1}  |  串数: {2}",
                StrOrDash(snapshot.ManufacturerName), StrOrDash(snapshot.BatteryModel),
                snapshot.CellCount.HasValue ? snapshot.CellCount.Value.ToString(CultureInfo.InvariantCulture) + "S" : "--"));

            SetTextIfChanged(_lblCoreLine, string.Format(CultureInfo.InvariantCulture,
                "总压: {0}  |  电流: {1}  |  温度: {2}  |  SOC: {3}  |  SOH: {4}",
                FormatNullableDouble(snapshot.Voltage, "F2", "V"),
                FormatNullableDouble(snapshot.Current, "F2", "A"),
                FormatNullableDouble(snapshot.Temperature, "F1", "℃"),
                FormatNullableDouble(snapshot.SOC, "F1", "%"),
                FormatNullableDouble(snapshot.SOH, "F0", "%")));

            int warnCnt = CountTrue(snapshot.WarnSingleOverVolt, snapshot.WarnSingleUnderVolt, snapshot.WarnGlobalOverVolt,
                snapshot.WarnGlobalUnderVolt, snapshot.WarnOverCurrent, snapshot.WarnHighTemp,
                snapshot.WarnLowTemp, snapshot.WarnVoltDiff, snapshot.WarnLowCapacity);
            int protCnt = CountTrue(snapshot.ProtOverVolt, snapshot.ProtUnderVolt, snapshot.ProtOverCurrent,
                snapshot.ProtShortCircuit, snapshot.ProtHighTemp, snapshot.ProtUnderTemp,
                snapshot.ProtSystemFault, snapshot.ProtSoftStart);
            Color stateColor = protCnt > 0 ? Color.FromArgb(185, 28, 28)
                : (warnCnt > 0 ? Color.FromArgb(180, 83, 9) : Color.FromArgb(22, 101, 52));
            _lblCoreLine.ForeColor = stateColor;
            _lblStatusLine.ForeColor = stateColor;
            SetTextIfChanged(_lblStatusLine, string.Format(CultureInfo.InvariantCulture,
                "状态: {0}  |  充/放使能: {1} / {2}  |  告警: {3}  |  保护: {4}",
                protCnt > 0 ? "保护跳闸" : (warnCnt > 0 ? "存在告警" : "正常"),
                BoolText(snapshot.StatusChargeEnable), BoolText(snapshot.StatusDischargeEnable), warnCnt, protCnt));

            UpdateCellsGrid(snapshot.CellVoltagesMv);
            UpdateTempsGrid(snapshot.TemperaturesC);
            UpdateRawGrid(snapshot);
        }

        public void ClearDisplay()
        {
            UpdateLatencySection(new LatencyStatsSnapshot());
            UpdateEmptyTelemetry(null);
        }

        private void UpdateLatencySection(LatencyStatsSnapshot lat)
        {
            if (lat.SampleCount <= 0)
            {
                SetTextIfChanged(_lblLatSamples, "样本数: 0 (窗: 0/512)  |  首字节 T_first_raw: -- ms  |  帧宽 T_frame: -- ms");
                SetTextIfChanged(_lblLatRtt, "总往返 RTT_total (最新/最小/平均/最大/P95): -- / -- / -- / -- / -- ms");
                SetTextIfChanged(_lblLatSub, "从机周转 T_turnaround_est (最新/平均/P95): -- / -- / -- ms");
                return;
            }
            SetTextIfChanged(_lblLatSamples, string.Format(CultureInfo.InvariantCulture,
                "样本数: {0} (窗: {1}/512)  |  首字节 T_first_raw: {2} ms  |  帧宽 T_frame: {3} ms",
                lat.SampleCount, lat.WindowCount, FmtMs(lat.LastFirstRawMs), FmtMs(lat.LastFrameMs)));
            SetTextIfChanged(_lblLatRtt, string.Format(CultureInfo.InvariantCulture,
                "总往返 RTT_total (最新/最小/平均/最大/P95): {0} / {1} / {2} / {3} / {4} ms",
                FmtMs(lat.LastRttMs), FmtMs(lat.MinRttMs), FmtMs(lat.AvgRttMs), FmtMs(lat.MaxRttMs), FmtMs(lat.P95RttMs)));
            SetTextIfChanged(_lblLatSub, string.Format(CultureInfo.InvariantCulture,
                "从机周转 T_turnaround_est (最新/平均/P95): {0} / {1} / {2} ms",
                FmtMs(lat.LastTurnaroundEstMs), FmtMs(lat.AvgTurnaroundEstMs), FmtMs(lat.P95TurnaroundEstMs)));
        }

        private void UpdateEmptyTelemetry(MasterTelemetrySnapshot snap)
        {
            string proto = (snap != null && !string.IsNullOrEmpty(snap.ProtocolName)) ? snap.ProtocolName : "--";
            string idStr = (snap != null && snap.TargetId.HasValue) ? snap.TargetId.Value.ToString(CultureInfo.InvariantCulture) : "--";
            long ok = snap != null ? snap.SuccessfulFrames : 0;
            long err = snap != null ? snap.ExceptionFrames : 0;
            SetTextIfChanged(_lblIdLine, string.Format(CultureInfo.InvariantCulture,
                "协议: {0}  |  ID: {1}  |  成功帧: {2}  |  异常帧: {3}", proto, idStr, ok, err));
            SetTextIfChanged(_lblVerLine, "SN: --  |  FW: --  |  HW: --");
            SetTextIfChanged(_lblVendorLine, "厂商/型号: -- / --  |  串数: --");
            SetTextIfChanged(_lblCoreLine, "总压: --  |  电流: --  |  温度: --  |  SOC: --  |  SOH: --");
            Color idleColor = Color.FromArgb(100, 116, 139);
            _lblCoreLine.ForeColor = idleColor;
            _lblStatusLine.ForeColor = idleColor;
            SetTextIfChanged(_lblStatusLine, "状态: 无遥测数据  |  充/放使能: -- / --  |  告警: --  |  保护: --");
            UpdateCellsGrid(null);
            UpdateTempsGrid(null);
            UpdateRawGrid(null);
        }

        private void UpdateCellsGrid(ushort[] cells)
        {
            List<string> keys = new List<string>();
            List<string[]> rows = new List<string[]>();
            if (cells == null || cells.Length == 0)
            {
                SetTextIfChanged(_lblCellSummary, "Max: -- mV  |  Min: -- mV  |  ΔV: -- mV");
                SyncGridRows(_dgvCells, _cellRows, keys, rows);
                return;
            }

            ushort minMv = ushort.MaxValue;
            ushort maxMv = ushort.MinValue;
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] < minMv) minMv = cells[i];
                if (cells[i] > maxMv) maxMv = cells[i];
            }
            SetTextIfChanged(_lblCellSummary, string.Format(CultureInfo.InvariantCulture,
                "Max: {0} mV  |  Min: {1} mV  |  ΔV: {2} mV  ({3} 串)",
                maxMv, minMv, maxMv - minMv, cells.Length));

            for (int i = 0; i < cells.Length; i++)
            {
                ushort mv = cells[i];
                string tag = (mv == maxMv && mv == minMv) ? "Max / Min" : (mv == maxMv ? "Max" : (mv == minMv ? "Min" : ""));
                keys.Add(string.Format(CultureInfo.InvariantCulture, "C{0:D3}", i + 1));
                rows.Add(new string[]
                {
                    "#" + (i + 1).ToString(CultureInfo.InvariantCulture),
                    mv.ToString(CultureInfo.InvariantCulture),
                    (mv / 1000.0).ToString("F3", CultureInfo.InvariantCulture),
                    tag
                });
            }
            SyncGridRows(_dgvCells, _cellRows, keys, rows);
            ApplyGridHighlights(keys, _cellRows, rows, 3, "Max", "Min");
        }

        private void UpdateTempsGrid(double[] temps)
        {
            List<string> keys = new List<string>();
            List<string[]> rows = new List<string[]>();
            if (temps != null)
            {
                for (int i = 0; i < temps.Length; i++)
                {
                    double t = temps[i];
                    bool invalid = double.IsNaN(t) || double.IsInfinity(t);
                    string state = invalid ? "无效" : ((t >= 60.0) ? "偏高" : ((t <= 0.0) ? "偏低" : "正常"));
                    keys.Add(string.Format(CultureInfo.InvariantCulture, "T{0:D3}", i + 1));
                    rows.Add(new string[] { "NTC #" + (i + 1).ToString(CultureInfo.InvariantCulture), invalid ? "--" : t.ToString("F1", CultureInfo.InvariantCulture), state });
                }
            }
            SyncGridRows(_dgvTemps, _tempRows, keys, rows);
            ApplyGridHighlights(keys, _tempRows, rows, 2, "偏高", "偏低");
        }

        private static void ApplyGridHighlights(List<string> keys, Dictionary<string, DataGridViewRow> map, List<string[]> rows, int colIdx, string hiTag, string loTag)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                DataGridViewRow row;
                if (!map.TryGetValue(keys[i], out row) || row == null) continue;
                string tag = rows[i][colIdx];
                DataGridViewCellStyle st = row.DefaultCellStyle;
                if (tag == hiTag) { st.BackColor = Color.FromArgb(254, 226, 226); st.ForeColor = Color.FromArgb(185, 28, 28); }
                else if (tag == loTag) { st.BackColor = Color.FromArgb(219, 234, 254); st.ForeColor = Color.FromArgb(29, 78, 216); }
                else { st.BackColor = SystemColors.Window; st.ForeColor = SystemColors.ControlText; }
            }
        }

        private void UpdateRawGrid(MasterTelemetrySnapshot snap)
        {
            List<string> keys = new List<string>();
            List<string[]> rows = new List<string[]>();
            if (snap != null)
            {
                foreach (string k in SortedKeys(snap.RawRegisters))
                {
                    ushort v = snap.RawRegisters[k];
                    keys.Add("R:" + k);
                    rows.Add(new string[] { "寄存器", k, string.Format(CultureInfo.InvariantCulture, "0x{0:X4} ({0})", v), "无符号/有符号: " + ((short)v).ToString(CultureInfo.InvariantCulture) });
                }
                foreach (string k in SortedKeys(snap.RawBitmaps)) { keys.Add("B:" + k); rows.Add(new string[] { "位图", k, snap.RawBitmaps[k] ?? "", "原始状态字" }); }
                foreach (string k in SortedKeys(snap.ExtraFields)) { keys.Add("E:" + k); rows.Add(new string[] { "扩展", k, snap.ExtraFields[k] ?? "", "协议扩展字段" }); }
            }
            SyncGridRows(_dgvRaw, _rawRows, keys, rows);
        }

        private static List<string> SortedKeys<T>(Dictionary<string, T> dict)
        {
            List<string> keys = dict != null ? new List<string>(dict.Keys) : new List<string>();
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            return keys;
        }

        private static void SyncGridRows(DataGridView grid, Dictionary<string, DataGridViewRow> map, List<string> keys, List<string[]> rowsData)
        {
            if (grid == null || grid.IsDisposed) return;
            HashSet<string> active = new HashSet<string>(keys, StringComparer.Ordinal);
            List<string> stale = new List<string>();
            foreach (string k in map.Keys) { if (!active.Contains(k)) stale.Add(k); }
            for (int i = 0; i < stale.Count; i++)
            {
                DataGridViewRow oldRow = map[stale[i]];
                map.Remove(stale[i]);
                if (oldRow != null && oldRow.DataGridView == grid) grid.Rows.Remove(oldRow);
            }
            for (int i = 0; i < keys.Count; i++)
            {
                DataGridViewRow row;
                string[] vals = rowsData[i];
                if (!map.TryGetValue(keys[i], out row) || row == null || row.DataGridView != grid)
                {
                    map[keys[i]] = grid.Rows[grid.Rows.Add(vals)];
                }
                else
                {
                    int colCount = Math.Min(vals.Length, row.Cells.Count);
                    for (int c = 0; c < colCount; c++)
                    {
                        string prev = row.Cells[c].Value != null ? row.Cells[c].Value.ToString() : "";
                        if (!string.Equals(prev, vals[c], StringComparison.Ordinal)) row.Cells[c].Value = vals[c];
                    }
                }
            }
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

        private static int CountTrue(params bool?[] flags)
        {
            int cnt = 0;
            for (int i = 0; i < flags.Length; i++) { if (flags[i] == true) cnt++; }
            return cnt;
        }

        private static string BoolText(bool? v) { return v.HasValue ? (v.Value ? "开" : "关") : "--"; }

        private static void SetTextIfChanged(Control ctrl, string text)
        {
            if (ctrl != null && !string.Equals(ctrl.Text, text, StringComparison.Ordinal))
            {
                ctrl.Text = text;
            }
        }

        private static string StrOrDash(string s) { return string.IsNullOrEmpty(s) ? "--" : s; }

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
