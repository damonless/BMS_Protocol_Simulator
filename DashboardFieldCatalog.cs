using System;
using System.Collections.Generic;
using System.Globalization;

namespace BMS_Protocol_Simulator
{
    public sealed class DashboardDetailRow { public string RowKey, Group, DisplayName, DisplayValue, RawRef; public bool IsUnsupported; public int SortOrder; }
    public sealed class DashboardTempEntry { public string RowKey, ProbeName, DisplayValue, StateText; public double ValueC; }

    public static class DashboardFieldCatalog
    {
        public static readonly string[] DetailGroups = new string[] {
            "全部分组", "状态与告警", "电压与电芯", "温度与热管理", "容量与循环", "配置与门限", "系统与身份", "原始寄存器"
        };

        private sealed class FieldMeta
        {
            public string Group, Name, Unit; public int Order;
            public FieldMeta(string g, string n, string u, int o) { Group = g; Name = n; Unit = u; Order = o; }
        }

        private static readonly Dictionary<string, FieldMeta> ExtraMeta = BuildExtraMeta();
        private static readonly Dictionary<string, int> GroupOrderMap = BuildGroupOrder();

        private static Dictionary<string, int> BuildGroupOrder()
        {
            Dictionary<string, int> m = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 1; i < DetailGroups.Length; i++) m[DetailGroups[i]] = i;
            return m;
        }

        private static Dictionary<string, FieldMeta> BuildExtraMeta()
        {
            Dictionary<string, FieldMeta> m = new Dictionary<string, FieldMeta>(StringComparer.Ordinal);
            string[] rows = new string[] {
                "MaxCellV_mV|电压与电芯|最高单体电压|mV|10", "MinCellV_mV|电压与电芯|最低单体电压|mV|11", "CellDiff_mV|电压与电芯|单体压差|mV|12", "DeltaCellV_mV|电压与电芯|单体压差|mV|12",
                "MaxCellNo|电压与电芯|最高电压电芯号||13", "MinCellNo|电压与电芯|最低电压电芯号||14", "EnvTemp_C|温度与热管理|环境温度|°C|20", "MosTemp1_C|温度与热管理|MOS1 温度|°C|21",
                "MosTemp2_C|温度与热管理|MOS2 温度|°C|22", "MosTemp3_C|温度与热管理|MOS3 温度|°C|23", "FetTemp_C|温度与热管理|FET(MOS)温度|°C|24", "MaxCellTemp_C|温度与热管理|最高单体温度|°C|25",
                "MinCellTemp_C|温度与热管理|最低单体温度|°C|26", "MaxTempNo|温度与热管理|最高温探头号||27", "MinTempNo|温度与热管理|最低温探头号||28", "NtcCount|温度与热管理|NTC 探头数|个|29",
                "HeatingOn|状态与告警|加热开启||15", "Charging|状态与告警|充电中||16", "Discharging|状态与告警|放电中||17", "ChgMosOn|状态与告警|充电 MOS 开启||18",
                "DisMosOn|状态与告警|放电 MOS 开启||19", "ChgCurrentLimitOn|状态与告警|充电限流开启||20", "TempSensorFault|状态与告警|温感故障||21", "ExtendedError|状态与告警|扩展错误码||22",
                "ChargeRemainMin|容量与循环|预计充满时间|min|30", "RunTimeToEmptySec|容量与循环|预计放空时间|s|31", "UsingCapacity_Wh|容量与循环|可用能量|Wh|32", "DesignCapacity_Ah|容量与循环|设计容量|Ah|33",
                "ProtocolVersion|系统与身份|协议版本||40", "ProtocolSignature|系统与身份|协议签名||41", "ProtocolType|系统与身份|协议类型||42", "BatteryChemistry|系统与身份|电芯化学体系||43",
                "BoxNumber|系统与身份|并联箱号||44", "Status0074Format|系统与身份|0x0074 格式||45", "InvalidSentinelRegs|系统与身份|无效寄存器列表||46", "SignedSentinelCollision|系统与身份|有符号0xFFFF碰撞||47",
                "Pylon60_PackCount|系统与身份|并联电池包数|包|50", "Pylon60_Barcode1|系统与身份|Pack1 条形码||51", "Pylon61_Volt_mV|电压与电芯|系统总压(61H)|mV|52", "Pylon61_Curr_A|电压与电芯|系统电流(61H)|A|53",
                "Pylon61_SOC_Pct|容量与循环|系统 SOC(61H)|%|54", "Pylon61_AvgCycles|容量与循环|平均循环次数|次|55", "Pylon61_MaxCycles|容量与循环|最大循环次数|次|56", "Pylon61_AvgSOH_Pct|容量与循环|平均 SOH|%|57",
                "Pylon61_MinSOH_Pct|容量与循环|最低 SOH|%|58", "Pylon61_MaxCellV_mV|电压与电芯|61H 最高单芯电压|mV|59", "Pylon61_MaxCellV_Mod|电压与电芯|最高单芯定位||60", "Pylon61_MinCellV_mV|电压与电芯|61H 最低单芯电压|mV|61",
                "Pylon61_MinCellV_Mod|电压与电芯|最低单芯定位||62", "Pylon61_AvgCellTemp_C|温度与热管理|平均电芯温度|°C|63", "Pylon61_MaxCellTemp_C|温度与热管理|最高电芯温度(61H)|°C|64", "Pylon61_MaxCellTemp_Mod|温度与热管理|最高电芯温定位||65",
                "Pylon61_MinCellTemp_C|温度与热管理|最低电芯温度(61H)|°C|66", "Pylon61_MinCellTemp_Mod|温度与热管理|最低电芯温定位||67", "Pylon61_AvgMosTemp_C|温度与热管理|平均 MOS 温度|°C|68", "Pylon61_MaxMosTemp_C|温度与热管理|最高 MOS 温度|°C|69",
                "Pylon61_MaxMosTemp_Mod|温度与热管理|最高 MOS 温定位||70", "Pylon61_MinMosTemp_C|温度与热管理|最低 MOS 温度|°C|71", "Pylon61_MinMosTemp_Mod|温度与热管理|最低 MOS 温定位||72", "Pylon61_AvgBmsTemp_C|温度与热管理|平均 BMS 温度|°C|73",
                "Pylon61_MaxBmsTemp_C|温度与热管理|最高 BMS 温度|°C|74", "Pylon61_MaxBmsTemp_Mod|温度与热管理|最高 BMS 温定位||75", "Pylon61_MinBmsTemp_C|温度与热管理|最低 BMS 温度|°C|76", "Pylon61_MinBmsTemp_Mod|温度与热管理|最低 BMS 温定位||77",
                "Pylon62_TempDiffWarn|状态与告警|单芯温差一致性告警||78", "Pylon62_InternalCommErr|状态与告警|内部通信故障||79", "Pylon44_ChgCurrAlarm|状态与告警|44H 充流告警码||80", "Pylon44_ModVoltAlarm|状态与告警|44H 模块压告警码||81",
                "Pylon44_DisCurrAlarm|状态与告警|44H 放流告警码||82", "Pylon64_ShutdownAck|系统与身份|关机指令应答||83", "Pylon96_MainlineVer|系统与身份|主线版本号||84", "JbdCallbackId|系统与身份|JBD 回调 ID||90",
                "Jbd00_ChipScheme|系统与身份|AFE 芯片方案||91", "Jbd03_ProdDate|系统与身份|生产日期||92", "Jbd03_HumidityPct|温度与热管理|箱体湿度|%|93", "Jbd03_BalanceCurr_mA|电压与电芯|均衡电流|mA|94",
                "JbdFA_BmsCode|系统与身份|JBD BMS 编码||95", "JbdFA_WriteAck|系统与身份|写参数确认||96", "JbdF6_CellIR_mOhm|电压与电芯|电芯内阻串(mΩ)||97"
            };
            for (int i = 0; i < rows.Length; i++) { string[] p = rows[i].Split('|'); m[p[0]] = new FieldMeta(p[1], p[2], p[3], int.Parse(p[4], CultureInfo.InvariantCulture)); }
            return m;
        }

        public static string FormatPylonModuleCode(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "--";
            string s = raw.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            ushort code;
            if (!ushort.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code)) return raw;
            if (code == 0xFFFF) return "未支持(0xFFFF)";
            byte hi = (byte)(code >> 8), lo = (byte)(code & 0xFF);
            if (hi == 0 && lo >= 0x12 && (lo >> 4) <= 7 && (lo & 0x0F) >= 2) return string.Format(CultureInfo.InvariantCulture, "组{0}·包{1} (0x{2:X4})", lo >> 4, lo & 0x0F, code);
            if (hi == 0) return string.Format(CultureInfo.InvariantCulture, "单组·包{0} (0x{1:X4})", lo, code);
            return string.Format(CultureInfo.InvariantCulture, "组{0}·包{1} (0x{2:X4})", hi, lo, code);
        }

        public static List<DashboardDetailRow> BuildDetailRows(MasterTelemetrySnapshot snap)
        {
            List<DashboardDetailRow> list = new List<DashboardDetailRow>();
            if (snap == null) return list;
            string protoKey = ProtocolRegisterMaps.NormalizeProtocolKey(snap.ProtocolName);
            if (snap.RawBitmaps != null) foreach (KeyValuePair<string, string> kv in snap.RawBitmaps) list.Add(TranslateBitmap(kv.Key, kv.Value, snap.ProtocolName));
            if (snap.ExtraFields != null) foreach (KeyValuePair<string, string> kv in snap.ExtraFields) list.Add(TranslateExtra(kv.Key, kv.Value));
            if (snap.RawRegisters != null) foreach (KeyValuePair<string, ushort> kv in snap.RawRegisters) list.Add(TranslateRegister(kv.Key, kv.Value, snap.ProtocolName, protoKey));
            list.Sort(CompareDetailRows);
            return list;
        }

        private static int CompareDetailRows(DashboardDetailRow a, DashboardDetailRow b)
        {
            int ga = GroupOrderMap.ContainsKey(a.Group) ? GroupOrderMap[a.Group] : 99, gb = GroupOrderMap.ContainsKey(b.Group) ? GroupOrderMap[b.Group] : 99;
            if (ga != gb) return ga.CompareTo(gb);
            if (a.SortOrder != b.SortOrder) return a.SortOrder.CompareTo(b.SortOrder);
            int c = string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            return c != 0 ? c : string.Compare(a.RowKey, b.RowKey, StringComparison.OrdinalIgnoreCase);
        }

        private static DashboardDetailRow TranslateBitmap(string key, string rawVal, string protoName)
        {
            string val = rawVal ?? "", desc = val, hex = val.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? val.Substring(2) : val;
            uint u32;
            if (uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out u32))
            {
                ushort addr;
                if (key.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && ushort.TryParse(key.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out addr)) desc = ProtocolRegisterMaps.FormatModbusRegisterSemantic(protoName, 0, addr, (ushort)u32, (short)u32);
                else if (key == "Pylon62_Alarm1") desc = ProtocolRegisterMaps.FormatPylon62Alarm1((byte)u32);
                else if (key == "Pylon62_Alarm2") desc = ProtocolRegisterMaps.FormatPylon62Alarm2((byte)u32);
                else if (key == "Pylon62_Protect1") desc = ProtocolRegisterMaps.FormatPylon62Protect1((byte)u32);
                else if (key == "Pylon62_Protect2") desc = ProtocolRegisterMaps.FormatPylon62Protect2((byte)u32);
                else if (key == "Pylon63_Status") desc = ProtocolRegisterMaps.FormatPylon63Status((byte)u32);
                else if (key == "Pylon92_Status") desc = ProtocolRegisterMaps.FormatPylon92Status((byte)u32);
                else if (key == "Pylon44_Status1") desc = ProtocolRegisterMaps.FormatPylon44Status1((byte)u32);
                else if (key == "Pylon44_Status2") desc = ProtocolRegisterMaps.FormatPylon44Status2((byte)u32);
                else if (key == "Pylon44_Status3") desc = ProtocolRegisterMaps.FormatPylon44Status3((byte)u32);
                else if (key == "Jbd03_Prot") desc = ProtocolRegisterMaps.FormatJbdProtBits((ushort)u32);
                else if (key == "Jbd03_Alarm") desc = ProtocolRegisterMaps.FormatJbdAlarmBits((ushort)u32);
                else if (key == "Jbd03_Fet") desc = ProtocolRegisterMaps.FormatJbdFetBits((byte)u32);
                else if (key == "Jbd03_Balance") desc = FormatJbdBalanceCells(u32);
                else desc = string.Format(CultureInfo.InvariantCulture, "状态位图 ({0})", val);
            }
            return new DashboardDetailRow { RowKey = "B:" + key, Group = "状态与告警", DisplayName = "位图 " + key, DisplayValue = desc, RawRef = key + "=" + val, IsUnsupported = false, SortOrder = 5 };
        }

        private static string FormatJbdBalanceCells(uint mask)
        {
            if (mask == 0) return "0x00000000 (无均衡)";
            List<string> cells = new List<string>();
            for (int i = 0; i < 32; i++) if ((mask & (1u << i)) != 0) cells.Add("#" + (i + 1));
            return string.Format(CultureInfo.InvariantCulture, "均衡开启: {0}", string.Join(", ", cells.ToArray()));
        }

        private static DashboardDetailRow TranslateExtra(string key, string rawVal)
        {
            string val = rawVal ?? "";
            bool isUnsup = string.Equals(val, "0xFFFF", StringComparison.OrdinalIgnoreCase) || string.Equals(val, "0xFF", StringComparison.OrdinalIgnoreCase)
                || (key.StartsWith("Ntc", StringComparison.Ordinal) && key.EndsWith("_C", StringComparison.Ordinal) && string.Equals(val, "0x0000", StringComparison.OrdinalIgnoreCase));
            if (key.StartsWith("Pylon47_", StringComparison.Ordinal))
            {
                string sub = key.Substring(8);
                int idx47 = Array.IndexOf(new string[] { "CellOV_mV", "CellUVAlarm_mV", "CellUVProt_mV", "ChgHT_C", "ChgLT_C", "MaxChgI_A", "BatOV_mV", "BatUVAlarm_mV", "BatUVProt_mV", "DisHT_C", "DisLT_C", "MaxDisI_A" }, sub);
                return new DashboardDetailRow { RowKey = "E:" + key, Group = "配置与门限", DisplayName = idx47 >= 0 ? ProtocolRegisterMaps.Pylon47ParamNames[idx47] : sub, DisplayValue = isUnsup ? "未支持(" + val + ")" : val, RawRef = key + "=" + val, IsUnsupported = isUnsup, SortOrder = 10 + Math.Max(0, idx47) };
            }
            if (key.StartsWith("JbdAA_", StringComparison.Ordinal)) return new DashboardDetailRow { RowKey = "E:" + key, Group = "状态与告警", DisplayName = "保护统计 " + key.Substring(6), DisplayValue = val + " 次", RawRef = key + "=" + val, IsUnsupported = false, SortOrder = 80 };
            FieldMeta meta;
            if (ExtraMeta.TryGetValue(key, out meta))
            {
                string disp = isUnsup ? "未支持(" + val + ")" : (key.EndsWith("_Mod", StringComparison.Ordinal) ? FormatPylonModuleCode(val) : (val == "true" ? "是" : (val == "false" ? "否" : (string.IsNullOrEmpty(meta.Unit) ? val : val + " " + meta.Unit))));
                return new DashboardDetailRow { RowKey = "E:" + key, Group = meta.Group, DisplayName = meta.Name, DisplayValue = disp, RawRef = key + "=" + val, IsUnsupported = isUnsup, SortOrder = meta.Order };
            }
            return FormatFallbackExtraField(key, val, isUnsup);
        }

        private static DashboardDetailRow FormatFallbackExtraField(string key, string val, bool isUnsup)
        {
            string grp = "系统与身份", unit = "";
            if (key.EndsWith("_mV", StringComparison.Ordinal)) { grp = "电压与电芯"; unit = "mV"; }
            else if (key.EndsWith("_C", StringComparison.Ordinal)) { grp = "温度与热管理"; unit = "°C"; }
            else if (key.EndsWith("_A", StringComparison.Ordinal)) { grp = "电压与电芯"; unit = "A"; }
            else if (key.EndsWith("_Pct", StringComparison.Ordinal)) { grp = "容量与循环"; unit = "%"; }
            else if (key.EndsWith("_mA", StringComparison.Ordinal)) { grp = "电压与电芯"; unit = "mA"; }
            else if (key.EndsWith("_Wh", StringComparison.Ordinal)) { grp = "容量与循环"; unit = "Wh"; }
            else if (key.EndsWith("_mOhm", StringComparison.Ordinal)) { grp = "电压与电芯"; unit = "mΩ"; }
            string disp = isUnsup ? "未支持(" + val + ")" : (val == "true" ? "是" : (val == "false" ? "否" : (string.IsNullOrEmpty(unit) ? val : val + " " + unit)));
            return new DashboardDetailRow { RowKey = "E:" + key, Group = grp, DisplayName = key, DisplayValue = disp, RawRef = key + "=" + val, IsUnsupported = isUnsup, SortOrder = 200 };
        }

        private static DashboardDetailRow TranslateRegister(string key, ushort v, string protoName, string protoKey)
        {
            string rawRef = string.Format(CultureInfo.InvariantCulture, "{0}=0x{1:X4} ({1})", key, v), dispName = "寄存器 " + key, dispVal = string.Format(CultureInfo.InvariantCulture, "0x{0:X4} (有符号: {1})", v, (short)v);
            bool isUnsup = false; ushort addr; int idx;
            if (key.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && ushort.TryParse(key.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out addr))
            {
                dispVal = ProtocolRegisterMaps.FormatModbusRegisterSemantic(protoName, 0, addr, v, (short)v);
                if (protoKey == "SHENGYANG" && v == 0xFFFF && !(addr == 0x1001 || addr == 0x1003 || addr == 0x1004 || addr == 0x1010 || addr == 0x1011 || addr == 0x1012)) isUnsup = true;
                if (protoKey == "VOLTRONIC" && addr >= 0x0026 && addr <= 0x002F && (v == 0x0000 || v == 0xFFFF)) isUnsup = true;
            }
            else if (key.StartsWith("Pylon47_", StringComparison.Ordinal) && int.TryParse(key.Substring(8), NumberStyles.Integer, CultureInfo.InvariantCulture, out idx) && idx >= 1 && idx <= ProtocolRegisterMaps.Pylon47ParamNames.Length)
            { dispName = "47H " + ProtocolRegisterMaps.Pylon47ParamNames[idx - 1]; isUnsup = (v == 0xFFFF && idx != 6 && idx != 12); dispVal = isUnsup ? "未支持(0xFFFF)" : string.Format(CultureInfo.InvariantCulture, "0x{0:X4} ({0})", v); }
            else if (key.StartsWith("JbdAA_", StringComparison.Ordinal) && int.TryParse(key.Substring(6), NumberStyles.Integer, CultureInfo.InvariantCulture, out idx) && idx >= 0 && idx < ProtocolRegisterMaps.JbdAaCounterNames.Length)
            { dispName = "0xAA " + ProtocolRegisterMaps.JbdAaCounterNames[idx]; dispVal = v.ToString(CultureInfo.InvariantCulture) + " 次"; }
            return new DashboardDetailRow { RowKey = "R:" + key, Group = "原始寄存器", DisplayName = dispName, DisplayValue = dispVal, RawRef = rawRef, IsUnsupported = isUnsup, SortOrder = 300 };
        }

        public static List<DashboardTempEntry> BuildTemperatureEntries(MasterTelemetrySnapshot snap)
        {
            List<DashboardTempEntry> list = new List<DashboardTempEntry>();
            if (snap == null) return list;
            string protoKey = ProtocolRegisterMaps.NormalizeProtocolKey(snap.ProtocolName);
            if (snap.TemperaturesC != null)
            {
                string[] syNames = new string[] { "最高单体温度", "最低单体温度", "FET(MOS)温度" };
                for (int i = 0; i < snap.TemperaturesC.Length; i++)
                    AddTempEntry(list, "T" + (i + 1).ToString("D3", CultureInfo.InvariantCulture), (protoKey == "SHENGYANG" && i < syNames.Length) ? syNames[i] : ("NTC #" + (i + 1).ToString(CultureInfo.InvariantCulture)), snap.TemperaturesC[i]);
            }
            if (snap.ExtraFields == null || snap.ExtraFields.Count == 0) return list;
            if (protoKey == "SHENGYANG") AppendExtraTemp(list, snap.ExtraFields, "EnvTemp_C", "环境温度", null);
            else if (protoKey == "CVTE") { AppendExtraTemp(list, snap.ExtraFields, "EnvTemp_C", "环境温度", null); AppendExtraTemp(list, snap.ExtraFields, "MosTemp1_C", "MOS1 温度", null); AppendExtraTemp(list, snap.ExtraFields, "MosTemp2_C", "MOS2 温度", null); AppendExtraTemp(list, snap.ExtraFields, "MosTemp3_C", "MOS3 温度", null); AppendExtraTemp(list, snap.ExtraFields, "MaxCellTemp_C", "最高单体温度", null); AppendExtraTemp(list, snap.ExtraFields, "MinCellTemp_C", "最低单体温度", null); }
            else if (protoKey == "PYLONTECH") { AppendExtraTemp(list, snap.ExtraFields, "Pylon61_AvgCellTemp_C", "61H 电芯均温", null); AppendExtraTemp(list, snap.ExtraFields, "Pylon61_MaxCellTemp_C", "61H 最高电芯温", "Pylon61_MaxCellTemp_Mod"); AppendExtraTemp(list, snap.ExtraFields, "Pylon61_MinCellTemp_C", "61H 最低电芯温", "Pylon61_MinCellTemp_Mod"); AppendExtraTemp(list, snap.ExtraFields, "Pylon61_AvgMosTemp_C", "61H MOS 均温", null); AppendExtraTemp(list, snap.ExtraFields, "Pylon61_MaxMosTemp_C", "61H 最高 MOS 温", "Pylon61_MaxMosTemp_Mod"); AppendExtraTemp(list, snap.ExtraFields, "Pylon61_MinMosTemp_C", "61H 最低 MOS 温", "Pylon61_MinMosTemp_Mod"); AppendExtraTemp(list, snap.ExtraFields, "Pylon61_AvgBmsTemp_C", "61H BMS 均温", null); AppendExtraTemp(list, snap.ExtraFields, "Pylon61_MaxBmsTemp_C", "61H 最高 BMS 温", "Pylon61_MaxBmsTemp_Mod"); AppendExtraTemp(list, snap.ExtraFields, "Pylon61_MinBmsTemp_C", "61H 最低 BMS 温", "Pylon61_MinBmsTemp_Mod"); }
            return list;
        }

        private static void AppendExtraTemp(List<DashboardTempEntry> list, Dictionary<string, string> extra, string key, string label, string modKey)
        {
            string raw, modRaw; double v;
            if (!extra.TryGetValue(key, out raw) || string.IsNullOrEmpty(raw) || string.Equals(raw, "0xFFFF", StringComparison.OrdinalIgnoreCase) || !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return;
            if (!string.IsNullOrEmpty(modKey) && extra.TryGetValue(modKey, out modRaw) && !string.Equals(modRaw, "0xFFFF", StringComparison.OrdinalIgnoreCase)) label = label + " [" + FormatPylonModuleCode(modRaw) + "]";
            AddTempEntry(list, "TE:" + key, label, v);
        }

        private static void AddTempEntry(List<DashboardTempEntry> list, string rowKey, string name, double t)
        {
            bool invalid = double.IsNaN(t) || double.IsInfinity(t);
            list.Add(new DashboardTempEntry { RowKey = rowKey, ProbeName = name, ValueC = t, DisplayValue = invalid ? "--" : t.ToString("F1", CultureInfo.InvariantCulture), StateText = invalid ? "无效" : ((t >= 60.0) ? "偏高" : ((t <= 0.0) ? "偏低" : "正常")) });
        }

        public static string FmtMs(double v, string fmt) { return (double.IsNaN(v) || double.IsInfinity(v)) ? "--" : v.ToString(fmt, CultureInfo.InvariantCulture); }
        public static string FormatNullableDouble(double? value, string format, string suffix) { return (!value.HasValue || double.IsNaN(value.Value) || double.IsInfinity(value.Value)) ? "--" : value.Value.ToString(string.IsNullOrEmpty(format) ? "F2" : format, CultureInfo.InvariantCulture) + (suffix ?? ""); }

        public static string FormatLatencyLine(LatencyStatsSnapshot latency)
        {
            if (latency.SampleCount <= 0) return "样本: 0 | 总往返 RTT_total: -- | 首字节 T_first_raw: -- | 从机周转 T_turnaround_est: -- | 帧宽 T_frame: --";
            return string.Format(CultureInfo.InvariantCulture, "样本:{0} | 总往返 RTT_total:{1}ms(均{2}/P95 {3}) | 首字节 T_first_raw:{4}ms | 从机周转 T_turnaround_est:{5}ms | 帧宽 T_frame:{6}ms",
                latency.SampleCount, FmtMs(latency.LastRttMs, "F1"), FmtMs(latency.AvgRttMs, "F1"), FmtMs(latency.P95RttMs, "F1"), FmtMs(latency.LastFirstRawMs, "F1"), FmtMs(latency.LastTurnaroundEstMs, "F1"), FmtMs(latency.LastFrameMs, "F1"));
        }

        public static string BuildCompatLatencySummary(LatencyStatsSnapshot lat)
        {
            if (lat.SampleCount <= 0) return "样本数: 0 (窗: 0/512)  |  首字节 T_first_raw: -- ms  |  帧宽 T_frame: -- ms | 总往返 RTT_total (最新/最小/平均/最大/P95): -- / -- / -- / -- / -- ms | 从机周转 T_turnaround_est (最新/平均/P95): -- / -- / -- ms";
            return string.Format(CultureInfo.InvariantCulture, "样本数: {0} (窗: {1}/512)  |  首字节 T_first_raw: {2} ms  |  帧宽 T_frame: {3} ms | 总往返 RTT_total (最新/最小/平均/最大/P95): {4} / {5} / {6} / {7} / {8} ms | 从机周转 T_turnaround_est (最新/平均/P95): {9} / {10} / {11} ms",
                lat.SampleCount, lat.WindowCount, FmtMs(lat.LastFirstRawMs, "F2"), FmtMs(lat.LastFrameMs, "F2"), FmtMs(lat.LastRttMs, "F2"), FmtMs(lat.MinRttMs, "F2"), FmtMs(lat.AvgRttMs, "F2"), FmtMs(lat.MaxRttMs, "F2"), FmtMs(lat.P95RttMs, "F2"), FmtMs(lat.LastTurnaroundEstMs, "F2"), FmtMs(lat.AvgTurnaroundEstMs, "F2"), FmtMs(lat.P95TurnaroundEstMs, "F2"));
        }

        public static string BuildCompatSummaryIdentity(MasterTelemetrySnapshot s)
        {
            if (s == null || !s.HasAnyTelemetry)
                return string.Format(CultureInfo.InvariantCulture, "协议: {0}  |  ID: {1}  |  成功帧: {2}  |  异常帧: {3} | SN: --  |  FW: --  |  HW: -- | 厂商/型号: -- / --  |  串数: -- | 总压: --  |  电流: --  |  温度: --  |  SOC: --  |  SOH: -- | 状态: 无遥测数据  |  充/放使能: -- / --  |  告警: --  |  保护: --",
                    (s != null && !string.IsNullOrEmpty(s.ProtocolName)) ? s.ProtocolName : "--", (s != null && s.TargetId.HasValue) ? s.TargetId.Value.ToString(CultureInfo.InvariantCulture) : "--", s != null ? s.SuccessfulFrames : 0, s != null ? s.ExceptionFrames : 0);
            List<string> prots, warns; GetActiveIssueNames(s, out prots, out warns);
            return string.Format(CultureInfo.InvariantCulture, "协议: {0}  |  ID: {1}  |  成功帧: {2}  |  异常帧: {3} | SN: {4}  |  FW: {5}  |  HW: {6} | 厂商/型号: {7} / {8}  |  串数: {9} | 总压: {10}  |  电流: {11}  |  温度: {12}  |  SOC: {13}  |  SOH: {14} | 状态: {15}  |  充/放使能: {16} / {17}  |  告警: {18}  |  保护: {19}",
                string.IsNullOrEmpty(s.ProtocolName) ? "--" : s.ProtocolName, s.TargetId.HasValue ? s.TargetId.Value.ToString(CultureInfo.InvariantCulture) : "--", s.SuccessfulFrames, s.ExceptionFrames,
                string.IsNullOrEmpty(s.SerialNumber) ? "--" : s.SerialNumber, string.IsNullOrEmpty(s.FirmwareVersion) ? "--" : s.FirmwareVersion, string.IsNullOrEmpty(s.HardwareVersion) ? "--" : s.HardwareVersion,
                string.IsNullOrEmpty(s.ManufacturerName) ? "--" : s.ManufacturerName, string.IsNullOrEmpty(s.BatteryModel) ? "--" : s.BatteryModel, s.CellCount.HasValue ? s.CellCount.Value.ToString(CultureInfo.InvariantCulture) + "S" : "--",
                FormatNullableDouble(s.Voltage, "F2", "V"), FormatNullableDouble(s.Current, "F2", "A"), FormatNullableDouble(s.Temperature, "F1", "℃"), FormatNullableDouble(s.SOC, "F1", "%"), FormatNullableDouble(s.SOH, "F0", "%"),
                prots.Count > 0 ? "保护跳闸" : (warns.Count > 0 ? "存在告警" : "正常"), s.StatusChargeEnable.HasValue ? (s.StatusChargeEnable.Value ? "开" : "关") : "--", s.StatusDischargeEnable.HasValue ? (s.StatusDischargeEnable.Value ? "开" : "关") : "--", warns.Count, prots.Count);
        }

        public static void GetActiveIssueNames(MasterTelemetrySnapshot s, out List<string> prots, out List<string> warns)
        {
            prots = new List<string>(); warns = new List<string>();
            if (s == null) return;
            if (s.ProtOverVolt == true) prots.Add("过压保护"); if (s.ProtUnderVolt == true) prots.Add("欠压保护"); if (s.ProtOverCurrent == true) prots.Add("过流保护"); if (s.ProtShortCircuit == true) prots.Add("短路保护");
            if (s.ProtHighTemp == true) prots.Add("过温保护"); if (s.ProtUnderTemp == true) prots.Add("欠温保护"); if (s.ProtSystemFault == true) prots.Add("系统故障"); if (s.ProtSoftStart == true) prots.Add("软起动失败");
            if (s.WarnSingleOverVolt == true) warns.Add("单体过压"); if (s.WarnSingleUnderVolt == true) warns.Add("单体欠压"); if (s.WarnGlobalOverVolt == true) warns.Add("总压过压"); if (s.WarnGlobalUnderVolt == true) warns.Add("总压欠压");
            if (s.WarnOverCurrent == true) warns.Add("过流告警"); if (s.WarnHighTemp == true) warns.Add("高温告警"); if (s.WarnLowTemp == true) warns.Add("低温告警"); if (s.WarnVoltDiff == true) warns.Add("压差过大"); if (s.WarnLowCapacity == true) warns.Add("低电量告警");
        }
    }
}
