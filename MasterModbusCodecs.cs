using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BMS_Protocol_Simulator
{
    public static class MasterModbusCodecs
    {
        public static IMasterProtocolCodec TryCreate(IBmsProtocolHandler handler)
        {
            if (handler is CvteModbusHandler) return new CvteMasterCodec();
            if (handler is GrowattModbusHandler) return new GrowattMasterCodec();
            if (handler is VoltronicModbusHandler) return new VoltronicMasterCodec();
            if (handler is LibModbusHandler) return new ShengyangMasterCodec();
            return null;
        }
    }

    public abstract class ModbusMasterCodecBase : IMasterProtocolCodec
    {
        public abstract string ProtocolName { get; }
        public abstract int GetPhaseCount(PollProfile profile);
        public abstract MasterPollRequest BuildPollRequest(byte targetId, int pollPhase, PollProfile profile);
        public abstract MasterDecodeResult DecodeResponse(MasterPollRequest request, byte[] rxFrame, int rxLength, MasterTelemetrySnapshot snapshot);
        public virtual byte[] GetScanAddressCandidates() { return BuildScanIds(false); }

        public virtual bool ValidateScanResponse(byte probedId, byte[] txProbe, byte[] rxFrame, int rxLength, out byte confirmedId)
        {
            confirmedId = probedId;
            if (rxFrame == null || rxLength < 5 || rxLength > rxFrame.Length) return false;
            if (txProbe != null && rxLength == txProbe.Length && MasterPollingEngine.IsExactEcho(txProbe, rxFrame, rxLength)) return false;
            if (!ModbusCrc.Check(rxFrame, rxLength) || rxFrame[0] != probedId) return false;
            confirmedId = rxFrame[0];
            return true;
        }

        protected static byte[] BuildScanIds(bool appendZero)
        {
            byte[] ids = new byte[appendZero ? 16 : 15];
            for (int i = 0; i < 15; i++) ids[i] = (byte)(i + 1);
            if (appendZero) ids[15] = 0;
            return ids;
        }

        protected static byte[] BuildReadFrame(byte id, byte fc, ushort start, ushort count)
        {
            byte[] f = new byte[8];
            f[0] = id; f[1] = fc; f[2] = (byte)(start >> 8); f[3] = (byte)(start & 0xFF); f[4] = (byte)(count >> 8); f[5] = (byte)(count & 0xFF);
            ushort crc = ModbusCrc.Calculate(f, 6); f[6] = (byte)(crc >> 8); f[7] = (byte)(crc & 0xFF);
            return f;
        }

        protected static byte[] BuildRead0x11Frame(byte id)
        {
            byte[] f = new byte[4]; f[0] = id; f[1] = 0x11;
            ushort crc = ModbusCrc.Calculate(f, 2); f[2] = (byte)(crc >> 8); f[3] = (byte)(crc & 0xFF);
            return f;
        }

        protected static byte[] BuildWrite10Frame(byte id, ushort start, ushort[] values)
        {
            int n = values != null ? values.Length : 0;
            byte[] f = new byte[9 + n * 2];
            f[0] = id; f[1] = 0x10; f[2] = (byte)(start >> 8); f[3] = (byte)(start & 0xFF); f[4] = (byte)(n >> 8); f[5] = (byte)(n & 0xFF); f[6] = (byte)(n * 2);
            for (int i = 0; i < n; i++) { f[7 + i * 2] = (byte)(values[i] >> 8); f[8 + i * 2] = (byte)(values[i] & 0xFF); }
            ushort crc = ModbusCrc.Calculate(f, 7 + n * 2); f[7 + n * 2] = (byte)(crc >> 8); f[8 + n * 2] = (byte)(crc & 0xFF);
            return f;
        }

        protected static MasterPollRequest MakeRequest(byte id, int phase, int total, byte fc, ushort start, ushort count, byte[] frame, string tag)
        {
            return new MasterPollRequest { TargetId = id, PollPhase = phase, TotalPhases = total, FrameBytes = frame, FunctionCode = fc, StartAddress = start, RegisterCount = count, RequestTag = tag };
        }

        protected static MasterPollRequest BuildPhasedRead03(byte id, int pollPhase, int total, ushort[] starts, ushort[] counts)
        {
            int phase = ((pollPhase % total) + total) % total;
            return MakeRequest(id, phase, total, 0x03, starts[phase], counts[phase], BuildReadFrame(id, 0x03, starts[phase], counts[phase]), string.Format("FC=0x03 0x{0:X4}+{1}", starts[phase], counts[phase]));
        }

        protected static ushort ResolveStartAddress(MasterPollRequest request)
        {
            if (request == null) return 0;
            if (request.StartAddress != 0) return request.StartAddress;
            return (request.FrameBytes != null && request.FrameBytes.Length >= 6) ? (ushort)((request.FrameBytes[2] << 8) | request.FrameBytes[3]) : (ushort)0;
        }

        private static bool PrecheckModbusFrame(byte[] rxFrame, int rxLength, string tag, out byte fc, out MasterDecodeResult err)
        {
            fc = 0; err = null;
            if (rxFrame == null || rxLength < 5 || rxLength > rxFrame.Length) { err = new MasterDecodeResult { ErrorReason = "Modbus frame too short" }; return false; }
            if (!ModbusCrc.Check(rxFrame, rxLength)) { err = new MasterDecodeResult { IsChecksumError = true, ErrorReason = "Modbus CRC invalid" }; return false; }
            fc = rxFrame[1];
            if ((fc & 0x80) != 0 && rxLength == 5)
            {
                err = new MasterDecodeResult { IsProtocolException = true, ErrorReason = string.Format("Modbus exception 0x{0:X2}", rxFrame[2]),
                    Summary = string.Format("[{0}] 从机异常响应 ID:{1:X2}, FC:0x{2:X2}, 错误码:0x{3:X2}", tag, rxFrame[0], fc, rxFrame[2]) };
                return false;
            }
            return true;
        }

        protected static bool TryParseStandardResponse(byte[] rxFrame, int rxLength, string protoTag, out byte fc, out ushort[] regs, out byte[] rawPayload, out MasterDecodeResult errorResult)
        {
            regs = null; rawPayload = null;
            if (!PrecheckModbusFrame(rxFrame, rxLength, protoTag, out fc, out errorResult)) return false;
            if (fc == 0x06 || fc == 0x10) { if (rxLength != 8) { errorResult = new MasterDecodeResult { ErrorReason = "Invalid ACK length" }; return false; } regs = new ushort[0]; return true; }
            if (fc == 0x03 || fc == 0x04 || fc == 0x11)
            {
                int byteCount = rxFrame[2];
                if (rxLength != 3 + byteCount + 2) { errorResult = new MasterDecodeResult { ErrorReason = string.Format("Response length mismatch ({0} != {1})", rxLength, 3 + byteCount + 2) }; return false; }
                rawPayload = new byte[byteCount]; Array.Copy(rxFrame, 3, rawPayload, 0, byteCount);
                if (fc == 0x03 || fc == 0x04) { regs = new ushort[byteCount / 2]; for (int i = 0; i < regs.Length; i++) regs[i] = (ushort)((rawPayload[i * 2] << 8) | rawPayload[i * 2 + 1]); }
                return true;
            }
            errorResult = new MasterDecodeResult { ErrorReason = string.Format("Unsupported FC 0x{0:X2}", fc) }; return false;
        }

        protected static bool TryParseVoltronicResponse(byte[] rxFrame, int rxLength, out byte fc, out ushort[] regs, out MasterDecodeResult errorResult)
        {
            regs = null;
            if (!PrecheckModbusFrame(rxFrame, rxLength, "VOLTRONIC", out fc, out errorResult)) return false;
            if (fc == 0x10 || fc == 0x06) { if (rxLength != 8) { errorResult = new MasterDecodeResult { ErrorReason = "Invalid Voltronic ACK length" }; return false; } regs = new ushort[0]; return true; }
            if (fc == 0x03)
            {
                int regCnt = (rxFrame[2] << 8) | rxFrame[3];
                if (regCnt <= 0 || rxLength != 4 + regCnt * 2 + 2) { errorResult = new MasterDecodeResult { ErrorReason = string.Format("Voltronic 4B length mismatch (regs={0}, len={1})", regCnt, rxLength) }; return false; }
                regs = new ushort[regCnt]; for (int i = 0; i < regCnt; i++) regs[i] = (ushort)((rxFrame[4 + i * 2] << 8) | rxFrame[5 + i * 2]);
                return true;
            }
            errorResult = new MasterDecodeResult { ErrorReason = string.Format("Unsupported Voltronic FC 0x{0:X2}", fc) }; return false;
        }

        protected static void RecordRawRegisters(MasterTelemetrySnapshot s, ushort startAddr, ushort[] regs)
        {
            if (s == null || regs == null || regs.Length == 0) return;
            if (s.RawRegisters == null) s.RawRegisters = new Dictionary<string, ushort>();
            for (int i = 0; i < regs.Length; i++) s.RawRegisters["0x" + ((ushort)(startAddr + i)).ToString("X4")] = regs[i];
        }

        protected static string DecodeAsciiBigEndian(ushort[] regs, int startIdx, int count)
        {
            if (regs == null || startIdx < 0 || count <= 0 || startIdx + count > regs.Length) return "";
            byte[] buf = new byte[count * 2];
            for (int i = 0; i < count; i++) { ushort v = regs[startIdx + i]; buf[i * 2] = (byte)(v >> 8); buf[i * 2 + 1] = (byte)(v & 0xFF); }
            return Encoding.ASCII.GetString(buf).Trim('\0', ' ');
        }

        protected static void DecodeCommonStatusWord(MasterTelemetrySnapshot s, string key, ushort v)
        {
            s.RawBitmaps[key] = "0x" + v.ToString("X4");
            s.StatusBalancing = (v & (1 << 3)) != 0; s.StatusSleep = (v & (1 << 4)) != 0;
            s.StatusDischargeEnable = (v & (1 << 5)) != 0; s.StatusChargeEnable = (v & (1 << 6)) != 0; s.StatusForceCharge = (v & (1 << 12)) != 0;
        }

        protected static void DecodePrefixedCells(MasterTelemetrySnapshot s, ushort[] regs, int maxCells, int multToMv)
        {
            if (regs == null || regs.Length < 1) return;
            int cnt = regs[0];
            if (cnt < 1 || cnt > maxCells) return;
            s.CellCount = cnt;
            int avail = Math.Min(cnt, regs.Length - 1);
            ushort[] cells = new ushort[avail];
            for (int i = 0; i < avail; i++) cells[i] = (ushort)Math.Min(65535, regs[1 + i] * multToMv);
            s.CellVoltagesMv = cells;
        }

        protected static string Inv(long v) { return v.ToString(CultureInfo.InvariantCulture); }
        protected static string InvF1(double v) { return v.ToString("F1", CultureInfo.InvariantCulture); }
        private static void AddFlag(List<string> list, bool? flag, string label) { if (flag == true) list.Add(label); }

        protected static string BuildSummaryWithTags(string prefix, MasterTelemetrySnapshot s)
        {
            if (s == null) return prefix;
            List<string> p = new List<string>(), w = new List<string>();
            AddFlag(p, s.ProtOverVolt, "过压保护"); AddFlag(p, s.ProtUnderVolt, "欠压保护"); AddFlag(p, s.ProtOverCurrent, "过流保护"); AddFlag(p, s.ProtShortCircuit, "短路保护");
            AddFlag(p, s.ProtHighTemp, "过温保护"); AddFlag(p, s.ProtUnderTemp, "欠温保护"); AddFlag(p, s.ProtSystemFault, "系统故障"); AddFlag(p, s.ProtSoftStart, "软起动失败");
            AddFlag(w, s.WarnSingleOverVolt, "单体过压告警"); AddFlag(w, s.WarnSingleUnderVolt, "单体欠压告警"); AddFlag(w, s.WarnGlobalOverVolt, "总压过压告警"); AddFlag(w, s.WarnGlobalUnderVolt, "总压欠压告警");
            AddFlag(w, s.WarnOverCurrent, "过流告警"); AddFlag(w, s.WarnHighTemp, "高温告警"); AddFlag(w, s.WarnLowTemp, "低温告警"); AddFlag(w, s.WarnVoltDiff, "压差过大"); AddFlag(w, s.WarnLowCapacity, "低电量告警");
            string tags = "";
            if (p.Count > 0) tags += string.Format(" [保护跳闸: {0}]", string.Join(",", p.ToArray()));
            if (w.Count > 0) tags += string.Format(" [告警提示: {0}]", string.Join(",", w.ToArray()));
            return prefix + tags;
        }

        protected MasterDecodeResult FinalizeSuccess(MasterPollRequest request, MasterTelemetrySnapshot snapshot, string summaryPrefix)
        {
            if (snapshot != null) { snapshot.LastUpdatedUtc = DateTime.UtcNow; snapshot.ProtocolName = ProtocolName; if (request != null) snapshot.TargetId = request.TargetId; snapshot.SuccessfulFrames++; }
            return new MasterDecodeResult { Success = true, Summary = BuildSummaryWithTags(summaryPrefix, snapshot) };
        }
    }

    public sealed class CvteMasterCodec : ModbusMasterCodecBase
    {
        private static readonly ushort[] Starts = new ushort[] { 0x0020, 0x0040, 0x0060, 0x0001, 0x0011 };
        private static readonly ushort[] Counts = new ushort[] { 23, 27, 15, 16, 15 };
        public override string ProtocolName { get { return "CVTE (Modbus RTU)"; } }
        public override int GetPhaseCount(PollProfile profile) { return profile == PollProfile.Full ? 5 : 1; }
        public override MasterPollRequest BuildPollRequest(byte targetId, int pollPhase, PollProfile profile) { return BuildPhasedRead03(targetId, pollPhase, GetPhaseCount(profile), Starts, Counts); }

        public override MasterDecodeResult DecodeResponse(MasterPollRequest request, byte[] rxFrame, int rxLength, MasterTelemetrySnapshot snapshot)
        {
            byte fc; ushort[] regs; byte[] rawPayload; MasterDecodeResult err;
            if (!TryParseStandardResponse(rxFrame, rxLength, "CVTE", out fc, out regs, out rawPayload, out err)) return err;
            MasterTelemetrySnapshot s = snapshot ?? new MasterTelemetrySnapshot();
            if (fc == 0x06 || fc == 0x10) return FinalizeSuccess(request, snapshot, string.Format("[CVTE] 写确认 FC=0x{0:X2}", fc));
            if (fc != 0x03) return new MasterDecodeResult { ErrorReason = "CVTE unexpected FC" };

            ushort startAddr = ResolveStartAddress(request);
            RecordRawRegisters(s, startAddr, regs);

            if (startAddr >= 0x0020 && startAddr <= 0x0036)
            {
                DecodeCoreBlock(s, startAddr, regs);
                return FinalizeSuccess(request, snapshot, string.Format("[CVTE] 0x{0:X4}+{1}: V={2:F2}V, I={3:F2}A, SOC={4:F0}%, CV={5:F2}V", startAddr, regs.Length, s.Voltage ?? 0.0, s.Current ?? 0.0, s.SOC ?? 0.0, s.CVVoltage ?? 0.0));
            }
            if (startAddr == 0x0040) { DecodePrefixedCells(s, regs, 26, 1); return FinalizeSuccess(request, snapshot, string.Format("[CVTE] 单体电芯采集: {0}串", s.CellCount ?? 0)); }
            if (startAddr == 0x0060 && regs.Length >= 5)
            {
                s.ExtraFields["EnvTemp_C"] = Inv((short)regs[0]); s.ExtraFields["MosTemp1_C"] = Inv((short)regs[1]); s.ExtraFields["MosTemp2_C"] = Inv((short)regs[2]); s.ExtraFields["MosTemp3_C"] = Inv((short)regs[3]); s.ExtraFields["NtcCount"] = Inv(regs[4]);
                int ntcCnt = (regs[4] <= 10) ? Math.Min((int)regs[4], Math.Max(0, regs.Length - 5)) : 0;
                if (ntcCnt > 0) { double[] temps = new double[ntcCnt]; for (int i = 0; i < ntcCnt; i++) { short t = (short)regs[5 + i]; temps[i] = t; s.ExtraFields["Ntc" + (i + 1) + "_C"] = Inv(t); } s.TemperaturesC = temps; }
                return FinalizeSuccess(request, snapshot, string.Format("[CVTE] 多路温度采集: {0}路NTC", ntcCnt));
            }
            if (startAddr == 0x0001) { s.SerialNumber = DecodeAsciiBigEndian(regs, 0, regs.Length); return FinalizeSuccess(request, snapshot, "[CVTE] SN=" + s.SerialNumber); }
            if (startAddr == 0x0011 && regs.Length >= 1)
            {
                s.FirmwareVersion = string.Format("V{0}.{1}", (regs[0] >> 8) & 0xFF, regs[0] & 0xFF);
                if (regs.Length >= 2) s.ManufacturerName = string.Format("CVTE-0x{0:X4}", regs[1]);
                if (regs.Length >= 15) { string sig = DecodeAsciiBigEndian(regs, 11, 4); s.ExtraFields["ProtocolSignature"] = sig; if (string.IsNullOrEmpty(s.BatteryModel)) s.BatteryModel = sig; }
                return FinalizeSuccess(request, snapshot, "[CVTE] 版本=" + s.FirmwareVersion);
            }
            return FinalizeSuccess(request, snapshot, string.Format("[CVTE] 0x{0:X4}+{1}", startAddr, regs.Length));
        }

        private static void DecodeCoreBlock(MasterTelemetrySnapshot s, ushort startAddr, ushort[] regs)
        {
            for (int i = 0; i < regs.Length; i++)
            {
                ushort addr = (ushort)(startAddr + i); ushort v = regs[i];
                switch (addr)
                {
                    case 0x0020: DecodeCommonStatusWord(s, "0x0020", v); break;
                    case 0x0021: s.Voltage = v / 100.0; break; case 0x0022: s.Current = (short)v / 100.0; break; case 0x0023: s.Temperature = (short)v; break;
                    case 0x0024: s.SOC = v; break; case 0x0025: s.RemainingCapacity = v / 100.0; break; case 0x0026: s.FullCapacity = v / 100.0; break;
                    case 0x0027:
                        s.RawBitmaps["0x0027"] = "0x" + v.ToString("X4");
                        s.ProtOverVolt = (v & 0x0001) != 0; s.ProtUnderVolt = (v & 0x0002) != 0; s.ProtOverCurrent = (v & 0x0004) != 0; s.ProtShortCircuit = (v & 0x0008) != 0;
                        s.ProtHighTemp = (v & 0x0010) != 0; s.ProtUnderTemp = (v & 0x0020) != 0; s.ProtSystemFault = (v & 0x00C0) != 0; s.ProtSoftStart = (v & 0x0100) != 0;
                        break;
                    case 0x0028: // Guard H5: Bit6..15 reserved, do not parse
                        s.RawBitmaps["0x0028"] = "0x" + v.ToString("X4");
                        s.WarnSingleOverVolt = (v & 0x0001) != 0; s.WarnGlobalOverVolt = (v & 0x0001) != 0; s.WarnSingleUnderVolt = (v & 0x0002) != 0; s.WarnGlobalUnderVolt = (v & 0x0002) != 0;
                        s.WarnOverCurrent = (v & 0x0004) != 0; s.WarnHighTemp = (v & 0x0008) != 0; s.WarnLowTemp = (v & 0x0010) != 0; s.WarnVoltDiff = (v & 0x0020) != 0;
                        break;
                    case 0x0029: s.MaxChargeCurrent = v / 100.0; break; case 0x002A: s.CVVoltage = v / 100.0; break; case 0x002B: s.SOH = v; break; case 0x002C: s.CycleCount = v; break;
                    case 0x002D: s.ExtraFields["ChargeRemainMin"] = Inv(v); break; case 0x002E: s.ExtraFields["MaxCellV_mV"] = Inv(v); break;
                    case 0x002F: s.ExtraFields["MaxCellNo"] = Inv(v); break; case 0x0030: s.ExtraFields["MinCellV_mV"] = Inv(v); break;
                    case 0x0031: s.ExtraFields["MinCellNo"] = Inv(v); break; case 0x0032: s.ExtraFields["CellDiff_mV"] = Inv(v); break;
                    case 0x0033: s.ExtraFields["MaxCellTemp_C"] = Inv((short)v); break; case 0x0034: s.ExtraFields["MaxTempNo"] = Inv(v); break;
                    case 0x0035: s.ExtraFields["MinCellTemp_C"] = Inv((short)v); break; case 0x0036: s.ExtraFields["MinTempNo"] = Inv(v); break;
                }
            }
        }
    }

    public sealed class GrowattMasterCodec : ModbusMasterCodecBase
    {
        public override string ProtocolName { get { return "GROWATT (Modbus RTU)"; } }
        public override int GetPhaseCount(PollProfile profile) { return profile == PollProfile.Full ? 4 : 1; }

        public override MasterPollRequest BuildPollRequest(byte targetId, int pollPhase, PollProfile profile)
        {
            int total = GetPhaseCount(profile); int phase = ((pollPhase % total) + total) % total;
            if (profile == PollProfile.Full && phase == 0)
                return MakeRequest(targetId, phase, total, 0x10, 0x0013, 1, BuildWrite10Frame(targetId, 0x0013, new ushort[] { 0x0000 }), "FC=0x10 0x0013+1");
            ushort start = (profile == PollProfile.Full && phase == 2) ? (ushort)0x0071 : ((profile == PollProfile.Full && phase == 3) ? (ushort)0x0001 : (ushort)0x0013);
            ushort cnt = (profile == PollProfile.Full && phase == 2) ? (ushort)16 : ((profile == PollProfile.Full && phase == 3) ? (ushort)15 : (ushort)23);
            return MakeRequest(targetId, phase, total, 0x03, start, cnt, BuildReadFrame(targetId, 0x03, start, cnt), string.Format("FC=0x03 0x{0:X4}+{1}", start, cnt));
        }

        public override MasterDecodeResult DecodeResponse(MasterPollRequest request, byte[] rxFrame, int rxLength, MasterTelemetrySnapshot snapshot)
        {
            byte fc; ushort[] regs; byte[] rawPayload; MasterDecodeResult err;
            if (!TryParseStandardResponse(rxFrame, rxLength, "GROWATT", out fc, out regs, out rawPayload, out err)) return err;
            MasterTelemetrySnapshot s = snapshot ?? new MasterTelemetrySnapshot();
            if (fc == 0x10 || fc == 0x06) return FinalizeSuccess(request, snapshot, string.Format("[GROWATT] 握手/写确认 FC=0x{0:X2}", fc));
            if (fc != 0x03) return new MasterDecodeResult { ErrorReason = "GROWATT unexpected FC" };

            ushort startAddr = ResolveStartAddress(request);
            RecordRawRegisters(s, startAddr, regs);

            if (startAddr >= 0x0013 && startAddr <= 0x0029)
            {
                DecodeStatusBlock(s, startAddr, regs);
                return FinalizeSuccess(request, snapshot, string.Format("[GROWATT] 0x{0:X4}+{1}: V={2:F2}V, I={3:F2}A, SOC={4:F0}%, CV={5:F2}V", startAddr, regs.Length, s.Voltage ?? 0.0, s.Current ?? 0.0, s.SOC ?? 0.0, s.CVVoltage ?? 0.0));
            }
            if (startAddr == 0x0071)
            {
                int limit = (s.CellCount.HasValue && s.CellCount.Value > 0) ? Math.Min(s.CellCount.Value, regs.Length) : regs.Length;
                while (limit > 0 && regs[limit - 1] == 0) limit--;
                if (limit > 0) { ushort[] cells = new ushort[limit]; Array.Copy(regs, 0, cells, 0, limit); s.CellVoltagesMv = cells; }
                return FinalizeSuccess(request, snapshot, string.Format("[GROWATT] 单体电芯采集: {0}串", limit));
            }
            if (startAddr == 0x0001 && regs.Length >= 1)
            {
                s.FirmwareVersion = string.Format("V{0}.{1}", (regs[0] >> 8) & 0xFF, regs[0] & 0xFF);
                if (regs.Length >= 12) s.SerialNumber = DecodeAsciiBigEndian(regs, 8, 4);
                if (regs.Length >= 14) s.ManufacturerName = string.Format("BMS:0x{0:X4}/PACK:0x{1:X4}", regs[12], regs[13]);
                if (regs.Length >= 15) s.ExtraFields["UsingCapacity_Wh"] = Inv(regs[14]);
                return FinalizeSuccess(request, snapshot, string.Format("[GROWATT] Spec SN={0}, FW={1}", s.SerialNumber ?? "", s.FirmwareVersion));
            }
            return FinalizeSuccess(request, snapshot, string.Format("[GROWATT] 0x{0:X4}+{1}", startAddr, regs.Length));
        }

        private static void DecodeStatusBlock(MasterTelemetrySnapshot s, ushort startAddr, ushort[] regs)
        {
            for (int i = 0; i < regs.Length; i++)
            {
                ushort addr = (ushort)(startAddr + i); ushort v = regs[i];
                switch (addr)
                {
                    case 0x0013: DecodeCommonStatusWord(s, "0x0013", v); break;
                    case 0x0014:
                        s.RawBitmaps["0x0014"] = "0x" + v.ToString("X4");
                        s.ProtOverCurrent = (v & 0x0801) != 0; s.ProtShortCircuit = (v & 0x0002) != 0; s.ProtOverVolt = (v & 0x0004) != 0; s.ProtUnderVolt = (v & 0x0008) != 0;
                        s.ProtHighTemp = (v & 0x3030) != 0; s.ProtUnderTemp = (v & 0x40C0) != 0; s.ProtSoftStart = (v & 0x0100) != 0; s.ProtSystemFault = (v & 0x0200) != 0; s.WarnVoltDiff = (v & 0x0400) != 0;
                        break;
                    case 0x0015: s.SOC = v; break; case 0x0016: s.Voltage = v / 100.0; break; case 0x0017: s.Current = (short)v / 100.0; break;
                    case 0x0018: s.Temperature = (v >= 0x0080 && v <= 0x00FF) ? (sbyte)(v & 0xFF) : (short)v; break;
                    case 0x0019: s.MaxChargeCurrent = v / 100.0; break; case 0x001A: s.RemainingCapacity = v / 100.0; break; case 0x001B: s.FullCapacity = v / 100.0; break;
                    case 0x001C: s.HardwareVersion = string.Format("V{0}.{1}", (v >> 8) & 0xFF, v & 0xFF); if (string.IsNullOrEmpty(s.FirmwareVersion)) s.FirmwareVersion = s.HardwareVersion; break;
                    case 0x001D: s.ExtraFields["DeltaCellV_mV"] = Inv(v); break; case 0x001E: s.CycleCount = v; break; case 0x001F: s.ExtraFields["BoxNumber"] = Inv(v); break;
                    case 0x0020: s.SOH = (v & 0x7F); break; case 0x0021: s.CVVoltage = v / 100.0; break;
                    case 0x0022:
                        s.RawBitmaps["0x0022"] = "0x" + v.ToString("X4");
                        s.WarnSingleOverVolt = (v & 0x0001) != 0; s.WarnSingleUnderVolt = (v & 0x0002) != 0; s.WarnGlobalOverVolt = (v & 0x0004) != 0; s.WarnGlobalUnderVolt = (v & 0x0008) != 0;
                        s.WarnOverCurrent = (v & 0x0030) != 0; s.WarnHighTemp = (v & 0x0D40) != 0; s.WarnLowTemp = (v & 0x1280) != 0; s.WarnLowCapacity = (v & 0x2000) != 0;
                        int chem = (v >> 14) & 0x03; s.ExtraFields["BatteryChemistry"] = chem == 0 ? "LFP" : (chem == 1 ? "NCM" : (chem == 2 ? "LTO" : "Reserved"));
                        break;
                    case 0x0023: s.MaxDischargeCurrent = v / 100.0; break; case 0x0024: s.ExtraFields["ExtendedError"] = "0x" + v.ToString("X4"); break;
                    case 0x0025: s.ExtraFields["MaxCellV_mV"] = Inv(v); break; case 0x0026: s.ExtraFields["MinCellV_mV"] = Inv(v); break;
                    case 0x0027: s.ExtraFields["MaxCellNo"] = Inv(v); break; case 0x0028: s.ExtraFields["MinCellNo"] = Inv(v); break;
                    case 0x0029: if (v > 0 && v <= 32) s.CellCount = v; break;
                }
            }
        }
    }

    public sealed class VoltronicMasterCodec : ModbusMasterCodecBase
    {
        private static readonly ushort[] Starts = new ushort[] { 0x0030, 0x0025, 0x0060, 0x0070, 0x0010, 0x0001 };
        private static readonly ushort[] Counts = new ushort[] { 6, 11, 10, 7, 21, 6 };
        public override string ProtocolName { get { return "VOLTRONIC (Modbus RTU)"; } }
        public override int GetPhaseCount(PollProfile profile) { return profile == PollProfile.Full ? 6 : 4; }
        public override MasterPollRequest BuildPollRequest(byte targetId, int pollPhase, PollProfile profile) { return BuildPhasedRead03(targetId, pollPhase, GetPhaseCount(profile), Starts, Counts); }

        public override MasterDecodeResult DecodeResponse(MasterPollRequest request, byte[] rxFrame, int rxLength, MasterTelemetrySnapshot snapshot)
        {
            byte fc; ushort[] regs; MasterDecodeResult err;
            if (!TryParseVoltronicResponse(rxFrame, rxLength, out fc, out regs, out err)) return err;
            MasterTelemetrySnapshot s = snapshot ?? new MasterTelemetrySnapshot();
            if (fc == 0x10 || fc == 0x06) return FinalizeSuccess(request, snapshot, string.Format("[VOLTRONIC] 写确认 FC=0x{0:X2}", fc));

            ushort startAddr = ResolveStartAddress(request);
            RecordRawRegisters(s, startAddr, regs);

            if (startAddr == 0x0030)
            {
                if (regs.Length >= 2) { double chg = regs[0] / 10.0, dis = regs[1] / 10.0; s.Current = chg > 0 ? chg : -dis; }
                if (regs.Length >= 3) s.Voltage = regs[2] / 10.0; if (regs.Length >= 4) s.SOC = regs[3];
                if (regs.Length >= 6) s.FullCapacity = (((uint)regs[4] << 16) | regs[5]) / 1000.0;
                return FinalizeSuccess(request, snapshot, string.Format("[VOLTRONIC] 模拟量: V={0:F1}V, I={1:F1}A, SOC={2:F0}%", s.Voltage ?? 0.0, s.Current ?? 0.0, s.SOC ?? 0.0));
            }
            if (startAddr == 0x0025 && regs.Length >= 1)
            {
                int m = (regs[0] != 0xFFFF && regs[0] <= 10) ? Math.Min((int)regs[0], Math.Max(0, regs.Length - 1)) : 0;
                if (m > 0)
                {
                    double[] temps = new double[m]; double sum = 0.0; int validCnt = 0;
                    for (int i = 0; i < m; i++) { ushort rk = regs[1 + i]; if (rk == 0x0000 || rk == 0xFFFF) temps[i] = double.NaN; else { double tc = Math.Round((rk / 10.0) - 273.15, 2); temps[i] = tc; sum += tc; validCnt++; } }
                    s.TemperaturesC = temps; if (validCnt > 0) s.Temperature = Math.Round(sum / validCnt, 2);
                }
                return FinalizeSuccess(request, snapshot, string.Format("[VOLTRONIC] 温度采集: {0}路, T={1}°C", m, s.Temperature.HasValue ? InvF1(s.Temperature.Value) : "--"));
            }
            if (startAddr == 0x0060 && regs.Length >= 10) { DecodeAlarmMatrix(s, regs); return FinalizeSuccess(request, snapshot, "[VOLTRONIC] 告警保护矩阵更新"); }
            if (startAddr >= 0x0070 && startAddr <= 0x0076)
            {
                DecodeControlBlock(s, startAddr, regs);
                return FinalizeSuccess(request, snapshot, string.Format("[VOLTRONIC] 控制参数: CV={0:F1}V, 截止={1:F1}V, 充限={2:F1}A", s.CVVoltage ?? 0.0, s.CutoffVoltage ?? 0.0, s.MaxChargeCurrent ?? 0.0));
            }
            if (startAddr == 0x0010) { DecodePrefixedCells(s, regs, 20, 100); return FinalizeSuccess(request, snapshot, string.Format("[VOLTRONIC] 单体电芯: {0}串", s.CellCount ?? 0)); }
            if (startAddr == 0x0001)
            {
                if (regs.Length >= 1) s.ExtraFields["ProtocolType"] = Inv(regs[0]);
                if (regs.Length >= 4) s.FirmwareVersion = string.Format("V{0}.{1}.{2}.{3}", (regs[2] >> 8) & 0xFF, regs[2] & 0xFF, (regs[3] >> 8) & 0xFF, regs[3] & 0xFF);
                if (regs.Length >= 6) s.HardwareVersion = string.Format("H{0}.{1}.{2}.{3}", (regs[4] >> 8) & 0xFF, regs[4] & 0xFF, (regs[5] >> 8) & 0xFF, regs[5] & 0xFF);
                return FinalizeSuccess(request, snapshot, "[VOLTRONIC] 版本=" + (s.FirmwareVersion ?? ""));
            }
            return FinalizeSuccess(request, snapshot, string.Format("[VOLTRONIC] 0x{0:X4}+{1}", startAddr, regs.Length));
        }

        private static void DecodeAlarmMatrix(MasterTelemetrySnapshot s, ushort[] r)
        {
            bool f0 = false; for (int i = 0; i < 10; i++) { if (r[i] == 0x00F0) f0 = true; }
            s.WarnGlobalOverVolt = (r[0] == 0x02); s.WarnGlobalUnderVolt = (r[1] == 0x01); s.WarnSingleOverVolt = (r[2] == 0x02); s.WarnSingleUnderVolt = (r[3] == 0x01);
            s.WarnOverCurrent = (r[4] == 0x02 || r[5] == 0x02); s.WarnHighTemp = (r[6] == 0x02 || r[7] == 0x02 || r[8] == 0x02 || r[9] == 0x02);
            s.WarnLowTemp = (r[6] == 0x01 || r[7] == 0x01 || r[8] == 0x01 || r[9] == 0x01);
            s.ProtOverVolt = (r[0] == 0x02 || r[2] == 0x02); s.ProtUnderVolt = (r[1] == 0x01 || r[3] == 0x01);
            s.ProtOverCurrent = s.WarnOverCurrent; s.ProtHighTemp = s.WarnHighTemp; s.ProtUnderTemp = s.WarnLowTemp; s.ProtSystemFault = f0;
        }

        private static void DecodeControlBlock(MasterTelemetrySnapshot s, ushort startAddr, ushort[] regs)
        {
            for (int i = 0; i < regs.Length; i++)
            {
                ushort addr = (ushort)(startAddr + i); ushort v = regs[i];
                switch (addr)
                {
                    case 0x0070: s.CVVoltage = v / 10.0; break; case 0x0071: s.CutoffVoltage = v / 10.0; break;
                    case 0x0072: s.MaxChargeCurrent = v / 10.0; break; case 0x0073: s.MaxDischargeCurrent = v / 10.0; break;
                    case 0x0074:
                        s.RawBitmaps["0x0074"] = "0x" + v.ToString("X4");
                        if ((v & 0xFF00) != 0 && (v & 0x00FF) == 0) { v = (ushort)(v >> 8); s.ExtraFields["Status0074Format"] = "HighByteShifted"; }
                        s.StatusChargeEnable = (v & (1 << 7)) != 0; s.StatusDischargeEnable = (v & (1 << 6)) != 0; s.StatusForceCharge = (v & (1 << 5)) != 0; s.StatusFullCharge = (v & (1 << 3)) != 0;
                        break;
                    case 0x0075: if (i + 1 < regs.Length) s.ExtraFields["RunTimeToEmptySec"] = Inv(((uint)v << 16) | regs[i + 1]); break;
                }
            }
        }
    }

    public sealed class ShengyangMasterCodec : ModbusMasterCodecBase
    {
        public override string ProtocolName { get { return "SHENGYANG (RS485 V1.30)"; } }
        public override int GetPhaseCount(PollProfile profile) { return 2; }
        public override byte[] GetScanAddressCandidates() { return BuildScanIds(true); }

        public override MasterPollRequest BuildPollRequest(byte targetId, int pollPhase, PollProfile profile)
        {
            int phase = ((pollPhase % 2) + 2) % 2;
            return phase == 1 ? MakeRequest(targetId, 1, 2, 0x11, 0, 0, BuildRead0x11Frame(targetId), "FC=0x11")
                              : MakeRequest(targetId, 0, 2, 0x04, 0x1000, 23, BuildReadFrame(targetId, 0x04, 0x1000, 23), "FC=0x04 0x1000+23");
        }

        public override MasterDecodeResult DecodeResponse(MasterPollRequest request, byte[] rxFrame, int rxLength, MasterTelemetrySnapshot snapshot)
        {
            byte fc; ushort[] regs; byte[] rawPayload; MasterDecodeResult err;
            if (!TryParseStandardResponse(rxFrame, rxLength, "SHENGYANG", out fc, out regs, out rawPayload, out err)) return err;
            MasterTelemetrySnapshot s = snapshot ?? new MasterTelemetrySnapshot();
            if (fc == 0x11) return DecodeProductInfo0x11(request, snapshot, s, rawPayload);
            if (fc != 0x04) return new MasterDecodeResult { ErrorReason = "SHENGYANG unexpected FC" };

            ushort startAddr = ResolveStartAddress(request); if (startAddr == 0) startAddr = 0x1000;
            RecordRawRegisters(s, startAddr, regs);
            DecodeInputRegisters(s, startAddr, regs);
            return FinalizeSuccess(request, snapshot, string.Format("[SHENGYANG] V={0:F2}V, I={1:F2}A, SOC={2:F1}%, T={3:F1}°C", s.Voltage ?? 0.0, s.Current ?? 0.0, s.SOC ?? 0.0, s.Temperature ?? 0.0));
        }

        private MasterDecodeResult DecodeProductInfo0x11(MasterPollRequest request, MasterTelemetrySnapshot snapshot, MasterTelemetrySnapshot s, byte[] p)
        {
            if (p == null || p.Length < 8) return new MasterDecodeResult { ErrorReason = "0x11 payload too short" };
            int star1 = Array.IndexOf(p, (byte)0x2A, 0);
            if (star1 < 1 || star1 > 15) return new MasterDecodeResult { ErrorReason = "0x11 invalid model delimiter" };
            int swIdx = star1 + 1, star2 = swIdx + 2, hwIdx = star2 + 1, star3 = hwIdx + 2, snIdx = star3 + 1;
            if (snIdx > p.Length || p[star2] != 0x2A || p[star3] != 0x2A) return new MasterDecodeResult { ErrorReason = "0x11 invalid SW/HW delimiter" };
            int snLen = Math.Max(0, p.Length - snIdx);
            if (snLen > 0 && p[snIdx + snLen - 1] == 0x2A) snLen--;
            snLen = Math.Min(20, snLen);

            s.BatteryModel = Encoding.ASCII.GetString(p, 0, star1).Trim('\0', ' ');
            s.FirmwareVersion = string.Format("V{0:X}.{1:X2}", p[swIdx], p[swIdx + 1]);
            s.HardwareVersion = string.Format("V{0:X}.{1:X2}", p[hwIdx], p[hwIdx + 1]);
            s.SerialNumber = snLen > 0 ? Encoding.ASCII.GetString(p, snIdx, snLen).Trim('\0', ' ') : "";
            return FinalizeSuccess(request, snapshot, string.Format("[SHENGYANG] 型号={0}, SW={1}, HW={2}, SN={3}", s.BatteryModel, s.FirmwareVersion, s.HardwareVersion, s.SerialNumber));
        }

        private static bool IsSignedReg(ushort addr) { return addr == 0x1001 || addr == 0x1003 || addr == 0x1004 || addr == 0x1010 || addr == 0x1011 || addr == 0x1012; }

        private static void DecodeInputRegisters(MasterTelemetrySnapshot s, ushort startAddr, ushort[] regs)
        {
            List<string> invalidUnsigned = new List<string>(), signedCollisions = new List<string>();
            List<double> temps = new List<double>();
            for (int i = 0; i < regs.Length; i++)
            {
                ushort addr = (ushort)(startAddr + i); ushort v = regs[i];
                if (v == 0xFFFF) { if (IsSignedReg(addr)) signedCollisions.Add("0x" + addr.ToString("X4")); else { invalidUnsigned.Add("0x" + addr.ToString("X4")); continue; } }
                switch (addr)
                {
                    case 0x1000: s.Voltage = v / 100.0; break; case 0x1001: s.Current = (short)v / 100.0; break;
                    case 0x1002: s.RemainingCapacity = v / 100.0; break; case 0x1003: s.Temperature = (short)v / 10.0; break;
                    case 0x1004: s.ExtraFields["EnvTemp_C"] = InvF1((short)v / 10.0); break;
                    case 0x1005:
                        s.RawBitmaps["0x1005"] = "0x" + v.ToString("X4");
                        s.WarnSingleOverVolt = (v & 0x0001) != 0; s.WarnSingleUnderVolt = (v & 0x0002) != 0; s.WarnGlobalOverVolt = (v & 0x0004) != 0; s.WarnGlobalUnderVolt = (v & 0x0008) != 0;
                        s.WarnOverCurrent = (v & 0x0030) != 0; s.WarnHighTemp = (v & 0x0540) != 0; s.WarnLowTemp = (v & 0x0280) != 0; s.WarnLowCapacity = (v & 0x0800) != 0;
                        break;
                    case 0x1006:
                        s.RawBitmaps["0x1006"] = "0x" + v.ToString("X4");
                        s.ProtOverVolt = (v & 0x0005) != 0; s.ProtUnderVolt = (v & 0x000A) != 0; s.ProtShortCircuit = (v & 0x0010) != 0;
                        s.ProtOverCurrent = (v & 0x0020) != 0; s.ProtHighTemp = (v & 0x0140) != 0; s.ProtUnderTemp = (v & 0x0280) != 0;
                        break;
                    case 0x1007:
                        s.RawBitmaps["0x1007"] = "0x" + v.ToString("X4");
                        s.ProtSystemFault = (v & 0x0001) != 0; s.ExtraFields["TempSensorFault"] = ((v & 0x0002) != 0) ? "true" : "false";
                        s.ExtraFields["Charging"] = ((v & 0x0100) != 0) ? "true" : "false"; s.ExtraFields["Discharging"] = ((v & 0x0200) != 0) ? "true" : "false";
                        s.StatusChargeEnable = (v & 0x0400) != 0; s.StatusDischargeEnable = (v & 0x0800) != 0;
                        s.ExtraFields["ChgMosOn"] = ((v & 0x0400) != 0) ? "true" : "false"; s.ExtraFields["DisMosOn"] = ((v & 0x0800) != 0) ? "true" : "false";
                        s.ExtraFields["ChgCurrentLimitOn"] = ((v & 0x1000) != 0) ? "true" : "false";
                        break;
                    case 0x1008: s.SOC = v / 10.0; break; case 0x1009: s.SOH = v / 10.0; break; case 0x100A: s.FullCapacity = v / 100.0; break;
                    case 0x100B: s.CycleCount = v; break; case 0x100C: s.MaxChargeCurrent = v / 100.0; break;
                    case 0x100D: s.ExtraFields["MaxCellV_mV"] = Inv(v); break; case 0x100E: s.ExtraFields["MinCellV_mV"] = Inv(v); break;
                    case 0x1010: { double t = (short)v / 10.0; temps.Add(t); s.ExtraFields["MaxCellTemp_C"] = InvF1(t); break; }
                    case 0x1011: { double t = (short)v / 10.0; temps.Add(t); s.ExtraFields["MinCellTemp_C"] = InvF1(t); break; }
                    case 0x1012: { double t = (short)v / 10.0; temps.Add(t); s.ExtraFields["FetTemp_C"] = InvF1(t); break; }
                    case 0x1014: s.CVVoltage = v / 100.0; break; case 0x1015: s.ExtraFields["DesignCapacity_Ah"] = (v / 100.0).ToString("F2", CultureInfo.InvariantCulture); break;
                }
            }
            if (temps.Count > 0) s.TemperaturesC = temps.ToArray();
            if (invalidUnsigned.Count > 0) s.ExtraFields["InvalidSentinelRegs"] = string.Join(",", invalidUnsigned.ToArray()); else s.ExtraFields.Remove("InvalidSentinelRegs");
            if (signedCollisions.Count > 0) s.ExtraFields["SignedSentinelCollision"] = string.Join(",", signedCollisions.ToArray()) + " (-0.01A/-0.1C vs 0xFFFF)"; else s.ExtraFields.Remove("SignedSentinelCollision");
        }
    }
}
