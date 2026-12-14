using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BMS_Protocol_Simulator
{
    public static class ProtocolRegisterMaps
    {
        private static readonly string[] Shengyang1005Labels = new string[] {
            "单体OV", "单体UV", "总压OV", "总压UV", "充OC", "放OC",
            "充HT", "充LT", "放HT", "放LT", "环境/MOS HT", "低SOC"
        };
        private static readonly string[] Shengyang1006Labels = new string[] {
            "单体OV", "单体UV", "总压OV", "总压UV", "短路", "过流", "充HT", "充LT", "放HT", "放LT"
        };
        private static readonly string[] Shengyang1007Labels = new string[] {
            "系统故障", "温感故障", null, null, null, null, null, null,
            "充电中", "放电中", "充MOS开", "放MOS开", "充电限流开"
        };
        private static readonly string[] CommonStatusLabels = new string[] {
            null, null, "错误有效", "均衡", "休眠", "放使能", "充使能",
            null, null, null, null, null, "强充"
        };
        private static readonly string[] Cvte0027Labels = new string[] {
            "过压", "欠压", "过流", "短路", "过温", "欠温", "系统故障(压差)", "系统故障", "软起失败"
        };
        private static readonly string[] Cvte0028Labels = new string[] {
            "过压", "欠压", "过流", "高温", "低温", "压差大",
            "保留", "保留", "保留", "保留", "保留", "保留", "保留", "保留", "保留", "保留"
        };
        private static readonly string[] Growatt0014Labels = new string[] {
            "过流", "短路", "过压", "欠压", "过温", "过温", "欠温", "欠温",
            "软起失败", "系统故障", "压差过大", "过流", "过温", "过温", "欠温"
        };
        private static readonly string[] Growatt0022Labels = new string[] {
            "单体OV", "单体UV", "总压OV", "总压UV", "放OC", "充OC", "高温", "低温",
            "高温", "低温", "高温", "高温", "低温", "低电量"
        };
        private static readonly string[] Voltronic0060Names = new string[] {
            "总压OV", "总压UV", "单体OV", "单体UV", "充OC", "放OC", "充温", "放温", "环温", "MOS温"
        };
        private static readonly string[] Voltronic0074Labels = new string[] {
            null, null, null, "满充请求", null, "强充", "放使能", "充使能"
        };
        private static readonly string[] Pylon62Alarm1Labels = new string[] {
            "单芯压差", "MOS高温", "单芯低温", "单芯高温", "单体UV", "单体OV", "总压UV", "总压OV"
        };
        private static readonly string[] Pylon62Alarm2Labels = new string[] {
            null, null, null, null, "内部通信错", "放OC", "充OC", "单芯温差一致性"
        };
        private static readonly string[] Pylon62Prot1Labels = new string[] {
            null, "MOS过温", "单芯低温", "单芯高温", "单体UV", "单体OV", "总压UV", "总压OV"
        };
        private static readonly string[] Pylon62Prot2Labels = new string[] {
            null, null, null, "系统故障", null, "放OC", "充OC", null
        };
        private static readonly string[] Pylon63StatusLabels = new string[] {
            null, null, null, null, "满充", "强充", "放使能", "充使能"
        };
        private static readonly string[] Pylon92StatusLabels = new string[] {
            null, null, null, "满充", "强充2", "强充1", "放使能", "充使能"
        };
        private static readonly string[] Pylon44St1Labels = new string[] {
            "过压保护", "单体UV保护", "充OC保护", null, "放OC保护", "放电温保护", "充电温保护", "总压UV保护"
        };
        private static readonly string[] Pylon44St2Labels = new string[] {
            null, "充使能", "放使能", "有效标志", null, null, null, null
        };
        private static readonly string[] Pylon44St3Labels = new string[] {
            null, null, null, "满充", null, null, "放电中", "充电中"
        };
        private static readonly string[] JbdProtLabels = new string[] {
            "单体OV", "单体UV", "整组OV", "整组UV", "充HT", "充LT", "放HT", "放LT",
            "充OC", "放OC", "短路", "前端IC错", "软件锁MOS", "充MOS击穿", "放MOS击穿", "保留"
        };
        private static readonly string[] JbdAlarmLabels = new string[] {
            "单体OV", "单体UV", "整组OV", "整组UV", "充HT", "充LT", "放HT", "放LT",
            "充OC", "放OC", "压差大", "低电量"
        };
        private static readonly string[] JbdFetLabels = new string[] {
            "充MOS开", "放MOS开", "限流开", "加热开", null, null, null, "大倍率(0.1A/Ah)"
        };

        public static readonly string[] Pylon47ParamNames = new string[] {
            "单体过压门限(mV)", "单体欠压告警(mV)", "单体欠压保护(mV)", "充电高温门限(°C)",
            "充电低温门限(°C)", "最大充电电流(A)", "总压过压门限(mV)", "总压欠压告警(mV)",
            "总压欠压保护(mV)", "放电高温门限(°C)", "放电低温门限(°C)", "最大放电电流(A)"
        };

        public static readonly string[] JbdAaCounterNames = new string[] {
            "短路保护次数", "充电过流次数", "放电过流次数", "整组过压次数", "整组欠压次数", "充电高温次数",
            "充电低温次数", "放电高温次数", "放电低温次数", "单体过压次数", "单体欠压次数", "系统重启次数"
        };

        public static string NormalizeProtocolKey(string protocolName)
        {
            if (string.IsNullOrEmpty(protocolName)) return "";
            string u = protocolName.ToUpperInvariant();
            if (u.Contains("CVTE")) return "CVTE";
            if (u.Contains("GROWATT")) return "GROWATT";
            if (u.Contains("VOLTRONIC")) return "VOLTRONIC";
            if (u.Contains("PYLON")) return "PYLONTECH";
            if (u.Contains("SHENGYANG") || u.Contains("LIB_MODBUS") || u.Contains("LIBMODBUS")) return "SHENGYANG";
            if (u.Contains("JBD")) return "JBD";
            return "";
        }

        public static string FormatBitFlags(uint val, string[] labels, string zeroText)
        {
            if (val == 0) return zeroText;
            string hexFmt = (labels != null && labels.Length <= 8 && val <= 0xFF) ? "0x{0:X2}" : "0x{0:X4}";
            List<string> bits = new List<string>();
            if (labels != null)
            {
                for (int i = 0; i < labels.Length && i < 32; i++)
                {
                    if ((val & (1u << i)) != 0 && !string.IsNullOrEmpty(labels[i]))
                        bits.Add(string.Format("{0}(Bit{1})", labels[i], i));
                }
            }
            if (bits.Count == 0) return string.Format(hexFmt + " (保留位)", val);
            return string.Format(hexFmt + " ({1})", val, string.Join("|", bits.ToArray()));
        }

        public static string GetModbusExceptionDescription(byte errCode)
        {
            switch (errCode)
            {
                case 0x01: return "非法功能码 (Illegal Function)";
                case 0x02: return "非法数据地址 (Illegal Data Address)";
                case 0x03: return "非法数据值/非法数据操作 (Illegal Data Value)";
                case 0x04: return "从机设备故障 (Slave Device Failure)";
                default: return "错误码: 0x" + errCode.ToString("X2");
            }
        }

        private static string DecodeAsciiWord(ushort uVal)
        {
            byte hi = (byte)(uVal >> 8);
            byte lo = (byte)(uVal & 0xFF);
            char c1 = (hi >= 0x20 && hi <= 0x7E) ? (char)hi : '.';
            char c2 = (lo >= 0x20 && lo <= 0x7E) ? (char)lo : '.';
            return new string(new char[] { c1, c2 });
        }

        private static string FormatCommonStatusWord(string title, ushort uVal)
        {
            uint mode = uVal & 0x03u;
            string modeStr = mode == 0 ? "软起" : (mode == 1 ? "待机" : (mode == 2 ? "充电" : "放电"));
            uint highBits = (uint)(uVal & ~0x0003);
            if (highBits == 0) return string.Format("{0}: 0x{1:X4} (模式:{2})", title, uVal, modeStr);
            List<string> bits = new List<string>();
            bits.Add("模式:" + modeStr);
            for (int i = 2; i < CommonStatusLabels.Length; i++)
            {
                if ((uVal & (1 << i)) != 0 && CommonStatusLabels[i] != null)
                    bits.Add(string.Format("{0}(Bit{1})", CommonStatusLabels[i], i));
            }
            return string.Format("{0}: 0x{1:X4} ({2})", title, uVal, string.Join("|", bits.ToArray()));
        }

        public static string FormatModbusRegisterSemantic(string protoKey, byte funcCode, ushort regAddr, ushort uVal, short sVal)
        {
            string key = NormalizeProtocolKey(protoKey);
            if (funcCode == 0x04 || regAddr >= 0x1000 || key == "SHENGYANG")
                return FormatShengyangRegister(regAddr, uVal, sVal);
            if (key == "VOLTRONIC") return FormatVoltronicRegister(regAddr, uVal);
            if (key == "GROWATT") return FormatGrowattRegister(regAddr, uVal, sVal);
            if (key == "CVTE") return FormatCvteRegister(regAddr, uVal, sVal);
            return string.Format("有符号: {0}", sVal);
        }

        private static string FormatShengyangRegister(ushort regAddr, ushort uVal, short sVal)
        {
            bool isInv = (uVal == 0xFFFF);
            string warn = isInv ? " [警告: 0xFFFF无效哨兵碰撞]" : "";
            switch (regAddr)
            {
                case 0x1000: return isInv ? "电池总电压: 无效值 (0xFFFF)" : string.Format("电池总电压: {0:F2} V", uVal / 100.0);
                case 0x1001: return string.Format("充放电电流: {0:F2} A{1}", sVal / 100.0, warn);
                case 0x1002: return isInv ? "剩余容量: 无效值 (0xFFFF)" : string.Format("剩余容量: {0:F2} Ah", uVal / 100.0);
                case 0x1003: return string.Format("电芯平均温度: {0:F1} °C{1}", sVal / 10.0, warn);
                case 0x1004: return string.Format("环境温度: {0:F1} °C{1}", sVal / 10.0, warn);
                case 0x1005: return "告警字: " + FormatBitFlags(uVal, Shengyang1005Labels, "0x0000 (无告警)");
                case 0x1006: return "保护字: " + FormatBitFlags(uVal, Shengyang1006Labels, "0x0000 (无保护)");
                case 0x1007: return "故障状态字: " + FormatBitFlags(uVal, Shengyang1007Labels, "0x0000 (正常待机)");
                case 0x1008: return isInv ? "电池 SOC: 无效值 (0xFFFF)" : string.Format("电池 SOC: {0:F1} %", uVal / 10.0);
                case 0x1009: return isInv ? "健康度 SOH: 无效值 (0xFFFF)" : string.Format("健康度 SOH: {0:F1} %", uVal / 10.0);
                case 0x100A: return isInv ? "满充容量: 无效值 (0xFFFF)" : string.Format("满充容量: {0:F2} Ah", uVal / 100.0);
                case 0x100B: return isInv ? "循环次数: 无效值 (0xFFFF)" : string.Format("循环次数: {0} 次", uVal);
                case 0x100C: return isInv ? "最大充电电流: 无效值 (0xFFFF)" : string.Format("最大充电电流: {0:F2} A", uVal / 100.0);
                case 0x100D: return isInv ? "最高单体电压: 无效值 (0xFFFF)" : string.Format("最高单体电压: {0} mV", uVal);
                case 0x100E: return isInv ? "最低单体电压: 无效值 (0xFFFF)" : string.Format("最低单体电压: {0} mV", uVal);
                case 0x1010: return string.Format("最高单体温度: {0:F1} °C{1}", sVal / 10.0, warn);
                case 0x1011: return string.Format("最低单体温度: {0:F1} °C{1}", sVal / 10.0, warn);
                case 0x1012: return string.Format("FET(MOS)温度: {0:F1} °C{1}", sVal / 10.0, warn);
                case 0x1014: return isInv ? "CV 恒压点: 无效值 (0xFFFF)" : string.Format("CV 恒压点: {0:F2} V", uVal / 100.0);
                case 0x1015: return isInv ? "设计容量: 无效值 (0xFFFF)" : string.Format("设计容量: {0:F2} Ah", uVal / 100.0);
                case 0x100F: case 0x1013: case 0x1016: return "预留寄存器 (Reserved)";
                default: return string.Format("有符号: {0}", sVal);
            }
        }

        private static string FormatCvteRegister(ushort regAddr, ushort uVal, short sVal)
        {
            if (regAddr >= 0x0001 && regAddr <= 0x0010)
                return uVal == 0x0000 ? "SN ASCII未填充 (0x0000)" : string.Format("SN ASCII#{0}: '{1}'", regAddr, DecodeAsciiWord(uVal));
            if (regAddr >= 0x001C && regAddr <= 0x001F)
                return string.Format("协议签名ASCII: '{0}'", DecodeAsciiWord(uVal));
            if (regAddr >= 0x0041 && regAddr <= 0x005A)
                return string.Format("电芯 #{0} 电压: {1} mV", regAddr - 0x0040, uVal);
            if (regAddr >= 0x0061 && regAddr <= 0x0063)
                return string.Format("MOS{0} 温度: {1} °C", regAddr - 0x0060, sVal);
            if (regAddr >= 0x0065 && regAddr <= 0x006E)
                return string.Format("NTC #{0} 温度: {1} °C", regAddr - 0x0064, sVal);
            if (regAddr >= 0x0080 && regAddr <= 0x00C7)
                return string.Format("写控制/配置区(0x{0:X4}): {1}", regAddr, uVal);

            switch (regAddr)
            {
                case 0x0011: return string.Format("FW版本: V{0}.{1}", (uVal >> 8) & 0xFF, uVal & 0xFF);
                case 0x0012: return string.Format("厂商码: 0x{0:X4}", uVal);
                case 0x0013: return string.Format("电池类型: {0} (0x{1:X4})", uVal == 0 ? "LFP" : "Other", uVal);
                case 0x0020: return FormatCommonStatusWord("运行状态字", uVal);
                case 0x0021: return string.Format("电池总压: {0:F2} V", uVal / 100.0);
                case 0x0022: return string.Format("充放电电流: {0:F2} A", sVal / 100.0);
                case 0x0023: return string.Format("最高温度: {0} °C", sVal);
                case 0x0024: return string.Format("电池 SOC: {0} %", uVal);
                case 0x0025: return string.Format("剩余容量: {0:F2} Ah", uVal / 100.0);
                case 0x0026: return string.Format("满充容量: {0:F2} Ah", uVal / 100.0);
                case 0x0027: return "故障保护字: " + FormatBitFlags(uVal, Cvte0027Labels, "0x0000 (无故障)");
                case 0x0028: return "警告状态字: " + FormatBitFlags(uVal, Cvte0028Labels, "0x0000 (无告警)");
                case 0x0029: return string.Format("最大充电电流: {0:F2} A", uVal / 100.0);
                case 0x002A: return string.Format("CV 恒压点: {0:F2} V", uVal / 100.0);
                case 0x002B: return string.Format("健康度 SOH: {0} %", uVal);
                case 0x002C: return string.Format("循环次数: {0} 次", uVal);
                case 0x002D: return string.Format("剩余充电时间: {0} min", uVal);
                case 0x002E: return string.Format("最高单体电压: {0} mV", uVal);
                case 0x002F: return string.Format("最高单体号: #{0}", uVal);
                case 0x0030: return string.Format("最低单体电压: {0} mV", uVal);
                case 0x0031: return string.Format("最低单体号: #{0}", uVal);
                case 0x0032: return string.Format("单体压差: {0} mV", uVal);
                case 0x0033: return string.Format("最高单体温度: {0} °C", sVal);
                case 0x0034: return string.Format("最高温探头号: #{0}", uVal);
                case 0x0035: return string.Format("最低单体温度: {0} °C", sVal);
                case 0x0036: return string.Format("最低温探头号: #{0}", uVal);
                case 0x0040: return string.Format("电芯串数: {0} 串", uVal);
                case 0x0060: return string.Format("环境温度: {0} °C", sVal);
                case 0x0064: return string.Format("NTC探头数: {0} 个", uVal);
                case 0x00C8: return string.Format("切从机缓存/OTA控制: 0x{0:X4}", uVal);
                default: return string.Format("有符号: {0}", sVal);
            }
        }

        private static string FormatGrowattRegister(ushort regAddr, ushort uVal, short sVal)
        {
            if (regAddr >= 0x0031 && regAddr <= 0x0052)
                return "[Pack2] " + FormatGrowattCore((ushort)(regAddr - 0x0030), uVal, sVal);
            if (regAddr >= 0x0071 && regAddr <= 0x0090)
                return string.Format("电芯 #{0} 电压: {1} mV", regAddr - 0x0070, uVal);
            if (regAddr == 0x0070) return string.Format("电芯串数/组号: {0}", uVal);
            return FormatGrowattCore(regAddr, uVal, sVal);
        }

        private static string FormatGrowattCore(ushort regAddr, ushort uVal, short sVal)
        {
            if (regAddr >= 0x0009 && regAddr <= 0x000C)
                return string.Format("SN ASCII: '{0}'", DecodeAsciiWord(uVal));
            switch (regAddr)
            {
                case 0x0001: return string.Format("FW版本: V{0}.{1}", (uVal >> 8) & 0xFF, uVal & 0xFF);
                case 0x0002: return string.Format("Gauge版本: V{0}.{1}", (uVal >> 8) & 0xFF, uVal & 0xFF);
                case 0x000D: return string.Format("BMS厂商码: 0x{0:X4}", uVal);
                case 0x000E: return string.Format("PACK厂商码: 0x{0:X4}", uVal);
                case 0x000F: return string.Format("可用容量: {0} Wh", uVal);
                case 0x0010: return string.Format("兼容电流: {0:F2} A", sVal / 100.0);
                case 0x0013: return FormatCommonStatusWord("系统状态字", uVal);
                case 0x0014: return "故障保护字: " + FormatBitFlags(uVal, Growatt0014Labels, "0x0000 (无故障)");
                case 0x0015: return string.Format("电池 SOC: {0} %", uVal);
                case 0x0016: return string.Format("电池总压: {0:F2} V", uVal / 100.0);
                case 0x0017: return string.Format("充放电电流: {0:F2} A", sVal / 100.0);
                case 0x0018:
                    int tC = (uVal >= 0x0080 && uVal <= 0x00FF) ? (int)(sbyte)(uVal & 0xFF) : (int)sVal;
                    return string.Format("电池温度: {0} °C", tC);
                case 0x0019: return string.Format("最大充电电流: {0:F2} A", uVal / 100.0);
                case 0x001A: return string.Format("剩余容量: {0:F2} Ah", uVal / 100.0);
                case 0x001B: return string.Format("满充容量: {0:F2} Ah", uVal / 100.0);
                case 0x001C: return string.Format("软硬件版本: V{0}.{1} (0x{2:X4})", (uVal >> 8) & 0xFF, uVal & 0xFF, uVal);
                case 0x001D: return string.Format("单体压差: {0} mV", uVal);
                case 0x001E: return string.Format("循环次数: {0} 次", uVal);
                case 0x001F: return string.Format("并联箱号: {0}", uVal);
                case 0x0020: return string.Format("健康度 SOH: {0} % (Flag:{1})", uVal & 0x7F, (uVal >> 7) & 1);
                case 0x0021: return string.Format("CV 恒压点: {0:F2} V", uVal / 100.0);
                case 0x0022:
                    int chem = (uVal >> 14) & 0x03;
                    string chemStr = chem == 0 ? "LFP" : (chem == 1 ? "NCM" : (chem == 2 ? "LTO" : "Reserved"));
                    return string.Format("警告字[{0}]: {1}", chemStr, FormatBitFlags(uVal & 0x3FFFu, Growatt0022Labels, "0x0000 (无告警)"));
                case 0x0023: return string.Format("最大放电电流: {0:F2} A", uVal / 100.0);
                case 0x0024: return string.Format("扩展错误: 0x{0:X4}", uVal);
                case 0x0025: return string.Format("最高单体电压: {0} mV", uVal);
                case 0x0026: return string.Format("最低单体电压: {0} mV", uVal);
                case 0x0027: return string.Format("最高单体号: #{0}", uVal);
                case 0x0028: return string.Format("最低单体号: #{0}", uVal);
                case 0x0029: return string.Format("电池串数: {0} 串", uVal);
                default: return string.Format("有符号: {0}", sVal);
            }
        }

        private static string FormatVoltronicRegister(ushort regAddr, ushort uVal)
        {
            if (regAddr >= 0x0011 && regAddr <= 0x0024)
                return string.Format("电芯 #{0} 电压: {1:F1} V", regAddr - 0x0010, uVal / 10.0);
            if (regAddr >= 0x0026 && regAddr <= 0x002F)
                return (uVal == 0x0000 || uVal == 0xFFFF) ? string.Format("温度 #{0}: 未支持(0x{1:X4})", regAddr - 0x0025, uVal) : string.Format("温度 #{0}: {1:F1} °C", regAddr - 0x0025, (uVal / 10.0) - 273.15);
            if (regAddr >= 0x0041 && regAddr <= 0x004A)
            {
                int pair = regAddr - 0x0041;
                return string.Format("扩展电芯 #{0}/#{1}: {2}/{3}", pair * 2 + 1, pair * 2 + 2,
                    DecodeVoltronicMatrixVal((byte)(uVal >> 8)), DecodeVoltronicMatrixVal((byte)(uVal & 0xFF)));
            }
            if (regAddr >= 0x0051 && regAddr <= 0x0055)
            {
                int pair = regAddr - 0x0051;
                return string.Format("扩展温度 #{0}/#{1}: {2}/{3}", pair * 2 + 1, pair * 2 + 2,
                    DecodeVoltronicMatrixVal((byte)(uVal >> 8)), DecodeVoltronicMatrixVal((byte)(uVal & 0xFF)));
            }
            if (regAddr >= 0x0060 && regAddr <= 0x0069)
            {
                string item = Voltronic0060Names[regAddr - 0x0060];
                return string.Format("{0}: {1} (0x{2:X2})", item, DecodeVoltronicMatrixVal(uVal), uVal);
            }
            switch (regAddr)
            {
                case 0x0001: return string.Format("协议类型: {0}", uVal);
                case 0x0002: return string.Format("协议版本: {0}", uVal);
                case 0x0003: return string.Format("FW版本Hi: V{0}.{1}", (uVal >> 8) & 0xFF, uVal & 0xFF);
                case 0x0004: return string.Format("FW版本Lo: .{0}.{1}", (uVal >> 8) & 0xFF, uVal & 0xFF);
                case 0x0005: return string.Format("HW版本Hi: H{0}.{1}", (uVal >> 8) & 0xFF, uVal & 0xFF);
                case 0x0006: return string.Format("HW版本Lo: .{0}.{1}", (uVal >> 8) & 0xFF, uVal & 0xFF);
                case 0x0010: case 0x0040: return string.Format("电芯串数: {0} 串", uVal);
                case 0x0025: case 0x0050: return string.Format("温度探头数: {0} 个", uVal);
                case 0x0030: return string.Format("充电电流: {0:F1} A", uVal / 10.0);
                case 0x0031: return string.Format("放电电流: {0:F1} A", uVal / 10.0);
                case 0x0032: return string.Format("电池总压: {0:F1} V", uVal / 10.0);
                case 0x0033: return string.Format("电池 SOC: {0} %", uVal);
                case 0x0034: return string.Format("总容量高字 (mAh Hi): {0}", uVal);
                case 0x0035: return string.Format("总容量低字 (mAh Lo): {0}", uVal);
                case 0x0070: return string.Format("CV 充电限压: {0:F1} V", uVal / 10.0);
                case 0x0071: return string.Format("放电截止电压: {0:F1} V", uVal / 10.0);
                case 0x0072: return string.Format("最大充电电流: {0:F1} A", uVal / 10.0);
                case 0x0073: return string.Format("最大放电电流: {0:F1} A", uVal / 10.0);
                case 0x0074: return FormatVoltronic0074Bits(uVal);
                case 0x0075: return string.Format("剩余运行时间Hi(S): {0}", uVal);
                case 0x0076: return string.Format("剩余运行时间Lo(S): {0}", uVal);
                default: return string.Format("无符号: {0}", uVal);
            }
        }

        private static string DecodeVoltronicMatrixVal(ushort val)
        {
            if (val == 0x00) return "正常";
            if (val == 0x01) return "欠压/低温";
            if (val == 0x02) return "过压/过流/高温";
            if (val == 0xF0) return "系统故障";
            return string.Format("未知(0x{0:X2})", val);
        }

        public static string FormatVoltronic0074Bits(ushort uVal)
        {
            bool hiShifted = (uVal & 0xFF00) != 0 && (uVal & 0x00FF) == 0;
            uint low = hiShifted ? (uint)(uVal >> 8) : (uint)(uVal & 0xFF);
            string tag = hiShifted ? "[高位偏移] " : "";
            return "充放状态字: " + tag + FormatBitFlags(low, Voltronic0074Labels, string.Format("0x{0:X4} (全部禁止)", uVal));
        }

        public static bool IsKnownPylonCid2(string cid2Hex)
        {
            if (string.IsNullOrEmpty(cid2Hex)) return false;
            switch (cid2Hex.ToUpperInvariant())
            {
                case "60": case "61": case "62": case "63": case "64":
                case "42": case "44": case "47": case "4F": case "51":
                case "92": case "93": case "96": return true;
                default: return false;
            }
        }

        public static string GetPylonCid2Description(string cid2Hex)
        {
            switch ((cid2Hex ?? "").ToUpperInvariant())
            {
                case "00": return "RTN=00H (正常应答无错误)";
                case "60": return "CID2=60H (读电池系统基本版本与条码)";
                case "61": return "CID2=61H (读电池系统运行模拟量)";
                case "62": return "CID2=62H (读电池系统告警与保护状态)";
                case "63": return "CID2=63H (读电池系统充放电管理参数)";
                case "64": return "CID2=64H (控制电池系统关机指令)";
                case "42": return "CID2=42H (读单包模拟量与单芯电压)";
                case "44": return "CID2=44H (读单包告警与保护状态)";
                case "47": return "CID2=47H (读单包系统配置参数)";
                case "4F": return "CID2=4FH (读通信协议版本号)";
                case "51": return "CID2=51H (读电池厂商信息)";
                case "92": return "CID2=92H (读单包充放电管理参数)";
                case "93": return "CID2=93H (读单包电池序列号)";
                case "96": return "CID2=96H (读单包固件版本号)";
                default: return "CID2=" + cid2Hex + "H";
            }
        }

        public static string GetPylonRtnDescription(string rtnHex)
        {
            switch ((rtnHex ?? "").ToUpperInvariant())
            {
                case "00": return "RTN=00H (正常应答)";
                case "01": return "RTN=01H (VER版本错)";
                case "02": return "RTN=02H (CHKSUM校验错)";
                case "03": return "RTN=03H (LCHKSUM长度校验错)";
                case "04": return "RTN=04H (CID2无效)";
                case "05": return "RTN=05H (命令格式错)";
                case "06": return "RTN=06H (数据无效)";
                case "90": return "RTN=90H (ADR地址错)";
                case "91": return "RTN=91H (内部通信错)";
                default: return "RTN=" + rtnHex + "H (未知返回码)";
            }
        }

        public static string FormatPylon62Alarm1(byte v) { return FormatBitFlags(v, Pylon62Alarm1Labels, "0x00 (无告警)"); }
        public static string FormatPylon62Alarm2(byte v) { return FormatBitFlags(v, Pylon62Alarm2Labels, "0x00 (无告警)"); }
        public static string FormatPylon62Protect1(byte v) { return FormatBitFlags(v, Pylon62Prot1Labels, "0x00 (无保护)"); }
        public static string FormatPylon62Protect2(byte v) { return FormatBitFlags(v, Pylon62Prot2Labels, "0x00 (无保护)"); }
        public static string FormatPylon63Status(byte v) { return FormatBitFlags(v, Pylon63StatusLabels, "0x00 (无使能)"); }
        public static string FormatPylon92Status(byte v) { return FormatBitFlags(v, Pylon92StatusLabels, "0x00 (无使能)"); }
        public static string FormatPylon44Status1(byte v) { return FormatBitFlags(v, Pylon44St1Labels, "0x00 (无保护)"); }
        public static string FormatPylon44Status2(byte v) { return FormatBitFlags(v, Pylon44St2Labels, "0x00 (无使能)"); }
        public static string FormatPylon44Status3(byte v) { return FormatBitFlags(v, Pylon44St3Labels, "0x00 (待机)"); }

        public static string GetJbdCmdDescription(byte cmd, byte rw)
        {
            switch (cmd)
            {
                case 0x00: return rw == 0x5A ? "0x00 (进入工厂模式)" : "0x00 (读芯片方案)";
                case 0x01: return "0x01 (退出工厂模式)";
                case 0x03: return "0x03 (读基本信息与状态)";
                case 0x04: return "0x04 (读电芯单体电压)";
                case 0x05: return "0x05 (读硬件版本/型号)";
                case 0x06: return "0x06 (蓝牙密码配对)";
                case 0x07: return "0x07 (修改蓝牙密码)";
                case 0x08: return "0x08 (重置蓝牙密码)";
                case 0x0A: return "0x0A (控制指令: 关机/清告警/休眠)";
                case 0x0B: return "0x0B (修改工厂密码)";
                case 0xAA: return "0xAA (读保护历史统计)";
                case 0xF6: return rw == 0x5A ? "0xF6 (写电芯内阻)" : "0xF6 (读电芯内阻)";
                case 0xFA: return rw == 0x5A ? "0xFA (写配置参数)" : "0xFA (读配置参数)";
                case 0xFB: return "0xFB (控制 MOS 充放电开关)";
                case 0xFC: return "0xFC (控制加热模块)";
                default: return string.Format("0x{0:X2} (自定义/扩展指令)", cmd);
            }
        }

        public static string GetJbdResponseCmdDescription(byte cmd, byte status, byte dLen)
        {
            bool errNoData = (status != 0x00 && dLen == 0);
            switch (cmd)
            {
                case 0x00: return errNoData ? "0x00 (工厂模式/芯片方案异常响应)" : (dLen >= 2 ? "0x00 (读芯片方案响应)" : "0x00 (进入工厂模式响应)");
                case 0x01: return "0x01 (退出工厂模式响应)";
                case 0x03: return "0x03 (读基本信息与状态)";
                case 0x04: return "0x04 (读电芯单体电压)";
                case 0x05: return "0x05 (读硬件版本/型号)";
                case 0x06: return "0x06 (蓝牙密码配对响应)";
                case 0x07: return "0x07 (修改蓝牙密码响应)";
                case 0x08: return "0x08 (重置蓝牙密码响应)";
                case 0x0A: return "0x0A (控制指令响应: 复位/清告警/休眠)";
                case 0x0B: return "0x0B (修改工厂密码响应)";
                case 0xAA: return "0xAA (读保护历史统计)";
                case 0xF6: return errNoData ? "0xF6 (电芯内阻读/写异常响应)" : (dLen > 0 ? "0xF6 (读电芯内阻响应)" : "0xF6 (写电芯内阻响应)");
                case 0xFA: return errNoData ? "0xFA (配置参数读/写异常响应)" : (dLen > 3 ? "0xFA (读配置参数响应)" : "0xFA (写配置参数响应)");
                case 0xFB: return "0xFB (控制 MOS 开关响应)";
                case 0xFC: return "0xFC (控制加热模块响应)";
                default: return string.Format("0x{0:X2} (自定义/扩展指令响应)", cmd);
            }
        }

        public static string GetJbdStatusDescription(byte status)
        {
            switch (status)
            {
                case 0x00: return "0x00 (执行成功 / OK)";
                case 0x80: return "0x80 (错误: 命令码不存在)";
                case 0x81: return "0x81 (错误: 非法操作/未进工厂模式)";
                case 0x82: return "0x82 (错误: 校验码错误)";
                case 0x83: return "0x83 (错误: 密码错误)";
                case 0x84: return "0x84 (错误: 修改工厂密码失败)";
                default: return string.Format("0x{0:X2} (未知状态码)", status);
            }
        }

        public static string FormatJbdProtBits(ushort prot) { return FormatBitFlags(prot, JbdProtLabels, "0x0000 (无保护触发)"); }
        public static string FormatJbdAlarmBits(ushort alarm) { return FormatBitFlags(alarm, JbdAlarmLabels, "0x0000 (无告警)"); }
        public static string FormatJbdFetBits(byte fet) { return FormatBitFlags(fet, JbdFetLabels, "0x00 (全关)"); }

        public static string FormatJbdFbControlPayload(byte yy, byte xx)
        {
            string target = yy == 0x00 ? "放电MOS" : (yy == 0x01 ? "充电MOS" : (yy == 0x03 ? "预放电MOS" : (yy == 0x0A ? "全部MOS(充+放)" : string.Format("未知目标(0x{0:X2})", yy))));
            string act = xx == 0x00 ? "开启(解除软件锁)" : (xx == 0x01 ? "关闭(软件锁死)" : string.Format("非法动作(0x{0:X2})", xx));
            return string.Format("目标 YY=0x{0:X2} ({1}), 动作 XX=0x{2:X2} ({3})", yy, target, xx, act);
        }

        internal static byte HexU8(string hex, int off) { return byte.Parse(hex.Substring(off, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture); }
        internal static ushort HexU16(string hex, int off) { return ushort.Parse(hex.Substring(off, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture); }
        private static uint HexU24(string hex, int off) { return uint.Parse(hex.Substring(off, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture); }
        private static string FmtK(ushort k) { return k == 0xFFFF ? "未支持(0xFFFF)" : string.Format("{0:F1} °C", (k - 2731) / 10.0); }
        private static string FmtTempTri(string info, int o) { return string.Format("{0} / {1}({2}) / {3}({4})", FmtK(HexU16(info, o)), FmtK(HexU16(info, o + 4)), info.Substring(o + 8, 4), FmtK(HexU16(info, o + 12)), info.Substring(o + 16, 4)); }
        private static string HexAscii(string hex, int off, int bytes) { byte[] b = new byte[bytes]; for (int i = 0; i < bytes; i++) b[i] = HexU8(hex, off + i * 2); return Encoding.ASCII.GetString(b).TrimEnd('\0', ' '); }
        private static void AddRow(List<string[]> rows, string k, string v) { rows.Add(new string[] { k, v }); }
        internal static List<string[]> BuildPylonInfoRows(string cid2, string ver, string info)
        {
            List<string[]> rows = new List<string[]>();
            if (cid2 == "60" && info.Length >= 98)
            {
                AddRow(rows, "主机设备 / 厂商", string.Format("{0} / {1}", HexAscii(info, 0, 10), HexAscii(info, 20, 20)));
                AddRow(rows, "主机软件 / 包数", string.Format("V{0}.{1} / {2}包", HexU8(info, 60), HexU8(info, 62), HexU8(info, 64)));
                AddRow(rows, "电池1条形码", HexAscii(info, 66, 16));
            }
            else if (cid2 == "61" && info.Length >= 98)
            {
                ushort uV = HexU16(info, 0), maxCv = HexU16(info, 22), minCv = HexU16(info, 30), c1 = HexU16(info, 10), c2 = HexU16(info, 14);
                byte soc = HexU8(info, 8), soh1 = HexU8(info, 18), soh2 = HexU8(info, 20);
                short sI = (short)HexU16(info, 4);
                AddRow(rows, "系统平均总压", uV == 0xFFFF ? "未支持(0xFFFF)" : string.Format("{0:F3} V ({1} mV)", uV / 1000.0, uV));
                AddRow(rows, "系统总电流(H1)", string.Format("{0:F2} A (0.01A精度, 原始={1})", sI / 100.0, sI));
                AddRow(rows, "SOC / SOH / 循环", string.Format("SOC={0} | AvgSOH={1} | MinSOH={2} | Cyc={3}/{4}", soc == 0xFF ? "0xFF" : (soc + "%"), soh1 == 0xFF ? "0xFF" : (soh1 + "%"), soh2 == 0xFF ? "0xFF" : (soh2 + "%"), c1 == 0xFFFF ? "0xFFFF" : c1.ToString(), c2 == 0xFFFF ? "0xFFFF" : c2.ToString()));
                AddRow(rows, "最高/低单芯电压", string.Format("{0} (Mod:{1}) / {2} (Mod:{3})", maxCv == 0xFFFF ? "未支持(0xFFFF)" : (maxCv + " mV"), info.Substring(26, 4), minCv == 0xFFFF ? "未支持(0xFFFF)" : (minCv + " mV"), info.Substring(34, 4)));
                AddRow(rows, "单芯温(均/高/低)", FmtTempTri(info, 38));
                AddRow(rows, "MOS温(均/高/低)", FmtTempTri(info, 58));
                AddRow(rows, "BMS温(均/高/低)", FmtTempTri(info, 78));
            }
            else if (cid2 == "62" && info.Length >= 8)
            {
                AddRow(rows, "Alarm1 / Alarm2", FormatPylon62Alarm1(HexU8(info, 0)) + " | " + FormatPylon62Alarm2(HexU8(info, 2)));
                AddRow(rows, "Protect1 / Protect2", FormatPylon62Protect1(HexU8(info, 4)) + " | " + FormatPylon62Protect2(HexU8(info, 6)));
            }
            else if (cid2 == "63" && info.Length >= 18)
            {
                AddRow(rows, "CV / 截止 / 限流", string.Format("{0:F3}V / {1:F3}V | 充={2:F1}A 放={3:F1}A", HexU16(info, 0) / 1000.0, HexU16(info, 4) / 1000.0, HexU16(info, 8) / 10.0, Math.Abs((int)(short)HexU16(info, 12)) / 10.0));
                AddRow(rows, "充放电状态字", FormatPylon63Status(HexU8(info, 16)));
            }
            else if (cid2 == "92" && info.Length >= 20)
            {
                AddRow(rows, "CmdVal / CV / 截止", string.Format("0x{0} | {1:F3} V / {2:F3} V", info.Substring(0, 2), HexU16(info, 2) / 1000.0, HexU16(info, 6) / 1000.0));
                AddRow(rows, "最大充/放限流", string.Format("充={0:F1} A | 放={1:F1} A (有符号)", HexU16(info, 10) / 10.0, ((short)HexU16(info, 14)) / 10.0));
                AddRow(rows, "单包充放状态字", FormatPylon92Status(HexU8(info, 18)));
            }
            else if (cid2 == "42" && info.Length >= 10)
            {
                int m = HexU8(info, 4), tempOff = 6 + m * 4, n = info.Length >= tempOff + 2 ? HexU8(info, tempOff) : 0, currOff = tempOff + 2 + n * 4;
                AddRow(rows, "INFOFLAG / CmdVal", string.Format("0x{0} / 0x{1}", info.Substring(0, 2), info.Substring(2, 2)));
                if (m > 0 && info.Length >= tempOff) { List<string> cs = new List<string>(); for (int i = 0; i < m; i++) cs.Add(string.Format("#{0}:{1}mV", i + 1, HexU16(info, 6 + i * 4))); AddRow(rows, string.Format("电芯电压 ({0}串)", m), string.Join(", ", cs.ToArray())); }
                if (n > 0 && info.Length >= currOff) { List<string> ts = new List<string>(); for (int i = 0; i < n; i++) ts.Add(string.Format("T{0}:{1}", i + 1, FmtK(HexU16(info, tempOff + 2 + i * 4)))); AddRow(rows, string.Format("温度探头 ({0}路)", n), string.Join(", ", ts.ToArray())); }
                if (info.Length >= currOff + 22)
                {
                    byte udef = HexU8(info, currOff + 12);
                    AddRow(rows, "电流 / 总压 / 循环", string.Format("{0:F1} A / {1:F3} V / {2}次 (UserDef=0x{3:X2})", ((short)HexU16(info, currOff)) / 10.0, HexU16(info, currOff + 4) / 1000.0, HexU16(info, currOff + 18), udef));
                    if (udef == 0x04 && info.Length >= currOff + 34) AddRow(rows, "24b扩展容量(剩/满)", string.Format("{0:F3} Ah / {1:F3} Ah", HexU24(info, currOff + 22) / 1000.0, HexU24(info, currOff + 28) / 1000.0));
                    else AddRow(rows, "16b容量(剩/满)", string.Format("{0:F3} Ah / {1:F3} Ah", HexU16(info, currOff + 8) / 1000.0, HexU16(info, currOff + 14) / 1000.0));
                }
            }
            else if (cid2 == "44" && info.Length >= 8)
            {
                int m = HexU8(info, 4), tempOff = 6 + m * 2, n = info.Length >= tempOff + 2 ? HexU8(info, tempOff) : 0, tailOff = tempOff + 2 + n * 2;
                AddRow(rows, "DATAFLAG / CmdVal", string.Format("0x{0} / 0x{1} ({2}串/{3}温)", info.Substring(0, 2), info.Substring(2, 2), m, n));
                if (info.Length >= tailOff + 16)
                {
                    AddRow(rows, "充流/压/放流告警", string.Format("0x{0} / 0x{1} / 0x{2}", info.Substring(tailOff, 2), info.Substring(tailOff + 2, 2), info.Substring(tailOff + 4, 2)));
                    AddRow(rows, "Status1 (保护字)", FormatPylon44Status1(HexU8(info, tailOff + 6)));
                    AddRow(rows, "Status2 (使能字)", FormatPylon44Status2(HexU8(info, tailOff + 8)));
                    AddRow(rows, "Status3 (充放态)", FormatPylon44Status3(HexU8(info, tailOff + 10)));
                    AddRow(rows, "Status4..5", string.Format("0x{0} / 0x{1}", info.Substring(tailOff + 12, 2), info.Substring(tailOff + 14, 2)));
                }
            }
            else if (cid2 == "47" && info.Length >= 50)
            {
                AddRow(rows, "INFOFLAG", "0x" + info.Substring(0, 2));
                for (int i = 0; i < 12; i++)
                {
                    ushort v = HexU16(info, 2 + i * 4);
                    string val = (i == 3 || i == 4 || i == 9 || i == 10) ? FmtK(v) : ((i == 5 || i == 11) ? string.Format("{0:F1} A", ((short)v) / 10.0) : (v == 0xFFFF ? "未支持(0xFFFF)" : string.Format("{0} mV", v)));
                    AddRow(rows, Pylon47ParamNames[i], val);
                }
            }
            else if (cid2 == "51" && info.Length >= 64) { AddRow(rows, "电池型号 / FW", string.Format("{0} / V{1}.{2}", HexAscii(info, 0, 10), HexU8(info, 20), HexU8(info, 22))); AddRow(rows, "厂商名称", HexAscii(info, 24, 20)); }
            else if (cid2 == "93" && info.Length >= 34) AddRow(rows, "CmdVal / 序列号", string.Format("0x{0} / {1}", info.Substring(0, 2), HexAscii(info, 2, 16)));
            else if (cid2 == "96" && info.Length >= 12) AddRow(rows, "CmdVal / 厂商 / 主线", string.Format("0x{0} / V{1}.{2} / {3}", info.Substring(0, 2), HexU8(info, 2), HexU8(info, 4), info.Substring(6, 6)));
            else if (cid2 == "4F" || cid2 == "64") AddRow(rows, cid2 == "64" ? "关机控制应答" : "协议版本", cid2 == "64" ? "OK" : ("V" + ver));
            return rows;
        }
    }
}
