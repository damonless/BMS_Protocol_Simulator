using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BMS_Protocol_Simulator
{
    public class DissectContext
    {
        public string ProtocolName { get; set; }
        public bool? IsTx { get; set; }
        public CaptureRecordKind? RecordKind { get; set; }
        public byte RequestFunctionCode { get; set; }
        public ushort RequestStartAddress { get; set; }
        public ushort RequestRegisterCount { get; set; }
        public bool HasRequestAddress { get; set; }
        public byte[] TxContextBytes { get; set; }
        public TransactionTiming? Timing { get; set; }
        public string Summary { get; set; }
        public string ErrorReason { get; set; }
    }

    public static class ProtocolDissector
    {
        private const string SepHeavy = "══════════════════════════════════════════════════════════════════════════════════════";
        private const string SepLight = "──────────────────────────────────────────────────────────────────────────────────────";
        private static readonly string[] SummaryTags = new string[] { "[CVTE", "CVTE", "[GROWATT", "GROWATT", "[VOLTRONIC", "VOLTRONIC", "[SHENGYANG", "SHENGYANG", "[JBD", "JBD", "[PYLON", "PYLONTECH" };
        private static readonly string[] SummaryLabels = new string[] { "CVTE (Modbus RTU)", "GROWATT (Modbus RTU)", "VOLTRONIC (Modbus RTU)", "SHENGYANG (RS485 V1.30)", "JBD (RS485/UART V12)", "PYLONTECH (RS485 ASCII)" };

        public static string DissectCaptureRecord(CaptureRecord record)
        {
            if (record == null) return "未选中有效抓包记录。";
            DissectContext ctx = new DissectContext
            {
                ProtocolName = record.ProtocolName, IsTx = record.IsTx, RecordKind = record.Kind,
                RequestFunctionCode = record.RequestFunctionCode, RequestStartAddress = record.RequestStartAddress,
                RequestRegisterCount = record.RequestRegisterCount,
                HasRequestAddress = (record.RequestStartAddress != 0 || record.RequestRegisterCount != 0),
                TxContextBytes = record.TxContextBytes, Timing = record.Timing,
                Summary = record.Summary, ErrorReason = record.ErrorReason
            };
            byte[] tx = ctx.TxContextBytes;
            if (tx != null && tx.Length >= 4)
            {
                if (tx[0] == 0x7E)
                {
                    byte cid2;
                    if (ctx.RequestFunctionCode == 0 && tx.Length >= 9 && byte.TryParse(Encoding.ASCII.GetString(tx, 7, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out cid2))
                        ctx.RequestFunctionCode = cid2;
                }
                else if (tx[0] == 0xDD)
                {
                    if (ctx.RequestFunctionCode == 0) ctx.RequestFunctionCode = tx[2];
                    if (!ctx.HasRequestAddress && tx[2] == 0xFA && tx.Length >= 7) { ctx.RequestStartAddress = (ushort)((tx[4] << 8) | tx[5]); ctx.RequestRegisterCount = tx[6]; ctx.HasRequestAddress = true; }
                }
                else
                {
                    if (ctx.RequestFunctionCode == 0) ctx.RequestFunctionCode = tx[1];
                    if (!ctx.HasRequestAddress && tx.Length >= 6 && (tx[1] == 0x03 || tx[1] == 0x04 || tx[1] == 0x06 || tx[1] == 0x10))
                    { ctx.RequestStartAddress = (ushort)((tx[2] << 8) | tx[3]); ctx.RequestRegisterCount = tx[1] == 0x06 ? (ushort)1 : (ushort)((tx[4] << 8) | tx[5]); ctx.HasRequestAddress = true; }
                }
            }
            return DissectFrame(record.RawBytes, ctx);
        }

        public static string DissectLogLine(string logLine, string currentProtocolName)
        {
            if (string.IsNullOrEmpty(logLine)) return "未选中有效报文行。";
            string trimmed = logLine.Trim();
            bool? isTx = null;
            int txIdx = trimmed.IndexOf("TX:"), rxIdx = trimmed.IndexOf("RX:"), hexStartIdx = -1;
            if (txIdx >= 0 && (rxIdx < 0 || txIdx < rxIdx)) { isTx = true; hexStartIdx = txIdx + 3; }
            else if (rxIdx >= 0) { isTx = false; hexStartIdx = rxIdx + 3; }

            List<byte> bytes = new List<byte>();
            string summaryPart = "";
            if (hexStartIdx >= 0 && hexStartIdx < trimmed.Length)
            {
                string rest = trimmed.Substring(hexStartIdx).TrimStart();
                string[] tokens = rest.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                int consumed = 0;
                for (int i = 0; i < tokens.Length; i++)
                {
                    byte b;
                    if (tokens[i].Length == 2 && byte.TryParse(tokens[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b)) bytes.Add(b);
                    else { int idx = rest.IndexOf(tokens[i], consumed); if (idx >= 0) summaryPart = rest.Substring(idx); break; }
                    consumed += tokens[i].Length;
                }
            }
            byte[] raw = bytes.ToArray();
            string report = DissectFrame(raw, new DissectContext { ProtocolName = currentProtocolName, IsTx = isTx, Summary = summaryPart });
            return raw.Length == 0 ? (report + Environment.NewLine + "原始文本: " + trimmed) : report;
        }

        public static string DissectFrame(byte[] raw, DissectContext context)
        {
            string curProto = context != null ? (context.ProtocolName ?? "") : "";
            string summaryPart = context != null ? (context.Summary ?? "") : "";
            string direction = (context != null && context.IsTx.HasValue) ? (context.IsTx.Value ? "TX (本机发出)" : "RX (外部发来)") : "未知方向";
            string resolvedKey = ProtocolRegisterMaps.NormalizeProtocolKey(curProto);
            string frameLabel = (raw != null && raw.Length > 0) ? ResolveProtocol(raw, context, curProto, out resolvedKey) : (string.IsNullOrEmpty(curProto) ? "未知" : curProto);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(SepHeavy).AppendLine("  BMS 协议帧深度解剖报告 (Protocol Dissector)").AppendLine(SepHeavy);
            sb.AppendLine(string.Format("• 传输方向 : {0}", direction));
            sb.AppendLine(string.Format("• {0} : {1}", (raw != null && raw.Length > 0) ? "报文协议" : "参考协议", frameLabel));
            if (context != null && context.RecordKind.HasValue) sb.AppendLine(string.Format("• 抓包分类 : {0}", context.RecordKind.Value));
            sb.AppendLine(string.Format("• 字节长度 : {0} Bytes", raw != null ? raw.Length : 0));
            if (context != null && context.Timing.HasValue)
            {
                TransactionTiming t = context.Timing.Value;
                sb.AppendLine(string.Format("• 时序遥测 : RTT={0:F2}ms, 首字节={1:F2}ms, 周转≈{2:F2}ms, 帧宽={3:F2}ms, TX={4:F2}ms", t.RttTotalMs, t.TFirstRawMs, t.TTurnaroundEstMs, t.TFrameMs, t.TxWireMs));
            }
            if (!string.IsNullOrEmpty(summaryPart)) AppendWrappedSummary(sb, "• 业务摘要 : ", summaryPart, 82);
            if (context != null && !string.IsNullOrEmpty(context.ErrorReason)) AppendWrappedSummary(sb, "• 异常原因 : ", context.ErrorReason, 82);

            if (raw == null || raw.Length == 0)
            {
                if (context != null && context.TxContextBytes != null && context.TxContextBytes.Length > 0) AppendFormattedHexBlock(sb, "• 关联请求 : ", context.TxContextBytes);
                sb.AppendLine().AppendLine("⚠️ 无可解析的原始字节流（如接收超时，或日志未勾选【显示HEX】）。");
                return sb.ToString().TrimEnd('\r', '\n');
            }

            AppendFormattedHexBlock(sb, "• 原始 HEX : ", raw);
            sb.AppendLine(SepLight);
            if (raw[0] == 0x7E) DissectPylonFrame(sb, raw, context);
            else if (raw[0] == 0xDD) DissectJbdFrame(sb, raw, context);
            else DissectModbusFrame(sb, raw, resolvedKey, context);
            return sb.ToString().TrimEnd('\r', '\n');
        }

        private static string ResolveProtocol(byte[] raw, DissectContext ctx, string curProto, out string key)
        {
            string curKey = ProtocolRegisterMaps.NormalizeProtocolKey(curProto);
            key = curKey;
            if (raw[0] == 0x7E) { key = "PYLONTECH"; return "PYLONTECH (RS485 ASCII) [按帧特征识别]"; }
            if (raw[0] == 0xDD) { key = "JBD"; return "JBD (RS485/UART V12) [按帧特征识别]"; }
            if (raw.Length >= 2 && (raw[1] == 0x11 || raw[1] == 0x04 || (raw.Length == 5 && (raw[1] == 0x84 || raw[1] == 0x91))))
            { key = "SHENGYANG"; return "SHENGYANG (RS485 V1.30) [按功能码识别]"; }

            if (ctx != null && (ctx.RecordKind.HasValue || ctx.TxContextBytes != null || ctx.HasRequestAddress) && !string.IsNullOrEmpty(curKey))
            { key = curKey; return curProto + " [按抓包上下文]"; }

            string uSum = ctx != null ? (ctx.Summary ?? "").ToUpperInvariant() : "";
            for (int i = 0; i < SummaryTags.Length; i += 2)
                if (uSum.Contains(SummaryTags[i])) { key = SummaryTags[i + 1]; return SummaryLabels[i / 2] + " [按日志摘要识别]"; }

            if (raw.Length > 8 && raw[1] == 0x03)
            {
                int vReg = (raw[2] << 8) | raw[3];
                if (vReg >= 2 && 4 + vReg * 2 + 2 == raw.Length && (3 + raw[2] + 2 != raw.Length)) { key = "VOLTRONIC"; return "VOLTRONIC (Modbus 4字节帧头) [按4字节帧头识别]"; }
            }

            if (raw.Length >= 8 && (raw[1] == 0x03 || raw[1] == 0x10))
            {
                byte fc = raw[1];
                ushort startReg = (ushort)((raw[2] << 8) | raw[3]), regCnt = (ushort)((raw[4] << 8) | raw[5]);
                bool isReqShape = (fc == 0x03 && raw.Length == 8) || (fc == 0x10 && (raw.Length == 8 || (raw.Length >= 9 && raw.Length == 9 + raw[6])));
                if (isReqShape && !(fc == 0x03 && raw.Length == 8 && IsVoltronicOneRegRx(raw, curKey, ctx)))
                {
                    if ((fc == 0x03 && ((startReg == 0x0001 && regCnt == 35) || (startReg == 0x0014 && regCnt == 15) || (startReg == 0x0013 && (regCnt == 17 || regCnt == 23)) || (startReg >= 0x0071 && startReg <= 0x0080))) ||
                        (fc == 0x10 && startReg == 0x0013 && regCnt == 1 && curKey != "CVTE" && curKey != "VOLTRONIC"))
                    { key = "GROWATT"; return "GROWATT (Modbus RTU) [按寄存器地址识别]"; }
                    if ((fc == 0x03 && ((startReg == 0x0001 && regCnt == 16) || (startReg == 0x0020 && (regCnt == 12 || regCnt == 13 || regCnt == 23)) || (startReg == 0x0040 && regCnt >= 12) || (startReg == 0x0060 && regCnt == 15))) ||
                        (fc == 0x10 && startReg == 0x00C8))
                    { key = "CVTE"; return "CVTE (Modbus RTU) [按寄存器地址识别]"; }
                    if (fc == 0x03 && startReg >= 0x0011 && startReg <= 0x001F)
                    { key = curKey == "VOLTRONIC" ? "VOLTRONIC" : "CVTE"; return key + " (Modbus RTU) [按寄存器地址识别]"; }
                    if (fc == 0x03 && ((startReg == 0x0030 && regCnt <= 6) || (startReg == 0x0060 && regCnt <= 10) || (startReg == 0x0070 && regCnt <= 7) || (startReg == 0x0025 && regCnt <= 11) || (startReg == 0x0026 && regCnt <= 10) || (startReg == 0x0010 && (regCnt == 1 || regCnt == 21)) || (startReg == 0x0040 && regCnt == 11) || (startReg == 0x0001 && regCnt <= 6 && curKey == "VOLTRONIC")))
                    { key = "VOLTRONIC"; return "VOLTRONIC (Modbus RTU) [按寄存器地址识别]"; }
                }
            }
            return (string.IsNullOrEmpty(curProto) ? "未知" : curProto) + " (按界面当前协议参考)";
        }

        private static bool IsVoltronicOneRegRx(byte[] raw, string protoKey, DissectContext ctx)
        {
            if (protoKey != "VOLTRONIC" || raw.Length != 8 || raw[1] != 0x03 || raw[2] != 0x00 || raw[3] != 0x01) return false;
            if (ctx != null && ctx.IsTx.HasValue) return !ctx.IsTx.Value;
            string sum = ctx != null ? (ctx.Summary ?? "") : "";
            ushort word = (ushort)((raw[4] << 8) | raw[5]);
            return sum.Contains("应答") || sum.Contains("响应") || word < 1 || word > 6;
        }

        private static void DissectModbusFrame(StringBuilder sb, byte[] raw, string protoKey, DissectContext ctx)
        {
            bool crcOk = raw.Length >= 4 && ModbusCrc.Check(raw, raw.Length);
            ushort calcCrc = raw.Length >= 3 ? ModbusCrc.Calculate(raw, raw.Length - 2) : (ushort)0;
            ushort frameCrc = raw.Length >= 2 ? (ushort)((raw[raw.Length - 2] << 8) | raw[raw.Length - 1]) : (ushort)0;
            sb.AppendLine("[协议帧类型] : Modbus RTU 二进制帧");
            sb.AppendLine(string.Format("[CRC16 校验] : {0} (报文值: 0x{1:X4}, 计算值: 0x{2:X4})", crcOk ? "✓ 校验通过 (PASS)" : "✕ 校验错误 (FAIL)", frameCrc, calcCrc)).AppendLine();
            if (raw.Length < 4) { sb.AppendLine("⚠️ 帧长度不足 4 字节，无法解析 Modbus RTU 字段。"); return; }

            byte id = raw[0], fc = raw[1];
            if (raw.Length == 5 && (fc & 0x80) != 0)
            {
                sb.AppendLine(string.Format("• 从机地址 (Slave ID) : 0x{0:X2} ({0})", id));
                sb.AppendLine(string.Format("• 异常功能码(Exception): 0x{0:X2} (对应请求功能码: 0x{1:X2})", fc, (byte)(fc & 0x7F)));
                sb.AppendLine(string.Format("• 异常代码 (Error Code): 0x{0:X2} - {1}", raw[2], ProtocolRegisterMaps.GetModbusExceptionDescription(raw[2])));
                return;
            }
            if (raw.Length == 4 && fc == 0x11)
            {
                sb.AppendLine(string.Format("• 从机地址 (Slave ID) : 0x{0:X2} ({0})", id)).AppendLine("• 功能码   (Function) : 0x11 (读设备/产品信息)").AppendLine("• 请求载荷 : 查询从机产品型号、软硬件版本及出厂序列号");
                return;
            }
            if (raw.Length >= 5 && fc == 0x11) { DissectModbus0x11Response(sb, raw); return; }
            if (raw.Length >= 9 && fc == 0x10 && raw.Length == 9 + raw[6])
            {
                ushort startAddr = (ushort)((raw[2] << 8) | raw[3]), regCnt = (ushort)((raw[4] << 8) | raw[5]);
                sb.AppendLine(string.Format("• 从机地址 (Slave ID) : 0x{0:X2} ({0})", id)).AppendLine("• 功能码   (Function) : 0x10 (写多个寄存器请求)");
                sb.AppendLine(string.Format("• 起始地址 (StartReg) : 0x{0:X4} | 写入数量: {1} 寄存器 ({2} Bytes)", startAddr, regCnt, raw[6])).AppendLine();
                AppendModbusRegTable(sb, protoKey, fc, raw, 7, regCnt, true, startAddr);
                return;
            }
            bool oneRegRx = IsVoltronicOneRegRx(raw, protoKey, ctx);
            if (!oneRegRx && raw.Length == 8 && (fc == 0x03 || fc == 0x04 || fc == 0x06 || fc == 0x10))
            {
                ushort addr = (ushort)((raw[2] << 8) | raw[3]), valOrCnt = (ushort)((raw[4] << 8) | raw[5]);
                string fcDesc = fc == 0x03 ? "0x03 (读保持寄存器)" : (fc == 0x04 ? "0x04 (读输入寄存器)" : (fc == 0x06 ? "0x06 (写单个寄存器)" : "0x10 (写多个寄存器 ACK)"));
                sb.AppendLine(string.Format("• 从机地址 (Slave ID) : 0x{0:X2} ({0})", id)).AppendLine(string.Format("• 功能码   (Function) : {0}", fcDesc));
                sb.AppendLine(string.Format("• 目标地址 (Reg Addr) : 0x{0:X4} (十进制: {0})", addr));
                if (fc == 0x03 || fc == 0x04 || fc == 0x10)
                    sb.AppendLine(string.Format("• {0} (Reg Cnt ) : {1} 个寄存器 ({2} Bytes)", fc == 0x10 ? "写入数量" : "读取数量", valOrCnt, valOrCnt * 2));
                else
                {
                    sb.AppendLine(string.Format("• 写入数值 (Reg Val ) : 0x{0:X4} (无符号: {0}, 有符号: {1})", valOrCnt, (short)valOrCnt));
                    sb.AppendLine(string.Format("• 字段语义 (Semantic) : {0}", ProtocolRegisterMaps.FormatModbusRegisterSemantic(protoKey, fc, addr, valOrCnt, (short)valOrCnt)));
                }
                return;
            }
            if (raw.Length >= 5 && (fc == 0x03 || fc == 0x04))
            {
                int dataStart = 3, regCount = raw[2] / 2; bool isVoltronicHdr = oneRegRx;
                if (oneRegRx) { dataStart = 4; regCount = 1; }
                else if (fc == 0x03 && raw.Length > 8)
                {
                    int vReg = (raw[2] << 8) | raw[3];
                    if (vReg >= 2 && 4 + vReg * 2 + 2 == raw.Length && (3 + raw[2] + 2 != raw.Length)) { isVoltronicHdr = true; dataStart = 4; regCount = vReg; }
                }
                ushort startAddr;
                bool hasStart = ResolveModbusStartAddress(ctx, protoKey, fc, regCount, isVoltronicHdr, out startAddr);
                sb.AppendLine(string.Format("• 从机地址 (Slave ID) : 0x{0:X2} ({0})", id));
                sb.AppendLine(string.Format("• 功能码   (Function) : 0x{0:X2} ({1})", fc, fc == 0x04 ? "读输入寄存器应答" : "读保持寄存器应答"));
                sb.AppendLine(string.Format("• 帧头格式 (Header  ) : {0} (共 {1} 个 16-bit 寄存器字)", isVoltronicHdr ? "Voltronic 双字节长度头 [ID][03][RegHi][RegLo]" : ("标准 Modbus 单字节长度头 [ID][0" + fc.ToString("X1") + "][ByteCnt]"), regCount)).AppendLine();
                AppendModbusRegTable(sb, protoKey, fc, raw, dataStart, regCount, hasStart, startAddr);
            }
        }

        private static void DissectModbus0x11Response(StringBuilder sb, byte[] raw)
        {
            byte byteCnt = raw[2];
            sb.AppendLine(string.Format("• 从机地址 (Slave ID) : 0x{0:X2} ({0})", raw[0])).AppendLine(string.Format("• 功能码   (Function) : 0x11 (读产品信息应答, 数据长度={0} Bytes)", byteCnt));
            int pStart = 3, pEnd = Math.Min(raw.Length - 2, pStart + byteCnt), s1 = -1;
            for (int i = pStart; i < Math.Min(pEnd, pStart + 16); i++) if (raw[i] == 0x2A) { s1 = i; break; }
            int s2 = s1 > pStart ? s1 + 3 : -1, s3 = s2 > 0 ? s2 + 3 : -1;
            if (s1 > pStart && s3 > 0 && s3 < pEnd && raw[s2] == 0x2A && raw[s3] == 0x2A)
            {
                int snStart = s3 + 1, s4 = pEnd;
                for (int i = snStart; i < pEnd; i++) if (raw[i] == 0x2A) { s4 = i; break; }
                List<string[]> rows = new List<string[]>();
                R(rows, "产品型号 (Model)", Encoding.ASCII.GetString(raw, pStart, s1 - pStart).TrimEnd('\0', ' '));
                R(rows, "固件版本 (SW Ver)", string.Format("V{0:X}.{1:X2}", raw[s1 + 1], raw[s1 + 2]));
                R(rows, "硬件版本 (HW Ver)", string.Format("V{0:X}.{1:X2}", raw[s2 + 1], raw[s2 + 2]));
                R(rows, "序列号   (SN)", snStart < s4 ? Encoding.ASCII.GetString(raw, snStart, Math.Min(20, s4 - snStart)).TrimEnd('\0', ' ') : "");
                sb.AppendLine(); AppendTable(sb, new string[] { "产品属性", "解析数值" }, new int[] { 18, 38 }, rows, true);
            }
        }

        private static bool ResolveModbusStartAddress(DissectContext ctx, string protoKey, byte fc, int regCount, bool isVoltronicHdr, out ushort startAddr)
        {
            startAddr = 0;
            if (ctx != null && ctx.HasRequestAddress) { startAddr = ctx.RequestStartAddress; return true; }
            string summaryPart = ctx != null ? (ctx.Summary ?? "") : "";
            int oxIdx = summaryPart.IndexOf("0x", StringComparison.OrdinalIgnoreCase);
            while (oxIdx >= 0 && oxIdx + 6 <= summaryPart.Length)
            {
                ushort parsed;
                if (ushort.TryParse(summaryPart.Substring(oxIdx + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out parsed)) { startAddr = parsed; return true; }
                oxIdx = summaryPart.IndexOf("0x", oxIdx + 2, StringComparison.OrdinalIgnoreCase);
            }
            if (fc == 0x04 || protoKey == "SHENGYANG") { startAddr = 0x1000; return true; }
            if (isVoltronicHdr || protoKey == "VOLTRONIC")
            {
                if (regCount == 6) { startAddr = 0x0030; return true; }
                if (regCount == 10) { startAddr = 0x0060; return true; }
                if (regCount == 5 || regCount == 7 || regCount == 3) { startAddr = 0x0070; return true; }
                if (regCount == 11) { startAddr = 0x0025; return true; }
                if (regCount == 21) { startAddr = 0x0010; return true; }
            }
            if (protoKey == "CVTE" && (regCount == 12 || regCount == 13 || regCount == 23)) { startAddr = 0x0020; return true; }
            if (protoKey == "GROWATT")
            {
                if (regCount == 17 || regCount == 23) { startAddr = 0x0013; return true; }
                if (regCount == 15) { startAddr = 0x0014; return true; }
                if (regCount == 35) { startAddr = 0x0001; return true; }
            }
            return false;
        }

        private static void AppendModbusRegTable(StringBuilder sb, string protoKey, byte fc, byte[] raw, int dataStart, int regCount, bool hasStart, ushort startAddr)
        {
            List<string[]> rows = new List<string[]>();
            for (int i = 0; i < regCount; i++)
            {
                int idx = dataStart + i * 2;
                if (idx + 1 >= raw.Length - 2) break;
                ushort uVal = (ushort)((raw[idx] << 8) | raw[idx + 1]); short sVal = (short)uVal;
                string scale = PadLeftDisplay(string.Format("{0:F2}", sVal / 100.0), 7) + " (÷100)";
                if (!hasStart) rows.Add(new string[] { string.Format("Word #{0}", i), string.Format("0x{0:X4}", uVal), uVal.ToString(), sVal.ToString(), scale });
                else { ushort addr = (ushort)(startAddr + i); rows.Add(new string[] { string.Format("Word #{0}", i), string.Format("0x{0:X4}", addr), string.Format("0x{0:X4}", uVal), uVal.ToString(), scale, ProtocolRegisterMaps.FormatModbusRegisterSemantic(protoKey, fc, addr, uVal, sVal) }); }
            }
            if (!hasStart) AppendTable(sb, new string[] { "寄存器序", "十六进制", "无符号十进", "有符号十进", "常见缩放参考" }, new int[] { 8, 8, 10, 10, 14 }, rows, false);
            else AppendTable(sb, new string[] { "寄存器序", "寄存器址", "十六进制", "无符号值", "常见缩放参考", "协议字段与物理量解析" }, new int[] { 8, 8, 8, 8, 14, 36 }, rows, true);
        }

        private static void DissectPylonFrame(StringBuilder sb, byte[] raw, DissectContext ctx)
        {
            string ascii = Encoding.ASCII.GetString(raw).TrimEnd('\r', '\n');
            bool chkOk = PylonChecksum.Verify(raw);
            ushort calcChk = raw.Length >= 6 ? PylonChecksum.Calculate(raw, 1, raw.Length - 6) : (ushort)0;
            sb.AppendLine("[协议帧类型] : Pylontech RS485 ASCII 协议帧");
            AppendWrappedSummary(sb, "[ASCII 文本] : ", ascii + "\\r", 74);
            sb.AppendLine(string.Format("[CHKSUM校验] : {0} (计算值: 0x{1:X4})", chkOk ? "✓ 校验通过 (PASS)" : "✕ 校验错误 (FAIL)", calcChk));
            if (ascii.Length < 17) { sb.AppendLine("⚠️ 帧长度不足 17 字符。"); return; }

            string ver = ascii.Substring(1, 2).ToUpperInvariant(), adr = ascii.Substring(3, 2).ToUpperInvariant(), cid1 = ascii.Substring(5, 2).ToUpperInvariant();
            string cid2Rtn = ascii.Substring(7, 2).ToUpperInvariant(), lenField = ascii.Substring(9, 4).ToUpperInvariant(), chkStr = ascii.Substring(ascii.Length - 4, 4);
            int infoHexLen = ascii.Length - 17;
            string info = infoHexLen > 0 ? ascii.Substring(13, infoHexLen).ToUpperInvariant() : "";
            ushort lenWord;
            bool lenParsed = ushort.TryParse(lenField, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out lenWord);
            int lenid = lenWord & 0x0FFF, rxLchk = (lenWord >> 12) & 0x0F, expLchk = (~(((lenid >> 8) & 0x0F) + ((lenid >> 4) & 0x0F) + (lenid & 0x0F)) + 1) & 0x0F;
            bool lchkOk = lenParsed && rxLchk == expLchk && (lenid & 1) == 0 && infoHexLen == lenid;
            sb.AppendLine(string.Format("[LCHKSUM校验]: {0} (LCHK=0x{1:X1}/期望0x{2:X1}, LENID={3}, 实测={4})", lchkOk ? "✓ 长度校验通过 (PASS)" : "✕ 长度校验失败 (FAIL)", rxLchk, expLchk, lenid, infoHexLen));

            bool isReq = (ctx != null && ctx.IsTx.HasValue) ? ctx.IsTx.Value : (lenid <= 2 && ProtocolRegisterMaps.IsKnownPylonCid2(cid2Rtn));
            sb.AppendLine(string.Format("[报文属性]   : {0}", isReq ? "主机请求帧 (Request)" : "从机响应帧 (Response)")).AppendLine();
            List<string[]> hdr = new List<string[]>();
            hdr.Add(new string[] { "SOI", "0x7E (~)", "起始标志位" });
            hdr.Add(new string[] { "VER", ver, string.Format("协议版本号 (V{0})", ver) });
            hdr.Add(new string[] { "ADR", "0x" + adr, "电池包通信地址" });
            hdr.Add(new string[] { "CID1", "0x" + cid1, "设备类型码 (46H=磷酸铁锂电池)" });
            hdr.Add(new string[] { isReq ? "CID2" : "RTN", "0x" + cid2Rtn, isReq ? ProtocolRegisterMaps.GetPylonCid2Description(cid2Rtn) : ProtocolRegisterMaps.GetPylonRtnDescription(cid2Rtn) });
            hdr.Add(new string[] { "LENGTH", "0x" + lenField, string.Format("LENID={0} HEX字符 ({1})", infoHexLen, lchkOk ? "合法" : "异常") });
            hdr.Add(new string[] { "CHKSUM", "0x" + chkStr, string.Format("帧校验和 ({0})", chkOk ? "合法" : "异常") });
            hdr.Add(new string[] { "EOI", "0x0D(\\r)", "结束标志位 (CR)" });
            AppendTable(sb, new string[] { "字段名称", "报文内容", "物理意义与规范解析" }, new int[] { 8, 8, 42 }, hdr, true);

            if (isReq && info.Length == 2) { sb.AppendLine().AppendLine(string.Format("• 请求载荷 Command Value : 0x{0} (目标模块/子地址)", info)); return; }
            if (!isReq && cid2Rtn == "00" && info.Length > 0 && IsHexAscii(info))
            {
                string pairedCid2 = ResolvePylonPairedCid2(info, ctx);
                if (!string.IsNullOrEmpty(pairedCid2)) { sb.AppendLine(); ExpandPylonInfo(sb, pairedCid2, ver, info); return; }
            }
            if (info.Length > 0) { sb.AppendLine().AppendLine("[INFO 数据域载荷]:"); for (int k = 0; k < info.Length; k += 64) sb.AppendLine("  " + info.Substring(k, Math.Min(64, info.Length - k))); }
        }

        private static string ResolvePylonPairedCid2(string info, DissectContext ctx)
        {
            if (ctx != null && ctx.RequestFunctionCode != 0 && ProtocolRegisterMaps.IsKnownPylonCid2(ctx.RequestFunctionCode.ToString("X2")))
                return ctx.RequestFunctionCode.ToString("X2");
            if (ctx != null && ctx.TxContextBytes != null && ctx.TxContextBytes.Length >= 9 && ctx.TxContextBytes[0] == 0x7E)
            { string h = Encoding.ASCII.GetString(ctx.TxContextBytes, 7, 2).ToUpperInvariant(); if (ProtocolRegisterMaps.IsKnownPylonCid2(h)) return h; }
            string sum = ctx != null ? (ctx.Summary ?? "").ToUpperInvariant() : "";
            string[] cands = new string[] { "60", "61", "62", "63", "64", "42", "44", "47", "4F", "51", "92", "93", "96" };
            for (int i = 0; i < cands.Length; i++) if (sum.Contains(cands[i] + "H")) return cands[i];
            int n = info.Length;
            if (n == 8) return "62"; if (n == 12) return "96"; if (n == 18) return "63"; if (n == 20) return "92";
            if (n == 34) return "93"; if (n == 50) return "47"; if (n == 64) return "51";
            if (n == 98) return (ProtocolRegisterMaps.HexU8(info, 64) <= 16 && IsPrintableHexAscii(info, 0, 10)) ? "60" : "61";
            if (n >= 32)
            {
                int m = ProtocolRegisterMaps.HexU8(info, 4), t42 = 6 + m * 4, t44 = 6 + m * 2;
                if (n >= t42 + 2) { int c42 = t42 + 2 + ProtocolRegisterMaps.HexU8(info, t42) * 4; if (n == c42 + 22 || n == c42 + 34) return "42"; }
                if (n >= t44 + 2) { int tail44 = t44 + 2 + ProtocolRegisterMaps.HexU8(info, t44) * 2; if (n == tail44 + 16 || n == tail44 + 18) return "44"; }
            }
            return "";
        }

        private static void ExpandPylonInfo(StringBuilder sb, string cid2, string ver, string info)
        {
            List<string[]> rows = ProtocolRegisterMaps.BuildPylonInfoRows(cid2, ver, info);
            if (rows.Count > 0) AppendTable(sb, new string[] { string.Format("PYLON {0}H 载荷解析", cid2), "物理意义与解码值" }, new int[] { 20, 56 }, rows, true);
        }

        private static void DissectJbdFrame(StringBuilder sb, byte[] raw, DissectContext ctx)
        {
            int coreLen, cbLen;
            bool isReq = JbdChecksum.VerifyRequest(raw, 0, raw.Length, out coreLen, out cbLen), isResp = JbdChecksum.VerifyResponse(raw, 0, raw.Length, out coreLen);
            bool isHostReq = (raw.Length >= 2 && (raw[1] == 0xA5 || raw[1] == 0x5A)) || (ctx != null && ctx.IsTx == true);
            sb.AppendLine("[协议帧类型] : JBD (RS485/UART V12) 二进制协议帧");
            if (raw.Length < 4) { sb.AppendLine("⚠️ 帧长度不足 4 字节，无法解析 JBD 字段。"); return; }

            byte dLen = raw[3], cmd = isHostReq ? raw[2] : raw[1], status = raw[2];
            ushort frameChk = (raw.Length >= 4 + dLen + 2) ? (ushort)((raw[4 + dLen] << 8) | raw[4 + dLen + 1]) : (ushort)0;
            ushort calcChk = (raw.Length >= 4 + dLen) ? JbdChecksum.Calculate(raw, 2, 2 + dLen) : (ushort)0;
            bool chkOk = (isHostReq ? isReq : isResp) || (frameChk == calcChk && raw.Length >= 7 + dLen && raw[4 + dLen + 2] == 0x77);
            sb.AppendLine(string.Format("[报文属性]   : {0}", isHostReq ? string.Format("主机下发{0}指令帧 (RW=0x{1:X2})", raw[1] == 0xA5 ? "读取" : "写入/控制", raw[1]) : "BMS 从机响应帧 (Slave Response)"));
            sb.AppendLine(string.Format("[校验码状态] : {0} (报文值: 0x{1:X4}, 计算值: 0x{2:X4})", chkOk ? "✓ 校验通过 (PASS)" : "✕ 校验错误 (FAIL)", frameChk, calcChk)).AppendLine();

            List<string[]> hdr = new List<string[]>();
            hdr.Add(new string[] { "SOI", "0xDD", "起始标志位 (Start of Frame)" });
            if (isHostReq) { hdr.Add(new string[] { "R/W 标志", string.Format("0x{0:X2}", raw[1]), raw[1] == 0xA5 ? "0xA5 (读数据/状态)" : "0x5A (写控制/参数)" }); hdr.Add(new string[] { "命令码", string.Format("0x{0:X2}", cmd), ProtocolRegisterMaps.GetJbdCmdDescription(cmd, raw[1]) }); }
            else { hdr.Add(new string[] { "命令码", string.Format("0x{0:X2}", cmd), ProtocolRegisterMaps.GetJbdResponseCmdDescription(cmd, status, dLen) }); hdr.Add(new string[] { "状态码", string.Format("0x{0:X2}", status), ProtocolRegisterMaps.GetJbdStatusDescription(status) }); }
            hdr.Add(new string[] { "数据长度", string.Format("0x{0:X2}({0})", dLen), string.Format("数据载荷长度 ({0} 字节)", dLen) });
            hdr.Add(new string[] { "校验和", string.Format("0x{0:X4}", frameChk), "CMD/STATUS+LEN+DATA 累加和取反加1" });
            hdr.Add(new string[] { "EOI", "0x77", "结束标志位 (End of Frame)" });
            int actualCb = Math.Max(0, Math.Min(4, raw.Length - (7 + dLen)));
            if (actualCb > 0) hdr.Add(new string[] { "CALLBACK", BitConverter.ToString(raw, 7 + dLen, actualCb).Replace("-", " "), string.Format("尾随透传/回显 ID ({0} 字节)", actualCb) });
            AppendTable(sb, new string[] { "字段名称", "报文内容", "物理意义与规范解析" }, new int[] { 8, 8, 42 }, hdr, true);
            if (raw.Length < 4 + dLen) return;

            if (isHostReq)
            {
                if (dLen == 0) return;
                sb.AppendLine();
                if (cmd == 0xFB && raw[1] == 0x5A && dLen >= 2) sb.AppendLine("• 0xFB 控制载荷 : " + ProtocolRegisterMaps.FormatJbdFbControlPayload(raw[4], raw[5]));
                else if (cmd == 0xFA && dLen >= 3)
                {
                    ushort pAddr = (ushort)((raw[4] << 8) | raw[5]);
                    sb.AppendLine(string.Format("• 0xFA 参数地址 : 0x{0:X4}, 寄存器数量={1}", pAddr, raw[6]));
                    if (raw[1] == 0x5A && dLen >= 3 + raw[6] * 2)
                        for (int k = 0; k < raw[6]; k++) { ushort v = (ushort)((raw[7 + k * 2] << 8) | raw[8 + k * 2]); sb.AppendLine(string.Format("  - Param[0x{0:X4}] = 0x{1:X4} (u:{1}, s:{2})", (ushort)(pAddr + k), v, (short)v)); }
                }
                else if (cmd == 0x00 && raw[1] == 0x5A && dLen >= 2) sb.AppendLine(string.Format("• 工厂模式密码  : 0x{0:X2}{1:X2}", raw[4], raw[5]));
                else if (cmd == 0x0A && dLen >= 1) sb.AppendLine(string.Format("• 0x0A 控制子命令: 0x{0:X2}", raw[4]));
                else if (cmd == 0xFC && dLen >= 1) sb.AppendLine(string.Format("• 0xFC 加热动作  : 0x{0:X2} ({1})", raw[4], raw[4] == 0x01 ? "开启加热" : (raw[4] == 0x02 ? "关闭加热" : "其他")));
                else sb.AppendLine("• 载荷数据 HEX  : " + BitConverter.ToString(raw, 4, dLen).Replace("-", " "));
                return;
            }
            if (status == 0x00) DissectJbdResponsePayload(sb, raw, cmd, dLen);
        }

        private static void DissectJbdResponsePayload(StringBuilder sb, byte[] raw, byte cmd, byte dLen)
        {
            List<string[]> rows = new List<string[]>();
            if (cmd == 0x03 && dLen >= 23)
            {
                ushort uVolt = (ushort)((raw[4] << 8) | raw[5]), uRem = (ushort)((raw[8] << 8) | raw[9]), uFull = (ushort)((raw[10] << 8) | raw[11]), uCyc = (ushort)((raw[12] << 8) | raw[13]), prot = (ushort)((raw[20] << 8) | raw[21]);
                short sCurr = (short)((raw[6] << 8) | raw[7]); byte rsoc = raw[23], fet = raw[24], strings = raw[25], ntc = raw[26];
                double iScale = (fet & 0x80) != 0 ? 10.0 : 100.0;
                R(rows, "电池组总电压", string.Format("{0:F2} V ({1} × 10mV)", uVolt / 100.0, uVolt));
                R(rows, "充放电实时电流", string.Format("{0:F2} A ({1}, 单位={2})", sCurr / iScale, sCurr >= 0 ? "充电" : "放电", (fet & 0x80) != 0 ? "0.1A" : "10mA"));
                R(rows, "剩余/满充容量", string.Format("{0:F2} Ah / {1:F2} Ah", uRem / iScale, uFull / iScale));
                R(rows, "SOC / 循环次数", string.Format("{0}% / {1} 次", rsoc, uCyc));
                R(rows, "MOS 开关状态(FET)", ProtocolRegisterMaps.FormatJbdFetBits(fet));
                R(rows, "电池串数/NTC探头", string.Format("{0} 串 / {1} 个探头", strings, ntc));
                for (int k = 0; k < ntc && dLen >= 23 + (k + 1) * 2; k++) { ushort tk = (ushort)((raw[27 + k * 2] << 8) | raw[28 + k * 2]); R(rows, string.Format("NTC 探头 #{0} 温度", k + 1), string.Format("{0:F1} °C ({1:F1} K)", (tk - 2731) / 10.0, tk / 10.0)); }
                R(rows, "保护状态字 (Prot)", ProtocolRegisterMaps.FormatJbdProtBits(prot));
                int tail = 4 + 23 + ntc * 2, tailBytes = (ntc * 2 <= dLen - 23) ? (dLen - 23 - ntc * 2) : 0;
                if (tailBytes >= 1) R(rows, "环境湿度", string.Format("{0} %", raw[tail]));
                if (tailBytes >= 3) R(rows, "告警状态字 (Alarm)", ProtocolRegisterMaps.FormatJbdAlarmBits((ushort)((raw[tail + 1] << 8) | raw[tail + 2])));
                if (tailBytes >= 5) R(rows, "尾部满充容量", string.Format("{0:F2} Ah", ((ushort)((raw[tail + 3] << 8) | raw[tail + 4])) / iScale));
                if (tailBytes >= 7) R(rows, "尾部剩余容量", string.Format("{0:F2} Ah", ((ushort)((raw[tail + 5] << 8) | raw[tail + 6])) / iScale));
                if (tailBytes >= 9) R(rows, "均衡电流", string.Format("{0} mA", (ushort)((raw[tail + 7] << 8) | raw[tail + 8])));
                sb.AppendLine(); AppendTable(sb, new string[] { "0x03 状态遥测属性", "解析数值与物理量" }, new int[] { 18, 58 }, rows, true);
            }
            else if (cmd == 0x04 && dLen >= 2) { for (int k = 0; k < dLen / 2; k++) { ushort cMv = (ushort)((raw[4 + k * 2] << 8) | raw[5 + k * 2]); R(rows, string.Format("Cell #{0}", k + 1), string.Format("0x{0:X4} -> {1} mV", cMv, cMv)); } sb.AppendLine(); AppendTable(sb, new string[] { "0x04 电芯电压", "测量值" }, new int[] { 18, 58 }, rows, false); }
            else if (cmd == 0x05 && dLen > 0) sb.AppendLine(string.Format("{0}• 硬件型号 ASCII: {1}", Environment.NewLine, Encoding.ASCII.GetString(raw, 4, dLen).TrimEnd('\0', ' ')));
            else if (cmd == 0x00 && dLen >= 2) { ushort chip = (ushort)((raw[4] << 8) | raw[5]); sb.AppendLine(string.Format("{0}• 芯片方案: {1}", Environment.NewLine, chip == 0 ? "TI 方案 (0x0000)" : string.Format("0x{0:X4}", chip))); }
            else if (cmd == 0xAA && dLen >= 24) { for (int i = 0; i < 12; i++) R(rows, ProtocolRegisterMaps.JbdAaCounterNames[i], ((ushort)((raw[4 + i * 2] << 8) | raw[5 + i * 2])).ToString()); sb.AppendLine(); AppendTable(sb, new string[] { "0xAA 保护历史统计", "累计触发次数" }, new int[] { 18, 58 }, rows, false); }
            else if (cmd == 0xFA && dLen >= 3)
            {
                ushort pAddr = (ushort)((raw[4] << 8) | raw[5]); byte cnt = raw[6]; int payLen = dLen - 3;
                if (dLen == 3) { sb.AppendLine(string.Format("{0}• 0xFA 写参数确认: 起始=0x{1:X4}, 数量={2}", Environment.NewLine, pAddr, cnt)); return; }
                if (pAddr == 0x0038 || pAddr == 0x0048 || pAddr == 0x0058) { int n = payLen > 1 ? Math.Min((int)raw[7], payLen - 1) : 0; sb.AppendLine(string.Format("{0}• 0xFA 字符串 (0x{1:X4}): {2}", Environment.NewLine, pAddr, n > 0 ? Encoding.ASCII.GetString(raw, 8, n).Trim('\0', ' ') : "")); return; }
                for (int k = 0; k < Math.Min((int)cnt, payLen / 2); k++) { ushort v = (ushort)((raw[7 + k * 2] << 8) | raw[8 + k * 2]); R(rows, string.Format("Param 0x{0:X4}", (ushort)(pAddr + k)), string.Format("0x{0:X4} (无符号:{1}, 有符号:{2})", v, v, (short)v)); }
                sb.AppendLine(); AppendTable(sb, new string[] { "0xFA 配置参数", "寄存器值" }, new int[] { 18, 58 }, rows, false);
            }
            else if (cmd == 0xF6)
            {
                if (dLen == 0) { sb.AppendLine(Environment.NewLine + "• 0xF6 写电芯内阻确认 OK"); return; }
                for (int k = 0; k < dLen / 2; k++) R(rows, string.Format("Cell #{0} 内阻", k + 1), string.Format("{0:F1} mΩ", ((ushort)((raw[4 + k * 2] << 8) | raw[5 + k * 2])) / 10.0));
                sb.AppendLine(); AppendTable(sb, new string[] { "0xF6 电芯内阻", "内阻值" }, new int[] { 18, 58 }, rows, false);
            }
        }

        private static void R(List<string[]> rows, string k, string v) { rows.Add(new string[] { k, v }); }
        private static bool IsHexAscii(string s) { if (string.IsNullOrEmpty(s)) return false; for (int i = 0; i < s.Length; i++) { char c = s[i]; if (!((c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f'))) return false; } return true; }
        private static bool IsPrintableHexAscii(string hex, int off, int bytes) { for (int i = 0; i < bytes; i++) { byte b = ProtocolRegisterMaps.HexU8(hex, off + i * 2); if (b != 0 && (b < 0x20 || b > 0x7E)) return false; } return true; }

        public static int GetCharDisplayWidth(char c)
        {
            if (c <= 0x00FF || (c >= 0x2500 && c <= 0x257F) || c == '✓' || c == '✕' || c == '•') return 1;
            if ((c >= 0x2E80 && c <= 0x9FFF) || (c >= 0xF900 && c <= 0xFAFF) || (c >= 0xFE30 && c <= 0xFE6F) || (c >= 0xFF01 && c <= 0xFF60)) return 2;
            return 1;
        }

        public static int GetDisplayWidth(string s) { if (string.IsNullOrEmpty(s)) return 0; int w = 0; for (int i = 0; i < s.Length; i++) w += GetCharDisplayWidth(s[i]); return w; }
        private static string PadLeftDisplay(string s, int targetWidth) { if (s == null) s = ""; int w = GetDisplayWidth(s); return w >= targetWidth ? s : (new string(' ', targetWidth - w) + s); }

        private static string PadRightDisplay(string s, int targetWidth)
        {
            if (s == null) s = "";
            int w = GetDisplayWidth(s);
            if (w <= targetWidth) return s + new string(' ', targetWidth - w);
            StringBuilder cut = new StringBuilder(); int cw = 0;
            for (int i = 0; i < s.Length; i++) { int charW = GetCharDisplayWidth(s[i]); if (cw + charW > targetWidth) break; cut.Append(s[i]); cw += charW; }
            return cut.ToString() + new string(' ', targetWidth - cw);
        }

        private static List<string> WrapLines(string content, int maxCols)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(content)) { lines.Add(""); return lines; }
            int pos = 0;
            while (pos < content.Length)
            {
                int cols = 0, end = pos, lastBreak = -1;
                while (end < content.Length)
                {
                    int cw = GetCharDisplayWidth(content[end]);
                    if (cols + cw > maxCols) break;
                    cols += cw;
                    if (content[end] == '|' || content[end] == ',' || content[end] == ' ') lastBreak = end + 1;
                    end++;
                }
                int cutEnd = (end < content.Length && lastBreak > pos + 4) ? lastBreak : Math.Max(pos + 1, end);
                lines.Add(content.Substring(pos, cutEnd - pos).Trim());
                pos = cutEnd;
                while (pos < content.Length && content[pos] == ' ') pos++;
            }
            return lines;
        }

        private static void AppendTable(StringBuilder sb, string[] headers, int[] widths, List<string[]> rows, bool wrapLastCol)
        {
            StringBuilder top = new StringBuilder("┌"), mid = new StringBuilder("├"), bot = new StringBuilder("└"), hdr = new StringBuilder("│");
            for (int c = 0; c < widths.Length; c++)
            {
                string bar = new string('─', widths[c] + 2);
                top.Append(bar).Append(c < widths.Length - 1 ? "┬" : "┐");
                mid.Append(bar).Append(c < widths.Length - 1 ? "┼" : "┤");
                bot.Append(bar).Append(c < widths.Length - 1 ? "┴" : "┘");
                hdr.Append(" ").Append(PadRightDisplay(headers[c], widths[c])).Append(" │");
            }
            sb.AppendLine(top.ToString()).AppendLine(hdr.ToString()).AppendLine(mid.ToString());
            int last = widths.Length - 1;
            for (int r = 0; r < rows.Count; r++)
            {
                List<string> tailLines = wrapLastCol ? WrapLines(rows[r][last], widths[last]) : new List<string>(new string[] { rows[r][last] });
                for (int li = 0; li < tailLines.Count; li++)
                {
                    StringBuilder line = new StringBuilder("│");
                    for (int c = 0; c < last; c++) line.Append(" ").Append(PadRightDisplay(li == 0 ? rows[r][c] : "", widths[c])).Append(" │");
                    line.Append(" ").Append(PadRightDisplay(tailLines[li], widths[last])).Append(" │");
                    sb.AppendLine(line.ToString());
                }
            }
            sb.AppendLine(bot.ToString());
        }

        private static void AppendFormattedHexBlock(StringBuilder sb, string prefix, byte[] raw)
        {
            if (raw == null || raw.Length == 0) return;
            if (raw.Length <= 16) { sb.AppendLine(prefix + BitConverter.ToString(raw).Replace("-", " ")); return; }
            string indent = new string(' ', GetDisplayWidth(prefix));
            for (int offset = 0; offset < raw.Length; offset += 16)
            {
                int count = Math.Min(16, raw.Length - offset);
                StringBuilder lh = new StringBuilder(); lh.AppendFormat("[{0:D2}..{1:D2}] ", offset, offset + count - 1);
                for (int i = 0; i < count; i++) { if (i == 8) lh.Append(' '); lh.AppendFormat("{0:X2}", raw[offset + i]); if (i < count - 1) lh.Append(' '); }
                sb.AppendLine((offset == 0 ? prefix : indent) + lh.ToString());
            }
        }

        private static void AppendWrappedSummary(StringBuilder sb, string prefix, string content, int maxCols)
        {
            if (string.IsNullOrEmpty(content)) return;
            List<string> lines = WrapLines(content, maxCols);
            string indent = new string(' ', GetDisplayWidth(prefix));
            for (int i = 0; i < lines.Count; i++) sb.AppendLine((i == 0 ? prefix : indent) + lines[i]);
        }
    }
}
