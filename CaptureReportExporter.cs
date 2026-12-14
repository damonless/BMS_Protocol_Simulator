using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BMS_Protocol_Simulator
{
    public sealed class CaptureReportContext
    {
        public DateTime GeneratedAt { get; set; }
        public string PortName { get; set; }
        public int BaudRate { get; set; }
        public string LineConfig { get; set; }
        public string ProtocolName { get; set; }
        public byte TargetId { get; set; }
        public PollProfile Profile { get; set; }
        public MasterTelemetrySnapshot Snapshot { get; set; }
        public LatencyStatsSnapshot Latency { get; set; }
        public CaptureRecord[] Records { get; set; }
        public long TotalWritten { get; set; }
        public long DroppedCount { get; set; }
    }

    public static class CaptureReportExporter
    {
        public static bool MatchesCaptureFilter(CaptureRecord record, bool errorsOnly, string protocolFilter, string keyword)
        {
            if (record == null) return false;
            if (errorsOnly && !record.IsErrorOrAnomaly) return false;

            string pf = protocolFilter != null ? protocolFilter.Trim() : "";
            if (pf.Length > 0 && !string.Equals(pf, "全部", StringComparison.Ordinal))
            {
                string rp = record.ProtocolName ?? "";
                if (rp.IndexOf(pf, StringComparison.OrdinalIgnoreCase) < 0) return false;
            }

            string kw = keyword != null ? keyword.Trim() : "";
            if (kw.Length > 0)
            {
                if (ContainsIgnoreCase(record.ProtocolName, kw)) return true;
                if (ContainsIgnoreCase(record.Summary, kw)) return true;
                if (ContainsIgnoreCase(record.ErrorReason, kw)) return true;
                if (ContainsIgnoreCase(record.RequestTag, kw)) return true;
                if (ContainsIgnoreCase(record.Kind.ToString(), kw)) return true;
                if (ContainsIgnoreCase(FormatBytesHex(record.RawBytes), kw)) return true;
                return false;
            }
            return true;
        }

        public static string FormatBytesHex(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return "";
            return BitConverter.ToString(bytes).Replace("-", " ");
        }

        public static void SaveToFile(string filePath, string content)
        {
            if (string.IsNullOrEmpty(filePath)) throw new ArgumentNullException("filePath");
            File.WriteAllText(filePath, content ?? "", new UTF8Encoding(false));
        }

        public static string ExportMarkdown(CaptureReportContext ctx)
        {
            CaptureReportContext c = ctx ?? new CaptureReportContext();
            MasterTelemetrySnapshot snap = c.Snapshot ?? new MasterTelemetrySnapshot();
            LatencyStatsSnapshot lat = c.Latency;
            CaptureRecord[] recs = c.Records ?? new CaptureRecord[0];
            DateTime gen = c.GeneratedAt == DateTime.MinValue ? DateTime.Now : c.GeneratedAt;
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("# BMS 主机轮询与抓包诊断报告");
            sb.AppendLine();
            sb.AppendLine("## 1. 会话元信息");
            sb.AppendLine("| 项目 | 值 |");
            sb.AppendLine("| :--- | :--- |");
            AppendMdKv(sb, "生成时间", gen.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
            AppendMdKv(sb, "串口", string.IsNullOrEmpty(c.PortName) ? "--" : c.PortName);
            AppendMdKv(sb, "波特率", c.BaudRate > 0 ? c.BaudRate.ToString(CultureInfo.InvariantCulture) : "--");
            AppendMdKv(sb, "线规", string.IsNullOrEmpty(c.LineConfig) ? "--" : c.LineConfig);
            AppendMdKv(sb, "协议", string.IsNullOrEmpty(c.ProtocolName) ? (string.IsNullOrEmpty(snap.ProtocolName) ? "--" : snap.ProtocolName) : c.ProtocolName);
            AppendMdKv(sb, "目标 ID", c.TargetId.ToString(CultureInfo.InvariantCulture));
            AppendMdKv(sb, "轮询档位", c.Profile == PollProfile.Full ? "全量 (Full)" : "标准 (Standard)");
            AppendMdKv(sb, "总捕获 / 环形丢弃 / 导出条数", string.Format(CultureInfo.InvariantCulture, "{0} / {1} / {2}", c.TotalWritten, c.DroppedCount, recs.Length));
            sb.AppendLine();

            sb.AppendLine("## 2. 4 维通信时延统计 (512 窗)");
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "- 样本数: `{0}` (窗口 `{1}`)", lat.SampleCount, lat.WindowCount));
            sb.AppendLine();
            sb.AppendLine("| 指标 | 最新 (ms) | 最小 (ms) | 平均 (ms) | 最大 (ms) | P95 (ms) |");
            sb.AppendLine("| :--- | ---: | ---: | ---: | ---: | ---: |");
            bool hasLat = lat.SampleCount > 0;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| 总往返 (RTT_total) | {0} | {1} | {2} | {3} | {4} |",
                FmtLat(hasLat, lat.LastRttMs), FmtLat(hasLat, lat.MinRttMs), FmtLat(hasLat, lat.AvgRttMs), FmtLat(hasLat, lat.MaxRttMs), FmtLat(hasLat, lat.P95RttMs)));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| 首字节 (T_first_raw) | {0} | -- | -- | -- | -- |", FmtLat(hasLat, lat.LastFirstRawMs)));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| 从机周转 (T_turnaround_est) | {0} | -- | {1} | -- | {2} |",
                FmtLat(hasLat, lat.LastTurnaroundEstMs), FmtLat(hasLat, lat.AvgTurnaroundEstMs), FmtLat(hasLat, lat.P95TurnaroundEstMs)));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| 帧宽 (T_frame) | {0} | -- | -- | -- | -- |", FmtLat(hasLat, lat.LastFrameMs)));
            sb.AppendLine();

            sb.AppendLine("## 3. 电池身份与核心遥测");
            sb.AppendLine("| 字段 | 值 | 字段 | 值 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- |");
            AppendMdPair(sb, "协议", StrOrDash(snap.ProtocolName), "目标 ID", snap.TargetId.HasValue ? snap.TargetId.Value.ToString(CultureInfo.InvariantCulture) : "--");
            AppendMdPair(sb, "成功帧 / 异常帧", string.Format(CultureInfo.InvariantCulture, "{0} / {1}", snap.SuccessfulFrames, snap.ExceptionFrames), "最后更新(本地)", snap.LastUpdatedUtc.HasValue ? snap.LastUpdatedUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) : "--");
            AppendMdPair(sb, "SN", StrOrDash(snap.SerialNumber), "厂商", StrOrDash(snap.ManufacturerName));
            AppendMdPair(sb, "固件版本 (FW)", StrOrDash(snap.FirmwareVersion), "硬件版本 (HW)", StrOrDash(snap.HardwareVersion));
            AppendMdPair(sb, "电池型号", StrOrDash(snap.BatteryModel), "串数", snap.CellCount.HasValue ? snap.CellCount.Value.ToString(CultureInfo.InvariantCulture) + "S" : "--");
            AppendMdPair(sb, "总电压", FmtD(snap.Voltage, "F2", " V"), "充放电流", FmtD(snap.Current, "F2", " A"));
            AppendMdPair(sb, "SOC", FmtD(snap.SOC, "F1", " %"), "SOH", FmtD(snap.SOH, "F0", " %"));
            AppendMdPair(sb, "温度", FmtD(snap.Temperature, "F1", " ℃"), "循环次数", snap.CycleCount.HasValue ? snap.CycleCount.Value.ToString(CultureInfo.InvariantCulture) : "--");
            AppendMdPair(sb, "剩余容量", FmtD(snap.RemainingCapacity, "F1", " Ah"), "满充容量", FmtD(snap.FullCapacity, "F1", " Ah"));
            AppendMdPair(sb, "最大充电电流", FmtD(snap.MaxChargeCurrent, "F1", " A"), "最大放电电流", FmtD(snap.MaxDischargeCurrent, "F1", " A"));
            AppendMdPair(sb, "CV 恒压点", FmtD(snap.CVVoltage, "F2", " V"), "放电截止点", FmtD(snap.CutoffVoltage, "F2", " V"));
            AppendMdPair(sb, "充/放使能", FmtB(snap.StatusChargeEnable) + " / " + FmtB(snap.StatusDischargeEnable), "均衡 / 休眠", FmtB(snap.StatusBalancing) + " / " + FmtB(snap.StatusSleep));
            sb.AppendLine();

            sb.AppendLine("## 4. 逐节电芯电压");
            if (snap.CellVoltagesMv != null && snap.CellVoltagesMv.Length > 0)
            {
                ushort minMv = ushort.MaxValue;
                ushort maxMv = ushort.MinValue;
                int validCells = 0;
                for (int i = 0; i < snap.CellVoltagesMv.Length; i++)
                {
                    ushort mv = snap.CellVoltagesMv[i];
                    if (mv == 0 || mv == 0xFFFF) continue;
                    validCells++;
                    if (mv < minMv) minMv = mv;
                    if (mv > maxMv) maxMv = mv;
                }
                sb.AppendLine(validCells > 0
                    ? string.Format(CultureInfo.InvariantCulture, "- 汇总: Max = `{0} mV`, Min = `{1} mV`, ΔV = `{2} mV` ({3} 节)",
                        maxMv, minMv, maxMv - minMv, snap.CellVoltagesMv.Length)
                    : string.Format(CultureInfo.InvariantCulture, "- 汇总: Max = `--`, Min = `--`, ΔV = `--` ({0} 节)", snap.CellVoltagesMv.Length));
                sb.AppendLine();
                sb.AppendLine("| 节号 | 电压 (mV) | 电压 (V) | 极值标注 |");
                sb.AppendLine("| :--- | ---: | ---: | :--- |");
                for (int i = 0; i < snap.CellVoltagesMv.Length; i++)
                {
                    ushort mv = snap.CellVoltagesMv[i];
                    if (mv == 0 || mv == 0xFFFF) { sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Cell #{0} | -- | -- | 未支持 |", i + 1)); continue; }
                    string tag = (mv == maxMv && mv == minMv) ? "Max / Min" : (mv == maxMv ? "Max" : (mv == minMv ? "Min" : ""));
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Cell #{0} | {1} | {2:F3} | {3} |", i + 1, mv, mv / 1000.0, tag));
                }
            }
            else
            {
                sb.AppendLine("-- (未采集)");
            }
            sb.AppendLine();

            sb.AppendLine("## 5. 多路温度探头");
            if (snap.TemperaturesC != null && snap.TemperaturesC.Length > 0)
            {
                sb.AppendLine("| 探头 | 温度 (℃) |");
                sb.AppendLine("| :--- | ---: |");
                for (int i = 0; i < snap.TemperaturesC.Length; i++)
                {
                    double tc = snap.TemperaturesC[i];
                    string tStr = (double.IsNaN(tc) || double.IsInfinity(tc)) ? "--" : tc.ToString("F1", CultureInfo.InvariantCulture);
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Temp #{0} | {1} |", i + 1, tStr));
                }
            }
            else
            {
                sb.AppendLine("-- (未采集)");
            }
            sb.AppendLine();

            sb.AppendLine("## 6. 原始寄存器、位图与扩展字段");
            int rawTotal = (snap.RawRegisters != null ? snap.RawRegisters.Count : 0) +
                           (snap.RawBitmaps != null ? snap.RawBitmaps.Count : 0) +
                           (snap.ExtraFields != null ? snap.ExtraFields.Count : 0);
            if (rawTotal > 0)
            {
                sb.AppendLine("| 类别 | 键名 | 值 |");
                sb.AppendLine("| :--- | :--- | :--- |");
                foreach (string k in SortedKeys(snap.RawRegisters))
                {
                    ushort v = snap.RawRegisters[k];
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Register | {0} | 0x{1:X4} ({1}) |", EscapeMd(k), v));
                }
                foreach (string k in SortedKeys(snap.RawBitmaps))
                {
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Bitmap | {0} | {1} |", EscapeMd(k), EscapeMd(snap.RawBitmaps[k])));
                }
                foreach (string k in SortedKeys(snap.ExtraFields))
                {
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| Extra | {0} | {1} |", EscapeMd(k), EscapeMd(snap.ExtraFields[k])));
                }
            }
            else
            {
                sb.AppendLine("-- (无原始寄存器或扩展字段)");
            }
            sb.AppendLine();

            sb.AppendLine("## 7. 完整抓包流水");
            if (recs.Length > 0)
            {
                sb.AppendLine("| Seq | 时间 | 方向/分类 | 协议 | ID | RTT(ms) | 首字节(ms) | 周转(ms) | 帧宽(ms) | 完整 HEX | 摘要/异常 |");
                sb.AppendLine("| ---: | :--- | :--- | :--- | ---: | ---: | ---: | ---: | ---: | :--- | :--- |");
                for (int i = 0; i < recs.Length; i++)
                {
                    CaptureRecord r = recs[i];
                    if (r == null) continue;
                    string dirKind = (r.IsTx ? "TX" : "RX") + "/" + r.Kind.ToString();
                    bool hasRxTiming = !r.IsTx && r.Timing.HasResponse;
                    string rtt = FmtLat(hasRxTiming, r.Timing.RttTotalMs);
                    string firstRaw = FmtLat(hasRxTiming, r.Timing.TFirstRawMs);
                    string turn = FmtLat(hasRxTiming, r.Timing.TTurnaroundEstMs);
                    string frame = hasRxTiming ? FmtLat(true, r.Timing.TFrameMs) : (r.IsTx ? FmtLat(true, r.Timing.TxWireMs) : "--");
                    string sumText = string.IsNullOrEmpty(r.ErrorReason) ? (r.Summary ?? "") : ((r.Summary ?? "") + " [" + r.ErrorReason + "]").Trim();
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | {9} | {10} |",
                        r.SequenceId,
                        r.Timestamp.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture),
                        EscapeMd(dirKind),
                        EscapeMd(r.ProtocolName ?? ""),
                        r.TargetId,
                        rtt, firstRaw, turn, frame,
                        EscapeMd(FormatBytesHex(r.RawBytes)),
                        EscapeMd(sumText)));
                }
            }
            else
            {
                sb.AppendLine("-- (无抓包记录)");
            }
            return sb.ToString();
        }

        public static string ExportCsv(CaptureReportContext ctx)
        {
            CaptureReportContext c = ctx ?? new CaptureReportContext();
            CaptureRecord[] recs = c.Records ?? new CaptureRecord[0];
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Seq,TransactionId,Timestamp,Direction,Kind,Protocol,TargetId,FuncCode,StartAddr,RegCount,RttMs,FirstRawMs,TurnaroundEstMs,FrameMs,TxWireMs,RawHex,Summary,ErrorReason");
            for (int i = 0; i < recs.Length; i++)
            {
                CaptureRecord r = recs[i];
                if (r == null) continue;
                sb.Append(r.SequenceId.ToString(CultureInfo.InvariantCulture)).Append(',');
                sb.Append(r.TransactionId.ToString(CultureInfo.InvariantCulture)).Append(',');
                sb.Append(EscapeCsv(r.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))).Append(',');
                sb.Append(r.IsTx ? "TX" : "RX").Append(',');
                sb.Append(EscapeCsv(r.Kind.ToString())).Append(',');
                sb.Append(EscapeCsv(r.ProtocolName ?? "")).Append(',');
                sb.Append(r.TargetId.ToString(CultureInfo.InvariantCulture)).Append(',');
                sb.Append(string.Format(CultureInfo.InvariantCulture, "0x{0:X2}", r.RequestFunctionCode)).Append(',');
                sb.Append(string.Format(CultureInfo.InvariantCulture, "0x{0:X4}", r.RequestStartAddress)).Append(',');
                sb.Append(r.RequestRegisterCount.ToString(CultureInfo.InvariantCulture)).Append(',');
                bool hasRxTiming = !r.IsTx && r.Timing.HasResponse;
                sb.Append(hasRxTiming ? FmtCsvDouble(r.Timing.RttTotalMs) : "").Append(',');
                sb.Append(hasRxTiming ? FmtCsvDouble(r.Timing.TFirstRawMs) : "").Append(',');
                sb.Append(hasRxTiming ? FmtCsvDouble(r.Timing.TTurnaroundEstMs) : "").Append(',');
                sb.Append(hasRxTiming ? FmtCsvDouble(r.Timing.TFrameMs) : "").Append(',');
                sb.Append(FmtCsvDouble(r.Timing.TxWireMs)).Append(',');
                sb.Append(EscapeCsv(FormatBytesHex(r.RawBytes))).Append(',');
                sb.Append(EscapeCsv(r.Summary ?? "")).Append(',');
                sb.AppendLine(EscapeCsv(r.ErrorReason ?? ""));
            }
            return sb.ToString();
        }

        public static string ExportJson(CaptureReportContext ctx)
        {
            CaptureReportContext c = ctx ?? new CaptureReportContext();
            MasterTelemetrySnapshot snap = c.Snapshot ?? new MasterTelemetrySnapshot();
            LatencyStatsSnapshot lat = c.Latency;
            CaptureRecord[] recs = c.Records ?? new CaptureRecord[0];
            DateTime gen = c.GeneratedAt == DateTime.MinValue ? DateTime.Now : c.GeneratedAt;
            StringBuilder sb = new StringBuilder();

            sb.Append("{");
            WriteJsonKey(sb, "meta", false); sb.Append("{");
            WriteJsonPropStr(sb, "generatedAt", gen.ToString("o", CultureInfo.InvariantCulture), false);
            WriteJsonPropStr(sb, "portName", c.PortName, true);
            WriteJsonPropLong(sb, "baudRate", c.BaudRate, true);
            WriteJsonPropStr(sb, "lineConfig", c.LineConfig, true);
            WriteJsonPropStr(sb, "protocolName", c.ProtocolName, true);
            WriteJsonPropLong(sb, "targetId", c.TargetId, true);
            WriteJsonPropStr(sb, "profile", c.Profile.ToString(), true);
            WriteJsonPropLong(sb, "totalWritten", c.TotalWritten, true);
            WriteJsonPropLong(sb, "droppedCount", c.DroppedCount, true);
            sb.Append("}");

            bool hasLat = (lat.SampleCount > 0);
            WriteJsonKey(sb, "latency", true); sb.Append("{");
            WriteJsonPropLong(sb, "sampleCount", lat.SampleCount, false);
            WriteJsonPropLong(sb, "windowCount", lat.WindowCount, true);
            WriteJsonPropNullDouble(sb, "lastRttMs", hasLat ? (double?)lat.LastRttMs : null, true);
            WriteJsonPropNullDouble(sb, "minRttMs", hasLat ? (double?)lat.MinRttMs : null, true);
            WriteJsonPropNullDouble(sb, "avgRttMs", hasLat ? (double?)lat.AvgRttMs : null, true);
            WriteJsonPropNullDouble(sb, "maxRttMs", hasLat ? (double?)lat.MaxRttMs : null, true);
            WriteJsonPropNullDouble(sb, "p95RttMs", hasLat ? (double?)lat.P95RttMs : null, true);
            WriteJsonPropNullDouble(sb, "lastFirstRawMs", hasLat ? (double?)lat.LastFirstRawMs : null, true);
            WriteJsonPropNullDouble(sb, "lastTurnaroundEstMs", hasLat ? (double?)lat.LastTurnaroundEstMs : null, true);
            WriteJsonPropNullDouble(sb, "avgTurnaroundEstMs", hasLat ? (double?)lat.AvgTurnaroundEstMs : null, true);
            WriteJsonPropNullDouble(sb, "p95TurnaroundEstMs", hasLat ? (double?)lat.P95TurnaroundEstMs : null, true);
            WriteJsonPropNullDouble(sb, "lastFrameMs", hasLat ? (double?)lat.LastFrameMs : null, true);
            sb.Append("}");

            WriteJsonTelemetry(sb, snap);

            WriteJsonKey(sb, "cellsMv", true); sb.Append("[");
            if (snap.CellVoltagesMv != null)
            {
                for (int i = 0; i < snap.CellVoltagesMv.Length; i++)
                {
                    if (i > 0) sb.Append(",");
                    sb.Append(snap.CellVoltagesMv[i].ToString(CultureInfo.InvariantCulture));
                }
            }
            sb.Append("]");

            WriteJsonKey(sb, "temperaturesC", true); sb.Append("[");
            if (snap.TemperaturesC != null)
            {
                for (int i = 0; i < snap.TemperaturesC.Length; i++)
                {
                    if (i > 0) sb.Append(",");
                    WriteJsonDoubleVal(sb, snap.TemperaturesC[i]);
                }
            }
            sb.Append("]");

            WriteJsonKey(sb, "rawRegisters", true); sb.Append("{");
            List<string> regKeys = SortedKeys(snap.RawRegisters);
            for (int i = 0; i < regKeys.Count; i++)
            {
                WriteJsonPropLong(sb, regKeys[i], snap.RawRegisters[regKeys[i]], i > 0);
            }
            sb.Append("}");

            WriteJsonKey(sb, "rawBitmaps", true); sb.Append("{");
            List<string> bmpKeys = SortedKeys(snap.RawBitmaps);
            for (int i = 0; i < bmpKeys.Count; i++)
            {
                WriteJsonPropStr(sb, bmpKeys[i], snap.RawBitmaps[bmpKeys[i]], i > 0);
            }
            sb.Append("}");

            WriteJsonKey(sb, "extraFields", true); sb.Append("{");
            List<string> extKeys = SortedKeys(snap.ExtraFields);
            for (int i = 0; i < extKeys.Count; i++)
            {
                WriteJsonPropStr(sb, extKeys[i], snap.ExtraFields[extKeys[i]], i > 0);
            }
            sb.Append("}");

            WriteJsonKey(sb, "captures", true); sb.Append("[");
            bool firstRec = true;
            for (int i = 0; i < recs.Length; i++)
            {
                CaptureRecord r = recs[i];
                if (r == null) continue;
                if (!firstRec) sb.Append(",");
                firstRec = false;
                WriteJsonCaptureRecord(sb, r);
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static void WriteJsonCaptureRecord(StringBuilder sb, CaptureRecord r)
        {
            sb.Append("{");
            WriteJsonPropLong(sb, "sequenceId", r.SequenceId, false);
            WriteJsonPropLong(sb, "transactionId", r.TransactionId, true);
            WriteJsonPropStr(sb, "timestamp", r.Timestamp.ToString("o", CultureInfo.InvariantCulture), true);
            WriteJsonPropStr(sb, "direction", r.IsTx ? "TX" : "RX", true);
            WriteJsonPropBool(sb, "isTx", r.IsTx, true);
            WriteJsonPropStr(sb, "kind", r.Kind.ToString(), true);
            WriteJsonPropStr(sb, "protocolName", r.ProtocolName, true);
            WriteJsonPropLong(sb, "targetId", r.TargetId, true);
            WriteJsonPropLong(sb, "requestFunctionCode", r.RequestFunctionCode, true);
            WriteJsonPropLong(sb, "requestStartAddress", r.RequestStartAddress, true);
            WriteJsonPropLong(sb, "requestRegisterCount", r.RequestRegisterCount, true);
            WriteJsonPropStr(sb, "requestTag", r.RequestTag, true);
            WriteJsonKey(sb, "timing", true); sb.Append("{");
            WriteJsonPropDouble(sb, "txWireMs", r.Timing.TxWireMs, false);
            WriteJsonPropDouble(sb, "rttTotalMs", r.Timing.RttTotalMs, true);
            WriteJsonPropDouble(sb, "tFirstRawMs", r.Timing.TFirstRawMs, true);
            WriteJsonPropDouble(sb, "tTurnaroundEstMs", r.Timing.TTurnaroundEstMs, true);
            WriteJsonPropDouble(sb, "tFrameMs", r.Timing.TFrameMs, true);
            WriteJsonPropBool(sb, "hasResponse", r.Timing.HasResponse, true);
            sb.Append("}");
            WriteJsonPropStr(sb, "rawHex", FormatBytesHex(r.RawBytes), true);
            WriteJsonPropStr(sb, "txContextHex", FormatBytesHex(r.TxContextBytes), true);
            WriteJsonPropStr(sb, "summary", r.Summary, true);
            WriteJsonPropStr(sb, "errorReason", r.ErrorReason, true);
            sb.Append("}");
        }

        private static void WriteJsonTelemetry(StringBuilder sb, MasterTelemetrySnapshot s)
        {
            WriteJsonKey(sb, "telemetry", true); sb.Append("{");
            WriteJsonPropStr(sb, "protocolName", s.ProtocolName, false);
            WriteJsonPropNullInt(sb, "targetId", s.TargetId.HasValue ? (int?)s.TargetId.Value : null, true);
            WriteJsonPropStr(sb, "lastUpdatedUtc", s.LastUpdatedUtc.HasValue ? s.LastUpdatedUtc.Value.ToString("o", CultureInfo.InvariantCulture) : null, true);
            WriteJsonPropLong(sb, "successfulFrames", s.SuccessfulFrames, true);
            WriteJsonPropLong(sb, "exceptionFrames", s.ExceptionFrames, true);
            WriteJsonPropStr(sb, "serialNumber", s.SerialNumber, true);
            WriteJsonPropStr(sb, "firmwareVersion", s.FirmwareVersion, true);
            WriteJsonPropStr(sb, "hardwareVersion", s.HardwareVersion, true);
            WriteJsonPropStr(sb, "manufacturerName", s.ManufacturerName, true);
            WriteJsonPropStr(sb, "batteryModel", s.BatteryModel, true);
            WriteJsonPropNullDouble(sb, "voltage", s.Voltage, true); WriteJsonPropNullDouble(sb, "current", s.Current, true);
            WriteJsonPropNullDouble(sb, "temperature", s.Temperature, true); WriteJsonPropNullDouble(sb, "soc", s.SOC, true);
            WriteJsonPropNullDouble(sb, "soh", s.SOH, true); WriteJsonPropNullDouble(sb, "remainingCapacity", s.RemainingCapacity, true);
            WriteJsonPropNullDouble(sb, "fullCapacity", s.FullCapacity, true); WriteJsonPropNullDouble(sb, "maxChargeCurrent", s.MaxChargeCurrent, true);
            WriteJsonPropNullDouble(sb, "maxDischargeCurrent", s.MaxDischargeCurrent, true); WriteJsonPropNullDouble(sb, "cvVoltage", s.CVVoltage, true);
            WriteJsonPropNullDouble(sb, "cutoffVoltage", s.CutoffVoltage, true); WriteJsonPropNullInt(sb, "cycleCount", s.CycleCount, true);
            WriteJsonPropNullInt(sb, "cellCount", s.CellCount, true);
            WriteJsonPropNullBool(sb, "statusChargeEnable", s.StatusChargeEnable, true); WriteJsonPropNullBool(sb, "statusDischargeEnable", s.StatusDischargeEnable, true);
            WriteJsonPropNullBool(sb, "statusForceCharge", s.StatusForceCharge, true); WriteJsonPropNullBool(sb, "statusFullCharge", s.StatusFullCharge, true);
            WriteJsonPropNullBool(sb, "statusBalancing", s.StatusBalancing, true); WriteJsonPropNullBool(sb, "statusSleep", s.StatusSleep, true);
            WriteJsonPropNullBool(sb, "warnSingleOverVolt", s.WarnSingleOverVolt, true); WriteJsonPropNullBool(sb, "warnSingleUnderVolt", s.WarnSingleUnderVolt, true);
            WriteJsonPropNullBool(sb, "warnGlobalOverVolt", s.WarnGlobalOverVolt, true); WriteJsonPropNullBool(sb, "warnGlobalUnderVolt", s.WarnGlobalUnderVolt, true);
            WriteJsonPropNullBool(sb, "warnOverCurrent", s.WarnOverCurrent, true); WriteJsonPropNullBool(sb, "warnHighTemp", s.WarnHighTemp, true);
            WriteJsonPropNullBool(sb, "warnLowTemp", s.WarnLowTemp, true); WriteJsonPropNullBool(sb, "warnVoltDiff", s.WarnVoltDiff, true);
            WriteJsonPropNullBool(sb, "warnLowCapacity", s.WarnLowCapacity, true); WriteJsonPropNullBool(sb, "protOverVolt", s.ProtOverVolt, true);
            WriteJsonPropNullBool(sb, "protUnderVolt", s.ProtUnderVolt, true); WriteJsonPropNullBool(sb, "protOverCurrent", s.ProtOverCurrent, true);
            WriteJsonPropNullBool(sb, "protShortCircuit", s.ProtShortCircuit, true); WriteJsonPropNullBool(sb, "protHighTemp", s.ProtHighTemp, true);
            WriteJsonPropNullBool(sb, "protUnderTemp", s.ProtUnderTemp, true); WriteJsonPropNullBool(sb, "protSystemFault", s.ProtSystemFault, true);
            WriteJsonPropNullBool(sb, "protSoftStart", s.ProtSoftStart, true);
            sb.Append("}");
        }

        private static bool ContainsIgnoreCase(string source, string kw) { return !string.IsNullOrEmpty(source) && source.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0; }
        private static string FmtLat(bool hasSample, double val) { return (!hasSample || double.IsNaN(val) || double.IsInfinity(val)) ? "--" : val.ToString("F2", CultureInfo.InvariantCulture); }
        private static string FmtCsvDouble(double v) { return (double.IsNaN(v) || double.IsInfinity(v)) ? "" : v.ToString("F3", CultureInfo.InvariantCulture); }
        private static string FmtD(double? val, string fmt, string suffix) { return (!val.HasValue || double.IsNaN(val.Value) || double.IsInfinity(val.Value)) ? "--" : val.Value.ToString(fmt, CultureInfo.InvariantCulture) + (suffix ?? ""); }
        private static string FmtB(bool? val) { return val.HasValue ? (val.Value ? "是" : "否") : "--"; }
        private static string StrOrDash(string s) { return string.IsNullOrEmpty(s) ? "--" : EscapeMd(s); }
        private static void AppendMdKv(StringBuilder sb, string k, string v) { sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| {0} | {1} |", EscapeMd(k), EscapeMd(v))); }
        private static void AppendMdPair(StringBuilder sb, string k1, string v1, string k2, string v2) { sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| {0} | {1} | {2} | {3} |", EscapeMd(k1), v1, EscapeMd(k2), v2)); }
        private static string EscapeMd(string s) { return string.IsNullOrEmpty(s) ? "" : s.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " "); }
        private static string EscapeCsv(string s) { return s == null ? "" : ((s.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) >= 0) ? ("\"" + s.Replace("\"", "\"\"") + "\"") : s); }

        private static List<string> SortedKeys<T>(Dictionary<string, T> dict)
        {
            List<string> keys = dict != null ? new List<string>(dict.Keys) : new List<string>();
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            return keys;
        }

        private static void WriteJsonKey(StringBuilder sb, string key, bool comma) { if (comma) sb.Append(","); WriteJsonStrVal(sb, key); sb.Append(":"); }
        private static void WriteJsonPropStr(StringBuilder sb, string key, string val, bool comma) { WriteJsonKey(sb, key, comma); if (val == null) sb.Append("null"); else WriteJsonStrVal(sb, val); }
        private static void WriteJsonPropLong(StringBuilder sb, string key, long val, bool comma) { WriteJsonKey(sb, key, comma); sb.Append(val.ToString(CultureInfo.InvariantCulture)); }
        private static void WriteJsonPropBool(StringBuilder sb, string key, bool val, bool comma) { WriteJsonKey(sb, key, comma); sb.Append(val ? "true" : "false"); }
        private static void WriteJsonPropNullBool(StringBuilder sb, string key, bool? val, bool comma) { WriteJsonKey(sb, key, comma); sb.Append(val.HasValue ? (val.Value ? "true" : "false") : "null"); }
        private static void WriteJsonPropNullInt(StringBuilder sb, string key, int? val, bool comma) { WriteJsonKey(sb, key, comma); sb.Append(val.HasValue ? val.Value.ToString(CultureInfo.InvariantCulture) : "null"); }
        private static void WriteJsonPropDouble(StringBuilder sb, string key, double val, bool comma) { WriteJsonKey(sb, key, comma); WriteJsonDoubleVal(sb, val); }
        private static void WriteJsonPropNullDouble(StringBuilder sb, string key, double? val, bool comma) { WriteJsonKey(sb, key, comma); if (!val.HasValue) sb.Append("null"); else WriteJsonDoubleVal(sb, val.Value); }
        private static void WriteJsonDoubleVal(StringBuilder sb, double val) { if (double.IsNaN(val) || double.IsInfinity(val)) sb.Append("null"); else sb.Append(val.ToString("G17", CultureInfo.InvariantCulture)); }

        private static void WriteJsonStrVal(StringBuilder sb, string s)
        {
            if (s == null) { sb.Append("null"); return; }
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20)
                            sb.AppendFormat(CultureInfo.InvariantCulture, "\\u{0:x4}", (int)ch);
                        else
                            sb.Append(ch);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
