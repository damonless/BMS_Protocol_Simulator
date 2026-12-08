using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace BMS_Protocol_Simulator
{
    public class MasterDashboardControl : UserControl
    {
        private sealed class BufferedDataGridView : DataGridView
        {
            public BufferedDataGridView()
            {
                this.DoubleBuffered = true;
                this.AllowUserToAddRows = false;
                this.AllowUserToDeleteRows = false;
                this.AllowUserToResizeRows = false;
                this.ReadOnly = true;
                this.RowHeadersVisible = false;
                this.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                this.MultiSelect = false;
                this.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                this.BackgroundColor = SystemColors.Window;
                this.BorderStyle = BorderStyle.FixedSingle;
                this.EnableHeadersVisualStyles = false;
                this.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
                this.ColumnHeadersHeight = 24;
                this.RowTemplate.Height = 22;
            }
        }

        private Font _fontRegular;
        private Font _fontBold;
        private Font _fontSmall;
        private Font _fontMono;

        private Label _lblLatSamples;
        private Label _lblLatRtt;
        private Label _lblLatSub;

        private Label _lblIdLine;
        private Label _lblVerLine;
        private Label _lblVendorLine;
        private Label _lblCoreLine;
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
                return string.Format("{0} | {1} | {2} | {3}",
                    _lblIdLine != null ? _lblIdLine.Text : "",
                    _lblVerLine != null ? _lblVerLine.Text : "",
                    _lblVendorLine != null ? _lblVendorLine.Text : "",
                    _lblCoreLine != null ? _lblCoreLine.Text : "");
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
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.Padding = new Padding(2);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // 1. 顶部时延统计
            GroupBox gbLat = new GroupBox();
            gbLat.Text = "4 维通信时延统计 (512 窗)";
            gbLat.Dock = DockStyle.Fill;
            gbLat.Font = _fontRegular;

            TableLayoutPanel tlpLat = new TableLayoutPanel();
            tlpLat.Dock = DockStyle.Fill;
            tlpLat.ColumnCount = 1;
            tlpLat.RowCount = 3;
            tlpLat.Padding = new Padding(4, 2, 4, 2);
            tlpLat.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
            tlpLat.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
            tlpLat.RowStyles.Add(new RowStyle(SizeType.Percent, 33.4f));

            _lblLatSamples = CreateInfoLabel(_fontBold, Color.FromArgb(30, 41, 59));
            _lblLatRtt = CreateInfoLabel(_fontMono, Color.FromArgb(15, 23, 42));
            _lblLatSub = CreateInfoLabel(_fontMono, Color.FromArgb(51, 65, 85));
            tlpLat.Controls.Add(_lblLatSamples, 0, 0);
            tlpLat.Controls.Add(_lblLatRtt, 0, 1);
            tlpLat.Controls.Add(_lblLatSub, 0, 2);
            gbLat.Controls.Add(tlpLat);
            root.Controls.Add(gbLat, 0, 0);

            // 2. 中部身份与核心遥测
            GroupBox gbTel = new GroupBox();
            gbTel.Text = "电池身份与核心遥测";
            gbTel.Dock = DockStyle.Fill;
            gbTel.Font = _fontRegular;

            TableLayoutPanel tlpTel = new TableLayoutPanel();
            tlpTel.Dock = DockStyle.Fill;
            tlpTel.ColumnCount = 1;
            tlpTel.RowCount = 4;
            tlpTel.Padding = new Padding(4, 2, 4, 2);
            tlpTel.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
            tlpTel.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
            tlpTel.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
            tlpTel.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));

            _lblIdLine = CreateInfoLabel(_fontBold, Color.FromArgb(15, 23, 42));
            _lblVerLine = CreateInfoLabel(_fontRegular, Color.FromArgb(51, 65, 85));
            _lblVendorLine = CreateInfoLabel(_fontRegular, Color.FromArgb(51, 65, 85));
            _lblCoreLine = CreateInfoLabel(_fontBold, Color.FromArgb(22, 101, 52));
            tlpTel.Controls.Add(_lblIdLine, 0, 0);
            tlpTel.Controls.Add(_lblVerLine, 0, 1);
            tlpTel.Controls.Add(_lblVendorLine, 0, 2);
            tlpTel.Controls.Add(_lblCoreLine, 0, 3);
            gbTel.Controls.Add(tlpTel);
            root.Controls.Add(gbTel, 0, 1);

            // 3. 下部详情 TabControl
            TabControl tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            tabs.Font = _fontRegular;

            TabPage tabCells = new TabPage("逐节电芯电压");
            TableLayoutPanel tlpCells = new TableLayoutPanel();
            tlpCells.Dock = DockStyle.Fill;
            tlpCells.ColumnCount = 1;
            tlpCells.RowCount = 2;
            tlpCells.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
            tlpCells.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _lblCellSummary = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = _fontBold,
                ForeColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(4, 0, 0, 0),
                AutoEllipsis = true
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

        private Label CreateInfoLabel(Font font, Color foreColor)
        {
            return new Label
            {
                Dock = DockStyle.Fill,
                Font = font,
                ForeColor = foreColor,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Margin = new Padding(0)
            };
        }

        private BufferedDataGridView CreateGrid(string[] headers, float[] weights)
        {
            BufferedDataGridView grid = new BufferedDataGridView();
            grid.Dock = DockStyle.Fill;
            grid.Font = _fontSmall;
            grid.ColumnHeadersDefaultCellStyle.Font = _fontSmall;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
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
                return "样本: 0 | RTT: -- | 首字节: -- | 周转: -- | 帧宽: --";
            }
            return string.Format(CultureInfo.InvariantCulture,
                "样本:{0} | RTT:{1:F1}ms(均{2:F1}/P95 {3:F1}) | 首字节:{4:F1}ms | 周转:{5:F1}ms | 帧宽:{6:F1}ms",
                latency.SampleCount, latency.LastRttMs, latency.AvgRttMs, latency.P95RttMs,
                latency.LastFirstRawMs, latency.LastTurnaroundEstMs, latency.LastFrameMs);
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
                SetTextIfChanged(_lblLatSamples, "样本数: 0 (窗: 0/512)  |  T_first_raw: -- ms  |  T_frame: -- ms");
                SetTextIfChanged(_lblLatRtt, "RTT_total (最新/最小/平均/最大/P95): -- / -- / -- / -- / -- ms");
                SetTextIfChanged(_lblLatSub, "T_turnaround_est (最新/平均/P95): -- / -- / -- ms");
                return;
            }
            SetTextIfChanged(_lblLatSamples, string.Format(CultureInfo.InvariantCulture,
                "样本数: {0} (窗: {1}/512)  |  T_first_raw: {2:F2} ms  |  T_frame: {3:F2} ms",
                lat.SampleCount, lat.WindowCount, lat.LastFirstRawMs, lat.LastFrameMs));
            SetTextIfChanged(_lblLatRtt, string.Format(CultureInfo.InvariantCulture,
                "RTT_total (最新/最小/平均/最大/P95): {0:F2} / {1:F2} / {2:F2} / {3:F2} / {4:F2} ms",
                lat.LastRttMs, lat.MinRttMs, lat.AvgRttMs, lat.MaxRttMs, lat.P95RttMs));
            SetTextIfChanged(_lblLatSub, string.Format(CultureInfo.InvariantCulture,
                "T_turnaround_est (最新/平均/P95): {0:F2} / {1:F2} / {2:F2} ms",
                lat.LastTurnaroundEstMs, lat.AvgTurnaroundEstMs, lat.P95TurnaroundEstMs));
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
                    string state = (t >= 60.0) ? "偏高" : ((t <= 0.0) ? "偏低" : "正常");
                    keys.Add(string.Format(CultureInfo.InvariantCulture, "T{0:D3}", i + 1));
                    rows.Add(new string[]
                    {
                        "NTC #" + (i + 1).ToString(CultureInfo.InvariantCulture),
                        t.ToString("F1", CultureInfo.InvariantCulture),
                        state
                    });
                }
            }
            SyncGridRows(_dgvTemps, _tempRows, keys, rows);
        }

        private void UpdateRawGrid(MasterTelemetrySnapshot snap)
        {
            List<string> keys = new List<string>();
            List<string[]> rows = new List<string[]>();
            if (snap != null)
            {
                if (snap.RawRegisters != null)
                {
                    List<string> rKeys = new List<string>(snap.RawRegisters.Keys);
                    rKeys.Sort(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < rKeys.Count; i++)
                    {
                        string k = rKeys[i];
                        ushort v = snap.RawRegisters[k];
                        keys.Add("R:" + k);
                        rows.Add(new string[]
                        {
                            "寄存器", k,
                            string.Format(CultureInfo.InvariantCulture, "0x{0:X4} ({0})", v),
                            "无符号/有符号: " + ((short)v).ToString(CultureInfo.InvariantCulture)
                        });
                    }
                }
                if (snap.RawBitmaps != null)
                {
                    List<string> bKeys = new List<string>(snap.RawBitmaps.Keys);
                    bKeys.Sort(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < bKeys.Count; i++)
                    {
                        string k = bKeys[i];
                        keys.Add("B:" + k);
                        rows.Add(new string[] { "位图", k, snap.RawBitmaps[k] ?? "", "原始状态字" });
                    }
                }
                if (snap.ExtraFields != null)
                {
                    List<string> eKeys = new List<string>(snap.ExtraFields.Keys);
                    eKeys.Sort(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < eKeys.Count; i++)
                    {
                        string k = eKeys[i];
                        keys.Add("E:" + k);
                        rows.Add(new string[] { "扩展", k, snap.ExtraFields[k] ?? "", "协议扩展字段" });
                    }
                }
            }
            SyncGridRows(_dgvRaw, _rawRows, keys, rows);
        }

        private static void SyncGridRows(DataGridView grid, Dictionary<string, DataGridViewRow> map, List<string> keys, List<string[]> rowsData)
        {
            if (grid == null || grid.IsDisposed) return;
            HashSet<string> active = new HashSet<string>(keys, StringComparer.Ordinal);
            List<string> stale = null;
            foreach (string existingKey in map.Keys)
            {
                if (!active.Contains(existingKey))
                {
                    if (stale == null) stale = new List<string>();
                    stale.Add(existingKey);
                }
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                {
                    DataGridViewRow oldRow = map[stale[i]];
                    map.Remove(stale[i]);
                    if (oldRow != null && oldRow.DataGridView == grid) grid.Rows.Remove(oldRow);
                }
            }

            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                string[] vals = rowsData[i];
                DataGridViewRow row;
                if (!map.TryGetValue(key, out row) || row == null || row.DataGridView != grid)
                {
                    int idx = grid.Rows.Add(vals);
                    map[key] = grid.Rows[idx];
                }
                else
                {
                    int colCount = Math.Min(vals.Length, row.Cells.Count);
                    for (int c = 0; c < colCount; c++)
                    {
                        string prev = row.Cells[c].Value != null ? row.Cells[c].Value.ToString() : "";
                        if (!string.Equals(prev, vals[c], StringComparison.Ordinal))
                        {
                            row.Cells[c].Value = vals[c];
                        }
                    }
                }
            }
        }

        private static void SetTextIfChanged(Label lbl, string text)
        {
            if (lbl != null && !string.Equals(lbl.Text, text, StringComparison.Ordinal))
            {
                lbl.Text = text;
            }
        }

        private static string StrOrDash(string s) { return string.IsNullOrEmpty(s) ? "--" : s; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_fontRegular != null) { _fontRegular.Dispose(); _fontRegular = null; }
                if (_fontBold != null) { _fontBold.Dispose(); _fontBold = null; }
                if (_fontSmall != null) { _fontSmall.Dispose(); _fontSmall = null; }
                if (_fontMono != null) { _fontMono.Dispose(); _fontMono = null; }
            }
            base.Dispose(disposing);
        }
    }
}
