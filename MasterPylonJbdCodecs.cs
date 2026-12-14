using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BMS_Protocol_Simulator
{
    public static class MasterPylonJbdCodecs
    {
        public static IMasterProtocolCodec TryCreate(IBmsProtocolHandler handler)
        {
            if (handler is PylontechAsciiHandler) return new PylontechMasterCodec();
            if (handler is JbdBinaryHandler) return new JbdMasterCodec();
            return null;
        }

        internal static int ResolveJbdResponseLength(byte[] rxBuf, int offset, int avail, int coreLen, byte[] txContext)
        {
            if (txContext != null && txContext.Length > 0 && avail >= txContext.Length && MasterPollingEngine.IsExactEcho(txContext, rxBuf, offset + avail, offset)) return 0;
            int extra = avail - coreLen; if (extra <= 0) return coreLen;
            int txCoreLen, txCbLen;
            if (txContext != null && JbdChecksum.VerifyRequest(txContext, 0, txContext.Length, out txCoreLen, out txCbLen) && txCbLen > 0 && extra >= txCbLen)
            {
                bool match = true; for (int j = 0; j < txCbLen; j++) { if (rxBuf[offset + coreLen + j] != txContext[txCoreLen + j]) { match = false; break; } }
                if (match) return coreLen + txCbLen;
            }
            int maxCb = Math.Min(4, extra), matched = 0;
            for (int k = 0; k < maxCb; k++)
            {
                int pos = offset + coreLen + k, rem = avail - (coreLen + k), nextCore, nextCb;
                if (rxBuf[pos] == 0xDD && (JbdChecksum.VerifyResponse(rxBuf, pos, rem, out nextCore) || JbdChecksum.VerifyRequest(rxBuf, pos, rem, out nextCore, out nextCb))) break;
                matched++;
            }
            return coreLen + matched;
        }

        internal static string Inv(long v) { return v.ToString(CultureInfo.InvariantCulture); }
        internal static string InvF1(double v) { return v.ToString("F1", CultureInfo.InvariantCulture); }
        internal static string InvF2(double v) { return v.ToString("F2", CultureInfo.InvariantCulture); }
        internal static string FmtU16(ushort v) { return v == 0xFFFF ? "0xFFFF" : Inv(v); }
        internal static string FmtU8(byte v) { return v == 0xFF ? "0xFF" : Inv(v); }
        internal static string FmtK(ushort k) { return k == 0xFFFF ? "0xFFFF" : InvF1(Math.Round((k - 2731) / 10.0, 1)); }
        internal static string FmtMod(string m) { return string.Equals(m, "FFFF", StringComparison.OrdinalIgnoreCase) ? "0xFFFF" : m; }
        internal static bool IsHexAscii(string s) { if (string.IsNullOrEmpty(s)) return false; for (int i = 0; i < s.Length; i++) { char c = s[i]; if (!((c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f'))) return false; } return true; }
        internal static byte HexU8(string hex, int off) { return byte.Parse(hex.Substring(off, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture); }
        internal static ushort HexU16(string hex, int off) { return ushort.Parse(hex.Substring(off, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture); }
        internal static uint HexU24(string hex, int off) { return uint.Parse(hex.Substring(off, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture); }
        internal static string DecodeHexAscii(string hex, int off, int bytes) { byte[] buf = new byte[bytes]; for (int i = 0; i < bytes; i++) buf[i] = HexU8(hex, off + i * 2); return Encoding.ASCII.GetString(buf).Trim('\0', ' '); }
        private static void AddFlag(List<string> list, bool? flag, string label) { if (flag == true) list.Add(label); }

        internal static string BuildSummaryWithTags(string prefix, MasterTelemetrySnapshot s)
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

        internal static MasterDecodeResult FinalizeSuccess(MasterPollRequest req, MasterTelemetrySnapshot snap, string protoName, string prefix)
        {
            if (snap != null) { snap.LastUpdatedUtc = DateTime.UtcNow; snap.ProtocolName = protoName; if (req != null) snap.TargetId = req.TargetId; snap.SuccessfulFrames++; }
            return new MasterDecodeResult { Success = true, Summary = BuildSummaryWithTags(prefix, snap) };
        }
    }

    public sealed class PylontechMasterCodec : IMasterProtocolCodec
    {
        private static readonly byte[] StandardCid2 = new byte[] { 0x61, 0x62, 0x63, 0x42 };
        private static readonly byte[] FullCid2 = new byte[] { 0x61, 0x62, 0x63, 0x42, 0x44, 0x92, 0x60, 0x47, 0x4F, 0x51, 0x93, 0x96 };
        private static readonly string[] P47Names = new string[] {
            "CellOV_mV", "CellUVAlarm_mV", "CellUVProt_mV", "ChgHT_C", "ChgLT_C", "MaxChgI_A",
            "BatOV_mV", "BatUVAlarm_mV", "BatUVProt_mV", "DisHT_C", "DisLT_C", "MaxDisI_A"
        };

        public string ProtocolName { get { return "PYLONTECH (RS485 ASCII)"; } }
        public bool UseExtendedScanAddresses { get; set; }
        public int GetPhaseCount(PollProfile profile) { return profile == PollProfile.Full ? FullCid2.Length : StandardCid2.Length; }
        public static byte ResolveEffectiveAdr(byte targetId) { return (targetId == 0x00 || targetId == 0x01 || targetId == 0xFF) ? (byte)0x02 : targetId; }

        public static byte[] GetExtendedScanAddressCandidates()
        {
            byte[] ids = new byte[21]; for (int i = 0; i < 14; i++) ids[i] = (byte)(i + 2);
            byte[] ext = new byte[] { 0x12, 0x22, 0x32, 0x42, 0x52, 0x62, 0x72 }; Array.Copy(ext, 0, ids, 14, ext.Length); return ids;
        }
        public byte[] GetScanAddressCandidates() { if (UseExtendedScanAddresses) return GetExtendedScanAddressCandidates(); byte[] ids = new byte[14]; for (int i = 0; i < 14; i++) ids[i] = (byte)(i + 2); return ids; }
        public MasterPollRequest BuildPollRequest(byte targetId, int pollPhase, PollProfile profile) { byte[] seq = profile == PollProfile.Full ? FullCid2 : StandardCid2; int total = seq.Length, phase = ((pollPhase % total) + total) % total; return BuildCommandRequest(targetId, seq[phase], phase, total); }

        public MasterPollRequest BuildCommandRequest(byte targetId, byte cid2, int phase = 0, int totalPhases = 1)
        {
            byte adr = ResolveEffectiveAdr(targetId);
            bool hasInfo = (cid2 == 0x42 || cid2 == 0x44 || cid2 == 0x92 || cid2 == 0x93 || cid2 == 0x96);
            string body = hasInfo ? string.Format("~20{0:X2}46{1:X2}E002{0:X2}", adr, cid2) : string.Format("~20{0:X2}46{1:X2}0000", adr, cid2);
            byte[] bodyBytes = Encoding.ASCII.GetBytes(body);
            ushort chk = PylonChecksum.Calculate(bodyBytes, 1, bodyBytes.Length - 1);
            byte[] frame = Encoding.ASCII.GetBytes(body + chk.ToString("X4") + "\r");
            return new MasterPollRequest { TargetId = adr, PollPhase = phase, TotalPhases = totalPhases, FrameBytes = frame, FunctionCode = cid2, RequestTag = string.Format("CID2={0:X2}H", cid2) };
        }

        private static bool TryParseValidatedAscii(byte[] exact, out byte adr, out string ver, out string rtn, out string info, out bool badLchk, out string err)
        {
            adr = 0; ver = ""; rtn = ""; info = ""; badLchk = false; err = "";
            string ascii = Encoding.ASCII.GetString(exact);
            if (ascii.Length < 18) { err = "Pylontech frame too short"; return false; }
            ver = ascii.Substring(1, 2).ToUpperInvariant(); string adrStr = ascii.Substring(3, 2).ToUpperInvariant();
            string cid1 = ascii.Substring(5, 2).ToUpperInvariant(); rtn = ascii.Substring(7, 2).ToUpperInvariant(); string lenStr = ascii.Substring(9, 4).ToUpperInvariant();
            if (!MasterPylonJbdCodecs.IsHexAscii(ver) || !MasterPylonJbdCodecs.IsHexAscii(adrStr) || !MasterPylonJbdCodecs.IsHexAscii(cid1) || !MasterPylonJbdCodecs.IsHexAscii(rtn) || !MasterPylonJbdCodecs.IsHexAscii(lenStr))
            { err = "Pylontech header non-hex"; return false; }
            if (cid1 != "46") { err = "Pylontech CID1 != 46"; return false; }
            adr = byte.Parse(adrStr, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            ushort lenWord = ushort.Parse(lenStr, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            int lenid = lenWord & 0x0FFF, rxLchk = (lenWord >> 12) & 0x0F;
            int expLchk = (~(((lenid >> 8) & 0x0F) + ((lenid >> 4) & 0x0F) + (lenid & 0x0F)) + 1) & 0x0F;
            if (rxLchk != expLchk) { badLchk = true; err = "Pylontech LCHKSUM invalid"; return false; }
            if ((lenid & 1) != 0 || ascii.Length != 18 + lenid) { err = "Pylontech LENID mismatch"; return false; }
            info = lenid > 0 ? ascii.Substring(13, lenid).ToUpperInvariant() : "";
            if (lenid > 0 && !MasterPylonJbdCodecs.IsHexAscii(info)) { err = "Pylontech INFO non-hex"; return false; }
            return true;
        }

        public bool ValidateScanResponse(byte probedId, byte[] txProbe, byte[] rxFrame, int rxLength, out byte confirmedId)
        {
            confirmedId = probedId;
            if (rxFrame == null || rxLength < 18 || rxLength > rxFrame.Length) return false;
            if (txProbe != null && rxLength == txProbe.Length && MasterPollingEngine.IsExactEcho(txProbe, rxFrame, rxLength)) return false;
            byte[] exact = MasterPollingEngine.SliceCopy(rxFrame, 0, rxLength);
            if (!PylonChecksum.Verify(exact)) return false;
            byte adr; string ver, rtn, info, err; bool badLchk;
            if (!TryParseValidatedAscii(exact, out adr, out ver, out rtn, out info, out badLchk, out err)) return false;
            if (rtn != "00" || adr == 0x00 || adr == 0xFF || adr != probedId) return false;
            confirmedId = adr; return true;
        }

        public MasterDecodeResult DecodeResponse(MasterPollRequest request, byte[] rxFrame, int rxLength, MasterTelemetrySnapshot snapshot)
        {
            if (rxFrame == null || rxLength < 18 || rxLength > rxFrame.Length) return new MasterDecodeResult { ErrorReason = "Pylontech frame too short" };
            byte[] exact = MasterPollingEngine.SliceCopy(rxFrame, 0, rxLength);
            if (!PylonChecksum.Verify(exact)) return new MasterDecodeResult { IsChecksumError = true, ErrorReason = "Pylontech checksum invalid" };
            byte adr; string ver, rtn, info, err; bool badLchk;
            if (!TryParseValidatedAscii(exact, out adr, out ver, out rtn, out info, out badLchk, out err)) return new MasterDecodeResult { IsChecksumError = badLchk, ErrorReason = err };
            if (rtn != "00")
            {
                string rDesc = rtn == "01" ? "VER错误" : (rtn == "02" ? "CHKSUM错误" : (rtn == "03" ? "LCHKSUM错误" : (rtn == "04" ? "CID2无效" :
                    (rtn == "05" ? "格式错误" : (rtn == "06" ? "数据无效" : (rtn == "90" ? "ADR错误" : (rtn == "91" ? "内部通信错" : "未知错误")))))));
                return new MasterDecodeResult { IsProtocolException = true, ErrorReason = string.Format("RTN={0} ({1})", rtn, rDesc), Summary = string.Format("[PYLON] 从机异常返回 RTN={0} ({1})", rtn, rDesc) };
            }
            byte cid2 = ResolveCid2(request); MasterTelemetrySnapshot s = snapshot ?? new MasterTelemetrySnapshot(); string prefix;
            if (!DispatchDecode(cid2, ver, info, s, out prefix)) return new MasterDecodeResult { ErrorReason = prefix };
            return MasterPylonJbdCodecs.FinalizeSuccess(request, snapshot, ProtocolName, prefix);
        }
        private static byte ResolveCid2(MasterPollRequest req) { if (req != null && req.FunctionCode != 0) return req.FunctionCode; byte p; if (req != null && req.FrameBytes != null && req.FrameBytes.Length >= 9 && byte.TryParse(Encoding.ASCII.GetString(req.FrameBytes, 7, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out p)) return p; return 0; }

        private static bool DispatchDecode(byte cid2, string ver, string info, MasterTelemetrySnapshot s, out string msg)
        {
            switch (cid2)
            {
                case 0x60: return Decode60(info, s, out msg);
                case 0x61: return Decode61(info, s, out msg);
                case 0x62: return Decode62(info, s, out msg);
                case 0x63: return Decode63(info, s, out msg);
                case 0x64: s.ExtraFields["Pylon64_ShutdownAck"] = "OK"; msg = "[PYLON-64H] 关机确认 OK"; return true;
                case 0x42: return Decode42(info, s, out msg);
                case 0x44: return Decode44(info, s, out msg);
                case 0x47: return Decode47(info, s, out msg);
                case 0x4F: string pv = ver.Length >= 2 ? ("V" + ver[0] + "." + ver[1]) : ("V" + ver); s.ExtraFields["ProtocolVersion"] = pv; msg = "[PYLON-4FH] 协议版本 " + pv; return true;
                case 0x51: return Decode51(info, s, out msg);
                case 0x92: return Decode92(info, s, out msg);
                case 0x93: if (info.Length < 34) { msg = "Pylon 93H INFO length < 34"; return false; } s.ExtraFields["Pylon93_CmdVal"] = "0x" + info.Substring(0, 2); s.SerialNumber = MasterPylonJbdCodecs.DecodeHexAscii(info, 2, 16); msg = "[PYLON-93H] SN=" + s.SerialNumber; return true;
                case 0x96: if (info.Length < 12) { msg = "Pylon 96H INFO length < 12"; return false; } s.ExtraFields["Pylon96_CmdVal"] = "0x" + info.Substring(0, 2); s.FirmwareVersion = string.Format("V{0}.{1}", MasterPylonJbdCodecs.HexU8(info, 2), MasterPylonJbdCodecs.HexU8(info, 4)); s.ExtraFields["Pylon96_MainlineVer"] = info.Substring(6, 6); msg = string.Format("[PYLON-96H] FW={0}, Mainline={1}", s.FirmwareVersion, s.ExtraFields["Pylon96_MainlineVer"]); return true;
                default: msg = string.Format("[PYLON-{0:X2}H] 未映射帧 ({1}B)", cid2, info.Length / 2); return true;
            }
        }

        private static bool Decode60(string info, MasterTelemetrySnapshot s, out string msg)
        {
            if (info.Length < 98) { msg = "Pylon 60H INFO length < 98"; return false; }
            s.BatteryModel = MasterPylonJbdCodecs.DecodeHexAscii(info, 0, 10); s.ManufacturerName = MasterPylonJbdCodecs.DecodeHexAscii(info, 20, 20);
            s.FirmwareVersion = string.Format("V{0}.{1}", MasterPylonJbdCodecs.HexU8(info, 60), MasterPylonJbdCodecs.HexU8(info, 62));
            s.ExtraFields["Pylon60_PackCount"] = MasterPylonJbdCodecs.Inv(MasterPylonJbdCodecs.HexU8(info, 64));
            string bc = MasterPylonJbdCodecs.DecodeHexAscii(info, 66, 16); s.SerialNumber = bc; s.ExtraFields["Pylon60_Barcode1"] = bc;
            msg = string.Format("[PYLON-60H] 型号={0}, 厂商={1}, FW={2}, 包数={3}", s.BatteryModel, s.ManufacturerName, s.FirmwareVersion, s.ExtraFields["Pylon60_PackCount"]); return true;
        }

        private static bool Decode61(string info, MasterTelemetrySnapshot s, out string msg)
        {
            if (info.Length < 98) { msg = "Pylon 61H INFO length < 98"; return false; }
            ushort uV = MasterPylonJbdCodecs.HexU16(info, 0), avgCyc = MasterPylonJbdCodecs.HexU16(info, 10), maxCyc = MasterPylonJbdCodecs.HexU16(info, 14);
            ushort maxCv = MasterPylonJbdCodecs.HexU16(info, 22), minCv = MasterPylonJbdCodecs.HexU16(info, 30);
            short sI = (short)MasterPylonJbdCodecs.HexU16(info, 4); byte soc = MasterPylonJbdCodecs.HexU8(info, 8), avgSoh = MasterPylonJbdCodecs.HexU8(info, 18), minSoh = MasterPylonJbdCodecs.HexU8(info, 20);
            if (uV != 0xFFFF) s.Voltage = uV / 1000.0;
            s.Current = sI / 100.0; // H1: 0.01A signed
            if (soc <= 100) s.SOC = soc;
            if (avgCyc != 0xFFFF) s.CycleCount = avgCyc;
            if (avgSoh <= 100) s.SOH = avgSoh;
            s.ExtraFields["Pylon61_Volt_mV"] = MasterPylonJbdCodecs.FmtU16(uV); s.ExtraFields["Pylon61_Curr_A"] = MasterPylonJbdCodecs.InvF2(s.Current.Value);
            s.ExtraFields["Pylon61_SOC_Pct"] = MasterPylonJbdCodecs.FmtU8(soc); s.ExtraFields["Pylon61_AvgCycles"] = MasterPylonJbdCodecs.FmtU16(avgCyc); s.ExtraFields["Pylon61_MaxCycles"] = MasterPylonJbdCodecs.FmtU16(maxCyc);
            s.ExtraFields["Pylon61_AvgSOH_Pct"] = MasterPylonJbdCodecs.FmtU8(avgSoh); s.ExtraFields["Pylon61_MinSOH_Pct"] = MasterPylonJbdCodecs.FmtU8(minSoh);
            s.ExtraFields["Pylon61_MaxCellV_mV"] = MasterPylonJbdCodecs.FmtU16(maxCv); s.ExtraFields["Pylon61_MaxCellV_Mod"] = MasterPylonJbdCodecs.FmtMod(info.Substring(26, 4));
            s.ExtraFields["Pylon61_MinCellV_mV"] = MasterPylonJbdCodecs.FmtU16(minCv); s.ExtraFields["Pylon61_MinCellV_Mod"] = MasterPylonJbdCodecs.FmtMod(info.Substring(34, 4));
            if (maxCv != 0xFFFF && minCv != 0xFFFF) { s.ExtraFields["MaxCellV_mV"] = MasterPylonJbdCodecs.Inv(maxCv); s.ExtraFields["MinCellV_mV"] = MasterPylonJbdCodecs.Inv(minCv); if (maxCv >= minCv) s.ExtraFields["CellDiff_mV"] = MasterPylonJbdCodecs.Inv(maxCv - minCv); }
            Store61TempTriple(info, s, 38, "Cell", true); Store61TempTriple(info, s, 58, "Mos", false); Store61TempTriple(info, s, 78, "Bms", false);
            msg = string.Format("[PYLON-61H] V={0:F2}V, I={1:F2}A, SOC={2:F0}%, SOH={3:F0}%, T={4:F1}°C", s.Voltage ?? 0.0, s.Current ?? 0.0, s.SOC ?? 0.0, s.SOH ?? 0.0, s.Temperature ?? 0.0); return true;
        }

        private static void Store61TempTriple(string info, MasterTelemetrySnapshot s, int off, string grp, bool setMainTemp)
        {
            ushort tAvgK = MasterPylonJbdCodecs.HexU16(info, off), tMaxK = MasterPylonJbdCodecs.HexU16(info, off + 4), tMinK = MasterPylonJbdCodecs.HexU16(info, off + 12);
            if (setMainTemp && tAvgK != 0xFFFF) s.Temperature = Math.Round((tAvgK - 2731) / 10.0, 1);
            s.ExtraFields["Pylon61_Avg" + grp + "Temp_C"] = MasterPylonJbdCodecs.FmtK(tAvgK);
            s.ExtraFields["Pylon61_Max" + grp + "Temp_C"] = MasterPylonJbdCodecs.FmtK(tMaxK); s.ExtraFields["Pylon61_Max" + grp + "Temp_Mod"] = MasterPylonJbdCodecs.FmtMod(info.Substring(off + 8, 4));
            s.ExtraFields["Pylon61_Min" + grp + "Temp_C"] = MasterPylonJbdCodecs.FmtK(tMinK); s.ExtraFields["Pylon61_Min" + grp + "Temp_Mod"] = MasterPylonJbdCodecs.FmtMod(info.Substring(off + 16, 4));
        }

        private static bool Decode62(string info, MasterTelemetrySnapshot s, out string msg)
        {
            if (info.Length < 8) { msg = "Pylon 62H INFO length < 8"; return false; }
            byte w1 = MasterPylonJbdCodecs.HexU8(info, 0), w2 = MasterPylonJbdCodecs.HexU8(info, 2), p1 = MasterPylonJbdCodecs.HexU8(info, 4), p2 = MasterPylonJbdCodecs.HexU8(info, 6);
            s.RawBitmaps["Pylon62_Alarm1"] = "0x" + w1.ToString("X2"); s.RawBitmaps["Pylon62_Alarm2"] = "0x" + w2.ToString("X2");
            s.RawBitmaps["Pylon62_Protect1"] = "0x" + p1.ToString("X2"); s.RawBitmaps["Pylon62_Protect2"] = "0x" + p2.ToString("X2");
            s.WarnGlobalOverVolt = (w1 & 0x80) != 0; s.WarnGlobalUnderVolt = (w1 & 0x40) != 0; s.WarnSingleOverVolt = (w1 & 0x20) != 0; s.WarnSingleUnderVolt = (w1 & 0x10) != 0;
            s.WarnHighTemp = (w1 & 0x0A) != 0; s.WarnLowTemp = (w1 & 0x04) != 0; s.WarnVoltDiff = (w1 & 0x01) != 0;
            s.ExtraFields["Pylon62_TempDiffWarn"] = ((w2 & 0x80) != 0) ? "true" : "false"; s.WarnOverCurrent = (w2 & 0x60) != 0;
            s.ExtraFields["Pylon62_InternalCommErr"] = ((w2 & 0x10) != 0) ? "true" : "false";
            s.ProtOverVolt = (p1 & 0xA0) != 0; s.ProtUnderVolt = (p1 & 0x50) != 0; s.ProtHighTemp = (p1 & 0x0A) != 0; s.ProtUnderTemp = (p1 & 0x04) != 0;
            s.ProtOverCurrent = (p2 & 0x60) != 0; s.ProtSystemFault = (p2 & 0x08) != 0;
            msg = string.Format("[PYLON-62H] A1=0x{0:X2}, A2=0x{1:X2}, P1=0x{2:X2}, P2=0x{3:X2}", w1, w2, p1, p2); return true;
        }

        private static bool Decode63(string info, MasterTelemetrySnapshot s, out string msg)
        {
            if (info.Length < 18) { msg = "Pylon 63H INFO length < 18"; return false; }
            ushort cv = MasterPylonJbdCodecs.HexU16(info, 0), cut = MasterPylonJbdCodecs.HexU16(info, 4), maxChg = MasterPylonJbdCodecs.HexU16(info, 8), maxDis = MasterPylonJbdCodecs.HexU16(info, 12);
            byte st = MasterPylonJbdCodecs.HexU8(info, 16);
            if (cv > 0 && cv != 0xFFFF) s.CVVoltage = cv / 1000.0; if (cut > 0 && cut != 0xFFFF) s.CutoffVoltage = cut / 1000.0;
            if (maxChg != 0xFFFF) s.MaxChargeCurrent = maxChg / 10.0; s.MaxDischargeCurrent = Math.Abs((int)(short)maxDis) / 10.0;
            s.RawBitmaps["Pylon63_Status"] = "0x" + st.ToString("X2");
            s.StatusChargeEnable = (st & 0x80) != 0; s.StatusDischargeEnable = (st & 0x40) != 0; s.StatusForceCharge = (st & 0x20) != 0; s.StatusFullCharge = (st & 0x10) != 0;
            msg = string.Format("[PYLON-63H] CV={0:F2}V, 截止={1:F2}V, 充限={2:F1}A, 放限={3:F1}A, St=0x{4:X2}", s.CVVoltage ?? 0.0, s.CutoffVoltage ?? 0.0, s.MaxChargeCurrent ?? 0.0, s.MaxDischargeCurrent ?? 0.0, st); return true;
        }

        private static bool Decode42(string info, MasterTelemetrySnapshot s, out string msg)
        {
            if (info.Length < 10) { msg = "Pylon 42H INFO too short"; return false; }
            int m = MasterPylonJbdCodecs.HexU8(info, 4), tempOff = 6 + m * 4;
            if (info.Length < tempOff + 2) { msg = "Pylon 42H cell block truncated"; return false; }
            int n = MasterPylonJbdCodecs.HexU8(info, tempOff), currOff = tempOff + 2 + n * 4;
            if (info.Length < currOff + 22) { msg = "Pylon 42H tail block truncated"; return false; }

            s.RawBitmaps["Pylon42_InfoFlag"] = "0x" + info.Substring(0, 2); s.ExtraFields["Pylon42_CmdVal"] = "0x" + info.Substring(2, 2);
            if (m > 0) { s.CellCount = m; ushort[] cells = new ushort[m]; for (int i = 0; i < m; i++) cells[i] = MasterPylonJbdCodecs.HexU16(info, 6 + i * 4); s.CellVoltagesMv = cells; }
            if (n > 0) { double[] temps = new double[n]; double tSum = 0.0; int vCnt = 0; for (int i = 0; i < n; i++) { ushort tk = MasterPylonJbdCodecs.HexU16(info, tempOff + 2 + i * 4); if (tk == 0xFFFF) temps[i] = double.NaN; else { double tc = Math.Round((tk - 2731) / 10.0, 1); temps[i] = tc; tSum += tc; vCnt++; } } s.TemperaturesC = temps; if (vCnt > 0) s.Temperature = Math.Round(tSum / vCnt, 1); }
            s.Current = (short)MasterPylonJbdCodecs.HexU16(info, currOff) / 10.0;
            ushort uVolt42 = MasterPylonJbdCodecs.HexU16(info, currOff + 4); if (uVolt42 != 0xFFFF) s.Voltage = uVolt42 / 1000.0;
            ushort rem1 = MasterPylonJbdCodecs.HexU16(info, currOff + 8); byte userDef = MasterPylonJbdCodecs.HexU8(info, currOff + 12); ushort tot1 = MasterPylonJbdCodecs.HexU16(info, currOff + 14);
            ushort cyc42 = MasterPylonJbdCodecs.HexU16(info, currOff + 18); if (cyc42 != 0xFFFF) s.CycleCount = cyc42;
            if (userDef == 0x04 && info.Length >= currOff + 34) { uint r2 = MasterPylonJbdCodecs.HexU24(info, currOff + 22), t2 = MasterPylonJbdCodecs.HexU24(info, currOff + 28); if (r2 != 0xFFFFFFu) s.RemainingCapacity = r2 / 1000.0; if (t2 != 0xFFFFFFu) s.FullCapacity = t2 / 1000.0; }
            else { if (rem1 != 0xFFFF) s.RemainingCapacity = rem1 / 1000.0; if (tot1 != 0xFFFF) s.FullCapacity = tot1 / 1000.0; }
            msg = string.Format("[PYLON-42H] V={0:F2}V, I={1:F1}A, {2}串, 容量={3:F1}/{4:F1}Ah", s.Voltage ?? 0.0, s.Current ?? 0.0, m, s.RemainingCapacity ?? 0.0, s.FullCapacity ?? 0.0); return true;
        }

        private static bool Decode44(string info, MasterTelemetrySnapshot s, out string msg)
        {
            if (info.Length < 8) { msg = "Pylon 44H INFO too short"; return false; }
            int m = MasterPylonJbdCodecs.HexU8(info, 4), tempOff = 6 + m * 2;
            if (info.Length < tempOff + 2) { msg = "Pylon 44H cell alarms truncated"; return false; }
            int n = MasterPylonJbdCodecs.HexU8(info, tempOff), tailOff = tempOff + 2 + n * 2;
            if (info.Length < tailOff + 16) { msg = "Pylon 44H status block truncated"; return false; }

            s.RawBitmaps["Pylon44_DataFlag"] = "0x" + info.Substring(0, 2); s.ExtraFields["Pylon44_CmdVal"] = "0x" + info.Substring(2, 2);
            bool cellOv = false, cellUv = false, tempHt = false, tempLt = false;
            for (int i = 0; i < m; i++) { byte b = MasterPylonJbdCodecs.HexU8(info, 6 + i * 2); if (b == 0x02) cellOv = true; else if (b == 0x01) cellUv = true; }
            for (int i = 0; i < n; i++) { byte b = MasterPylonJbdCodecs.HexU8(info, tempOff + 2 + i * 2); if (b == 0x02) tempHt = true; else if (b == 0x01) tempLt = true; }

            byte chgI = MasterPylonJbdCodecs.HexU8(info, tailOff), modV = MasterPylonJbdCodecs.HexU8(info, tailOff + 2), disI = MasterPylonJbdCodecs.HexU8(info, tailOff + 4);
            byte st1 = MasterPylonJbdCodecs.HexU8(info, tailOff + 6), st2 = MasterPylonJbdCodecs.HexU8(info, tailOff + 8), st3 = MasterPylonJbdCodecs.HexU8(info, tailOff + 10);
            s.RawBitmaps["Pylon44_Status1"] = "0x" + st1.ToString("X2"); s.RawBitmaps["Pylon44_Status2"] = "0x" + st2.ToString("X2"); s.RawBitmaps["Pylon44_Status3"] = "0x" + st3.ToString("X2");
            s.RawBitmaps["Pylon44_Status4"] = "0x" + info.Substring(tailOff + 12, 2); s.RawBitmaps["Pylon44_Status5"] = "0x" + info.Substring(tailOff + 14, 2);
            if (info.Length >= tailOff + 18) s.RawBitmaps["Pylon44_Status6"] = "0x" + info.Substring(tailOff + 16, 2);
            s.ExtraFields["Pylon44_ChgCurrAlarm"] = "0x" + chgI.ToString("X2"); s.ExtraFields["Pylon44_ModVoltAlarm"] = "0x" + modV.ToString("X2"); s.ExtraFields["Pylon44_DisCurrAlarm"] = "0x" + disI.ToString("X2");

            bool has62 = s.RawBitmaps.ContainsKey("Pylon62_Protect1"), pTemp = (st1 & 0x60) != 0;
            s.WarnSingleOverVolt = Merge44(s.WarnSingleOverVolt, cellOv, has62); s.WarnSingleUnderVolt = Merge44(s.WarnSingleUnderVolt, cellUv, has62);
            s.WarnGlobalOverVolt = Merge44(s.WarnGlobalOverVolt, (modV & 0x02) != 0, has62); s.WarnGlobalUnderVolt = Merge44(s.WarnGlobalUnderVolt, (modV & 0x01) != 0, has62);
            s.WarnOverCurrent = Merge44(s.WarnOverCurrent, chgI != 0 || disI != 0, has62); s.WarnHighTemp = Merge44(s.WarnHighTemp, tempHt, has62); s.WarnLowTemp = Merge44(s.WarnLowTemp, tempLt, has62);
            s.ProtOverVolt = Merge44(s.ProtOverVolt, (st1 & 0x01) != 0, has62); s.ProtUnderVolt = Merge44(s.ProtUnderVolt, (st1 & 0x82) != 0, has62); s.ProtOverCurrent = Merge44(s.ProtOverCurrent, (st1 & 0x14) != 0, has62);
            s.ProtHighTemp = Merge44(s.ProtHighTemp, pTemp && !tempLt, has62); s.ProtUnderTemp = Merge44(s.ProtUnderTemp, pTemp && tempLt, has62);
            s.StatusChargeEnable = (st2 & 0x02) != 0; s.StatusDischargeEnable = (st2 & 0x04) != 0; if ((st3 & 0x08) != 0) s.StatusFullCharge = true;
            msg = string.Format("[PYLON-44H] St1=0x{0:X2}, St2=0x{1:X2}, St3=0x{2:X2}", st1, st2, st3); return true;
        }

        private static bool? Merge44(bool? cur, bool active, bool has62) { return has62 ? (active ? (bool?)true : cur) : (bool?)active; }

        private static bool Decode47(string info, MasterTelemetrySnapshot s, out string msg)
        {
            if (info.Length < 50) { msg = "Pylon 47H INFO length < 50"; return false; }
            s.RawBitmaps["Pylon47_InfoFlag"] = "0x" + info.Substring(0, 2);
            for (int i = 0; i < 12; i++)
            {
                ushort v = MasterPylonJbdCodecs.HexU16(info, 2 + i * 4); s.RawRegisters[string.Format("Pylon47_{0:D2}", i + 1)] = v;
                s.ExtraFields["Pylon47_" + P47Names[i]] = (i == 3 || i == 4 || i == 9 || i == 10) ? MasterPylonJbdCodecs.FmtK(v) : ((i == 5 || i == 11) ? MasterPylonJbdCodecs.InvF1((short)v / 10.0) : MasterPylonJbdCodecs.FmtU16(v));
            }
            msg = string.Format("[PYLON-47H] CellOV={0}mV, CellUV={1}mV", s.ExtraFields["Pylon47_CellOV_mV"], s.ExtraFields["Pylon47_CellUVProt_mV"]); return true;
        }

        private static bool Decode51(string info, MasterTelemetrySnapshot s, out string msg)
        {
            if (info.Length < 64) { msg = "Pylon 51H INFO length < 64"; return false; }
            s.BatteryModel = MasterPylonJbdCodecs.DecodeHexAscii(info, 0, 10);
            s.FirmwareVersion = string.Format("V{0}.{1}", MasterPylonJbdCodecs.HexU8(info, 20), MasterPylonJbdCodecs.HexU8(info, 22));
            s.ManufacturerName = MasterPylonJbdCodecs.DecodeHexAscii(info, 24, 20);
            msg = string.Format("[PYLON-51H] 型号={0}, 厂商={1}, FW={2}", s.BatteryModel, s.ManufacturerName, s.FirmwareVersion); return true;
        }

        private static bool Decode92(string info, MasterTelemetrySnapshot s, out string msg)
        {
            if (info.Length < 20) { msg = "Pylon 92H INFO length < 20"; return false; }
            s.ExtraFields["Pylon92_CmdVal"] = "0x" + info.Substring(0, 2);
            ushort cv = MasterPylonJbdCodecs.HexU16(info, 2), cut = MasterPylonJbdCodecs.HexU16(info, 6), maxChg = MasterPylonJbdCodecs.HexU16(info, 10), maxDis = MasterPylonJbdCodecs.HexU16(info, 14);
            byte st = MasterPylonJbdCodecs.HexU8(info, 18);
            if (cv > 0 && cv != 0xFFFF) s.CVVoltage = cv / 1000.0; if (cut > 0 && cut != 0xFFFF) s.CutoffVoltage = cut / 1000.0;
            if (maxChg != 0xFFFF) s.MaxChargeCurrent = maxChg / 10.0; s.MaxDischargeCurrent = Math.Abs((int)(short)maxDis) / 10.0;
            s.RawBitmaps["Pylon92_Status"] = "0x" + st.ToString("X2");
            s.StatusChargeEnable = (st & 0x80) != 0; s.StatusDischargeEnable = (st & 0x40) != 0; s.StatusForceCharge = (st & 0x30) != 0; s.StatusFullCharge = (st & 0x08) != 0;
            msg = string.Format("[PYLON-92H] CV={0:F2}V, 截止={1:F2}V, 充限={2:F1}A, 放限={3:F1}A, St=0x{4:X2}", s.CVVoltage ?? 0.0, s.CutoffVoltage ?? 0.0, s.MaxChargeCurrent ?? 0.0, s.MaxDischargeCurrent ?? 0.0, st); return true;
        }
    }

    public sealed class JbdMasterCodec : IMasterProtocolCodec
    {
        private static readonly byte[] StandardCmds = new byte[] { 0x03, 0x04 };
        private static readonly byte[] FullCmds = new byte[] { 0x03, 0x04, 0x05, 0xAA, 0x00, 0xFA, 0xFA, 0xFA };
        private static readonly string[] AaNames = new string[] {
            "ShortCircuit", "ChgOverCurrent", "DisOverCurrent", "PackOverVolt", "PackUnderVolt", "ChgHighTemp",
            "ChgLowTemp", "DisHighTemp", "DisLowTemp", "CellOverVolt", "CellUnderVolt", "ResetCount"
        };

        public string ProtocolName { get { return "JBD (RS485/UART V12)"; } }
        public byte[] GetScanAddressCandidates() { return new byte[] { 1 }; }
        public int GetPhaseCount(PollProfile profile) { return profile == PollProfile.Full ? FullCmds.Length : StandardCmds.Length; }

        public bool ValidateScanResponse(byte probedId, byte[] txProbe, byte[] rxFrame, int rxLength, out byte confirmedId)
        {
            confirmedId = probedId;
            if (rxFrame == null || rxLength < 7 || rxLength > rxFrame.Length) return false;
            if (txProbe != null && rxLength == txProbe.Length && MasterPollingEngine.IsExactEcho(txProbe, rxFrame, rxLength)) return false;
            int coreLen;
            if (!JbdChecksum.VerifyResponse(rxFrame, 0, rxLength, out coreLen)) return false;
            if (txProbe == null || txProbe.Length < 3 || rxFrame[1] != txProbe[2] || rxFrame[2] != 0x00) return false;
            confirmedId = 1; return true;
        }

        public MasterPollRequest BuildPollRequest(byte targetId, int pollPhase, PollProfile profile)
        {
            byte[] seq = profile == PollProfile.Full ? FullCmds : StandardCmds;
            int total = seq.Length, phase = ((pollPhase % total) + total) % total;
            if (profile == PollProfile.Full && phase >= 5)
            {
                MasterPollRequest fa = BuildReadParamRequest(phase == 5 ? (ushort)0x0000 : (phase == 6 ? (ushort)0x0038 : (ushort)0x0058), phase == 5 ? (byte)32 : (byte)16, null);
                fa.TargetId = targetId; fa.PollPhase = phase; fa.TotalPhases = total; return fa;
            }
            byte cmd = seq[phase];
            return new MasterPollRequest { TargetId = targetId, PollPhase = phase, TotalPhases = total, FrameBytes = JbdChecksum.BuildRequest(0xA5, cmd, new byte[0]), FunctionCode = cmd, RequestTag = "CMD=0x" + cmd.ToString("X2") };
        }

        public MasterPollRequest BuildReadParamRequest(ushort paramAddr, byte regCount, byte[] callbackId = null)
        {
            byte[] data = new byte[] { (byte)(paramAddr >> 8), (byte)(paramAddr & 0xFF), regCount };
            return new MasterPollRequest { TargetId = 1, PollPhase = 0, TotalPhases = 1, FrameBytes = JbdChecksum.BuildRequest(0xA5, 0xFA, data, callbackId), FunctionCode = 0xFA, StartAddress = paramAddr, RegisterCount = regCount, RequestTag = string.Format("CMD=0xFA 0x{0:X4}+{1}", paramAddr, regCount) };
        }

        public MasterDecodeResult DecodeResponse(MasterPollRequest request, byte[] rxFrame, int rxLength, MasterTelemetrySnapshot snapshot)
        {
            if (rxFrame == null || rxLength < 7 || rxLength > rxFrame.Length) return new MasterDecodeResult { ErrorReason = "JBD frame too short" };
            int coreLen;
            if (!JbdChecksum.VerifyResponse(rxFrame, 0, rxLength, out coreLen)) return new MasterDecodeResult { IsChecksumError = true, ErrorReason = "JBD checksum invalid" };

            byte cmd = rxFrame[1], status = rxFrame[2], dataLen = rxFrame[3], expCmd;
            if (TryGetExpectedCmd(request, out expCmd) && cmd != expCmd) return new MasterDecodeResult { ErrorReason = string.Format("JBD CMD mismatch (expected 0x{0:X2}, got 0x{1:X2})", expCmd, cmd) };
            if (status != 0x00)
            {
                string eDesc = status == 0x80 ? "命令不存在" : (status == 0x81 ? "非法操作/未进工厂模式" : (status == 0x82 ? "校验错误" : (status == 0x83 ? "密码错误" : (status == 0x84 ? "修改工厂密码失败" : ("未知错误 0x" + status.ToString("X2"))))));
                return new MasterDecodeResult { IsProtocolException = true, ErrorReason = string.Format("JBD status 0x{0:X2} ({1})", status, eDesc), Summary = string.Format("[JBD V12] 从机异常响应 CMD=0x{0:X2}, 状态码=0x{1:X2} ({2})", cmd, status, eDesc) };
            }

            MasterTelemetrySnapshot s = snapshot ?? new MasterTelemetrySnapshot();
            string msg;
            if (!DispatchJbdDecode(cmd, rxFrame, dataLen, s, out msg)) return new MasterDecodeResult { ErrorReason = msg };
            int cbLen = Math.Min(4, rxLength - coreLen);
            if (cbLen > 0) { StringBuilder cb = new StringBuilder(cbLen * 2); for (int i = 0; i < cbLen; i++) cb.Append(rxFrame[coreLen + i].ToString("X2")); s.ExtraFields["JbdCallbackId"] = cb.ToString(); }
            return MasterPylonJbdCodecs.FinalizeSuccess(request, snapshot, ProtocolName, msg);
        }

        private static bool TryGetExpectedCmd(MasterPollRequest req, out byte cmd) { cmd = 0; if (req == null) return false; if (req.FrameBytes != null && req.FrameBytes.Length >= 4) { cmd = req.FrameBytes[2]; return true; } if (req.FunctionCode != 0 || (req.RequestTag != null && req.RequestTag.Contains("0x00"))) { cmd = req.FunctionCode; return true; } return false; }

        private static bool DispatchJbdDecode(byte cmd, byte[] rx, byte dataLen, MasterTelemetrySnapshot s, out string msg)
        {
            switch (cmd)
            {
                case 0x03: return Decode03(rx, dataLen, s, out msg);
                case 0x04: return Decode04(rx, dataLen, s, out msg);
                case 0x05: string hw = Encoding.ASCII.GetString(rx, 4, dataLen).Trim('\0', ' '); s.HardwareVersion = hw; if (string.IsNullOrEmpty(s.BatteryModel)) s.BatteryModel = hw; msg = "[JBD V12] 0x05 硬件型号=" + hw; return true;
                case 0xAA: return DecodeAA(rx, dataLen, s, out msg);
                case 0x00:
                    if (dataLen < 2) { msg = "JBD 0x00 dataLen < 2"; return false; }
                    ushort chip = (ushort)((rx[4] << 8) | rx[5]); s.RawRegisters["Jbd00_Chip"] = chip;
                    s.ExtraFields["Jbd00_ChipScheme"] = chip == 0 ? "TI (0x0000)" : ("0x" + chip.ToString("X4")); msg = "[JBD V12] 0x00 芯片方案=" + s.ExtraFields["Jbd00_ChipScheme"]; return true;
                case 0xFA: return DecodeFA(rx, dataLen, s, out msg);
                case 0xF6: return DecodeF6(rx, dataLen, s, out msg);
                case 0xFB: case 0x0A: case 0x0B: case 0x06: case 0x07: case 0x08: case 0xFC: case 0x01:
                    msg = string.Format("[JBD V12] 指令确认 CMD=0x{0:X2}", cmd); return true;
                default: msg = string.Format("[JBD V12] CMD=0x{0:X2} ({1}B)", cmd, dataLen); return true;
            }
        }

        private static bool Decode03(byte[] rx, byte dataLen, MasterTelemetrySnapshot s, out string msg)
        {
            if (dataLen < 23) { msg = "JBD 0x03 dataLen < 23"; return false; }
            ushort uVolt = (ushort)((rx[4] << 8) | rx[5]), uRem = (ushort)((rx[8] << 8) | rx[9]), uFull = (ushort)((rx[10] << 8) | rx[11]);
            short sCurr = (short)((rx[6] << 8) | rx[7]);
            ushort cyc = (ushort)((rx[12] << 8) | rx[13]), pd = (ushort)((rx[14] << 8) | rx[15]), eqL = (ushort)((rx[16] << 8) | rx[17]), eqH = (ushort)((rx[18] << 8) | rx[19]), prot = (ushort)((rx[20] << 8) | rx[21]);
            byte sw = rx[22], soc = rx[23], fet = rx[24], cells = rx[25], ntc = rx[26];

            s.Voltage = uVolt / 100.0; s.CycleCount = cyc;
            s.ExtraFields["Jbd03_ProdDate"] = string.Format("{0:D4}-{1:D2}-{2:D2}", 2000 + ((pd >> 9) & 0x7F), (pd >> 5) & 0x0F, pd & 0x1F);
            s.StatusBalancing = (eqL != 0 || eqH != 0); s.RawBitmaps["Jbd03_Balance"] = string.Format("0x{0:X4}{1:X4}", eqH, eqL);
            s.RawBitmaps["Jbd03_Prot"] = "0x" + prot.ToString("X4");
            s.ProtOverVolt = (prot & 0x0005) != 0; s.ProtUnderVolt = (prot & 0x000A) != 0; s.ProtHighTemp = (prot & 0x0050) != 0; s.ProtUnderTemp = (prot & 0x00A0) != 0;
            s.ProtOverCurrent = (prot & 0x0300) != 0; s.ProtShortCircuit = (prot & 0x0400) != 0; s.ProtSystemFault = (prot & 0x0800) != 0; s.ProtSoftStart = (prot & 0x1000) != 0;
            s.FirmwareVersion = string.Format("V{0}.{1}", (sw >> 4) & 0x0F, sw & 0x0F); if (soc <= 100) s.SOC = soc;
            s.RawBitmaps["Jbd03_Fet"] = "0x" + fet.ToString("X2"); s.StatusChargeEnable = (fet & 0x01) != 0; s.StatusDischargeEnable = (fet & 0x02) != 0;
            s.ExtraFields["HeatingOn"] = ((fet & 0x08) != 0) ? "true" : "false";
            double iScale = (fet & 0x80) != 0 ? 10.0 : 100.0;
            s.Current = sCurr / iScale; s.RemainingCapacity = uRem / iScale; s.FullCapacity = uFull / iScale;
            if (cells > 0) s.CellCount = cells;

            int ntcAvail = Math.Min((int)ntc, Math.Max(0, (dataLen - 23) / 2));
            if (ntcAvail > 0)
            {
                double[] temps = new double[ntcAvail]; double tSum = 0.0; int vCnt = 0;
                for (int i = 0; i < ntcAvail; i++) { ushort tk = (ushort)((rx[27 + i * 2] << 8) | rx[28 + i * 2]); if (tk == 0x0000 || tk == 0xFFFF) { temps[i] = double.NaN; s.ExtraFields["Ntc" + (i + 1) + "_C"] = tk == 0xFFFF ? "0xFFFF" : "0x0000"; } else { double tc = Math.Round((tk - 2731) / 10.0, 1); temps[i] = tc; tSum += tc; vCnt++; s.ExtraFields["Ntc" + (i + 1) + "_C"] = MasterPylonJbdCodecs.InvF1(tc); } }
                s.TemperaturesC = temps; if (vCnt > 0) s.Temperature = Math.Round(tSum / vCnt, 1);
            }

            int tailOff = 23 + ntc * 2, tailLen = (ntc * 2 <= dataLen - 23) ? (dataLen - tailOff) : 0;
            if (tailLen >= 1) { byte hum = rx[4 + tailOff]; if (hum <= 100) s.ExtraFields["Jbd03_HumidityPct"] = MasterPylonJbdCodecs.Inv(hum); else if (hum == 0xFF) s.ExtraFields["Jbd03_HumidityPct"] = "0xFF"; }
            if (tailLen >= 3)
            {
                ushort al = (ushort)((rx[4 + tailOff + 1] << 8) | rx[4 + tailOff + 2]); s.RawBitmaps["Jbd03_Alarm"] = "0x" + al.ToString("X4");
                s.WarnSingleOverVolt = (al & 0x0001) != 0; s.WarnSingleUnderVolt = (al & 0x0002) != 0; s.WarnGlobalOverVolt = (al & 0x0004) != 0; s.WarnGlobalUnderVolt = (al & 0x0008) != 0;
                s.WarnHighTemp = (al & 0x0050) != 0; s.WarnLowTemp = (al & 0x00A0) != 0; s.WarnOverCurrent = (al & 0x0300) != 0; s.WarnVoltDiff = (al & 0x0400) != 0; s.WarnLowCapacity = (al & 0x0800) != 0;
            }
            else if (s.WarnSingleOverVolt.HasValue || s.WarnSingleUnderVolt.HasValue || s.WarnGlobalOverVolt.HasValue || s.WarnGlobalUnderVolt.HasValue || s.WarnOverCurrent.HasValue || s.WarnHighTemp.HasValue || s.WarnLowTemp.HasValue || s.WarnVoltDiff.HasValue || s.WarnLowCapacity.HasValue)
            {
                s.WarnSingleOverVolt = false; s.WarnSingleUnderVolt = false; s.WarnGlobalOverVolt = false; s.WarnGlobalUnderVolt = false; s.WarnHighTemp = false; s.WarnLowTemp = false; s.WarnOverCurrent = false; s.WarnVoltDiff = false; s.WarnLowCapacity = false;
                s.RawBitmaps.Remove("Jbd03_Alarm");
            }
            if (tailLen >= 5) s.FullCapacity = ((ushort)((rx[4 + tailOff + 3] << 8) | rx[4 + tailOff + 4])) / iScale;
            if (tailLen >= 7) s.RemainingCapacity = ((ushort)((rx[4 + tailOff + 5] << 8) | rx[4 + tailOff + 6])) / iScale;
            if (tailLen >= 9) { ushort bc = (ushort)((rx[4 + tailOff + 7] << 8) | rx[4 + tailOff + 8]); s.ExtraFields["Jbd03_BalanceCurr_mA"] = MasterPylonJbdCodecs.FmtU16(bc); }

            msg = string.Format("[JBD V12] 0x03: V={0:F2}V, I={1:F2}A, SOC={2:F0}%, T={3:F1}°C, Cap={4:F2}/{5:F2}Ah", s.Voltage ?? 0.0, s.Current ?? 0.0, s.SOC ?? 0.0, s.Temperature ?? 0.0, s.RemainingCapacity ?? 0.0, s.FullCapacity ?? 0.0); return true;
        }

        private static bool Decode04(byte[] rx, byte dataLen, MasterTelemetrySnapshot s, out string msg)
        {
            if (dataLen < 2 || (dataLen % 2) != 0) { msg = "JBD 0x04 invalid length"; return false; }
            int cnt = dataLen / 2, validCnt = 0; ushort[] cells = new ushort[cnt]; ushort maxV = 0, minV = ushort.MaxValue;
            for (int i = 0; i < cnt; i++) { ushort v = (ushort)((rx[4 + i * 2] << 8) | rx[5 + i * 2]); cells[i] = v; if (v != 0 && v != 0xFFFF) { validCnt++; if (v > maxV) maxV = v; if (v < minV) minV = v; } }
            s.CellCount = cnt; s.CellVoltagesMv = cells;
            if (validCnt > 0) { s.ExtraFields["MaxCellV_mV"] = MasterPylonJbdCodecs.Inv(maxV); s.ExtraFields["MinCellV_mV"] = MasterPylonJbdCodecs.Inv(minV); s.ExtraFields["CellDiff_mV"] = MasterPylonJbdCodecs.Inv(maxV - minV); }
            msg = validCnt > 0 ? string.Format("[JBD V12] 0x04 单体: {0}串 ({1}~{2}mV)", cnt, minV, maxV) : string.Format("[JBD V12] 0x04 单体: {0}串 (--)", cnt); return true;
        }

        private static bool DecodeAA(byte[] rx, byte dataLen, MasterTelemetrySnapshot s, out string msg)
        {
            if (dataLen < 24) { msg = "JBD 0xAA dataLen < 24"; return false; }
            for (int i = 0; i < 12; i++) { ushort v = (ushort)((rx[4 + i * 2] << 8) | rx[5 + i * 2]); s.RawRegisters[string.Format("JbdAA_{0:D2}", i)] = v; s.ExtraFields["JbdAA_" + AaNames[i]] = MasterPylonJbdCodecs.Inv(v); }
            msg = "[JBD V12] 0xAA 保护历史统计"; return true;
        }

        private static bool DecodeFA(byte[] rx, byte dataLen, MasterTelemetrySnapshot s, out string msg)
        {
            if (dataLen < 3) { msg = "JBD 0xFA dataLen < 3"; return false; }
            ushort pAddr = (ushort)((rx[4] << 8) | rx[5]); byte regCnt = rx[6];
            if (dataLen == 3) { s.ExtraFields["JbdFA_WriteAck"] = string.Format("0x{0:X4}+{1}", pAddr, regCnt); msg = "[JBD V12] 0xFA 写参数确认 " + s.ExtraFields["JbdFA_WriteAck"]; return true; }
            int payLen = dataLen - 3;
            if (pAddr == 0x0038) { s.ManufacturerName = ReadLenAscii(rx, 7, payLen); msg = "[JBD V12] 0xFA 厂商=" + s.ManufacturerName; return true; }
            if (pAddr == 0x0048) { s.ExtraFields["JbdFA_BmsCode"] = ReadLenAscii(rx, 7, payLen); msg = "[JBD V12] 0xFA 编码=" + s.ExtraFields["JbdFA_BmsCode"]; return true; }
            if (pAddr == 0x0058) { s.SerialNumber = ReadLenAscii(rx, 7, payLen); msg = "[JBD V12] 0xFA SN=" + s.SerialNumber; return true; }

            int nRegs = Math.Min((int)regCnt, payLen / 2); double scale = ResolveFaScale(rx, pAddr, nRegs, s);
            for (int k = 0; k < nRegs; k++)
            {
                ushort idx = (ushort)(pAddr + k), val = (ushort)((rx[7 + k * 2] << 8) | rx[8 + k * 2]);
                s.RawRegisters[string.Format("JbdFA_0x{0:X4}", idx)] = val;
                if (idx == 16 && val != 0xFFFF) s.CVVoltage = val / 100.0; else if (idx == 18 && val != 0xFFFF) s.CutoffVoltage = val / 100.0;
                else if (idx == 24 && val != 0xFFFF) s.MaxChargeCurrent = val / scale; else if (idx == 25) s.MaxDischargeCurrent = Math.Abs((int)(short)val) / scale;
                else if (idx == 29) s.RawBitmaps["JbdFA_FuncConfig"] = "0x" + val.ToString("X4"); else if (idx == 30) s.RawBitmaps["JbdFA_NtcMask"] = "0x" + val.ToString("X4");
                else if (idx == 31 && val >= 1 && val <= 64) s.CellCount = val;
                else if (idx == 117 && val != 0xFFFF) s.CVVoltage = val / 10.0; else if (idx == 118 && val != 0xFFFF) s.MaxDischargeCurrent = val; else if (idx == 119 && val != 0xFFFF) s.MaxChargeCurrent = val;
            }
            msg = string.Format("[JBD V12] 0xFA 参数 0x{0:X4}+{1}", pAddr, nRegs); return true;
        }

        private static double ResolveFaScale(byte[] rx, ushort pAddr, int nRegs, MasterTelemetrySnapshot s)
        {
            for (int k = 0; k < nRegs; k++) { if ((ushort)(pAddr + k) == 29) return ((((rx[7 + k * 2] << 8) | rx[8 + k * 2]) & 0x1000) != 0) ? 10.0 : 100.0; }
            ushort p29; string fetHex;
            if (s.RawRegisters.TryGetValue("JbdFA_0x001D", out p29)) return (p29 & 0x1000) != 0 ? 10.0 : 100.0;
            if (s.RawBitmaps.TryGetValue("Jbd03_Fet", out fetHex)) { byte fet; if (byte.TryParse(fetHex.Replace("0x", ""), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out fet)) return (fet & 0x80) != 0 ? 10.0 : 100.0; }
            return 100.0;
        }

        private static string ReadLenAscii(byte[] rx, int lenPos, int payLen) { if (payLen <= 1) return ""; int n = Math.Min((int)rx[lenPos], payLen - 1); return n > 0 ? Encoding.ASCII.GetString(rx, lenPos + 1, n).Trim('\0', ' ') : ""; }

        private static bool DecodeF6(byte[] rx, byte dataLen, MasterTelemetrySnapshot s, out string msg)
        {
            if (dataLen == 0) { msg = "[JBD V12] 0xF6 写内阻确认"; return true; }
            if ((dataLen % 2) != 0) { msg = "JBD 0xF6 invalid length"; return false; }
            int cnt = dataLen / 2; string[] vals = new string[cnt];
            for (int i = 0; i < cnt; i++) vals[i] = MasterPylonJbdCodecs.InvF1(((rx[4 + i * 2] << 8) | rx[5 + i * 2]) / 10.0);
            s.ExtraFields["JbdF6_CellIR_mOhm"] = string.Join(",", vals); msg = string.Format("[JBD V12] 0xF6 内阻: {0}串", cnt); return true;
        }
    }
}
