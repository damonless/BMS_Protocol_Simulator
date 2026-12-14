using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Threading;

namespace BMS_Protocol_Simulator
{
    internal static class BmsSelfTests
    {
        private static int _passed = 0;
        private static int _failed = 0;

        private delegate void TestAction();

        public static int Main(string[] args)
        {
            Console.WriteLine("=== BMS Protocol Simulator Zero-Dep Self-Tests ===");

            // Suite 1: Checksums & 6-Protocol Baseline Golden Vectors
            RunTest("Suite1_ModbusCrc_GoldenVectors", Suite1_ModbusCrc_GoldenVectors);
            RunTest("Suite1_PylonChecksum_GoldenVectors", Suite1_PylonChecksum_GoldenVectors);
            RunTest("Suite1_JbdChecksum_GoldenVectors", Suite1_JbdChecksum_GoldenVectors);
            RunTest("Suite1_AllSixProtocols_SlaveSmoke", Suite1_AllSixProtocols_SlaveSmoke);
            RunTest("Suite1_CvteSlave_PdfCompliance_And_H5", Suite1_CvteSlave_PdfCompliance_And_H5);
            RunTest("Suite1_GrowattSlave_PdfCompliance_And_H8", Suite1_GrowattSlave_PdfCompliance_And_H8);
            RunTest("Suite1_VoltronicSlave_PdfCompliance_And_H7", Suite1_VoltronicSlave_PdfCompliance_And_H7);
            RunTest("Suite1_PylontechSlave_V36Compliance_H1ToH4", Suite1_PylontechSlave_V36Compliance_H1ToH4);
            RunTest("Suite1_ShengyangSlave_PdfCompliance", Suite1_ShengyangSlave_PdfCompliance);
            RunTest("Suite1_JbdSlave_0xFB_And_V12Compliance", Suite1_JbdSlave_0xFB_And_V12Compliance);

            // Suite 2: Framer Baseline Seams & C2 Adversarial Tests
            RunTest("Suite2_TryExtractSlaveFrame_CleanFrames", Suite2_TryExtractSlaveFrame_CleanFrames);
            RunTest("Suite2_TryExtractSlaveFrame_IdleAndReset", Suite2_TryExtractSlaveFrame_IdleAndReset);
            RunTest("Suite2_TryExtractMasterResponseFrame_CleanFrames", Suite2_TryExtractMasterResponseFrame_CleanFrames);
            RunTest("Suite2_TryExtractSlaveFrame_Embedded7E_FragmentedBinary", Suite2_TryExtractSlaveFrame_Embedded7E_FragmentedBinary);
            RunTest("Suite2_TryExtractSlaveFrame_Jbd250ms_AndCallbackFragmentation", Suite2_TryExtractSlaveFrame_Jbd250ms_AndCallbackFragmentation);
            RunTest("Suite2_JbdCallbackWithEmbeddedDD_AndBackToBack", Suite2_JbdCallbackWithEmbeddedDD_AndBackToBack);
            RunTest("Suite2_TryExtractSlaveFrame_Modbus06And10_StickyFrames", Suite2_TryExtractSlaveFrame_Modbus06And10_StickyFrames);
            RunTest("Suite2_InverterDetector_CrossProtocolReset_AndNoVoltronicCollision", Suite2_InverterDetector_CrossProtocolReset_AndNoVoltronicCollision);
            RunTest("Suite2_SlaveRxSummary_ProtocolVersion_DelayAndLineConfig", Suite2_SlaveRxSummary_ProtocolVersion_DelayAndLineConfig);

            // Suite 3: BmsDataModel, INI Persistence & Cross-Protocol Isolation
            RunTest("Suite3_BmsDataModel_ProfilesAndProtection", Suite3_BmsDataModel_ProfilesAndProtection);
            RunTest("Suite3_SimulatorDefaultsConfig_IniRoundTrip", Suite3_SimulatorDefaultsConfig_IniRoundTrip);
            RunTest("Suite3_ModbusThreeProtocols_CrossIsolation_H6_Fault56", Suite3_ModbusThreeProtocols_CrossIsolation_H6_Fault56);

            // Suite 4: Master Polling Engine, FakeLoopbackTransport, 4D Latency, RingBuffer & Scanner
            RunTest("Suite4_MasterSnapshot_ZeroFakeDefaults_And_PartialFrameIsolation", Suite4_MasterSnapshot_ZeroFakeDefaults_And_PartialFrameIsolation);
            RunTest("Suite4_Latency4D_Precision50ms_FragmentedFrame_And_P95Window", Suite4_Latency4D_Precision50ms_FragmentedFrame_And_P95Window);
            RunTest("Suite4_CaptureRingBuffer_20000Bound_And_ZeroSilentDropAnomalies", Suite4_CaptureRingBuffer_20000Bound_And_ZeroSilentDropAnomalies);
            RunTest("Suite4_MasterScanner_EchoRejection_JbdSingle_WrongId_AndCancel", Suite4_MasterScanner_EchoRejection_JbdSingle_WrongId_AndCancel);
            RunTest("Suite4_MasterPollingEngine_EndToEnd_SixProtocols_Loopback", Suite4_MasterPollingEngine_EndToEnd_SixProtocols_Loopback);
            RunTest("Suite4_CvteMasterCodec_FullProfile_CellsTempsIdentity_AndExceptions", Suite4_CvteMasterCodec_FullProfile_CellsTempsIdentity_AndExceptions);
            RunTest("Suite4_GrowattMasterCodec_Handshake10_FullProfile_AndChemistryBits", Suite4_GrowattMasterCodec_Handshake10_FullProfile_AndChemistryBits);
            RunTest("Suite4_VoltronicMasterCodec_ContextDispatch_Short0070_C000_F0_AndFull", Suite4_VoltronicMasterCodec_ContextDispatch_Short0070_C000_F0_AndFull);
            RunTest("Suite4_ShengyangMasterCodec_FFFFSentinel_0x11Dynamic_AndBit1_8_9_12", Suite4_ShengyangMasterCodec_FFFFSentinel_0x11Dynamic_AndBit1_8_9_12);
            RunTest("Suite4_ModbusFourCodecs_DefaultRouting_And_ZeroFakeDefaults", Suite4_ModbusFourCodecs_DefaultRouting_And_ZeroFakeDefaults);
            RunTest("Suite4_PylontechMasterCodec_TxFormat_FullProfile_And_H1ToH4", Suite4_PylontechMasterCodec_TxFormat_FullProfile_And_H1ToH4);
            RunTest("Suite4_PylontechMasterCodec_ContextNoCollision_42HExtCap_44HNoClear62H_AndRtnEx", Suite4_PylontechMasterCodec_ContextNoCollision_42HExtCap_44HNoClear62H_AndRtnEx);
            RunTest("Suite4_JbdMasterCodec_FullProfile_CellsNtc_CallbackId_AlarmTailClear_And0x84", Suite4_JbdMasterCodec_FullProfile_CellsNtc_CallbackId_AlarmTailClear_And0x84);
            RunTest("Suite4_SmartScanner_PylontechAndJbd_EchoSlowPacketRtnAndCancel", Suite4_SmartScanner_PylontechAndJbd_EchoSlowPacketRtnAndCancel);

            // Suite 5: ParameterValidator, H9 & Interlocks
            RunTest("Suite5_ParameterValidator_CoreBounds", Suite5_ParameterValidator_CoreBounds);
            RunTest("Suite5_ParameterValidator_H9_ConditionalCutoff", Suite5_ParameterValidator_H9_ConditionalCutoff);
            RunTest("Suite5_ParameterValidator_ProtocolBounds", Suite5_ParameterValidator_ProtocolBounds);
            RunTest("Suite5_ParameterValidator_RoundingAndLimits", Suite5_ParameterValidator_RoundingAndLimits);
            RunTest("Suite5_NumericTextParse_InvariantAndPrecision", Suite5_NumericTextParse_InvariantAndPrecision);
            RunTest("Suite5_RestoreNormalOperation_And_ProtectionLimitInterlock", Suite5_RestoreNormalOperation_And_ProtectionLimitInterlock);
            RunTest("Suite5_SlaveSnapshot_ModeIsolation_And_CellDeltaAuto", Suite5_SlaveSnapshot_ModeIsolation_And_CellDeltaAuto);
            RunTest("Suite5_ProtocolDissector_AntiHijack_And_ContextInjection", Suite5_ProtocolDissector_AntiHijack_And_ContextInjection);
            RunTest("Suite5_ProtocolDissector_Modbus10_And_BitfieldExpansions", Suite5_ProtocolDissector_Modbus10_And_BitfieldExpansions);
            RunTest("Suite5_ProtocolDissector_PylontechV36_FullInfo_And_Rtn", Suite5_ProtocolDissector_PylontechV36_FullInfo_And_Rtn);
            RunTest("Suite5_ProtocolDissector_JbdV12_Fixes_And_Payloads", Suite5_ProtocolDissector_JbdV12_Fixes_And_Payloads);
            RunTest("Suite5_CaptureReportExporter_MdCsvJson_AndZeroFakeDefaults", Suite5_CaptureReportExporter_MdCsvJson_AndZeroFakeDefaults);
            RunTest("Suite5_CaptureFilter_NonDestructive_AndDissectorRecord", Suite5_CaptureFilter_NonDestructive_AndDissectorRecord);
            RunTest("Suite5_MasterDashboardControl_ZeroFakeDefaults_InPlaceUpdate_AndDispose", Suite5_MasterDashboardControl_ZeroFakeDefaults_InPlaceUpdate_AndDispose);
            RunTest("Suite5_UxPolish_DashboardDissectorAndExporter", Suite5_UxPolish_DashboardDissectorAndExporter);
            RunTest("Suite4_PylontechAndJbd_SentinelLeakProtection", Suite4_PylontechAndJbd_SentinelLeakProtection);
            RunTest("Suite4_VoltronicCvteGrowatt_SentinelAndBounds", Suite4_VoltronicCvteGrowatt_SentinelAndBounds);
            RunTest("Suite5_DashboardFieldCatalog_And_RefactoredMasterDashboard", Suite5_DashboardFieldCatalog_And_RefactoredMasterDashboard);

            Console.WriteLine("--------------------------------------------------");
            Console.WriteLine("Summary: {0} passed, {1} failed", _passed, _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void RunTest(string name, TestAction action)
        {
            try
            {
                action();
                _passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
            }
        }

        private static void AssertTrue(bool cond, string msg)
        {
            if (!cond) throw new Exception("AssertTrue failed: " + msg);
        }

        private static void AssertFalse(bool cond, string msg)
        {
            if (cond) throw new Exception("AssertFalse failed: " + msg);
        }

        private static void AssertEqual<T>(T expected, T actual, string msg)
        {
            if (!object.Equals(expected, actual))
                throw new Exception(string.Format("AssertEqual failed ({0}): expected={1}, actual={2}", msg, expected, actual));
        }

        private static void AssertDoubleEqual(double expected, double actual, double tol, string msg)
        {
            if (Math.Abs(expected - actual) > tol)
                throw new Exception(string.Format("AssertDoubleEqual failed ({0}): expected={1}, actual={2}", msg, expected, actual));
        }

        private static void AssertBytesEqual(byte[] expected, byte[] actual, string msg)
        {
            if (expected == null || actual == null || expected.Length != actual.Length)
                throw new Exception("AssertBytesEqual length mismatch: " + msg);
            for (int i = 0; i < expected.Length; i++)
            {
                if (expected[i] != actual[i])
                    throw new Exception(string.Format("AssertBytesEqual mismatch at [{0}] ({1}): exp=0x{2:X2}, act=0x{3:X2}", i, msg, expected[i], actual[i]));
            }
        }

        private static byte[] BuildModbusRead(byte id, byte fc, ushort startReg, ushort count)
        {
            byte[] f = new byte[8];
            f[0] = id;
            f[1] = fc;
            f[2] = (byte)(startReg >> 8);
            f[3] = (byte)(startReg & 0xFF);
            f[4] = (byte)(count >> 8);
            f[5] = (byte)(count & 0xFF);
            ushort crc = ModbusCrc.Calculate(f, 6);
            f[6] = (byte)(crc >> 8);
            f[7] = (byte)(crc & 0xFF);
            return f;
        }

        private static byte[] BuildPylonFrame(string bodyWithoutSoiChkEoi)
        {
            string s = "~" + bodyWithoutSoiChkEoi;
            byte[] b = Encoding.ASCII.GetBytes(s);
            ushort chk = PylonChecksum.Calculate(b, 1, b.Length - 1);
            return Encoding.ASCII.GetBytes(s + chk.ToString("X4") + "\r");
        }

        private static void Suite1_ModbusCrc_GoldenVectors()
        {
            byte[] cvte = new byte[] { 0x01, 0x03, 0x00, 0x20, 0x00, 0x0E, 0xC5, 0xC4 };
            AssertTrue(ModbusCrc.Check(cvte, cvte.Length), "CVTE 0x0020 CRC");

            byte[] growatt = new byte[] { 0x0A, 0x03, 0x00, 0x14, 0x00, 0x0F, 0x44, 0xB1 };
            AssertTrue(ModbusCrc.Check(growatt, growatt.Length), "Growatt 0x0014 CRC");

            byte[] sy11 = new byte[] { 0x01, 0x11, 0xC0, 0x2C };
            AssertTrue(ModbusCrc.Check(sy11, sy11.Length), "Shengyang 0x11 CRC");

            byte[] bad = (byte[])cvte.Clone();
            bad[7] ^= 0xFF;
            AssertFalse(ModbusCrc.Check(bad, bad.Length), "Corrupted CRC rejected");
        }

        private static void Suite1_PylonChecksum_GoldenVectors()
        {
            byte[] body = Encoding.ASCII.GetBytes("20024661E00202");
            ushort chk = PylonChecksum.Calculate(body, 0, body.Length);
            AssertEqual((ushort)0xFD32, chk, "Pylon 61H checksum");

            byte[] frame = BuildPylonFrame("200246610000");
            AssertTrue(PylonChecksum.Verify(frame), "Pylon valid frame verify");

            byte[] bad = (byte[])frame.Clone();
            bad[13] = (byte)'0';
            bad[14] = (byte)'0';
            AssertFalse(PylonChecksum.Verify(bad), "Pylon bad checksum rejected");
        }

        private static void Suite1_JbdChecksum_GoldenVectors()
        {
            byte[] req = JbdChecksum.BuildRequest(0xA5, 0x03, new byte[0]);
            AssertBytesEqual(new byte[] { 0xDD, 0xA5, 0x03, 0x00, 0xFF, 0xFD, 0x77 }, req, "JBD 0x03 request");

            int coreLen, cbLen;
            AssertTrue(JbdChecksum.VerifyRequest(req, 0, req.Length, out coreLen, out cbLen), "JBD VerifyRequest");
            AssertEqual(7, coreLen, "JBD coreLen");
            AssertEqual(0, cbLen, "JBD cbLen");

            byte[] badReq = (byte[])req.Clone();
            badReq[5] ^= 0x01;
            AssertFalse(JbdChecksum.VerifyRequest(badReq, 0, badReq.Length, out coreLen, out cbLen), "JBD bad req rejected");

            byte[] resp = JbdChecksum.BuildResponse(0x05, 0x00, Encoding.ASCII.GetBytes("JBD-TEST"));
            int respLen;
            AssertTrue(JbdChecksum.VerifyResponse(resp, 0, resp.Length, out respLen), "JBD VerifyResponse");
            AssertEqual(resp.Length, respLen, "JBD respLen");
        }

        private static byte[] InvokeSlaveQuery(IBmsProtocolHandler handler, byte[] query, BmsDataModel model, int specificId)
        {
            byte[] tx;
            string info;
            bool ok = handler.TryProcessQuery(query, query.Length, model, true, specificId, out tx, out info);
            AssertTrue(ok, "TryProcessQuery returned true for " + handler.ProtocolName);
            return tx;
        }

        private static void Suite1_AllSixProtocols_SlaveSmoke()
        {
            BmsDataModel model = new BmsDataModel();

            // 1. CVTE
            CvteModbusHandler cvte = new CvteModbusHandler();
            byte[] rCvte = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0020, 12), model, 1);
            AssertTrue(rCvte != null && rCvte.Length == 29 && ModbusCrc.Check(rCvte, rCvte.Length), "CVTE 0x0020 len 12");

            // 2. Growatt
            GrowattModbusHandler growatt = new GrowattModbusHandler();
            byte[] rGrw = InvokeSlaveQuery(growatt, BuildModbusRead(1, 0x03, 0x0014, 15), model, 1);
            AssertTrue(rGrw != null && rGrw.Length == 35 && ModbusCrc.Check(rGrw, rGrw.Length), "Growatt 0x0014 len 15");

            // 3. Voltronic (4-byte response header)
            VoltronicModbusHandler volt = new VoltronicModbusHandler();
            byte[] rVolt = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0030, 6), model, 1);
            AssertTrue(rVolt != null && rVolt.Length == 18 && rVolt[2] == 0x00 && rVolt[3] == 0x06 && ModbusCrc.Check(rVolt, rVolt.Length), "Voltronic 0x0030 len 6");

            // 4. Pylontech
            PylontechAsciiHandler pylon = new PylontechAsciiHandler();
            string[] cids = new string[] { "61", "62", "63" };
            for (int i = 0; i < cids.Length; i++)
            {
                byte[] rPy = InvokeSlaveQuery(pylon, BuildPylonFrame("200246" + cids[i] + "0000"), model, 2);
                AssertTrue(rPy != null && PylonChecksum.Verify(rPy), "Pylontech " + cids[i] + "H");
            }

            // 5. Shengyang
            LibModbusHandler sy = new LibModbusHandler();
            byte[] rSy04 = InvokeSlaveQuery(sy, BuildModbusRead(1, 0x04, 0x1000, 23), model, 1);
            AssertTrue(rSy04 != null && rSy04.Length == 51 && ModbusCrc.Check(rSy04, rSy04.Length), "Shengyang 0x04");
            byte[] rSy11 = InvokeSlaveQuery(sy, new byte[] { 0x01, 0x11, 0xC0, 0x2C }, model, 1);
            AssertTrue(rSy11 != null && rSy11[1] == 0x11 && ModbusCrc.Check(rSy11, rSy11.Length), "Shengyang 0x11");

            // 6. JBD
            JbdBinaryHandler jbd = new JbdBinaryHandler();
            byte[] cmds = new byte[] { 0x03, 0x04, 0x05 };
            for (int i = 0; i < cmds.Length; i++)
            {
                byte[] rJbd = InvokeSlaveQuery(jbd, JbdChecksum.BuildRequest(0xA5, cmds[i], new byte[0]), model, 1);
                int rLen;
                AssertTrue(rJbd != null && JbdChecksum.VerifyResponse(rJbd, 0, rJbd.Length, out rLen), "JBD 0x" + cmds[i].ToString("X2"));
            }
        }

        private static void AssertSlaveRejected(IBmsProtocolHandler handler, byte[] query, BmsDataModel model, int specificId, string msg)
        {
            byte[] tx;
            string info;
            bool ok = handler.TryProcessQuery(query, query.Length, model, true, specificId, out tx, out info);
            AssertFalse(ok, "Expected rejection: " + msg);
            AssertTrue(tx == null, "Expected null tx on rejection: " + msg);
        }

        private static ushort ReadBeU16(byte[] buf, int offset)
        {
            return (ushort)((buf[offset] << 8) | buf[offset + 1]);
        }

        private static void Suite1_CvteSlave_PdfCompliance_And_H5()
        {
            CvteModbusHandler cvte = new CvteModbusHandler();
            BmsDataModel model = new BmsDataModel();

            // 1. 0x0001 len 16 -> 32B SN ("CVTEBMS000000001" + 0x0000 padding)
            byte[] snResp = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0001, 16), model, 1);
            AssertEqual(37, snResp.Length, "CVTE SN 16-reg response len");
            AssertTrue(ModbusCrc.Check(snResp, snResp.Length), "CVTE SN CRC");
            AssertEqual("CVTEBMS000000001", Encoding.ASCII.GetString(snResp, 3, 16), "CVTE SN ASCII prefix");
            for (int i = 8; i < 16; i++)
            {
                AssertEqual((ushort)0x0000, ReadBeU16(snResp, 3 + i * 2), "CVTE SN zero padding reg " + i);
            }

            // 2. 0x0022 current clamped to [-32768, 32767] (+400A -> 0x7FFF, -400A -> 0x8000)
            model.Current = 400.0;
            byte[] rPos = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0022, 1), model, 1);
            AssertEqual((ushort)0x7FFF, ReadBeU16(rPos, 3), "CVTE +400A clamped to 0x7FFF");
            model.Current = -400.0;
            byte[] rNeg = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0022, 1), model, 1);
            AssertEqual((ushort)0x8000, ReadBeU16(rNeg, 3), "CVTE -400A clamped to 0x8000");
            model.Current = 0.0;

            // 3. D-S03 & H5: 0x0028 Bit6 removed; 0x0027 Bit6 decoupling preserved
            model.WarnLowCapacity = true;
            model.WarnVoltDiff = true;
            byte[] rWarn = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0027, 2), model, 1);
            AssertEqual((ushort)0x0000, ReadBeU16(rWarn, 3), "H5: 0x0027 Bit6 stays 0 without ProtSystemFault");
            AssertEqual((ushort)0x0020, ReadBeU16(rWarn, 5), "D-S03: 0x0028 Bit6 removed, only Bit5 set");

            model.ProtSystemFault = true;
            byte[] rFault = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0027, 1), model, 1);
            AssertEqual((ushort)0x00C0, ReadBeU16(rFault, 3), "H5: ProtSystemFault + WarnVoltDiff sets 0x00C0");
            model.ProtSystemFault = false;
            model.WarnVoltDiff = false;
            model.WarnLowCapacity = false;

            // 4. D-S04: 0x10 write 0x00C8 ACK, reject Growatt 0x0013; allow 0x0030 single & 0x0011..1F cross-segment
            byte[] wrC8 = BuildModbusWriteMultiple(1, 0x00C8, new ushort[] { 0x0001 });
            byte[] ackC8 = InvokeSlaveQuery(cvte, wrC8, model, 1);
            AssertEqual(8, ackC8.Length, "CVTE 0x10 0x00C8 ACK len");
            AssertTrue(ModbusCrc.Check(ackC8, 8) && ackC8[1] == 0x10 && ReadBeU16(ackC8, 2) == 0x00C8, "CVTE 0x10 0x00C8 ACK content");
            AssertSlaveRejected(cvte, BuildModbusWriteMultiple(1, 0x0013, new ushort[] { 0x0000 }), model, 1, "CVTE rejects Growatt 0x0013 write");

            byte[] r30 = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0030, 1), model, 1);
            AssertEqual(7, r30.Length, "CVTE 0x0030 single read allowed");
            byte[] r11 = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0011, 15), model, 1);
            AssertEqual(35, r11.Length, "CVTE 0x0011..0x001F cross-segment read");
            AssertEqual((ushort)0x4356, ReadBeU16(r11, 3 + 11 * 2), "CVTE 0x001C 'CV'");

            // 5. D-S05: 0x0060 len 15 -> 0x0064=4, 0x0066==0x0035==T-1, 0x0069..0x006E==0x0000; ID 0x00/0x10 rejected
            model.Temperature = 28.0;
            byte[] r60 = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0060, 15), model, 1);
            byte[] r35 = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0035, 1), model, 1);
            AssertEqual((ushort)4, ReadBeU16(r60, 3 + 4 * 2), "CVTE 0x0064=4");
            AssertEqual(ReadBeU16(r35, 3), ReadBeU16(r60, 3 + 6 * 2), "CVTE 0x0066 matches 0x0035 (T-1)");
            for (int reg = 0x0069; reg <= 0x006E; reg++)
            {
                AssertEqual((ushort)0x0000, ReadBeU16(r60, 3 + (reg - 0x0060) * 2), "CVTE unused NTC 0x" + reg.ToString("X4") + "=0");
            }
            AssertSlaveRejected(cvte, BuildModbusRead(0, 0x03, 0x0020, 12), model, 1, "CVTE rejects ID 0x00");
            AssertSlaveRejected(cvte, BuildModbusRead(0x10, 0x03, 0x0020, 12), model, 1, "CVTE rejects ID 0x10");
        }

        private static void Suite1_GrowattSlave_PdfCompliance_And_H8()
        {
            GrowattModbusHandler grw = new GrowattModbusHandler();
            BmsDataModel model = new BmsDataModel();

            // 1. D-S06: 0x10 handshake
            byte[] hs = BuildModbusWriteMultiple(1, 0x0013, new ushort[] { 0x0000 });
            byte[] hsAck = InvokeSlaveQuery(grw, hs, model, 1);
            AssertEqual(8, hsAck.Length, "Growatt 0x10 handshake ACK len");
            AssertTrue(ModbusCrc.Check(hsAck, 8) && hsAck[1] == 0x10 && ReadBeU16(hsAck, 2) == 0x0013, "Growatt 0x10 handshake ACK");

            // 2. D-S07: 0x0025..0x0029 (len 5)
            model.CellCount = 15;
            byte[] r25 = InvokeSlaveQuery(grw, BuildModbusRead(1, 0x03, 0x0025, 5), model, 1);
            AssertEqual(15, r25.Length, "Growatt 0x0025 len 5 response");
            AssertEqual((ushort)15, ReadBeU16(r25, 3 + 4 * 2), "Growatt 0x0029 == CellCount");

            // 3. D-S08 & D-S10: 0x0010/0x0017 current clamp & 0x0018 temp clamp
            model.Current = 400.0;
            model.Temperature = 150.0;
            byte[] rPos = InvokeSlaveQuery(grw, BuildModbusRead(1, 0x03, 0x0010, 9), model, 1);
            AssertEqual((ushort)0x7FFF, ReadBeU16(rPos, 3), "Growatt 0x0010 +400A clamp");
            AssertEqual((ushort)0x7FFF, ReadBeU16(rPos, 3 + 7 * 2), "Growatt 0x0017 +400A clamp");
            AssertEqual((ushort)127, ReadBeU16(rPos, 3 + 8 * 2), "Growatt 0x0018 +150C clamp to 127");

            model.Current = -400.0;
            model.Temperature = -150.0;
            byte[] rNeg = InvokeSlaveQuery(grw, BuildModbusRead(1, 0x03, 0x0010, 9), model, 1);
            AssertEqual((ushort)0x8000, ReadBeU16(rNeg, 3), "Growatt 0x0010 -400A clamp");
            AssertEqual((ushort)0x8000, ReadBeU16(rNeg, 3 + 7 * 2), "Growatt 0x0017 -400A clamp");
            AssertEqual(unchecked((ushort)(short)-127), ReadBeU16(rNeg, 3 + 8 * 2), "Growatt 0x0018 -150C clamp to -127");
            model.Current = 0.0;
            model.Temperature = 28.0;

            // 4. D-S09 & H8: WarnVoltDiff alone sets 0x0014 Bit10 AND 0x0013 Bit2
            model.WarnVoltDiff = true;
            byte[] r13 = InvokeSlaveQuery(grw, BuildModbusRead(1, 0x03, 0x0013, 2), model, 1);
            AssertTrue((ReadBeU16(r13, 3) & (1 << 2)) != 0, "H8: 0x0013 Bit2=1 when WarnVoltDiff=true");
            AssertEqual((ushort)0x0400, ReadBeU16(r13, 5), "H8: 0x0014 Bit10=1");
            model.WarnVoltDiff = false;

            // 5. D-S10: sub-ranges & Pack 2 mirror
            byte[] r02 = InvokeSlaveQuery(grw, BuildModbusRead(1, 0x03, 0x0002, 14), model, 1);
            AssertEqual(33, r02.Length, "Growatt 0x0002 len 14");
            byte[] r70 = InvokeSlaveQuery(grw, BuildModbusRead(1, 0x03, 0x0070, 1), model, 1);
            AssertEqual((ushort)0x0001, ReadBeU16(r70, 3), "Growatt 0x0070 len 1");
            byte[] r72 = InvokeSlaveQuery(grw, BuildModbusRead(1, 0x03, 0x0072, 4), model, 1);
            AssertEqual(13, r72.Length, "Growatt 0x0072 len 4");
            byte[] r16 = InvokeSlaveQuery(grw, BuildModbusRead(1, 0x03, 0x0016, 1), model, 1);
            byte[] r31 = InvokeSlaveQuery(grw, BuildModbusRead(1, 0x03, 0x0031, 34), model, 1);
            AssertEqual(ReadBeU16(r16, 3), ReadBeU16(r31, 3 + (0x0046 - 0x0031) * 2), "Growatt Pack 2 0x0046 mirrors 0x0016");
            byte[] r81 = InvokeSlaveQuery(grw, BuildModbusRead(1, 0x03, 0x0081, 16), model, 1);
            AssertEqual(37, r81.Length, "Growatt Pack 2 cells 0x0081 len 16");
        }

        private static void Suite1_VoltronicSlave_PdfCompliance_And_H7()
        {
            VoltronicModbusHandler volt = new VoltronicModbusHandler();
            BmsDataModel model = new BmsDataModel();

            // 1. D-S11: 0x0001 len 6, 0x0010 len 21, 0x0011 len 20, 0x0075 len 2
            byte[] r01 = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0001, 6), model, 1);
            AssertEqual(18, r01.Length, "Voltronic 0x0001 len 6");
            AssertEqual((ushort)0x0100, ReadBeU16(r01, 4 + 2 * 2), "Voltronic 0x0003 FW Hi");

            model.CellCount = 15;
            byte[] r10 = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0010, 21), model, 1);
            AssertEqual(48, r10.Length, "Voltronic 0x0010 len 21 merged read");
            AssertEqual((ushort)15, ReadBeU16(r10, 4), "Voltronic 0x0010 cell count=15");
            AssertEqual((ushort)0x0000, ReadBeU16(r10, 4 + 16 * 2), "Voltronic unused cell 16=0x0000");

            byte[] r11 = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0011, 20), model, 1);
            AssertEqual(46, r11.Length, "Voltronic 0x0011 len 20");

            model.RemainingCapacity = 100.0;
            model.Current = -20.0;
            byte[] r75 = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0075, 2), model, 1);
            uint runSec = ((uint)ReadBeU16(r75, 4) << 16) | (uint)ReadBeU16(r75, 6);
            AssertEqual((uint)18000, runSec, "Voltronic 0x0075..76 run time to empty = 18000s");
            model.Current = 0.0;

            // 2. D-S12 & H7: 15S cell states & 4-sensor temp states clear unused halves
            model.WarnSingleOverVolt = true;
            byte[] r40 = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0040, 11), model, 1);
            AssertEqual((ushort)0x0200, ReadBeU16(r40, 4 + 8 * 2), "Voltronic 15S 0x0048 == 0x0200");
            AssertEqual((ushort)0x0000, ReadBeU16(r40, 4 + 9 * 2), "Voltronic 15S 0x0049 == 0x0000");
            AssertEqual((ushort)0x0000, ReadBeU16(r40, 4 + 10 * 2), "Voltronic 15S 0x004A == 0x0000");
            model.WarnSingleOverVolt = false;

            model.WarnHighTemp = true;
            byte[] r50 = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0050, 6), model, 1);
            AssertEqual((ushort)0x0202, ReadBeU16(r50, 4 + 1 * 2), "Voltronic 0x0051 == 0x0202");
            AssertEqual((ushort)0x0202, ReadBeU16(r50, 4 + 2 * 2), "Voltronic 0x0052 == 0x0202");
            AssertEqual((ushort)0x0000, ReadBeU16(r50, 4 + 3 * 2), "Voltronic 0x0053 == 0x0000");
            AssertEqual((ushort)0x0000, ReadBeU16(r50, 4 + 5 * 2), "Voltronic 0x0055 == 0x0000");
            model.WarnHighTemp = false;

            // 3. H7: 0x0025==10 & 0x0026..0x002F all valid 0.1K
            model.Temperature = 28.0;
            byte[] r25 = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0025, 11), model, 1);
            AssertEqual((ushort)10, ReadBeU16(r25, 4), "H7: Voltronic 0x0025 == 10");
            for (int t = 1; t <= 10; t++)
            {
                AssertEqual((ushort)3012, ReadBeU16(r25, 4 + t * 2), "H7: Voltronic 0.1K temp sensor " + t);
            }

            // 4. H5/H7: 0x0074 keeps 0x00C0 and Bit4 decoupled; D-S13: 0x00F0, ID 1..16, 0x10 write
            byte[] r74Norm = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0074, 1), model, 1);
            AssertEqual((ushort)0x00C0, ReadBeU16(r74Norm, 4), "H7: Voltronic 0x0074 normal == 0x00C0");
            model.StatusForceCharge = true;
            byte[] r74Fc = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0074, 1), model, 1);
            AssertEqual((ushort)0x00E0, ReadBeU16(r74Fc, 4), "H5: Voltronic 0x0074 ForceCharge sets Bit5 only (Bit4 decoupled)");
            model.StatusForceCharge = false;

            model.ProtSystemFault = true;
            byte[] r60Sys = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0060, 2), model, 1);
            AssertEqual((ushort)0x00F0, ReadBeU16(r60Sys, 4), "Voltronic 0x0060 returns 0x00F0 on ProtSystemFault");
            AssertEqual((ushort)0x00F0, ReadBeU16(r60Sys, 6), "Voltronic 0x0061 returns 0x00F0 on ProtSystemFault");
            model.ProtSystemFault = false;

            AssertSlaveRejected(volt, BuildModbusRead(0, 0x03, 0x0030, 6), model, 1, "Voltronic rejects ID 0");
            AssertSlaveRejected(volt, BuildModbusRead(17, 0x03, 0x0030, 6), model, 1, "Voltronic rejects ID 17");
            byte[] wr70 = BuildModbusWriteMultiple(1, 0x0070, new ushort[] { 560 });
            byte[] ack70 = InvokeSlaveQuery(volt, wr70, model, 1);
            AssertTrue(ack70.Length == 8 && ModbusCrc.Check(ack70, 8) && ack70[1] == 0x10, "Voltronic 0x10 0x0070 ACK");
            AssertSlaveRejected(volt, BuildModbusWriteMultiple(1, 0x0013, new ushort[] { 0x0000 }), model, 1, "Voltronic rejects Growatt 0x0013 write");
        }

        private static void Suite3_ModbusThreeProtocols_CrossIsolation_H6_Fault56()
        {
            BmsDataModel model = new BmsDataModel();
            CvteModbusHandler cvte = new CvteModbusHandler();
            GrowattModbusHandler grw = new GrowattModbusHandler();
            VoltronicModbusHandler volt = new VoltronicModbusHandler();

            byte[] cvte20_12 = BuildModbusRead(1, 0x03, 0x0020, 12);
            byte[] cvte20_13 = BuildModbusRead(1, 0x03, 0x0020, 13);
            byte[] cvte40_12 = BuildModbusRead(1, 0x03, 0x0040, 12);
            byte[] cvte01_16 = BuildModbusRead(1, 0x03, 0x0001, 16);
            byte[] cvte60_15 = BuildModbusRead(1, 0x03, 0x0060, 15);
            byte[] cvteWrC8 = BuildModbusWriteMultiple(1, 0x00C8, new ushort[] { 1 });

            byte[] grw14_15 = BuildModbusRead(1, 0x03, 0x0014, 15);
            byte[] grw01_35 = BuildModbusRead(1, 0x03, 0x0001, 35);
            byte[] grw71_16 = BuildModbusRead(1, 0x03, 0x0071, 16);
            byte[] grwWr13 = BuildModbusWriteMultiple(1, 0x0013, new ushort[] { 0 });

            byte[] volt30_6 = BuildModbusRead(1, 0x03, 0x0030, 6);
            byte[] volt60_10 = BuildModbusRead(1, 0x03, 0x0060, 10);
            byte[] volt70_3 = BuildModbusRead(1, 0x03, 0x0070, 3);
            byte[] volt70_5 = BuildModbusRead(1, 0x03, 0x0070, 5);
            byte[] volt26_10 = BuildModbusRead(1, 0x03, 0x0026, 10);
            byte[] volt40_11 = BuildModbusRead(1, 0x03, 0x0040, 11);
            byte[] volt50_6 = BuildModbusRead(1, 0x03, 0x0050, 6);

            // CVTE rejects Growatt & Voltronic
            AssertSlaveRejected(cvte, grw14_15, model, 1, "CVTE rejects Growatt 0x0014 len 15");
            AssertSlaveRejected(cvte, grw01_35, model, 1, "CVTE rejects Growatt 0x0001 len 35");
            AssertSlaveRejected(cvte, grwWr13, model, 1, "CVTE rejects Growatt 0x10 0x0013");
            AssertSlaveRejected(cvte, volt30_6, model, 1, "CVTE rejects Voltronic 0x0030 len 6");
            AssertSlaveRejected(cvte, volt60_10, model, 1, "CVTE rejects Voltronic 0x0060 len 10");
            AssertSlaveRejected(cvte, volt70_3, model, 1, "CVTE rejects Voltronic 0x0070 len 3");
            AssertSlaveRejected(cvte, volt70_5, model, 1, "CVTE rejects Voltronic 0x0070 len 5");
            AssertSlaveRejected(cvte, volt26_10, model, 1, "CVTE rejects Voltronic 0x0026 len 10");
            AssertSlaveRejected(cvte, volt40_11, model, 1, "CVTE rejects Voltronic 0x0040 len 11");
            AssertSlaveRejected(cvte, volt50_6, model, 1, "CVTE rejects Voltronic 0x0050 len 6");

            // Growatt rejects CVTE & Voltronic
            AssertSlaveRejected(grw, cvte20_12, model, 1, "Growatt rejects CVTE 0x0020 len 12");
            AssertSlaveRejected(grw, cvte20_13, model, 1, "Growatt rejects CVTE 0x0020 len 13");
            AssertSlaveRejected(grw, cvte40_12, model, 1, "Growatt rejects CVTE 0x0040 len 12");
            AssertSlaveRejected(grw, cvte01_16, model, 1, "Growatt rejects CVTE 0x0001 len 16");
            AssertSlaveRejected(grw, cvteWrC8, model, 1, "Growatt rejects CVTE 0x10 0x00C8");
            AssertSlaveRejected(grw, volt30_6, model, 1, "Growatt rejects Voltronic 0x0030 len 6");
            AssertSlaveRejected(grw, volt60_10, model, 1, "Growatt rejects Voltronic 0x0060 len 10");
            AssertSlaveRejected(grw, volt70_3, model, 1, "Growatt rejects Voltronic 0x0070 len 3");
            AssertSlaveRejected(grw, volt70_5, model, 1, "Growatt rejects Voltronic 0x0070 len 5");
            AssertSlaveRejected(grw, volt26_10, model, 1, "Growatt rejects Voltronic 0x0026 len 10");
            AssertSlaveRejected(grw, volt40_11, model, 1, "Growatt rejects Voltronic 0x0040 len 11");
            AssertSlaveRejected(grw, volt50_6, model, 1, "Growatt rejects Voltronic 0x0050 len 6");

            // Voltronic rejects CVTE & Growatt
            AssertSlaveRejected(volt, cvte20_12, model, 1, "Voltronic rejects CVTE 0x0020 len 12");
            AssertSlaveRejected(volt, cvte40_12, model, 1, "Voltronic rejects CVTE 0x0040 len 12");
            AssertSlaveRejected(volt, cvte01_16, model, 1, "Voltronic rejects CVTE 0x0001 len 16");
            AssertSlaveRejected(volt, cvte60_15, model, 1, "Voltronic rejects CVTE 0x0060 len 15");
            AssertSlaveRejected(volt, cvteWrC8, model, 1, "Voltronic rejects CVTE 0x10 0x00C8");
            AssertSlaveRejected(volt, grw14_15, model, 1, "Voltronic rejects Growatt 0x0014 len 15");
            AssertSlaveRejected(volt, grw01_35, model, 1, "Voltronic rejects Growatt 0x0001 len 35");
            AssertSlaveRejected(volt, grw71_16, model, 1, "Voltronic rejects Growatt 0x0071 len 16");
            AssertSlaveRejected(volt, grwWr13, model, 1, "Voltronic rejects Growatt 0x10 0x0013");
        }

        private static void Suite2_TryExtractSlaveFrame_CleanFrames()
        {
            byte[] buf = new byte[1024];
            bool resetIdle;

            // Modbus 8B
            byte[] mb = BuildModbusRead(1, 0x03, 0x0020, 12);
            Array.Copy(mb, 0, buf, 0, mb.Length);
            int len = mb.Length;
            byte[] ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(mb, ext, "Extract Modbus 0x03");
            AssertEqual(0, len, "Remaining len after Modbus");
            AssertFalse(resetIdle, "No idle reset on Modbus");

            // Shengyang 4B 0x11
            byte[] sy11 = new byte[] { 0x01, 0x11, 0xC0, 0x2C };
            Array.Copy(sy11, 0, buf, 0, sy11.Length);
            len = sy11.Length;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(sy11, ext, "Extract Shengyang 0x11");
            AssertEqual(0, len, "Remaining len after 0x11");

            // Pylontech
            byte[] py = BuildPylonFrame("200246610000");
            Array.Copy(py, 0, buf, 0, py.Length);
            len = py.Length;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(py, ext, "Extract Pylontech");
            AssertEqual(0, len, "Remaining len after Pylon");

            // JBD 0x03: idleMs < 15 defers, idleMs >= 15 extracts
            byte[] jbd = JbdChecksum.BuildRequest(0xA5, 0x03, new byte[0]);
            Array.Copy(jbd, 0, buf, 0, jbd.Length);
            len = jbd.Length;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 5, out resetIdle);
            AssertTrue(ext == null, "JBD idleMs=5 defers");
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 20, out resetIdle);
            AssertBytesEqual(jbd, ext, "Extract JBD idleMs=20");
            AssertEqual(0, len, "Remaining len after JBD");
        }

        private static void Suite2_TryExtractSlaveFrame_IdleAndReset()
        {
            byte[] buf = new byte[256];
            bool resetIdle;

            // Unknown noise flushed at idleMs >= 35
            buf[0] = 0x12; buf[1] = 0x34; buf[2] = 0x56;
            int len = 3;
            byte[] ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 35, out resetIdle);
            AssertBytesEqual(new byte[] { 0x12, 0x34, 0x56 }, ext, "35ms unknown flush");
            AssertEqual(0, len, "Buffer cleared on 35ms flush");

            // Incomplete Pylon '~' frame dropped at 250ms with resetIdle=true
            byte[] stale = Encoding.ASCII.GetBytes("~2002466100");
            Array.Copy(stale, 0, buf, 0, stale.Length);
            len = stale.Length;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 250, out resetIdle);
            AssertTrue(ext == null, "Stale ~ returns null");
            AssertTrue(resetIdle, "Stale ~ sets resetIdle=true");
            AssertEqual(stale.Length - 1, len, "Stale ~ drops leading tilde");
        }

        private static void Suite2_TryExtractMasterResponseFrame_CleanFrames()
        {
            byte[] buf = new byte[1024];

            // Voltronic 4B response
            BmsDataModel model = new BmsDataModel();
            VoltronicModbusHandler volt = new VoltronicModbusHandler();
            byte[] rVolt = InvokeSlaveQuery(volt, BuildModbusRead(1, 0x03, 0x0030, 6), model, 1);
            Array.Copy(rVolt, 0, buf, 0, rVolt.Length);
            int len = rVolt.Length;
            byte[] ext = SerialCommManager.TryExtractMasterResponseFrame(buf, ref len, volt, 0);
            AssertBytesEqual(rVolt, ext, "Master extract Voltronic 4B");
            AssertEqual(0, len, "Remaining len after Voltronic");

            // Pylontech response
            PylontechAsciiHandler py = new PylontechAsciiHandler();
            byte[] rPy = InvokeSlaveQuery(py, BuildPylonFrame("200246620000"), model, 2);
            Array.Copy(rPy, 0, buf, 0, rPy.Length);
            len = rPy.Length;
            ext = SerialCommManager.TryExtractMasterResponseFrame(buf, ref len, py, 0);
            AssertBytesEqual(rPy, ext, "Master extract Pylon");

            // JBD response
            JbdBinaryHandler jbd = new JbdBinaryHandler();
            byte[] rJbd = InvokeSlaveQuery(jbd, JbdChecksum.BuildRequest(0xA5, 0x03, new byte[0]), model, 1);
            Array.Copy(rJbd, 0, buf, 0, rJbd.Length);
            len = rJbd.Length;
            ext = SerialCommManager.TryExtractMasterResponseFrame(buf, ref len, jbd, 0);
            AssertBytesEqual(rJbd, ext, "Master extract JBD");
        }

        private static byte[] BuildModbusWriteSingle(byte id, ushort regAddr, ushort value)
        {
            byte[] f = new byte[8];
            f[0] = id;
            f[1] = 0x06;
            f[2] = (byte)(regAddr >> 8);
            f[3] = (byte)(regAddr & 0xFF);
            f[4] = (byte)(value >> 8);
            f[5] = (byte)(value & 0xFF);
            ushort crc = ModbusCrc.Calculate(f, 6);
            f[6] = (byte)(crc >> 8);
            f[7] = (byte)(crc & 0xFF);
            return f;
        }

        private static byte[] BuildModbusWriteMultiple(byte id, ushort startReg, ushort[] values)
        {
            int qty = values.Length;
            int byteCount = qty * 2;
            byte[] f = new byte[9 + byteCount];
            f[0] = id;
            f[1] = 0x10;
            f[2] = (byte)(startReg >> 8);
            f[3] = (byte)(startReg & 0xFF);
            f[4] = (byte)(qty >> 8);
            f[5] = (byte)(qty & 0xFF);
            f[6] = (byte)byteCount;
            for (int i = 0; i < qty; i++)
            {
                f[7 + i * 2] = (byte)(values[i] >> 8);
                f[7 + i * 2 + 1] = (byte)(values[i] & 0xFF);
            }
            ushort crc = ModbusCrc.Calculate(f, 7 + byteCount);
            f[7 + byteCount] = (byte)(crc >> 8);
            f[8 + byteCount] = (byte)(crc & 0xFF);
            return f;
        }

        private static void Suite2_TryExtractSlaveFrame_Embedded7E_FragmentedBinary()
        {
            byte[] buf = new byte[1024];
            bool resetIdle;

            // 1. Fragmented Modbus 0x03 containing 0x7E (0x007E): [01 03 00 7E] arrives first
            byte[] mb7e = BuildModbusRead(1, 0x03, 0x007E, 2);
            Array.Copy(mb7e, 0, buf, 0, 4);
            int len = 4;
            byte[] ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertTrue(ext == null, "Fragmented Modbus with 0x7E waits");
            AssertEqual(4, len, "Embedded 0x7E must not delete leading bytes at idleMs=0");

            Array.Copy(mb7e, 4, buf, len, 4);
            len += 4;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(mb7e, ext, "Completed Modbus 0x007E extracted intact");
            AssertEqual(0, len, "Buffer empty after Modbus 0x007E");

            // 2. Fragmented JBD write containing 0x7E in payload, idleMs=60 must not delete header
            byte[] jbd7e = JbdChecksum.BuildRequest(0x5A, 0xFA, new byte[] { 0x00, 0x7E, 0x12 });
            Array.Copy(jbd7e, 0, buf, 0, 6);
            len = 6;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 60, out resetIdle);
            AssertTrue(ext == null, "Fragmented JBD with 0x7E waits at idleMs=60");
            AssertEqual(6, len, "JBD with 0x7E must not delete leading bytes at idleMs=60");

            Array.Copy(jbd7e, 6, buf, len, jbd7e.Length - 6);
            len += (jbd7e.Length - 6);
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 10, out resetIdle);
            AssertBytesEqual(jbd7e, ext, "Completed JBD with 0x7E extracted intact");
            AssertEqual(0, len, "Buffer empty after JBD 0x7E");

            // 3. Noise '~12' followed by valid Pylon frame extracts valid frame
            byte[] noise = Encoding.ASCII.GetBytes("~12");
            byte[] py = BuildPylonFrame("200246610000");
            Array.Copy(noise, 0, buf, 0, noise.Length);
            Array.Copy(py, 0, buf, noise.Length, py.Length);
            len = noise.Length + py.Length;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(py, ext, "Skips ~12 noise and extracts real Pylon frame");
            AssertEqual(0, len, "Buffer empty after skipping noise + Pylon");

            // 4. Dead prefix + incomplete '~' releases at idleMs >= 250 with resetIdle=true
            byte[] deadPrefix = new byte[] { 0x12, 0x34, (byte)'~', (byte)'A', (byte)'B' };
            Array.Copy(deadPrefix, 0, buf, 0, deadPrefix.Length);
            len = deadPrefix.Length;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 100, out resetIdle);
            AssertTrue(ext == null, "Dead prefix + incomplete ~ waits before 250ms");
            AssertEqual(deadPrefix.Length, len, "Buffer intact before 250ms");

            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 250, out resetIdle);
            AssertBytesEqual(new byte[] { 0x12, 0x34 }, ext, "Dead prefix flushed at 250ms");
            AssertTrue(resetIdle, "Dead prefix flush resets idle timer");
            AssertEqual(3, len, "Remaining ~AB stays after prefix flush");
        }

        private static void Suite2_TryExtractSlaveFrame_Jbd250ms_AndCallbackFragmentation()
        {
            byte[] buf = new byte[1024];
            bool resetIdle;

            // 1. Slow fragmented JBD [DD A5 03 00] must survive idleMs=35, 100, 249 and extract once completed
            byte[] jbd = JbdChecksum.BuildRequest(0xA5, 0x03, new byte[0]);
            Array.Copy(jbd, 0, buf, 0, 4);
            int len = 4;
            int[] waitChecks = new int[] { 35, 100, 249 };
            for (int i = 0; i < waitChecks.Length; i++)
            {
                byte[] partial = SerialCommManager.TryExtractSlaveFrame(buf, ref len, waitChecks[i], out resetIdle);
                AssertTrue(partial == null, "JBD fragment not truncated at idleMs=" + waitChecks[i]);
                AssertEqual(4, len, "JBD fragment length preserved at idleMs=" + waitChecks[i]);
            }

            Array.Copy(jbd, 4, buf, 4, 3);
            len = 7;
            byte[] ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 10, out resetIdle);
            AssertBytesEqual(jbd, ext, "Slow JBD completed and extracted");
            AssertEqual(0, len, "Buffer empty after slow JBD");

            // At 250ms, stale incomplete JBD drops leading 0xDD and sets resetIdle=true
            Array.Copy(jbd, 0, buf, 0, 4);
            len = 4;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 250, out resetIdle);
            AssertTrue(ext == null, "Stale JBD drops at 250ms");
            AssertTrue(resetIdle, "Stale JBD sets resetIdle=true");
            AssertEqual(3, len, "Stale JBD drops leading 0xDD");

            // 2. JBD 4B CALLBACK_ID fragmentation: first 2B arrives -> waits at idleMs=3 -> remaining 2B completes at idleMs=0
            byte[] cb = new byte[] { 0x11, 0x22, 0x33, 0x44 };
            byte[] jbdWithCb = new byte[jbd.Length + 4];
            Array.Copy(jbd, 0, jbdWithCb, 0, jbd.Length);
            Array.Copy(cb, 0, jbdWithCb, jbd.Length, 4);

            Array.Copy(jbdWithCb, 0, buf, 0, jbd.Length + 2);
            len = jbd.Length + 2;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 3, out resetIdle);
            AssertTrue(ext == null, "2B partial CALLBACK_ID waits at idleMs=3");

            Array.Copy(cb, 2, buf, len, 2);
            len += 2;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(jbdWithCb, ext, "Full 4B CALLBACK_ID extracted immediately at idleMs=0");
            AssertEqual(0, len, "Buffer empty after 4B CALLBACK_ID");

            // 3. Back-to-back JBD frames without callback extract first frame immediately at idleMs=0
            Array.Copy(jbd, 0, buf, 0, jbd.Length);
            Array.Copy(jbd, 0, buf, jbd.Length, jbd.Length);
            len = jbd.Length * 2;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(jbd, ext, "Back-to-back JBD extracts first frame at idleMs=0");
            AssertEqual(jbd.Length, len, "Second JBD frame remains in buffer");

            // 4. Single JBD frame without callback: waits at idleMs=5, extracts at idleMs=8
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 5, out resetIdle);
            AssertTrue(ext == null, "JBD without callback waits at idleMs=5");
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 8, out resetIdle);
            AssertBytesEqual(jbd, ext, "JBD without callback extracts at idleMs=8");
            AssertEqual(0, len, "Buffer empty after idleMs=8 JBD");
        }

        private static void Suite2_TryExtractSlaveFrame_Modbus06And10_StickyFrames()
        {
            byte[] buf = new byte[1024];
            bool resetIdle;

            // 1. 0x06 single write
            byte[] wr06 = BuildModbusWriteSingle(1, 0x0010, 0x0001);
            Array.Copy(wr06, 0, buf, 0, wr06.Length);
            int len = wr06.Length;
            byte[] ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(wr06, ext, "Extract Modbus 0x06");
            AssertEqual(0, len, "Buffer empty after 0x06");

            // 2. Sticky Growatt 0x10 handshake (11B) + 0x03 (8B)
            byte[] grw10 = BuildModbusWriteMultiple(1, 0x0013, new ushort[] { 0x0000 });
            AssertEqual(11, grw10.Length, "Growatt 0x10 handshake length 11");
            byte[] mb03 = BuildModbusRead(1, 0x03, 0x0014, 15);
            Array.Copy(grw10, 0, buf, 0, grw10.Length);
            Array.Copy(mb03, 0, buf, grw10.Length, mb03.Length);
            len = grw10.Length + mb03.Length;

            byte[] ext1 = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(grw10, ext1, "Sticky 0x10+0x03 extracts 0x10 first at idleMs=0");
            byte[] ext2 = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(mb03, ext2, "Sticky 0x10+0x03 extracts 0x03 second at idleMs=0");
            AssertEqual(0, len, "Buffer empty after sticky 0x10+0x03");

            // 3. CVTE 0x10 write to 0x00C8
            byte[] cvte10 = BuildModbusWriteMultiple(1, 0x00C8, new ushort[] { 0x0001, 0x0002 });
            Array.Copy(cvte10, 0, buf, 0, cvte10.Length);
            len = cvte10.Length;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertBytesEqual(cvte10, ext, "Extract CVTE 0x10 0x00C8");

            // 4. Invalid 0x10 with mismatched byteCount != qty*2 must not extract at idleMs=0
            byte[] bad10 = (byte[])grw10.Clone();
            bad10[6] = 0x04;
            ushort badCrc = ModbusCrc.Calculate(bad10, 9);
            bad10[9] = (byte)(badCrc >> 8);
            bad10[10] = (byte)(badCrc & 0xFF);
            Array.Copy(bad10, 0, buf, 0, bad10.Length);
            len = bad10.Length;
            ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
            AssertTrue(ext == null, "Mismatched byteCount 0x10 rejected at idleMs=0");
        }

        private static void Suite2_InverterDetector_CrossProtocolReset_AndNoVoltronicCollision()
        {
            InverterDetector det = new InverterDetector();

            // 1. Voltronic 3KU latch -> switch to Growatt 0x0077 len 4 must NOT inherit INV_3KU
            byte[] v3ku = BuildModbusRead(1, 0x03, 0x0070, 3);
            DetectionResult r1 = det.InspectFrame(v3ku, 0, v3ku.Length);
            AssertEqual(DetectedProtocolType.Voltronic, r1.Protocol, "Voltronic 0x0070 len 3");
            AssertEqual(InverterModel.INV_3KU, r1.Model, "Voltronic 3KU latched");

            byte[] grw77 = BuildModbusRead(1, 0x03, 0x0077, 4);
            DetectionResult r2 = det.InspectFrame(grw77, 0, grw77.Length);
            AssertEqual(DetectedProtocolType.Growatt, r2.Protocol, "Growatt 0x0077 len 4");
            AssertEqual(InverterModel.Unknown, r2.Model, "Cross-protocol Growatt must not inherit Voltronic INV_3KU");

            // 2. CVTE 6KU latch -> switch to Voltronic 0x0030 len 6 must NOT inherit INV_6KU
            byte[] cvte20 = BuildModbusRead(1, 0x03, 0x0020, 12);
            DetectionResult r3 = det.InspectFrame(cvte20, 0, cvte20.Length);
            AssertEqual(DetectedProtocolType.Cvte, r3.Protocol, "CVTE 0x0020 len 12");
            AssertEqual(InverterModel.INV_6KU, r3.Model, "CVTE 6KU latched");

            byte[] volt30 = BuildModbusRead(1, 0x03, 0x0030, 6);
            DetectionResult r4 = det.InspectFrame(volt30, 0, volt30.Length);
            AssertEqual(DetectedProtocolType.Voltronic, r4.Protocol, "Voltronic 0x0030 len 6");
            AssertEqual(InverterModel.Unknown, r4.Model, "Cross-protocol Voltronic must not inherit CVTE INV_6KU");

            // 3. Voltronic 0x0040 len 11 & 0x0050 len 6 must detect as Voltronic, never CVTE
            byte[] volt40 = BuildModbusRead(1, 0x03, 0x0040, 11);
            DetectionResult r5 = det.InspectFrame(volt40, 0, volt40.Length);
            AssertEqual(DetectedProtocolType.Voltronic, r5.Protocol, "Voltronic 0x0040 len 11");

            byte[] volt50 = BuildModbusRead(1, 0x03, 0x0050, 6);
            DetectionResult r6 = det.InspectFrame(volt50, 0, volt50.Length);
            AssertEqual(DetectedProtocolType.Voltronic, r6.Protocol, "Voltronic 0x0050 len 6");

            // 4. Overlapping Voltronic ranges 0x0001 len 2 / len 6 / 0x0075 len 2 must return Unknown, never Growatt
            ushort[,] overlapChecks = new ushort[,] { { 0x0001, 2 }, { 0x0001, 6 }, { 0x0075, 2 } };
            for (int i = 0; i < 3; i++)
            {
                byte[] f = BuildModbusRead(1, 0x03, overlapChecks[i, 0], overlapChecks[i, 1]);
                DetectionResult rOv = det.InspectFrame(f, 0, f.Length);
                AssertEqual(DetectedProtocolType.Unknown, rOv.Protocol, string.Format("Overlap 0x{0:X4} len {1} is Unknown", overlapChecks[i, 0], overlapChecks[i, 1]));
            }

            // 5. 3KU/6KU signature regression checks
            AssertEqual(InverterModel.INV_3KU, det.InspectFrame(BuildModbusRead(1, 0x03, 0x0014, 15), 0, 8).Model, "Growatt 3KU");
            AssertEqual(InverterModel.INV_6KU, det.InspectFrame(BuildModbusRead(1, 0x03, 0x0001, 35), 0, 8).Model, "Growatt 6KU");
            byte[] grwHandshake = BuildModbusWriteMultiple(1, 0x0013, new ushort[] { 0x0000 });
            AssertEqual(DetectedProtocolType.Growatt, det.InspectFrame(grwHandshake, 0, grwHandshake.Length).Protocol, "Growatt 0x10 0x0013");
            AssertEqual(InverterModel.INV_6KU, det.InspectFrame(BuildModbusRead(1, 0x03, 0x0040, 12), 0, 8).Model, "CVTE 0x0040 len 12");
            AssertEqual(InverterModel.INV_6KU, det.InspectFrame(BuildModbusRead(1, 0x03, 0x0001, 16), 0, 8).Model, "CVTE 0x0001 len 16");
            AssertEqual(InverterModel.INV_6KU, det.InspectFrame(BuildModbusRead(1, 0x03, 0x0070, 5), 0, 8).Model, "Voltronic 6KU 0x0070 len 5");
            AssertEqual(InverterModel.INV_6KU, det.InspectFrame(BuildModbusRead(1, 0x03, 0x0026, 10), 0, 8).Model, "Voltronic 6KU 0x0026 len 10");

            // 6. Pylontech 60H -> 61H latches 6KU, then cross-protocol resets 60H memory
            byte[] py60 = BuildPylonFrame("200246600000");
            byte[] py61 = BuildPylonFrame("200246610000");
            AssertEqual(InverterModel.INV_6KU, det.InspectFrame(py60, 0, py60.Length).Model, "Pylon 60H 6KU");
            AssertEqual(InverterModel.INV_6KU, det.InspectFrame(py61, 0, py61.Length).Model, "Pylon 61H inherits 6KU within 15s");
            det.InspectFrame(BuildModbusRead(1, 0x03, 0x0030, 6), 0, 8);
            AssertEqual(InverterModel.Unknown, det.InspectFrame(py61, 0, py61.Length).Model, "Pylon 61H after cross-protocol no longer inherits 6KU");
        }

        private static void Suite2_SlaveRxSummary_ProtocolVersion_DelayAndLineConfig()
        {
            // 1. FormatSlaveRxSummary preserves RawSignature and ignore reason
            DetectionResult det = new DetectionResult();
            det.RawSignature = "Modbus RTU: 从机 ID=2, 起始=0x0020, 长度=12";
            string summary = SerialCommManager.FormatSlaveRxSummary(det, false, "收到对 ID:02 的查询 (已按单包规则忽略)");
            AssertTrue(summary.Contains(det.RawSignature), "Summary preserves RawSignature");
            AssertTrue(summary.Contains("已按单包规则忽略"), "Summary preserves ignore reason");

            // 2. ProtocolVersion increments on SetProtocolHandlerManual and AutoAdaptEnabled=false
            SerialCommManager mgr = new SerialCommManager(new BmsDataModel());
            int v0 = mgr.ProtocolVersion;
            mgr.SetProtocolHandlerManual(new GrowattModbusHandler());
            int v1 = mgr.ProtocolVersion;
            AssertTrue(v1 > v0, "SetProtocolHandlerManual increments ProtocolVersion");
            mgr.AutoAdaptEnabled = true;
            mgr.AutoAdaptEnabled = false;
            int v2 = mgr.ProtocolVersion;
            AssertTrue(v2 > v1, "AutoAdaptEnabled=false increments ProtocolVersion");

            // 3. FormatLineConfig
            AssertEqual("8-E-1", SerialCommManager.FormatLineConfig(8, Parity.Even, StopBits.One), "FormatLineConfig 8-E-1");
            AssertEqual("8-N-2", SerialCommManager.FormatLineConfig(8, Parity.None, StopBits.Two), "FormatLineConfig 8-N-2");

            // 4. High-res timer + WaitAccurateDelayMs(100) avoids 1.56x tick bloat
            bool active = SerialCommManager.BeginHighResTimer();
            try
            {
                Stopwatch sw = Stopwatch.StartNew();
                SerialCommManager.WaitAccurateDelayMs(100, null);
                sw.Stop();
                long elapsed = sw.ElapsedMilliseconds;
                AssertTrue(elapsed >= 90 && elapsed <= 130, "WaitAccurateDelayMs(100) elapsed=" + elapsed + "ms (expected 90..130ms)");
            }
            finally
            {
                SerialCommManager.EndHighResTimer(active);
            }
        }

        private static void Suite3_BmsDataModel_ProfilesAndProtection()
        {
            BmsDataModel m = new BmsDataModel();
            AssertEqual("6KU", m.ActiveProfileName, "Default profile 6KU");
            AssertEqual(16, m.GetEffectiveCellCount(), "Default 16S");
            AssertDoubleEqual(53.0, m.Voltage, 0.001, "Default 6KU voltage");

            m.ApplyProfile("3KU");
            AssertEqual(8, m.GetEffectiveCellCount(), "3KU 8S");
            AssertDoubleEqual(28.0, m.Voltage, 0.001, "3KU voltage");

            m.ApplyProfile("6KU");
            m.CellCount = 15;
            m.Voltage = 33.0;
            AssertEqual(15, m.GetEffectiveCellCount(), "Explicit 15S preserved at 33V");

            AssertTrue(m.CanCharge && m.CanDischarge, "Normal can charge/discharge");
            m.ProtOverVolt = true;
            AssertFalse(m.CanCharge, "ProtOverVolt blocks charge");
            AssertTrue(m.CanDischarge, "ProtOverVolt allows discharge");
            m.ProtOverVolt = false;
            m.ProtSystemFault = true;
            AssertFalse(m.CanCharge || m.CanDischarge, "ProtSystemFault blocks both");
        }

        private static void Suite3_SimulatorDefaultsConfig_IniRoundTrip()
        {
            string tmp = Path.GetTempFileName();
            try
            {
                SimulatorDefaultsConfig cfg = new SimulatorDefaultsConfig();
                cfg.Protocol = "SHENGYANG";
                cfg.Profile = "6KU";
                cfg.CellCount = 15;
                cfg.BaudRate = 115200;
                cfg.AutoAdapt = true;
                cfg.ReplyAllIds = false;
                cfg.SpecificId = 7;
                SimulatorDefaultsConfig.Save(tmp, cfg);

                SimulatorDefaultsConfig loaded = SimulatorDefaultsConfig.Load(tmp);
                AssertEqual("SHENGYANG", loaded.Protocol, "INI Protocol");
                AssertEqual("6KU", loaded.Profile, "INI Profile");
                AssertEqual(15, loaded.CellCount, "INI CellCount");
                AssertEqual(115200, loaded.BaudRate, "INI BaudRate");
                AssertTrue(loaded.AutoAdapt, "INI AutoAdapt");
                AssertFalse(loaded.ReplyAllIds, "INI ReplyAllIds");
                AssertEqual(7, loaded.SpecificId, "INI SpecificId");

                // 0..247 扩展边界与往返测试 (如 Pylontech 0x12 = 18)
                cfg.SpecificId = 18;
                SimulatorDefaultsConfig.Save(tmp, cfg);
                AssertEqual(18, SimulatorDefaultsConfig.Load(tmp).SpecificId, "INI SpecificId 18 (0x12) round-trip");

                cfg.SpecificId = 247;
                SimulatorDefaultsConfig.Save(tmp, cfg);
                AssertEqual(247, SimulatorDefaultsConfig.Load(tmp).SpecificId, "INI SpecificId 247 round-trip");

                cfg.SpecificId = 300;
                SimulatorDefaultsConfig.Save(tmp, cfg);
                AssertEqual(247, SimulatorDefaultsConfig.Load(tmp).SpecificId, "INI Save clamps 300 -> 247");

                cfg.SpecificId = -5;
                SimulatorDefaultsConfig.Save(tmp, cfg);
                AssertEqual(0, SimulatorDefaultsConfig.Load(tmp).SpecificId, "INI Save clamps -5 -> 0");

                File.WriteAllText(tmp, "[Defaults]\r\nSpecificId=248\r\n", new UTF8Encoding(false));
                AssertEqual(1, SimulatorDefaultsConfig.Load(tmp).SpecificId, "INI Load ignores 248 and keeps default 1");
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
        }

        private static void Suite5_ParameterValidator_CoreBounds()
        {
            string msg;
            ValidationContext ctx = new ValidationContext
            {
                CurrentFullCap = 100M,
                CurrentRemCap = 80M,
                CurrentCvVolt = 56M,
                CurrentCutoffVolt = 42M,
                IsCutoffEnabled = true,
                ProtocolType = BmsProtocolType.PYLONTECH_ASCII,
                WorkMode = WorkMode.SlaveSimulator
            };

            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.RemainingCapacity, 101M, ctx, out msg), "RemCap > FullCap");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.FullCapacity, 0M, ctx, out msg), "FullCap <= 0");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.FullCapacity, 70M, ctx, out msg), "FullCap < RemCap");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.SOC, 101M, ctx, out msg), "SOC > 100");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.SOH, -1M, ctx, out msg), "SOH < 0");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.Voltage, 0M, ctx, out msg), "Voltage <= 0");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.CVVoltage, 10M, ctx, out msg), "CV <= 10");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.CutoffVoltage, 56M, ctx, out msg), "Cutoff >= CV");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.CycleCount, -1M, ctx, out msg), "CycleCount < 0");
            AssertTrue(ParameterValidator.ValidateNumericValue(NumericParamKind.Voltage, 53.2M, ctx, out msg), "Valid Voltage");
        }

        private static void Suite5_ParameterValidator_H9_ConditionalCutoff()
        {
            string msg;
            ValidationContext ctxEnabled = new ValidationContext
            {
                CurrentCvVolt = 28.8M,
                CurrentCutoffVolt = 42.0M,
                IsCutoffEnabled = true,
                ProtocolType = BmsProtocolType.PYLONTECH_ASCII,
                WorkMode = WorkMode.SlaveSimulator
            };
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.CVVoltage, 25.0M, ctxEnabled, out msg), "H9: CV < Cutoff rejected when enabled");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.CVVoltage, 42.0M, ctxEnabled, out msg), "H9: CV == Cutoff rejected when enabled");
            AssertTrue(ParameterValidator.ValidateNumericValue(NumericParamKind.CVVoltage, 42.01M, ctxEnabled, out msg), "H9: CV > Cutoff allowed when enabled");

            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.CutoffVoltage, 30.0M, ctxEnabled, out msg), "H9: Cutoff > CV rejected when enabled");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.CutoffVoltage, 28.8M, ctxEnabled, out msg), "H9: Cutoff == CV rejected when enabled");
            AssertTrue(ParameterValidator.ValidateNumericValue(NumericParamKind.CutoffVoltage, 21.0M, ctxEnabled, out msg), "H9: Cutoff < CV allowed when enabled");

            ValidationContext ctxDisabled = new ValidationContext
            {
                CurrentCvVolt = 28.8M,
                CurrentCutoffVolt = 42.0M,
                IsCutoffEnabled = false,
                ProtocolType = BmsProtocolType.CVTE,
                WorkMode = WorkMode.SlaveSimulator
            };
            AssertTrue(ParameterValidator.ValidateNumericValue(NumericParamKind.CVVoltage, 28.8M, ctxDisabled, out msg), "H9: CV < Cutoff allowed when Cutoff disabled (CVTE 24V)");
            AssertTrue(ParameterValidator.ValidateNumericValue(NumericParamKind.CutoffVoltage, 42.0M, ctxDisabled, out msg), "H9: Cutoff > CV allowed when Cutoff disabled (CVTE 24V)");
            AssertTrue(ParameterValidator.ValidateNumericValue(NumericParamKind.CVVoltage, 42.0M, ctxDisabled, out msg), "H9: CV == Cutoff allowed when Cutoff disabled");
            AssertTrue(ParameterValidator.ValidateNumericValue(NumericParamKind.CutoffVoltage, 28.8M, ctxDisabled, out msg), "H9: Cutoff == CV allowed when Cutoff disabled");
        }

        private static void Suite5_ParameterValidator_ProtocolBounds()
        {
            string msg;
            ValidationContext syCtx = new ValidationContext
            {
                CurrentFullCap = 700M,
                CurrentRemCap = 100M,
                ProtocolType = BmsProtocolType.LIB_MODBUS,
                WorkMode = WorkMode.SlaveSimulator
            };
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.Current, -327.69M, syCtx, out msg), "Shengyang I < -327.68");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.Current, 327.68M, syCtx, out msg), "Shengyang I > 327.67");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.MaxChargeCurrent, 327.68M, syCtx, out msg), "Shengyang MaxChgI > 327.67");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.Voltage, 655.36M, syCtx, out msg), "Shengyang V > 655.35");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.FullCapacity, 655.36M, syCtx, out msg), "Shengyang Cap > 655.35");

            ValidationContext jbdCtx = new ValidationContext
            {
                CurrentFullCap = 7000M,
                CurrentRemCap = 100M,
                ProtocolType = BmsProtocolType.JBD,
                WorkMode = WorkMode.SlaveSimulator
            };
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.Voltage, 655.36M, jbdCtx, out msg), "JBD V > 655.35");
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.FullCapacity, 6553.6M, jbdCtx, out msg), "JBD Cap > 6553.5");
        }

        private static void Suite5_ParameterValidator_RoundingAndLimits()
        {
            AssertEqual(53.13M, ParameterValidator.RoundToPrecision(53.129M, 2), "Round away from zero");

            BmsDataModel m = new BmsDataModel();
            bool canChg, canDis;
            double effChg, effDis;
            ParameterValidator.ComputeEffectiveLimits(m, 100.0, 80.0, out canChg, out canDis, out effChg, out effDis);
            AssertTrue(canChg && canDis, "Normal limits enabled");
            AssertDoubleEqual(100.0, effChg, 0.001, "Effective Chg 100A");
            AssertDoubleEqual(80.0, effDis, 0.001, "Effective Dis 80A");

            m.ProtOverVolt = true;
            ParameterValidator.ComputeEffectiveLimits(m, 100.0, 80.0, out canChg, out canDis, out effChg, out effDis);
            AssertFalse(canChg, "ProtOV disables chg");
            AssertDoubleEqual(0.0, effChg, 0.001, "Effective Chg 0A under ProtOV");
            AssertDoubleEqual(80.0, effDis, 0.001, "Effective Dis 80A under ProtOV");
        }

        private static void Suite5_NumericTextParse_InvariantAndPrecision()
        {
            CultureInfo originalCulture = Thread.CurrentThread.CurrentCulture;
            try
            {
                decimal parsed;
                string msg;

                // 1. Dot-decimal culture (en-US): invariant & strict rejection of grouped/invalid inputs
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

                AssertTrue(ParameterValidator.TryParseNumericText("53.129", 2, out parsed), "en-US: Parse 53.129");
                AssertEqual(53.13M, parsed, "en-US: 53.129 rounded to 53.13M");

                AssertTrue(ParameterValidator.TryParseNumericText("0.004", 2, out parsed), "en-US: Parse 0.004");
                AssertEqual(0.00M, parsed, "en-US: 0.004 rounded to 0.00M");
                AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.Voltage, parsed, null, out msg), "en-US: 0.00M rejected by Voltage validation");

                AssertTrue(ParameterValidator.TryParseNumericText(" 28.80 ", 2, out parsed), "en-US: Parse trimmed 28.80");
                AssertEqual(28.80M, parsed, "en-US: Trimmed 28.80 value");

                AssertFalse(ParameterValidator.TryParseNumericText("12,34", 2, out parsed), "en-US: Reject comma-grouped 12,34");
                AssertFalse(ParameterValidator.TryParseNumericText("1,234", 2, out parsed), "en-US: Reject thousands comma 1,234");
                AssertFalse(ParameterValidator.TryParseNumericText("1,234.56", 2, out parsed), "en-US: Reject mixed grouping 1,234.56");
                AssertFalse(ParameterValidator.TryParseNumericText("abc", 2, out parsed), "en-US: Reject non-numeric abc");
                AssertFalse(ParameterValidator.TryParseNumericText("", 2, out parsed), "en-US: Reject empty string");
                AssertFalse(ParameterValidator.TryParseNumericText(null, 2, out parsed), "en-US: Reject null string");
                AssertFalse(ParameterValidator.TryParseNumericText("99999999999999999999999999999999", 2, out parsed), "en-US: Reject decimal overflow string");

                // 2. Comma-decimal culture (de-DE): fallback branch parses comma decimal, InvariantCulture still accepts dot decimal, mixed rejected
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

                AssertTrue(ParameterValidator.TryParseNumericText("12,34", 2, out parsed), "de-DE: Parse comma-decimal 12,34");
                AssertEqual(12.34M, parsed, "de-DE: 12,34 parsed as 12.34M (not 1234M)");

                AssertTrue(ParameterValidator.TryParseNumericText("53.129", 2, out parsed), "de-DE: Parse dot-decimal 53.129 via InvariantCulture");
                AssertEqual(53.13M, parsed, "de-DE: 53.129 rounded to 53.13M");

                AssertFalse(ParameterValidator.TryParseNumericText("1,234.56", 2, out parsed), "de-DE: Reject mixed grouping 1,234.56");
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = originalCulture;
            }
        }

        private static void Suite5_RestoreNormalOperation_And_ProtectionLimitInterlock()
        {
            BmsDataModel model = new BmsDataModel();

            // 1. RestoreNormalOperation clears all Warn*/Prot* and restores enables + limits
            model.WarnSingleOverVolt = true;
            model.WarnVoltDiff = true;
            model.WarnLowCapacity = true;
            model.ProtOverVolt = true;
            model.ProtUnderVolt = true;
            model.ProtSystemFault = true;
            model.StatusChargeEnable = false;
            model.StatusDischargeEnable = false;
            model.MaxChargeCurrent = 0.0;
            model.MaxDischargeCurrent = 0.0;

            model.RestoreNormalOperation(45.0, 60.0);
            AssertFalse(model.HasWarning, "RestoreNormalOperation clears warnings");
            AssertFalse(model.HasProtection, "RestoreNormalOperation clears protections");
            AssertTrue(model.StatusChargeEnable, "RestoreNormalOperation restores StatusChargeEnable");
            AssertTrue(model.StatusDischargeEnable, "RestoreNormalOperation restores StatusDischargeEnable");
            AssertDoubleEqual(45.0, model.MaxChargeCurrent, 0.001, "RestoreNormalOperation sets MaxChargeCurrent=45");
            AssertDoubleEqual(60.0, model.MaxDischargeCurrent, 0.001, "RestoreNormalOperation sets MaxDischargeCurrent=60");

            // Non-positive args fallback to 100.0
            model.ProtOverCurrent = true;
            model.StatusChargeEnable = false;
            model.StatusDischargeEnable = false;
            model.RestoreNormalOperation(0.0, -10.0);
            AssertFalse(model.HasProtection, "RestoreNormalOperation fallback clears ProtOverCurrent");
            AssertTrue(model.StatusChargeEnable && model.StatusDischargeEnable, "RestoreNormalOperation fallback restores enables");
            AssertDoubleEqual(100.0, model.MaxChargeCurrent, 0.001, "RestoreNormalOperation <=0 chg falls back to 100");
            AssertDoubleEqual(100.0, model.MaxDischargeCurrent, 0.001, "RestoreNormalOperation <=0 dis falls back to 100");

            // 2. ApplyConfiguredCurrentLimit 4 scenarios + protocol verification
            bool autoEnabled;
            double effectiveLimit;
            CvteModbusHandler cvte = new CvteModbusHandler();
            PylontechAsciiHandler pylon = new PylontechAsciiHandler();
            string rtn, lenField, info;

            // Scenario 1: No protection & enable ON -> returns false, sets limit, autoEnabled == false
            bool blocked = ParameterValidator.ApplyConfiguredCurrentLimit(model, true, 45.0, out autoEnabled, out effectiveLimit);
            AssertFalse(blocked, "Scenario 1: chg not blocked");
            AssertFalse(autoEnabled, "Scenario 1: autoEnabled false when already enabled");
            AssertDoubleEqual(45.0, effectiveLimit, 0.001, "Scenario 1: effectiveLimit=45");
            AssertDoubleEqual(45.0, model.MaxChargeCurrent, 0.001, "Scenario 1: model.MaxChargeCurrent=45");

            // Scenario 2: No protection & manually disabled -> autoEnabled == true, restores enable
            model.StatusChargeEnable = false;
            model.MaxChargeCurrent = 0.0;
            blocked = ParameterValidator.ApplyConfiguredCurrentLimit(model, true, 52.5, out autoEnabled, out effectiveLimit);
            AssertFalse(blocked, "Scenario 2: chg not blocked");
            AssertTrue(autoEnabled, "Scenario 2: autoEnabled true");
            AssertTrue(model.StatusChargeEnable, "Scenario 2: StatusChargeEnable auto-restored");
            AssertDoubleEqual(52.5, effectiveLimit, 0.001, "Scenario 2: effectiveLimit=52.5");
            AssertDoubleEqual(52.5, model.MaxChargeCurrent, 0.001, "Scenario 2: model.MaxChargeCurrent=52.5");

            model.StatusDischargeEnable = false;
            model.MaxDischargeCurrent = 0.0;
            blocked = ParameterValidator.ApplyConfiguredCurrentLimit(model, false, 60.0, out autoEnabled, out effectiveLimit);
            AssertFalse(blocked, "Scenario 2: dis not blocked");
            AssertTrue(autoEnabled, "Scenario 2: dis autoEnabled true");
            AssertTrue(model.StatusDischargeEnable, "Scenario 2: StatusDischargeEnable auto-restored");
            AssertDoubleEqual(60.0, effectiveLimit, 0.001, "Scenario 2: dis effectiveLimit=60");

            // Scenario 3a: ProtOverVolt blocks charge (returns true, limit=0, preserves StatusChargeEnable) but allows discharge
            model.ProtOverVolt = true;
            model.StatusChargeEnable = true;
            blocked = ParameterValidator.ApplyConfiguredCurrentLimit(model, true, 40.0, out autoEnabled, out effectiveLimit);
            AssertTrue(blocked, "Scenario 3a: ProtOV blocks chg");
            AssertFalse(autoEnabled, "Scenario 3a: autoEnabled false under ProtOV");
            AssertDoubleEqual(0.0, effectiveLimit, 0.001, "Scenario 3a: chg effectiveLimit=0");
            AssertDoubleEqual(0.0, model.MaxChargeCurrent, 0.001, "Scenario 3a: model.MaxChargeCurrent=0");
            AssertTrue(model.StatusChargeEnable, "Scenario 3a: StatusChargeEnable=true preserved");

            model.StatusChargeEnable = false;
            blocked = ParameterValidator.ApplyConfiguredCurrentLimit(model, true, 40.0, out autoEnabled, out effectiveLimit);
            AssertTrue(blocked, "Scenario 3a: ProtOV blocks chg with StatusChargeEnable=false");
            AssertFalse(model.StatusChargeEnable, "Scenario 3a: StatusChargeEnable=false preserved");

            blocked = ParameterValidator.ApplyConfiguredCurrentLimit(model, false, 60.0, out autoEnabled, out effectiveLimit);
            AssertFalse(blocked, "Scenario 3a: ProtOV allows dis");
            AssertDoubleEqual(60.0, effectiveLimit, 0.001, "Scenario 3a: dis effectiveLimit=60 under ProtOV");

            // Verify real protocol wire output under ProtOverVolt: CVTE 0x0029 == 0, Pylon 63H chg==0000 & dis==0258 & bit7==0
            byte[] cvte0029Prot = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0029, 1), model, 1);
            AssertEqual((ushort)0, ReadBeU16(cvte0029Prot, 3), "CVTE 0x0029 stays 0A under ProtOverVolt");
            byte[] pylon63ProtOv = InvokeSlaveQuery(pylon, BuildPylonFrame("200246630000"), model, 2);
            GetPylonField(pylon63ProtOv, out rtn, out lenField, out info);
            AssertEqual("0000", info.Substring(8, 4), "Pylon 63H MaxChgI=0000 under ProtOverVolt");
            AssertEqual("0258", info.Substring(12, 4), "Pylon 63H MaxDisI=0258 (60.0A) under ProtOverVolt");
            AssertEqual("40", info.Substring(16, 2), "Pylon 63H Status=0x40 (ChgEnable=0, DisEnable=1)");

            // Scenario 3b: ProtUnderVolt blocks discharge (returns true, limit=0, preserves StatusDischargeEnable) but allows charge
            model.ProtOverVolt = false;
            model.ProtUnderVolt = true;
            model.StatusChargeEnable = true;
            model.StatusDischargeEnable = true;
            blocked = ParameterValidator.ApplyConfiguredCurrentLimit(model, false, 50.0, out autoEnabled, out effectiveLimit);
            AssertTrue(blocked, "Scenario 3b: ProtUV blocks dis");
            AssertFalse(autoEnabled, "Scenario 3b: autoEnabled false under ProtUV");
            AssertDoubleEqual(0.0, effectiveLimit, 0.001, "Scenario 3b: dis effectiveLimit=0");
            AssertDoubleEqual(0.0, model.MaxDischargeCurrent, 0.001, "Scenario 3b: model.MaxDischargeCurrent=0");
            AssertTrue(model.StatusDischargeEnable, "Scenario 3b: StatusDischargeEnable preserved");

            blocked = ParameterValidator.ApplyConfiguredCurrentLimit(model, true, 45.0, out autoEnabled, out effectiveLimit);
            AssertFalse(blocked, "Scenario 3b: ProtUV allows chg");
            AssertDoubleEqual(45.0, effectiveLimit, 0.001, "Scenario 3b: chg effectiveLimit=45 under ProtUV");

            byte[] pylon63ProtUv = InvokeSlaveQuery(pylon, BuildPylonFrame("200246630000"), model, 2);
            GetPylonField(pylon63ProtUv, out rtn, out lenField, out info);
            AssertEqual("01C2", info.Substring(8, 4), "Pylon 63H MaxChgI=01C2 (45.0A) under ProtUnderVolt");
            AssertEqual("0000", info.Substring(12, 4), "Pylon 63H MaxDisI=0000 under ProtUnderVolt");
            AssertEqual("80", info.Substring(16, 2), "Pylon 63H Status=0x80 (ChgEnable=1, DisEnable=0)");

            // Scenario 4: Requesting 0.0 under protection returns false
            blocked = ParameterValidator.ApplyConfiguredCurrentLimit(model, false, 0.0, out autoEnabled, out effectiveLimit);
            AssertFalse(blocked, "Scenario 4: requesting 0.0 under protection returns false");
            AssertFalse(autoEnabled, "Scenario 4: autoEnabled false");
            AssertDoubleEqual(0.0, effectiveLimit, 0.001, "Scenario 4: effectiveLimit=0");
            AssertDoubleEqual(0.0, model.MaxDischargeCurrent, 0.001, "Scenario 4: model.MaxDischargeCurrent=0");

            // Restore and verify CVTE 0x0029 recovers 45.00A -> 4500 (0x1194)
            model.RestoreNormalOperation(45.0, 60.0);
            byte[] cvte0029Norm = InvokeSlaveQuery(cvte, BuildModbusRead(1, 0x03, 0x0029, 1), model, 1);
            AssertEqual((ushort)4500, ReadBeU16(cvte0029Norm, 3), "CVTE 0x0029 recovers 45.00A after RestoreNormalOperation");
        }

        private static void Suite5_SlaveSnapshot_ModeIsolation_And_CellDeltaAuto()
        {
            // 1. AC-04: 38-field CaptureSnapshot / Pollute / RestoreSnapshot exact round-trip
            BmsDataModel model = new BmsDataModel();
            model.ApplyProfile("3KU");
            model.CellCount = 15;
            model.CellImbalanceMv = 150;

            model.Voltage = 49.35;
            model.Current = -12.45;
            model.Temperature = 33.7;
            model.SOC = 64.5;
            model.SOH = 92.3;
            model.RemainingCapacity = 77.25;
            model.FullCapacity = 120.5;
            model.MaxChargeCurrent = 35.6;
            model.MaxDischargeCurrent = 55.8;
            model.CVVoltage = 52.45;
            model.CutoffVoltage = 40.15;
            model.CycleCount = 123;

            model.StatusChargeEnable = false;
            model.StatusDischargeEnable = false;
            model.StatusForceCharge = true;
            model.StatusFullCharge = true;
            model.StatusBalancing = true;
            model.StatusSleep = true;

            model.WarnSingleOverVolt = true;
            model.WarnSingleUnderVolt = true;
            model.WarnGlobalOverVolt = true;
            model.WarnGlobalUnderVolt = true;
            model.WarnOverCurrent = true;
            model.WarnHighTemp = true;
            model.WarnLowTemp = true;
            model.WarnVoltDiff = true;
            model.WarnLowCapacity = true;

            model.ProtOverVolt = true;
            model.ProtUnderVolt = true;
            model.ProtOverCurrent = true;
            model.ProtShortCircuit = true;
            model.ProtHighTemp = true;
            model.ProtUnderTemp = true;
            model.ProtSystemFault = true;
            model.ProtSoftStart = true;

            BmsSlaveSnapshot snap = model.CaptureSnapshot();

            // Simulate MasterPoller overwriting every field
            model.ApplyProfile("6KU");
            model.CellCount = 8;
            model.CellImbalanceMv = 300;
            model.Voltage = 58.11;
            model.Current = 22.22;
            model.Temperature = -5.5;
            model.SOC = 11.1;
            model.SOH = 88.8;
            model.RemainingCapacity = 12.34;
            model.FullCapacity = 200.0;
            model.MaxChargeCurrent = 99.9;
            model.MaxDischargeCurrent = 88.8;
            model.CVVoltage = 57.6;
            model.CutoffVoltage = 43.2;
            model.CycleCount = 999;

            model.RestoreSnapshot(null); // Safe no-op
            AssertEqual("6KU", model.ActiveProfileName, "RestoreSnapshot(null) leaves polluted state untouched");

            model.RestoreSnapshot(snap);

            AssertEqual("3KU", model.ActiveProfileName, "Snap ActiveProfileName");
            AssertEqual(15, model.CellCount, "Snap CellCount");
            AssertEqual(150, model.CellImbalanceMv, "Snap CellImbalanceMv");

            AssertDoubleEqual(49.35, model.Voltage, 0.0001, "Snap Voltage");
            AssertDoubleEqual(-12.45, model.Current, 0.0001, "Snap Current");
            AssertDoubleEqual(33.7, model.Temperature, 0.0001, "Snap Temperature");
            AssertDoubleEqual(64.5, model.SOC, 0.0001, "Snap SOC");
            AssertDoubleEqual(92.3, model.SOH, 0.0001, "Snap SOH");
            AssertDoubleEqual(77.25, model.RemainingCapacity, 0.0001, "Snap RemainingCapacity");
            AssertDoubleEqual(120.5, model.FullCapacity, 0.0001, "Snap FullCapacity");
            AssertDoubleEqual(35.6, model.MaxChargeCurrent, 0.0001, "Snap MaxChargeCurrent");
            AssertDoubleEqual(55.8, model.MaxDischargeCurrent, 0.0001, "Snap MaxDischargeCurrent");
            AssertDoubleEqual(52.45, model.CVVoltage, 0.0001, "Snap CVVoltage");
            AssertDoubleEqual(40.15, model.CutoffVoltage, 0.0001, "Snap CutoffVoltage");
            AssertEqual(123, model.CycleCount, "Snap CycleCount");

            AssertFalse(model.StatusChargeEnable, "Snap StatusChargeEnable");
            AssertFalse(model.StatusDischargeEnable, "Snap StatusDischargeEnable");
            AssertTrue(model.StatusForceCharge, "Snap StatusForceCharge");
            AssertTrue(model.StatusFullCharge, "Snap StatusFullCharge");
            AssertTrue(model.StatusBalancing, "Snap StatusBalancing");
            AssertTrue(model.StatusSleep, "Snap StatusSleep");

            AssertTrue(model.WarnSingleOverVolt, "Snap WarnSingleOverVolt");
            AssertTrue(model.WarnSingleUnderVolt, "Snap WarnSingleUnderVolt");
            AssertTrue(model.WarnGlobalOverVolt, "Snap WarnGlobalOverVolt");
            AssertTrue(model.WarnGlobalUnderVolt, "Snap WarnGlobalUnderVolt");
            AssertTrue(model.WarnOverCurrent, "Snap WarnOverCurrent");
            AssertTrue(model.WarnHighTemp, "Snap WarnHighTemp");
            AssertTrue(model.WarnLowTemp, "Snap WarnLowTemp");
            AssertTrue(model.WarnVoltDiff, "Snap WarnVoltDiff");
            AssertTrue(model.WarnLowCapacity, "Snap WarnLowCapacity");

            AssertTrue(model.ProtOverVolt, "Snap ProtOverVolt");
            AssertTrue(model.ProtUnderVolt, "Snap ProtUnderVolt");
            AssertTrue(model.ProtOverCurrent, "Snap ProtOverCurrent");
            AssertTrue(model.ProtShortCircuit, "Snap ProtShortCircuit");
            AssertTrue(model.ProtHighTemp, "Snap ProtHighTemp");
            AssertTrue(model.ProtUnderTemp, "Snap ProtUnderTemp");
            AssertTrue(model.ProtSystemFault, "Snap ProtSystemFault");
            AssertTrue(model.ProtSoftStart, "Snap ProtSoftStart");

            // 2. D-C05: CellImbalanceMv auto-delta switching invariant
            BmsDataModel cellModel = new BmsDataModel();
            cellModel.ApplyProfile("6KU");
            cellModel.Voltage = 52.80; // 52800 / 16 = 3300 mV avg
            cellModel.CellCount = 16;
            cellModel.CellImbalanceMv = 0;

            ushort maxMv, minMv;
            cellModel.WarnVoltDiff = false;
            ushort c0 = cellModel.GetCellMillivolts(0, 16, out maxMv, out minMv);
            ushort c1 = cellModel.GetCellMillivolts(1, 16, out maxMv, out minMv);
            AssertEqual((ushort)3310, c0, "D-C05 auto normal cell0=3310");
            AssertEqual((ushort)3290, c1, "D-C05 auto normal cell1=3290");
            AssertEqual(20, maxMv - minMv, "D-C05 auto normal delta=20mV");

            cellModel.WarnVoltDiff = true;
            c0 = cellModel.GetCellMillivolts(0, 16, out maxMv, out minMv);
            c1 = cellModel.GetCellMillivolts(1, 16, out maxMv, out minMv);
            AssertEqual((ushort)3420, c0, "D-C05 auto WarnVoltDiff cell0=3420");
            AssertEqual((ushort)3180, c1, "D-C05 auto WarnVoltDiff cell1=3180");
            AssertEqual(240, maxMv - minMv, "D-C05 auto WarnVoltDiff delta=240mV");

            // Manual override 20mV suppresses auto 240mV even while WarnVoltDiff==true
            cellModel.CellImbalanceMv = 20;
            cellModel.GetCellMillivolts(0, 16, out maxMv, out minMv);
            AssertEqual(20, maxMv - minMv, "D-C05 manual 20mV overrides WarnVoltDiff");

            // Switch back to auto (0) restores 240mV while WarnVoltDiff==true
            cellModel.CellImbalanceMv = 0;
            cellModel.GetCellMillivolts(0, 16, out maxMv, out minMv);
            AssertEqual(240, maxMv - minMv, "D-C05 return to auto=0 restores 240mV under WarnVoltDiff");

            cellModel.WarnVoltDiff = false;
            cellModel.GetCellMillivolts(0, 16, out maxMv, out minMv);
            AssertEqual(20, maxMv - minMv, "D-C05 auto=0 returns to 20mV when WarnVoltDiff cleared");
        }

        private static string GetPylonField(byte[] frame, out string rtn, out string lenField, out string info)
        {
            AssertTrue(frame != null && PylonChecksum.Verify(frame), "Pylon response checksum valid");
            string ascii = Encoding.ASCII.GetString(frame);
            AssertTrue(ascii.Length >= 18, "Pylon response min len >= 18");
            rtn = ascii.Substring(7, 2);
            lenField = ascii.Substring(9, 4);
            info = ascii.Substring(13, ascii.Length - 18);
            return ascii;
        }

        private static byte[] InvokeSlaveQueryWithFlags(IBmsProtocolHandler handler, byte[] query, BmsDataModel model, bool replyAllIds, int specificId)
        {
            byte[] tx;
            string info;
            bool ok = handler.TryProcessQuery(query, query.Length, model, replyAllIds, specificId, out tx, out info);
            AssertTrue(ok, "TryProcessQuery returned true for " + handler.ProtocolName);
            return tx;
        }

        private static void AssertSlaveRejectedWithFlags(IBmsProtocolHandler handler, byte[] query, BmsDataModel model, bool replyAllIds, int specificId, string msg)
        {
            byte[] tx;
            string info;
            bool ok = handler.TryProcessQuery(query, query.Length, model, replyAllIds, specificId, out tx, out info);
            AssertFalse(ok, "Expected rejection: " + msg);
            AssertTrue(tx == null, "Expected null tx on rejection: " + msg);
        }

        private static byte[] BuildModbusArbitrary(byte[] bodyWithoutCrc)
        {
            byte[] f = new byte[bodyWithoutCrc.Length + 2];
            Array.Copy(bodyWithoutCrc, 0, f, 0, bodyWithoutCrc.Length);
            ushort crc = ModbusCrc.Calculate(bodyWithoutCrc, bodyWithoutCrc.Length);
            f[bodyWithoutCrc.Length] = (byte)(crc >> 8);
            f[bodyWithoutCrc.Length + 1] = (byte)(crc & 0xFF);
            return f;
        }

        private static void AssertModbusException(byte[] resp, byte expectedAddr, byte expectedErrFc, byte expectedCode, string msg)
        {
            AssertTrue(resp != null && resp.Length == 5, msg + " (len=5)");
            AssertTrue(ModbusCrc.Check(resp, resp.Length), msg + " (CRC)");
            AssertEqual(expectedAddr, resp[0], msg + " (addr)");
            AssertEqual(expectedErrFc, resp[1], msg + " (errFc)");
            AssertEqual(expectedCode, resp[2], msg + " (errCode)");
        }

        private static void Suite1_PylontechSlave_V36Compliance_H1ToH4()
        {
            PylontechAsciiHandler pylon = new PylontechAsciiHandler();
            BmsDataModel model = new BmsDataModel();
            string rtn, lenField, info;

            // 1. D-S14: 63H vs 92H
            model.MaxChargeCurrent = 25.0;
            model.MaxDischargeCurrent = 53.0;
            model.StatusForceCharge = true;
            model.StatusFullCharge = true;

            byte[] r63 = InvokeSlaveQuery(pylon, BuildPylonFrame("200246630000"), model, 2);
            GetPylonField(r63, out rtn, out lenField, out info);
            AssertEqual("00", rtn, "63H RTN=00");
            AssertEqual("D012", lenField, "63H LENGTH=D012");
            AssertEqual(18, info.Length, "63H INFO 18 hex chars");
            AssertEqual("0212", info.Substring(12, 4), "63H unsigned MaxDisI=0x0212");
            AssertEqual("F0", info.Substring(16, 2), "63H Status=0xF0 (Bit5|Bit4)");

            byte[] r92 = InvokeSlaveQuery(pylon, BuildPylonFrame("20024692E00202"), model, 2);
            GetPylonField(r92, out rtn, out lenField, out info);
            AssertEqual("00", rtn, "92H RTN=00");
            AssertEqual("B014", lenField, "92H LENGTH=B014");
            AssertEqual(20, info.Length, "92H INFO 20 hex chars");
            AssertEqual("02", info.Substring(0, 2), "92H CmdVal=02");
            AssertEqual("FDEE", info.Substring(14, 4), "92H signed MaxDisI=0xFDEE (-530)");
            AssertEqual("E8", info.Substring(18, 2), "92H Status=0xE8 (Bit5=1, Bit4=0, Bit3=1)");

            // 2. D-S14: 42H (<=65.535Ah and >65.535Ah, no trailing SOC byte)
            model.CellCount = 16;
            model.RemainingCapacity = 30.5;
            model.FullCapacity = 50.0;
            byte[] r42Std = InvokeSlaveQuery(pylon, BuildPylonFrame("20024642E00202"), model, 2);
            GetPylonField(r42Std, out rtn, out lenField, out info);
            AssertEqual("00", rtn, "42H std RTN=00");
            int mStd = Convert.ToInt32(info.Substring(4, 2), 16);
            AssertEqual(16, mStd, "42H std M=16");
            int expectedLenStd = 2 + 2 + 2 + mStd * 4 + 2 + 16 + 4 + 4 + 4 + 2 + 4 + 4;
            AssertEqual(expectedLenStd, info.Length, "42H std INFO length without trailing SOC");
            AssertEqual("00", info.Substring(0, 2), "42H std INFOFLAG=00");
            AssertEqual("02", info.Substring(2, 2), "42H std CmdVal=02");
            int capBaseStd = 2 + 2 + 2 + mStd * 4 + 2 + 16 + 4 + 4;
            AssertEqual("7724", info.Substring(capBaseStd, 4), "42H std RemCap1=0x7724 (30500)");
            AssertEqual("02", info.Substring(capBaseStd + 4, 2), "42H std UserDef=02");
            AssertEqual("C350", info.Substring(capBaseStd + 6, 4), "42H std TotCap1=0xC350 (50000)");

            model.RemainingCapacity = 51.8;
            model.FullCapacity = 74.0;
            byte[] r42Ext = InvokeSlaveQuery(pylon, BuildPylonFrame("20024642E00202"), model, 2);
            GetPylonField(r42Ext, out rtn, out lenField, out info);
            int expectedLenExt = 2 + 2 + 2 + mStd * 4 + 2 + 16 + 4 + 4 + 4 + 2 + 4 + 4 + 6 + 6;
            AssertEqual(expectedLenExt, info.Length, "42H ext INFO length without trailing SOC");
            AssertEqual("FFFF", info.Substring(capBaseStd, 4), "42H ext RemCap1=FFFF");
            AssertEqual("04", info.Substring(capBaseStd + 4, 2), "42H ext UserDef=04");
            AssertEqual("FFFF", info.Substring(capBaseStd + 6, 4), "42H ext TotCap1=FFFF");
            AssertEqual("00CA58", info.Substring(capBaseStd + 14, 6), "42H ext RemCap2=00CA58");
            AssertEqual("012110", info.Substring(capBaseStd + 20, 6), "42H ext TotCap2=012110");

            // 3. D-S14: 44H
            model = new BmsDataModel();
            model.WarnOverCurrent = true;
            model.Current = 15.0;
            byte[] r44Pos = InvokeSlaveQuery(pylon, BuildPylonFrame("20024644E00202"), model, 2);
            GetPylonField(r44Pos, out rtn, out lenField, out info);
            int m44 = Convert.ToInt32(info.Substring(4, 2), 16);
            int tail44 = 2 + 2 + 2 + m44 * 2 + 2 + 8;
            AssertEqual(tail44 + 6 + 10, info.Length, "44H INFO length (DATAFLAG..Status5)");
            AssertEqual("00", info.Substring(0, 2), "44H DATAFLAG=00");
            AssertEqual("02", info.Substring(tail44, 2), "44H ChgCurr=02 on positive current");
            AssertEqual("00", info.Substring(tail44 + 4, 2), "44H DisCurr=00 on positive current");
            byte st3Pos = Convert.ToByte(info.Substring(tail44 + 10, 2), 16);
            AssertTrue((st3Pos & 0x80) != 0 && (st3Pos & 0x08) != 0, "44H Status3 Chg(0x80)|Full(0x08)");

            model.Current = -15.0;
            byte[] r44Neg = InvokeSlaveQuery(pylon, BuildPylonFrame("20024644E00202"), model, 2);
            GetPylonField(r44Neg, out rtn, out lenField, out info);
            AssertEqual("00", info.Substring(tail44, 2), "44H ChgCurr=00 on negative current");
            AssertEqual("02", info.Substring(tail44 + 4, 2), "44H DisCurr=02 on negative current");
            byte st2Norm = Convert.ToByte(info.Substring(tail44 + 8, 2), 16);
            byte st3Neg = Convert.ToByte(info.Substring(tail44 + 10, 2), 16);
            AssertTrue((st2Norm & 0x06) == 0x06, "44H Status2 Bit1|Bit2 set when normal");
            AssertTrue((st3Neg & 0x40) != 0, "44H Status3 Dis(0x40) when Current<-0.1");
            model.WarnOverCurrent = false;

            model.ProtOverVolt = true;
            byte[] r44Ov = InvokeSlaveQuery(pylon, BuildPylonFrame("20024644E00202"), model, 2);
            GetPylonField(r44Ov, out rtn, out lenField, out info);
            byte st1Ov = Convert.ToByte(info.Substring(tail44 + 6, 2), 16);
            byte st2Ov = Convert.ToByte(info.Substring(tail44 + 8, 2), 16);
            AssertTrue((st1Ov & 0x01) != 0, "44H Status1 ProtOverVolt Bit0");
            AssertTrue((st2Ov & 0x02) == 0 && (st2Ov & 0x04) != 0, "44H Status2 CanCharge=0, CanDischarge=1");
            model.ProtOverVolt = false;

            model.ProtUnderVolt = true;
            byte[] r44Uv = InvokeSlaveQuery(pylon, BuildPylonFrame("20024644E00202"), model, 2);
            GetPylonField(r44Uv, out rtn, out lenField, out info);
            byte st1Uv = Convert.ToByte(info.Substring(tail44 + 6, 2), 16);
            byte st2Uv = Convert.ToByte(info.Substring(tail44 + 8, 2), 16);
            AssertTrue((st1Uv & 0x82) == 0x82, "44H Status1 ProtUnderVolt Bit7|Bit1");
            AssertTrue((st2Uv & 0x02) != 0 && (st2Uv & 0x04) == 0, "44H Status2 CanCharge=1, CanDischarge=0");
            model.ProtUnderVolt = false;

            model.ProtOverCurrent = true;
            byte[] r44Oc = InvokeSlaveQuery(pylon, BuildPylonFrame("20024644E00202"), model, 2);
            GetPylonField(r44Oc, out rtn, out lenField, out info);
            byte st1Oc = Convert.ToByte(info.Substring(tail44 + 6, 2), 16);
            byte st2Oc = Convert.ToByte(info.Substring(tail44 + 8, 2), 16);
            AssertTrue((st1Oc & 0x10) != 0, "44H Status1 ProtOverCurrent Dis(0x10)");
            AssertTrue((st2Oc & 0x06) == 0, "44H Status2 CanCharge=0, CanDischarge=0");
            model.ProtOverCurrent = false;
            model.Current = 0.0;

            // 4. D-S14: 47H
            model.MaxChargeCurrent = 25.0;
            model.MaxDischargeCurrent = 53.0;
            model.CutoffVoltage = 42.0;
            byte[] r47 = InvokeSlaveQuery(pylon, BuildPylonFrame("200246470000"), model, 2);
            GetPylonField(r47, out rtn, out lenField, out info);
            AssertEqual("B032", lenField, "47H LENGTH=B032");
            AssertEqual(50, info.Length, "47H INFO 50 hex chars");
            AssertEqual("00", info.Substring(0, 2), "47H INFOFLAG=00");
            AssertEqual("00FA", info.Substring(22, 4), "47H item 6 sMaxChg100Ma=0x00FA (250)");
            AssertEqual("A410", info.Substring(34, 4), "47H item 9 batUvProtMv=0xA410 (42000)");
            AssertEqual("FDEE", info.Substring(46, 4), "47H item 12 sMaxDis100Ma=0xFDEE (-530)");

            // 5. D-S15: VER / LCHKSUM / LENID / RTN / 4FH / 64H / 95H / unknown CID2
            byte[] rVerErr = InvokeSlaveQuery(pylon, BuildPylonFrame("100246610000"), model, 2);
            GetPylonField(rVerErr, out rtn, out lenField, out info);
            AssertEqual("01", rtn, "VER=10 -> RTN=01");
            AssertEqual("0000", lenField, "VER=10 -> LENGTH=0000");

            byte[] r4F = InvokeSlaveQuery(pylon, BuildPylonFrame("0002464F0000"), model, 2);
            string ascii4F = GetPylonField(r4F, out rtn, out lenField, out info);
            AssertEqual("20", ascii4F.Substring(1, 2), "4FH VER=00 responds VER=20");
            AssertEqual("00", rtn, "4FH -> RTN=00");
            AssertEqual("0000", lenField, "4FH -> LENGTH=0000");

            byte[] rLchkErr = InvokeSlaveQuery(pylon, BuildPylonFrame("200246611000"), model, 2);
            GetPylonField(rLchkErr, out rtn, out lenField, out info);
            AssertEqual("03", rtn, "Bad LCHKSUM -> RTN=03");
            AssertEqual("0000", lenField, "Bad LCHKSUM -> LENGTH=0000");

            byte[] rLenMismatch = InvokeSlaveQuery(pylon, BuildPylonFrame("20024661E002"), model, 2);
            GetPylonField(rLenMismatch, out rtn, out lenField, out info);
            AssertEqual("05", rtn, "LENID mismatch -> RTN=05");
            AssertEqual("0000", lenField, "LENID mismatch -> LENGTH=0000");

            byte[] rOddLen = InvokeSlaveQuery(pylon, BuildPylonFrame("20024661F001A"), model, 2);
            GetPylonField(rOddLen, out rtn, out lenField, out info);
            AssertEqual("05", rtn, "Odd LENID -> RTN=05");
            AssertEqual("0000", lenField, "Odd LENID -> LENGTH=0000");

            byte[] rNonHexInfo = InvokeSlaveQuery(pylon, BuildPylonFrame("20024661E002ZZ"), model, 2);
            GetPylonField(rNonHexInfo, out rtn, out lenField, out info);
            AssertEqual("05", rtn, "Non-hex INFO -> RTN=05");
            AssertEqual("0000", lenField, "Non-hex INFO -> LENGTH=0000");

            byte[] r64 = InvokeSlaveQuery(pylon, BuildPylonFrame("200246640000"), model, 2);
            GetPylonField(r64, out rtn, out lenField, out info);
            AssertEqual("00", rtn, "64H -> RTN=00");
            AssertEqual("0000", lenField, "64H -> LENGTH=0000");

            byte[] r95 = InvokeSlaveQuery(pylon, BuildPylonFrame("200246950000"), model, 2);
            GetPylonField(r95, out rtn, out lenField, out info);
            AssertEqual("00", rtn, "95H -> RTN=00");
            AssertEqual("0000", lenField, "95H -> LENGTH=0000");

            byte[] rUnk = InvokeSlaveQuery(pylon, BuildPylonFrame("200246990000"), model, 2);
            GetPylonField(rUnk, out rtn, out lenField, out info);
            AssertEqual("04", rtn, "Unknown CID2 99H -> RTN=04");
            AssertEqual("0000", lenField, "Unknown CID2 99H -> LENGTH=0000");

            // 6. D-S16, H1, H2: 61H 0.01A & 62H warn1/warn2
            model.Current = 25.0;
            byte[] r61Pos = InvokeSlaveQuery(pylon, BuildPylonFrame("200246610000"), model, 2);
            GetPylonField(r61Pos, out rtn, out lenField, out info);
            AssertEqual("09C4", info.Substring(4, 4), "H1: 61H +25.0A -> 0x09C4");

            model.Current = -25.0;
            byte[] r61Neg = InvokeSlaveQuery(pylon, BuildPylonFrame("200246610000"), model, 2);
            GetPylonField(r61Neg, out rtn, out lenField, out info);
            AssertEqual("F63C", info.Substring(4, 4), "H1: 61H -25.0A -> 0xF63C");
            model.Current = 0.0;

            model.WarnVoltDiff = true;
            byte[] r62Diff = InvokeSlaveQuery(pylon, BuildPylonFrame("200246620000"), model, 2);
            GetPylonField(r62Diff, out rtn, out lenField, out info);
            AssertEqual("01", info.Substring(0, 2), "D-S16: WarnVoltDiff -> warn1=0x01");
            AssertEqual("00", info.Substring(2, 2), "D-S16: WarnVoltDiff -> warn2=0x00 (no Bit7)");
            model.WarnVoltDiff = false;

            model.WarnSingleOverVolt = true;
            byte[] r62Ov = InvokeSlaveQuery(pylon, BuildPylonFrame("200246620000"), model, 2);
            GetPylonField(r62Ov, out rtn, out lenField, out info);
            byte warn1Ov = Convert.ToByte(info.Substring(0, 2), 16);
            AssertEqual((byte)(0x80 | 0x20), warn1Ov, "H2: WarnSingleOverVolt sets 0x80|0x20");
            model.WarnSingleOverVolt = false;

            // 7. D-S17, H4: ADR / 60H / 51H / 61H / 93H / 96H
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("200046610000"), model, true, 1, "ADR=0x00 rejected even with replyAllIds=true");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("20FF46610000"), model, true, 1, "ADR=0xFF rejected even with replyAllIds=true");

            InvokeSlaveQueryWithFlags(pylon, BuildPylonFrame("200246610000"), model, true, 1);
            InvokeSlaveQueryWithFlags(pylon, BuildPylonFrame("200346610000"), model, true, 1);
            InvokeSlaveQueryWithFlags(pylon, BuildPylonFrame("201246610000"), model, true, 1);
            InvokeSlaveQueryWithFlags(pylon, BuildPylonFrame("207246610000"), model, true, 1);

            // 1) replyAllIds=false, specificId=2: 仅放行 0x02，严格拒绝其他地址及错 VER 帧
            InvokeSlaveQueryWithFlags(pylon, BuildPylonFrame("200246610000"), model, false, 2);
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("200346610000"), model, false, 2, "specificId=2 rejects 0x03");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("201246610000"), model, false, 2, "specificId=2 rejects 0x12");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("201346610000"), model, false, 2, "specificId=2 rejects 0x13");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("207246610000"), model, false, 2, "specificId=2 rejects 0x72");

            byte[] txIgn03;
            string infoIgn03;
            bool okIgn03 = pylon.TryProcessQuery(BuildPylonFrame("200346610000"), BuildPylonFrame("200346610000").Length, model, false, 2, out txIgn03, out infoIgn03);
            AssertFalse(okIgn03, "specificId=2 TryProcessQuery 0x03 returns false");
            AssertTrue(txIgn03 == null, "specificId=2 TryProcessQuery 0x03 txResponse == null");
            AssertTrue(infoIgn03 != null && infoIgn03.Contains("已按单包规则忽略"), "specificId=2 0x03 decodedInfo contains 已按单包规则忽略");

            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("20034642E00203"), model, false, 2, "specificId=2 rejects 42H to 0x03");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("20034692E00203"), model, false, 2, "specificId=2 rejects 92H to 0x03");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("100346610000"), model, false, 2, "specificId=2 silently rejects bad VER frame to 0x03 without RTN=01");

            // 2) replyAllIds=false, specificId=1: 拒绝 0x02/0x12/0x72/0x03/0x13
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("200246610000"), model, false, 1, "specificId=1 rejects 0x02");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("201246610000"), model, false, 1, "specificId=1 rejects 0x12");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("207246610000"), model, false, 1, "specificId=1 rejects 0x72");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("200346610000"), model, false, 1, "specificId=1 rejects 0x03");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("201346610000"), model, false, 1, "specificId=1 rejects 0x13");

            // 3) replyAllIds=false, specificId=3: 放行 0x03，拒绝 0x02/0x04/0x13
            InvokeSlaveQueryWithFlags(pylon, BuildPylonFrame("200346610000"), model, false, 3);
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("200246610000"), model, false, 3, "specificId=3 rejects 0x02");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("200446610000"), model, false, 3, "specificId=3 rejects 0x04");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("201346610000"), model, false, 3, "specificId=3 rejects 0x13");

            // 4) replyAllIds=false, specificId=18 (0x12): 放行 0x12，拒绝 0x02/0x13/0x22/0x72
            InvokeSlaveQueryWithFlags(pylon, BuildPylonFrame("201246610000"), model, false, 18);
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("200246610000"), model, false, 18, "specificId=18 rejects 0x02");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("201346610000"), model, false, 18, "specificId=18 rejects 0x13");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("202246610000"), model, false, 18, "specificId=18 rejects 0x22");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("207246610000"), model, false, 18, "specificId=18 rejects 0x72");

            // 5) replyAllIds=false, specificId=114 (0x72): 放行 0x72，拒绝 0x02/0x12
            InvokeSlaveQueryWithFlags(pylon, BuildPylonFrame("207246610000"), model, false, 114);
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("200246610000"), model, false, 114, "specificId=114 rejects 0x02");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("201246610000"), model, false, 114, "specificId=114 rejects 0x12");

            // 6) replyAllIds=false, specificId=0/255: 拒绝保留地址 0x00/0xFF 及 0x02
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("200046610000"), model, false, 0, "specificId=0 rejects 0x00");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("200246610000"), model, false, 0, "specificId=0 rejects 0x02");
            AssertSlaveRejectedWithFlags(pylon, BuildPylonFrame("20FF46610000"), model, false, 255, "specificId=255 rejects 0xFF");

            byte[] r60 = InvokeSlaveQuery(pylon, BuildPylonFrame("200246600000"), model, 2);
            GetPylonField(r60, out rtn, out lenField, out info);
            AssertEqual("466F7263655F4C000000", info.Substring(0, 20), "60H BatName 10B NUL padded");
            AssertTrue(info.Substring(20, 40).EndsWith("000000000000000000000000000000"), "60H MfgName 20B NUL padded");

            byte[] r51 = InvokeSlaveQuery(pylon, BuildPylonFrame("200246510000"), model, 2);
            GetPylonField(r51, out rtn, out lenField, out info);
            AssertEqual("C040", lenField, "51H LENGTH=C040");
            AssertEqual(64, info.Length, "51H INFO 64 hex chars");
            AssertEqual("466F7263655F4C000000", info.Substring(0, 20), "51H BatName 10B NUL padded");
            AssertEqual("0100", info.Substring(20, 4), "51H SwVer=0100");
            AssertEqual("50796C6F6E000000000000000000000000000000", info.Substring(24, 40), "51H MfgName 20B NUL padded");

            byte[] r61Adr02 = InvokeSlaveQuery(pylon, BuildPylonFrame("200246610000"), model, 2);
            GetPylonField(r61Adr02, out rtn, out lenField, out info);
            int[] modOffsets = new int[] { 26, 34, 46, 54, 66, 74, 86, 94 };
            for (int i = 0; i < modOffsets.Length; i++)
            {
                string tag = info.Substring(modOffsets[i], 4);
                AssertEqual("0002", tag, "61H ADR=0x02 module tag #" + i);
            }

            byte[] r61Adr12 = InvokeSlaveQuery(pylon, BuildPylonFrame("201246610000"), model, 2);
            GetPylonField(r61Adr12, out rtn, out lenField, out info);
            for (int i = 0; i < modOffsets.Length; i++)
            {
                string tag = info.Substring(modOffsets[i], 4);
                AssertEqual("0102", tag, "61H ADR=0x12 module tag #" + i);
            }

            byte[] r93 = InvokeSlaveQuery(pylon, BuildPylonFrame("20024693E00202"), model, 2);
            GetPylonField(r93, out rtn, out lenField, out info);
            AssertEqual(34, info.Length, "93H INFO 34 hex chars");
            AssertEqual("02", info.Substring(0, 2), "93H CmdVal=02");

            byte[] r96 = InvokeSlaveQuery(pylon, BuildPylonFrame("20024696E00202"), model, 2);
            GetPylonField(r96, out rtn, out lenField, out info);
            AssertEqual("400C", lenField, "96H LENGTH=400C");
            AssertEqual(12, info.Length, "96H INFO 12 hex chars");
            AssertEqual("02", info.Substring(0, 2), "96H CmdVal=02");
        }

        private static void Suite1_ShengyangSlave_PdfCompliance()
        {
            LibModbusHandler sy = new LibModbusHandler();
            BmsDataModel model = new BmsDataModel();

            // 1. D-S18 exception codes & ID range
            AssertModbusException(InvokeSlaveQuery(sy, BuildModbusRead(1, 0x04, 0x1000, 0), model, 1),
                0x01, 0x84, 0x03, "SY 0x04 regCount=0 -> 0x03");

            AssertModbusException(InvokeSlaveQuery(sy, BuildModbusArbitrary(new byte[] { 0x01, 0x04, 0x10, 0x00 }), model, 1),
                0x01, 0x84, 0x03, "SY 0x04 6B len -> 0x03");

            AssertModbusException(InvokeSlaveQuery(sy, BuildModbusArbitrary(new byte[] { 0x01, 0x11, 0x00, 0x00 }), model, 1),
                0x01, 0x91, 0x03, "SY 0x11 6B len -> 0x03");

            AssertModbusException(InvokeSlaveQuery(sy, BuildModbusRead(1, 0x04, 0x1000, 24), model, 1),
                0x01, 0x84, 0x02, "SY 0x04 0x1000 len 24 -> 0x02");

            AssertModbusException(InvokeSlaveQuery(sy, BuildModbusRead(1, 0x04, 0x0FFF, 1), model, 1),
                0x01, 0x84, 0x02, "SY 0x04 0x0FFF len 1 -> 0x02");

            AssertModbusException(InvokeSlaveQuery(sy, BuildModbusRead(1, 0x03, 0x1000, 1), model, 1),
                0x01, 0x83, 0x01, "SY unknown FC 0x03 -> 0x01");

            AssertSlaveRejected(sy, BuildModbusRead(16, 0x04, 0x1000, 1), model, 1, "SY rejects ID=16");

            // 2. D-S18 saturation clamp at 0xFFFE (65534)
            model.Voltage = 700.0;
            model.FullCapacity = 700.0;
            model.RemainingCapacity = 700.0;
            model.CycleCount = 70000;
            model.MaxChargeCurrent = 700.0;
            model.CVVoltage = 700.0;
            byte[] rSat = InvokeSlaveQuery(sy, BuildModbusRead(1, 0x04, 0x1000, 22), model, 1);
            AssertEqual(49, rSat.Length, "SY 0x1000 len 22 response len");
            int[] satRegs = new int[] { 0x1000, 0x1002, 0x100A, 0x100B, 0x100C, 0x1014, 0x1015 };
            for (int i = 0; i < satRegs.Length; i++)
            {
                ushort val = ReadBeU16(rSat, 3 + (satRegs[i] - 0x1000) * 2);
                AssertEqual((ushort)0xFFFE, val, string.Format("SY 0x{0:X4} clamped to 0xFFFE", satRegs[i]));
            }

            // 3. D-S18 temperature clamp [-400, 1200]
            int[] tempRegs = new int[] { 0x1003, 0x1004, 0x1010, 0x1011, 0x1012 };
            model.Temperature = -60.0;
            byte[] rTMin = InvokeSlaveQuery(sy, BuildModbusRead(1, 0x04, 0x1003, 16), model, 1);
            for (int i = 0; i < tempRegs.Length; i++)
            {
                ushort val = ReadBeU16(rTMin, 3 + (tempRegs[i] - 0x1003) * 2);
                AssertEqual(unchecked((ushort)(short)-400), val, string.Format("SY 0x{0:X4} -60C clamped to -400", tempRegs[i]));
            }

            model.Temperature = 150.0;
            byte[] rTMax = InvokeSlaveQuery(sy, BuildModbusRead(1, 0x04, 0x1003, 16), model, 1);
            for (int i = 0; i < tempRegs.Length; i++)
            {
                ushort val = ReadBeU16(rTMax, 3 + (tempRegs[i] - 0x1003) * 2);
                AssertEqual((ushort)1200, val, string.Format("SY 0x{0:X4} +150C clamped to 1200", tempRegs[i]));
            }
        }

        private static byte[] InvokeJbd(JbdBinaryHandler jbd, byte rw, byte cmd, byte[] payload, BmsDataModel model, byte expectedStatus, string msg)
        {
            byte[] req = JbdChecksum.BuildRequest(rw, cmd, payload);
            byte[] resp = InvokeSlaveQuery(jbd, req, model, 1);
            int respLen;
            AssertTrue(JbdChecksum.VerifyResponse(resp, 0, resp.Length, out respLen), msg + " (VerifyResponse)");
            AssertEqual(expectedStatus, resp[2], msg + " (status)");
            return resp;
        }

        private static void Suite1_JbdSlave_0xFB_And_V12Compliance()
        {
            JbdBinaryHandler jbd = new JbdBinaryHandler();
            BmsDataModel model = new BmsDataModel();

            // 1. D-S19: 0x5A 0xFB MOS control
            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x00, 0x01 }, model, 0x00, "JBD 0xFB YY=00 XX=01 lock dis");
            AssertFalse(model.StatusDischargeEnable, "YY=00 XX=01 -> StatusDischargeEnable=false");
            AssertTrue(model.StatusChargeEnable, "YY=00 XX=01 -> StatusChargeEnable=true");

            // D-S20: 0x03 Prot Bit12 & FET=0x01 when only discharge MOS soft-locked
            byte[] r03Lock = InvokeJbd(jbd, 0xA5, 0x03, new byte[0], model, 0x00, "JBD 0x03 under dis soft-lock");
            ushort protLock = ReadBeU16(r03Lock, 4 + 16);
            byte fetLock = r03Lock[4 + 20];
            AssertTrue((protLock & 0x1000) != 0, "D-S20: 0x03 Prot Bit12=1 under dis soft-lock");
            AssertEqual((byte)0x01, fetLock, "D-S20: 0x03 FET=0x01 (charge only)");

            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x00, 0x00 }, model, 0x00, "JBD 0xFB YY=00 XX=00 unlock dis");
            AssertTrue(model.StatusDischargeEnable, "YY=00 XX=00 -> StatusDischargeEnable=true");

            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x01, 0x01 }, model, 0x00, "JBD 0xFB YY=01 XX=01 lock chg");
            AssertFalse(model.StatusChargeEnable, "YY=01 XX=01 -> StatusChargeEnable=false");
            AssertTrue(model.StatusDischargeEnable, "YY=01 XX=01 -> StatusDischargeEnable=true");

            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x01, 0x00 }, model, 0x00, "JBD 0xFB YY=01 XX=00 unlock chg");
            AssertTrue(model.StatusChargeEnable, "YY=01 XX=00 -> StatusChargeEnable=true");

            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x03, 0x01 }, model, 0x00, "JBD 0xFB YY=03 XX=01 pre-dis off");
            AssertTrue(model.StatusChargeEnable && model.StatusDischargeEnable, "YY=03 XX=01 preserves chg/dis");
            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x03, 0x00 }, model, 0x00, "JBD 0xFB YY=03 XX=00 pre-dis on");
            AssertTrue(model.StatusChargeEnable && model.StatusDischargeEnable, "YY=03 XX=00 preserves chg/dis");

            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x0A, 0x01 }, model, 0x00, "JBD 0xFB YY=0A XX=01 all off");
            AssertFalse(model.StatusChargeEnable || model.StatusDischargeEnable, "YY=0A XX=01 turns off both");
            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x0A, 0x00 }, model, 0x00, "JBD 0xFB YY=0A XX=00 all on");
            AssertTrue(model.StatusChargeEnable && model.StatusDischargeEnable, "YY=0A XX=00 turns on both");

            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x02, 0x00 }, model, 0x81, "JBD 0xFB invalid YY=02 -> 0x81");
            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x00, 0x02 }, model, 0x81, "JBD 0xFB invalid XX=02 -> 0x81");
            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x00 }, model, 0x81, "JBD 0xFB len=1 -> 0x81");
            InvokeJbd(jbd, 0x5A, 0xFB, new byte[] { 0x00, 0x00, 0x00 }, model, 0x81, "JBD 0xFB len=3 -> 0x81");

            // 2. D-S20: 0xFA write permission & payload validation
            double origFull = model.FullCapacity;
            InvokeJbd(jbd, 0x5A, 0xFA, new byte[] { 0x00, 0x00, 0x01, 0x2E, 0xE0 }, model, 0x81, "JBD 0xFA write rejected before factory mode");
            AssertDoubleEqual(origFull, model.FullCapacity, 0.001, "Model unchanged when 0xFA rejected outside factory");

            InvokeJbd(jbd, 0x5A, 0x00, new byte[] { 0x56, 0x78 }, model, 0x00, "JBD enter factory mode");
            InvokeJbd(jbd, 0x5A, 0xFA, new byte[] { 0x00, 0x00, 0x02, 0x2E, 0xE0 }, model, 0x81, "JBD 0xFA truncated payload -> 0x81");
            AssertDoubleEqual(origFull, model.FullCapacity, 0.001, "Model unchanged on truncated 0xFA");

            InvokeJbd(jbd, 0x5A, 0xFA, new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00 }, model, 0x81, "JBD 0xFA countN=0 -> 0x81");
            AssertDoubleEqual(origFull, model.FullCapacity, 0.001, "Model unchanged on countN=0");

            InvokeJbd(jbd, 0x5A, 0xFA, new byte[] { 0x00, 0x00, 0x01, 0x2E, 0xE0 }, model, 0x00, "JBD 0xFA valid write in factory mode");
            AssertDoubleEqual(120.0, model.FullCapacity, 0.001, "Model FullCapacity updated to 120.0Ah");
            InvokeJbd(jbd, 0x5A, 0x01, new byte[0], model, 0x00, "JBD exit factory mode");

            // 3. D-S20: 0xFA Param 29 / 30 / scale / Param 25
            model = new BmsDataModel();
            byte[] rP29_30 = InvokeJbd(jbd, 0xA5, 0xFA, new byte[] { 0x00, 29, 2 }, model, 0x00, "JBD 0xFA read Param 29..30 normal");
            ushort p29Norm = ReadBeU16(rP29_30, 7);
            ushort p30Norm = ReadBeU16(rP29_30, 9);
            AssertEqual((ushort)0x0003, p30Norm, "JBD Param 30 == 0x0003");
            AssertTrue((p29Norm & 0x1000) == 0, "JBD Param 29 Bit12=0 normally");

            model.Current = 400.0;
            model.FullCapacity = 800.0;
            model.MaxDischargeCurrent = 400.0;
            byte[] r03High = InvokeJbd(jbd, 0xA5, 0x03, new byte[0], model, 0x00, "JBD 0x03 high current/cap");
            AssertTrue((r03High[4 + 20] & 0x80) != 0, "JBD 0x03 FET Bit7=1 in 100mA mode");

            byte[] rP29High = InvokeJbd(jbd, 0xA5, 0xFA, new byte[] { 0x00, 29, 1 }, model, 0x00, "JBD 0xFA Param 29 high");
            AssertTrue((ReadBeU16(rP29High, 7) & 0x1000) != 0, "JBD Param 29 Bit12=1 in 100mA mode");
            byte[] rP0High = InvokeJbd(jbd, 0xA5, 0xFA, new byte[] { 0x00, 0, 1 }, model, 0x00, "JBD 0xFA Param 0 high");
            AssertEqual((ushort)8000, ReadBeU16(rP0High, 7), "JBD Param 0 = 8000 (100mAh)");
            byte[] rP25High = InvokeJbd(jbd, 0xA5, 0xFA, new byte[] { 0x00, 25, 1 }, model, 0x00, "JBD 0xFA Param 25 high");
            AssertEqual(unchecked((ushort)(short)-4000), ReadBeU16(rP25High, 7), "JBD Param 25 = -4000 two's complement");

            model.MaxDischargeCurrent = 5000.0;
            byte[] rP25Clamp = InvokeJbd(jbd, 0xA5, 0xFA, new byte[] { 0x00, 25, 1 }, model, 0x00, "JBD 0xFA Param 25 extreme 5000A");
            AssertEqual((ushort)0x8000, ReadBeU16(rP25Clamp, 7), "JBD Param 25 extreme clamped to 0x8000");

            InvokeJbd(jbd, 0x5A, 0x00, new byte[] { 0x56, 0x78 }, model, 0x00, "JBD re-enter factory mode");
            InvokeJbd(jbd, 0x5A, 0xFA, new byte[] { 0x00, 25, 1, 0x80, 0x00 }, model, 0x00, "JBD write Param 25=0x8000 no OverflowException");
            AssertDoubleEqual(3276.8, model.MaxDischargeCurrent, 0.001, "JBD Param 25=0x8000 sets 3276.8A");

            // 4. D-S20: 0xF6 dynamic resistance length (8S/15S/16S)
            int[] testCells = new int[] { 8, 15, 16 };
            for (int i = 0; i < testCells.Length; i++)
            {
                model.CellCount = testCells[i];
                byte[] rF6 = InvokeJbd(jbd, 0xA5, 0xF6, new byte[0], model, 0x00, "JBD 0xF6 " + testCells[i] + "S");
                AssertEqual((byte)(testCells[i] * 2), rF6[3], "JBD 0xF6 dataLen for " + testCells[i] + "S");
            }
        }

        private static void AssertJbdCallbackEcho(byte[] resp, byte[] expectedCb, string msg)
        {
            int respCoreLen;
            AssertTrue(JbdChecksum.VerifyResponse(resp, 0, resp.Length, out respCoreLen), msg + " (VerifyResponse)");
            int actualCbLen = resp.Length - respCoreLen;
            AssertEqual(expectedCb.Length, actualCbLen, msg + " (cbLen)");
            for (int i = 0; i < expectedCb.Length; i++)
            {
                AssertEqual(expectedCb[i], resp[respCoreLen + i], msg + " (cb[" + i + "])");
            }
        }

        private static void Suite2_JbdCallbackWithEmbeddedDD_AndBackToBack()
        {
            JbdBinaryHandler jbd = new JbdBinaryHandler();
            BmsDataModel model = new BmsDataModel();
            byte[] buf = new byte[1024];
            bool resetIdle;

            byte[] req03 = JbdChecksum.BuildRequest(0xA5, 0x03, new byte[0]);
            byte[] req04 = JbdChecksum.BuildRequest(0xA5, 0x04, new byte[0]);

            // 1. 4B CALLBACK_ID containing 0xDD
            byte[][] embeddedCbs = new byte[][]
            {
                new byte[] { 0xDD, 0x01, 0x02, 0x03 },
                new byte[] { 0x11, 0xDD, 0x22, 0x33 },
                new byte[] { 0xDD, 0xA5, 0x03, 0x00 }
            };
            for (int i = 0; i < embeddedCbs.Length; i++)
            {
                byte[] cb = embeddedCbs[i];
                byte[] full = new byte[req03.Length + cb.Length];
                Array.Copy(req03, 0, full, 0, req03.Length);
                Array.Copy(cb, 0, full, req03.Length, cb.Length);

                int coreLen, cbLen;
                AssertTrue(JbdChecksum.VerifyRequest(full, 0, full.Length, out coreLen, out cbLen), "VerifyRequest embedded DD #" + i);
                AssertEqual(4, cbLen, "VerifyRequest cbLen==4 #" + i);

                Array.Copy(full, 0, buf, 0, full.Length);
                int len = full.Length;
                byte[] ext = SerialCommManager.TryExtractSlaveFrame(buf, ref len, 0, out resetIdle);
                AssertBytesEqual(full, ext, "TryExtractSlaveFrame embedded DD #" + i);
                AssertEqual(0, len, "Buffer empty after embedded DD #" + i);

                byte[] resp = InvokeSlaveQuery(jbd, ext, model, 1);
                AssertJbdCallbackEcho(resp, cb, "Slave echoes embedded DD cb #" + i);
            }

            // 2. 1B CALLBACK_ID = {0xDD} at idleMs=8
            byte[] cb1 = new byte[] { 0xDD };
            byte[] full1 = new byte[req03.Length + 1];
            Array.Copy(req03, 0, full1, 0, req03.Length);
            full1[req03.Length] = 0xDD;
            Array.Copy(full1, 0, buf, 0, full1.Length);
            int len1 = full1.Length;
            AssertTrue(SerialCommManager.TryExtractSlaveFrame(buf, ref len1, 5, out resetIdle) == null, "1B cb {0xDD} waits at idleMs=5");
            byte[] ext1 = SerialCommManager.TryExtractSlaveFrame(buf, ref len1, 8, out resetIdle);
            AssertBytesEqual(full1, ext1, "1B cb {0xDD} extracted at idleMs=8");
            AssertEqual(0, len1, "Buffer empty after 1B cb");
            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, ext1, model, 1), cb1, "Slave echoes 1B {0xDD}");

            // 3. Back-to-back without callback [Frame1][Frame2]
            Array.Copy(req03, 0, buf, 0, req03.Length);
            Array.Copy(req04, 0, buf, req03.Length, req04.Length);
            int lenBt = req03.Length + req04.Length;
            byte[] bt1 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenBt, 0, out resetIdle);
            AssertBytesEqual(req03, bt1, "Back-to-back no-cb extracts Frame1");
            AssertEqual(req04.Length, lenBt, "Frame2 remains after Frame1");
            byte[] bt2 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenBt, 8, out resetIdle);
            AssertBytesEqual(req04, bt2, "Back-to-back no-cb extracts Frame2");
            AssertEqual(0, lenBt, "Buffer empty after Frame2");
            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, bt1, model, 1), new byte[0], "Frame1 no-cb echo");
            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, bt2, model, 1), new byte[0], "Frame2 no-cb echo");

            // 4. Back-to-back with {0xDD, 0x11, 0x22, 0x33} + Frame2
            byte[] cbSticky = new byte[] { 0xDD, 0x11, 0x22, 0x33 };
            byte[] frame1WithCb = new byte[req03.Length + 4];
            Array.Copy(req03, 0, frame1WithCb, 0, req03.Length);
            Array.Copy(cbSticky, 0, frame1WithCb, req03.Length, 4);

            Array.Copy(frame1WithCb, 0, buf, 0, frame1WithCb.Length);
            Array.Copy(req04, 0, buf, frame1WithCb.Length, req04.Length);
            int lenSt = frame1WithCb.Length + req04.Length;

            byte[] st1 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenSt, 0, out resetIdle);
            AssertBytesEqual(frame1WithCb, st1, "Sticky Frame1+{DD,11,22,33} extracted intact");
            AssertEqual(req04.Length, lenSt, "Sticky Frame2 remains in buffer");
            byte[] st2 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenSt, 8, out resetIdle);
            AssertBytesEqual(req04, st2, "Sticky Frame2 extracted intact");
            AssertEqual(0, lenSt, "Buffer empty after sticky Frame2");

            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, st1, model, 1), cbSticky, "Sticky Frame1 echoes {DD,11,22,33}");
            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, st2, model, 1), new byte[0], "Sticky Frame2 echoes empty cb");

            // 5. Scenario A: [Frame1(7B)] + [partial Frame2 5B: DD A5 04 00 FF] at idleMs=0
            Array.Copy(req03, 0, buf, 0, req03.Length);
            Array.Copy(req04, 0, buf, req03.Length, 5);
            int lenA = req03.Length + 5;
            byte[] extA1 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenA, 0, out resetIdle);
            AssertBytesEqual(req03, extA1, "Scenario A extracts Frame1 intact");
            AssertEqual(5, lenA, "Scenario A leaves 5B partial Frame2");
            Array.Copy(req04, 5, buf, lenA, 2);
            lenA += 2;
            byte[] extA2 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenA, 8, out resetIdle);
            AssertBytesEqual(req04, extA2, "Scenario A extracts completed Frame2");
            AssertEqual(0, lenA, "Scenario A buffer empty");

            // 6. Scenario B: [Frame1(7B)] + [1B CB: 0x11] + [partial Frame2 4B: DD A5 04 00] at idleMs=0
            byte[] f1Cb11 = new byte[req03.Length + 1];
            Array.Copy(req03, 0, f1Cb11, 0, req03.Length);
            f1Cb11[req03.Length] = 0x11;
            Array.Copy(f1Cb11, 0, buf, 0, f1Cb11.Length);
            Array.Copy(req04, 0, buf, f1Cb11.Length, 4);
            int lenB = f1Cb11.Length + 4;
            byte[] extB1 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenB, 0, out resetIdle);
            AssertBytesEqual(f1Cb11, extB1, "Scenario B extracts Frame1 + 0x11 (8B)");
            AssertEqual(4, lenB, "Scenario B leaves 4B partial Frame2");
            Array.Copy(req04, 4, buf, lenB, 3);
            lenB += 3;
            byte[] extB2 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenB, 8, out resetIdle);
            AssertBytesEqual(req04, extB2, "Scenario B extracts completed Frame2");
            AssertEqual(0, lenB, "Scenario B buffer empty");

            // 7. Scenario C: [Frame1(7B)] + [partial 0xFA Frame2 6B] at idleMs=0
            byte[] reqFa = JbdChecksum.BuildRequest(0xA5, 0xFA, new byte[] { 0x00, 0x00, 0x01 });
            AssertEqual(10, reqFa.Length, "Scenario C reqFa len == 10");
            Array.Copy(req03, 0, buf, 0, req03.Length);
            Array.Copy(reqFa, 0, buf, req03.Length, 6);
            int lenC = req03.Length + 6;
            byte[] extC1 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenC, 0, out resetIdle);
            AssertBytesEqual(req03, extC1, "Scenario C extracts Frame1 intact");
            AssertEqual(6, lenC, "Scenario C leaves 6B partial 0xFA");
            Array.Copy(reqFa, 6, buf, lenC, 4);
            lenC += 4;
            byte[] extC2 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenC, 8, out resetIdle);
            AssertBytesEqual(reqFa, extC2, "Scenario C extracts completed 0xFA (10B)");
            AssertEqual(0, lenC, "Scenario C buffer empty");

            // 8. Scenario D: [Frame1(7B)] + [4B CB: {0xDD, 0xA5, 0x03, 0x00}] + [complete Frame2(7B)] at idleMs=0
            byte[] cbD = new byte[] { 0xDD, 0xA5, 0x03, 0x00 };
            byte[] f1CbD = new byte[req03.Length + 4];
            Array.Copy(req03, 0, f1CbD, 0, req03.Length);
            Array.Copy(cbD, 0, f1CbD, req03.Length, 4);
            Array.Copy(f1CbD, 0, buf, 0, f1CbD.Length);
            Array.Copy(req04, 0, buf, f1CbD.Length, req04.Length);
            int lenD = f1CbD.Length + req04.Length;
            byte[] extD1 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenD, 0, out resetIdle);
            AssertBytesEqual(f1CbD, extD1, "Scenario D extracts Frame1 + {DD,A5,03,00} (11B)");
            AssertEqual(req04.Length, lenD, "Scenario D leaves complete Frame2 (7B)");
            byte[] extD2 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenD, 8, out resetIdle);
            AssertBytesEqual(req04, extD2, "Scenario D extracts complete Frame2 (7B)");
            AssertEqual(0, lenD, "Scenario D buffer empty");
            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, extD1, model, 1), cbD, "Scenario D echoes {DD,A5,03,00}");
            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, extD2, model, 1), new byte[0], "Scenario D Frame2 echoes empty cb");

            // 9. Scenario E: [Frame1(7B)] + [2B CB: {0xDD, 0xA5}] + [complete Frame2(7B)] at idleMs=0
            byte[] cbE = new byte[] { 0xDD, 0xA5 };
            byte[] f1CbE = new byte[req03.Length + 2];
            Array.Copy(req03, 0, f1CbE, 0, req03.Length);
            Array.Copy(cbE, 0, f1CbE, req03.Length, 2);
            Array.Copy(f1CbE, 0, buf, 0, f1CbE.Length);
            Array.Copy(req04, 0, buf, f1CbE.Length, req04.Length);
            int lenE = f1CbE.Length + req04.Length;
            byte[] extE1 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenE, 0, out resetIdle);
            AssertBytesEqual(f1CbE, extE1, "Scenario E extracts Frame1 + {DD,A5} (9B)");
            AssertEqual(req04.Length, lenE, "Scenario E leaves complete Frame2 (7B)");
            byte[] extE2 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenE, 8, out resetIdle);
            AssertBytesEqual(req04, extE2, "Scenario E extracts complete Frame2 (7B)");
            AssertEqual(0, lenE, "Scenario E buffer empty");
            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, extE1, model, 1), cbE, "Scenario E echoes {DD,A5}");
            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, extE2, model, 1), new byte[0], "Scenario E Frame2 echoes empty cb");

            // 10. Scenario F: [Frame1(7B)] + [4B CB: {0xDD, 0xA5, 0x03, 0x05}] + [complete Frame2(7B)] at idleMs=0
            byte[] cbF = new byte[] { 0xDD, 0xA5, 0x03, 0x05 };
            byte[] f1CbF = new byte[req03.Length + 4];
            Array.Copy(req03, 0, f1CbF, 0, req03.Length);
            Array.Copy(cbF, 0, f1CbF, req03.Length, 4);
            Array.Copy(f1CbF, 0, buf, 0, f1CbF.Length);
            Array.Copy(req04, 0, buf, f1CbF.Length, req04.Length);
            int lenF = f1CbF.Length + req04.Length;
            byte[] extF1 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenF, 0, out resetIdle);
            AssertBytesEqual(f1CbF, extF1, "Scenario F extracts Frame1 + {DD,A5,03,05} (11B)");
            AssertEqual(req04.Length, lenF, "Scenario F leaves complete Frame2 (7B)");
            byte[] extF2 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenF, 8, out resetIdle);
            AssertBytesEqual(req04, extF2, "Scenario F extracts complete Frame2 (7B)");
            AssertEqual(0, lenF, "Scenario F buffer empty");
            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, extF1, model, 1), cbF, "Scenario F echoes {DD,A5,03,05}");
            AssertJbdCallbackEcho(InvokeSlaveQuery(jbd, extF2, model, 1), new byte[0], "Scenario F Frame2 echoes empty cb");

            // 11. Scenario G: [Frame1(7B)] + [4B CB: {0xDD, 0x11, 0x22, 0x33}] + [partial Frame2 3B: DD A5 04] at idleMs=0
            Array.Copy(frame1WithCb, 0, buf, 0, frame1WithCb.Length);
            Array.Copy(req04, 0, buf, frame1WithCb.Length, 3);
            int lenG = frame1WithCb.Length + 3;
            byte[] extG1 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenG, 0, out resetIdle);
            AssertBytesEqual(frame1WithCb, extG1, "Scenario G extracts Frame1 + {DD,11,22,33} (11B)");
            AssertEqual(3, lenG, "Scenario G leaves 3B partial Frame2");
            Array.Copy(req04, 3, buf, lenG, 4);
            lenG += 4;
            byte[] extG2 = SerialCommManager.TryExtractSlaveFrame(buf, ref lenG, 8, out resetIdle);
            AssertBytesEqual(req04, extG2, "Scenario G extracts completed Frame2 (7B)");
            AssertEqual(0, lenG, "Scenario G buffer empty");
        }

        // ─────────────────────────────────────────────────────────────────
        // Suite 4: FakeLoopbackTransport & Master Engine Automation Tests
        // ─────────────────────────────────────────────────────────────────

        private sealed class ScheduledChunk
        {
            public int DelayMs;
            public byte[] Bytes;

            public ScheduledChunk(int delayMs, byte[] bytes)
            {
                DelayMs = delayMs;
                Bytes = bytes;
            }
        }

        private sealed class PendingChunk
        {
            public long DueTicks;
            public byte[] Bytes;
        }

        private sealed class FakeLoopbackTransport : ISerialTransport
        {
            private readonly object _lock = new object();
            private readonly Queue<byte> _readyBytes = new Queue<byte>();
            private readonly Queue<PendingChunk> _pendingChunks = new Queue<PendingChunk>();
            private readonly Queue<List<ScheduledChunk>> _queuedResponses = new Queue<List<ScheduledChunk>>();
            private readonly List<byte[]> _txHistory = new List<byte[]>();

            public bool IsOpen { get; set; }
            public int BaudRate { get; set; }
            public int DataBits { get; set; }
            public Parity Parity { get; set; }
            public StopBits StopBits { get; set; }
            public int ReadTimeout { get; set; }
            public Func<byte[], List<ScheduledChunk>> ResponseHandler { get; set; }

            public FakeLoopbackTransport()
            {
                IsOpen = true;
                BaudRate = 115200;
                DataBits = 8;
                Parity = Parity.None;
                StopBits = StopBits.One;
                ReadTimeout = 10;
            }

            public List<byte[]> TxHistory
            {
                get { lock (_lock) { return new List<byte[]>(_txHistory); } }
            }

            public void EnqueueNoise(byte[] noise)
            {
                if (noise == null || noise.Length == 0) return;
                lock (_lock)
                {
                    for (int i = 0; i < noise.Length; i++) _readyBytes.Enqueue(noise[i]);
                }
            }

            public void EnqueueResponse(params ScheduledChunk[] chunks)
            {
                List<ScheduledChunk> list = new List<ScheduledChunk>();
                if (chunks != null)
                {
                    for (int i = 0; i < chunks.Length; i++)
                    {
                        if (chunks[i] != null) list.Add(chunks[i]);
                    }
                }
                EnqueueResponse(list);
            }

            public void EnqueueResponse(List<ScheduledChunk> chunks)
            {
                lock (_lock)
                {
                    _queuedResponses.Enqueue(chunks ?? new List<ScheduledChunk>());
                }
            }

            public int BytesToRead
            {
                get
                {
                    lock (_lock)
                    {
                        FlushDueChunksLocked(Stopwatch.GetTimestamp());
                        return _readyBytes.Count;
                    }
                }
            }

            public void DiscardInBuffer()
            {
                lock (_lock)
                {
                    _readyBytes.Clear();
                    _pendingChunks.Clear();
                }
            }

            public void Write(byte[] buffer, int offset, int count)
            {
                if (!IsOpen) throw new InvalidOperationException("Port is closed.");
                if (buffer == null) throw new ArgumentNullException("buffer");
                if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");

                byte[] txCopy = new byte[count];
                if (count > 0) Array.Copy(buffer, offset, txCopy, 0, count);

                Func<byte[], List<ScheduledChunk>> handler;
                List<ScheduledChunk> chunks = null;
                lock (_lock)
                {
                    _txHistory.Add(txCopy);
                    handler = ResponseHandler;
                    if (handler == null && _queuedResponses.Count > 0)
                    {
                        chunks = _queuedResponses.Dequeue();
                    }
                }

                if (handler != null)
                {
                    chunks = handler(txCopy);
                }

                if (chunks != null && chunks.Count > 0)
                {
                    long anchorTicks = Stopwatch.GetTimestamp();
                    double ticksPerMs = Stopwatch.Frequency / 1000.0;
                    lock (_lock)
                    {
                        for (int i = 0; i < chunks.Count; i++)
                        {
                            ScheduledChunk c = chunks[i];
                            if (c == null) continue;
                            if (c.DelayMs > 0)
                            {
                                anchorTicks += (long)Math.Round(c.DelayMs * ticksPerMs);
                            }
                            if (c.Bytes != null && c.Bytes.Length > 0)
                            {
                                _pendingChunks.Enqueue(new PendingChunk
                                {
                                    DueTicks = anchorTicks,
                                    Bytes = (byte[])c.Bytes.Clone()
                                });
                            }
                        }
                    }
                }
            }

            public int Read(byte[] buffer, int offset, int count)
            {
                if (!IsOpen) throw new InvalidOperationException("Port is closed.");
                if (buffer == null) throw new ArgumentNullException("buffer");
                if (offset < 0 || count < 0 || offset + count > buffer.Length) throw new ArgumentOutOfRangeException("count");
                if (count == 0) return 0;

                int timeoutMs = ReadTimeout;
                long timeoutTicks = timeoutMs > 0
                    ? (long)Math.Round(timeoutMs * (Stopwatch.Frequency / 1000.0))
                    : 0;
                long callStartTicks = Stopwatch.GetTimestamp();

                while (true)
                {
                    long now = Stopwatch.GetTimestamp();
                    long waitTargetTicks;

                    lock (_lock)
                    {
                        FlushDueChunksLocked(now);
                        if (_readyBytes.Count > 0)
                        {
                            int n = Math.Min(count, _readyBytes.Count);
                            for (int i = 0; i < n; i++) buffer[offset + i] = _readyBytes.Dequeue();
                            return n;
                        }

                        if (timeoutMs == 0)
                        {
                            throw new TimeoutException("Read timed out.");
                        }

                        long deadlineTicks = timeoutMs > 0 ? (callStartTicks + timeoutTicks) : long.MaxValue;
                        if (timeoutMs > 0 && now >= deadlineTicks)
                        {
                            throw new TimeoutException("Read timed out.");
                        }

                        if (_pendingChunks.Count > 0)
                        {
                            long nextDue = _pendingChunks.Peek().DueTicks;
                            waitTargetTicks = Math.Min(nextDue, deadlineTicks);
                        }
                        else if (timeoutMs < 0)
                        {
                            throw new TimeoutException("No pending chunks for infinite read.");
                        }
                        else
                        {
                            waitTargetTicks = deadlineTicks;
                        }
                    }

                    long remTicks = waitTargetTicks - Stopwatch.GetTimestamp();
                    if (remTicks > 0)
                    {
                        double remMs = remTicks * 1000.0 / Stopwatch.Frequency;
                        int sleepMs = (int)Math.Floor(remMs);
                        if (sleepMs >= 1)
                        {
                            SerialCommManager.WaitAccurateDelayMs(sleepMs, null);
                        }
                        while (Stopwatch.GetTimestamp() < waitTargetTicks)
                        {
                            Thread.SpinWait(50);
                        }
                    }
                }
            }

            private void FlushDueChunksLocked(long nowTicks)
            {
                while (_pendingChunks.Count > 0 && _pendingChunks.Peek().DueTicks <= nowTicks)
                {
                    PendingChunk pc = _pendingChunks.Dequeue();
                    if (pc.Bytes != null)
                    {
                        for (int i = 0; i < pc.Bytes.Length; i++) _readyBytes.Enqueue(pc.Bytes[i]);
                    }
                }
            }
        }

        private static void AssertFreshSnapshotEmpty(MasterTelemetrySnapshot snap)
        {
            AssertFalse(snap.HasAnyTelemetry, "Fresh snapshot HasAnyTelemetry == false");
            AssertFalse(snap.Voltage.HasValue, "Voltage.HasValue == false");
            AssertFalse(snap.Current.HasValue, "Current.HasValue == false");
            AssertFalse(snap.Temperature.HasValue, "Temperature.HasValue == false");
            AssertFalse(snap.SOC.HasValue, "SOC.HasValue == false");
            AssertFalse(snap.SOH.HasValue, "SOH.HasValue == false");
            AssertFalse(snap.RemainingCapacity.HasValue, "RemainingCapacity.HasValue == false");
            AssertFalse(snap.FullCapacity.HasValue, "FullCapacity.HasValue == false");
            AssertFalse(snap.MaxChargeCurrent.HasValue, "MaxChargeCurrent.HasValue == false");
            AssertFalse(snap.MaxDischargeCurrent.HasValue, "MaxDischargeCurrent.HasValue == false");
            AssertFalse(snap.CVVoltage.HasValue, "CVVoltage.HasValue == false");
            AssertFalse(snap.CutoffVoltage.HasValue, "CutoffVoltage.HasValue == false");
            AssertFalse(snap.CycleCount.HasValue, "CycleCount.HasValue == false");
            AssertFalse(snap.CellCount.HasValue, "CellCount.HasValue == false");

            AssertFalse(snap.StatusChargeEnable.HasValue, "StatusChargeEnable.HasValue == false");
            AssertFalse(snap.StatusDischargeEnable.HasValue, "StatusDischargeEnable.HasValue == false");
            AssertFalse(snap.StatusForceCharge.HasValue, "StatusForceCharge.HasValue == false");
            AssertFalse(snap.StatusFullCharge.HasValue, "StatusFullCharge.HasValue == false");
            AssertFalse(snap.StatusBalancing.HasValue, "StatusBalancing.HasValue == false");
            AssertFalse(snap.StatusSleep.HasValue, "StatusSleep.HasValue == false");

            AssertFalse(snap.WarnSingleOverVolt.HasValue, "WarnSingleOverVolt.HasValue == false");
            AssertFalse(snap.WarnSingleUnderVolt.HasValue, "WarnSingleUnderVolt.HasValue == false");
            AssertFalse(snap.WarnGlobalOverVolt.HasValue, "WarnGlobalOverVolt.HasValue == false");
            AssertFalse(snap.WarnGlobalUnderVolt.HasValue, "WarnGlobalUnderVolt.HasValue == false");
            AssertFalse(snap.WarnOverCurrent.HasValue, "WarnOverCurrent.HasValue == false");
            AssertFalse(snap.WarnHighTemp.HasValue, "WarnHighTemp.HasValue == false");
            AssertFalse(snap.WarnLowTemp.HasValue, "WarnLowTemp.HasValue == false");
            AssertFalse(snap.WarnVoltDiff.HasValue, "WarnVoltDiff.HasValue == false");
            AssertFalse(snap.WarnLowCapacity.HasValue, "WarnLowCapacity.HasValue == false");

            AssertFalse(snap.ProtOverVolt.HasValue, "ProtOverVolt.HasValue == false");
            AssertFalse(snap.ProtUnderVolt.HasValue, "ProtUnderVolt.HasValue == false");
            AssertFalse(snap.ProtOverCurrent.HasValue, "ProtOverCurrent.HasValue == false");
            AssertFalse(snap.ProtShortCircuit.HasValue, "ProtShortCircuit.HasValue == false");
            AssertFalse(snap.ProtHighTemp.HasValue, "ProtHighTemp.HasValue == false");
            AssertFalse(snap.ProtUnderTemp.HasValue, "ProtUnderTemp.HasValue == false");
            AssertFalse(snap.ProtSystemFault.HasValue, "ProtSystemFault.HasValue == false");
            AssertFalse(snap.ProtSoftStart.HasValue, "ProtSoftStart.HasValue == false");

            AssertTrue(snap.CellVoltagesMv == null, "CellVoltagesMv == null");
            AssertTrue(snap.TemperaturesC == null, "TemperaturesC == null");
            AssertTrue(snap.SerialNumber == null, "SerialNumber == null");
            AssertTrue(snap.FirmwareVersion == null, "FirmwareVersion == null");
            AssertTrue(snap.HardwareVersion == null, "HardwareVersion == null");
            AssertTrue(snap.ManufacturerName == null, "ManufacturerName == null");
            AssertTrue(snap.BatteryModel == null, "BatteryModel == null");
            AssertFalse(snap.LastUpdatedUtc.HasValue, "LastUpdatedUtc.HasValue == false");
            AssertTrue(snap.ProtocolName == null, "ProtocolName == null");
            AssertFalse(snap.TargetId.HasValue, "TargetId.HasValue == false");
            AssertEqual(0L, snap.SuccessfulFrames, "SuccessfulFrames == 0");
            AssertEqual(0L, snap.ExceptionFrames, "ExceptionFrames == 0");
            AssertEqual(0, snap.RawRegisters.Count, "RawRegisters empty");
            AssertEqual(0, snap.RawBitmaps.Count, "RawBitmaps empty");
            AssertEqual(0, snap.ExtraFields.Count, "ExtraFields empty");
        }

        private static void Suite4_MasterSnapshot_ZeroFakeDefaults_And_PartialFrameIsolation()
        {
            // 1. Fresh MasterTelemetrySnapshot must have zero fake defaults
            MasterTelemetrySnapshot fresh = new MasterTelemetrySnapshot();
            AssertFreshSnapshotEmpty(fresh);

            // 2. Partial CVTE 12-register frame (0x0020..0x002B): CutoffVoltage/CycleCount/CellCount/MaxDischargeCurrent stay null
            BmsDataModel slaveModel = new BmsDataModel();
            slaveModel.Voltage = 49.50;
            slaveModel.Current = 11.20;
            slaveModel.SOC = 72.0;
            slaveModel.CutoffVoltage = 41.50;
            slaveModel.CycleCount = 123;
            slaveModel.CellCount = 15;
            slaveModel.MaxDischargeCurrent = 88.0;
            slaveModel.StatusFullCharge = true;

            CvteModbusHandler cvte = new CvteModbusHandler();
            byte[] cvteQuery12 = BuildModbusRead(1, 0x03, 0x0020, 12);
            byte[] cvteResp12 = InvokeSlaveQuery(cvte, cvteQuery12, slaveModel, 1);

            LegacyHandlerMasterCodec cvteCodec = new LegacyHandlerMasterCodec(cvte);
            MasterTelemetrySnapshot cvteSnap = new MasterTelemetrySnapshot();
            MasterDecodeResult cvteDec = cvteCodec.DecodeResponse(
                new MasterPollRequest { TargetId = 1, FrameBytes = cvteQuery12 },
                cvteResp12, cvteResp12.Length, cvteSnap);
            AssertTrue(cvteDec.Success, "CVTE 12-reg decode succeeded");
            AssertTrue(cvteSnap.HasAnyTelemetry, "CVTE snapshot HasAnyTelemetry");
            AssertDoubleEqual(49.50, cvteSnap.Voltage.Value, 0.001, "CVTE Voltage");
            AssertDoubleEqual(11.20, cvteSnap.Current.Value, 0.001, "CVTE Current");
            AssertDoubleEqual(72.0, cvteSnap.SOC.Value, 0.001, "CVTE SOC");
            AssertFalse(cvteSnap.CutoffVoltage.HasValue, "CVTE partial frame keeps CutoffVoltage == null");
            AssertFalse(cvteSnap.CycleCount.HasValue, "CVTE 12-reg keeps CycleCount == null");
            AssertFalse(cvteSnap.CellCount.HasValue, "CVTE partial frame keeps CellCount == null");
            AssertFalse(cvteSnap.MaxDischargeCurrent.HasValue, "CVTE partial frame keeps MaxDischargeCurrent == null");
            AssertFalse(cvteSnap.StatusFullCharge.HasValue, "CVTE partial frame keeps StatusFullCharge == null");

            // 3. Single-frame Voltronic Phase 0 (0x0030 len 6: only Current/Voltage/SOC/FullCapacity)
            slaveModel.Voltage = 26.4;
            slaveModel.Current = 7.5;
            slaveModel.SOC = 65.0;
            slaveModel.FullCapacity = 90.0;
            slaveModel.CVVoltage = 28.8;
            slaveModel.CutoffVoltage = 21.0;

            VoltronicModbusHandler volt = new VoltronicModbusHandler();
            LegacyHandlerMasterCodec voltCodec = new LegacyHandlerMasterCodec(volt);
            MasterPollRequest voltReq0 = voltCodec.BuildPollRequest(1, 0, PollProfile.Standard);
            byte[] voltResp0 = InvokeSlaveQuery(volt, voltReq0.FrameBytes, slaveModel, 1);

            MasterTelemetrySnapshot voltSnap = new MasterTelemetrySnapshot();
            MasterDecodeResult voltDec = voltCodec.DecodeResponse(voltReq0, voltResp0, voltResp0.Length, voltSnap);
            AssertTrue(voltDec.Success, "Voltronic Phase 0 decode succeeded");
            AssertDoubleEqual(26.4, voltSnap.Voltage.Value, 0.001, "Voltronic Voltage");
            AssertDoubleEqual(7.5, voltSnap.Current.Value, 0.001, "Voltronic Current");
            AssertDoubleEqual(65.0, voltSnap.SOC.Value, 0.001, "Voltronic SOC");
            AssertDoubleEqual(90.0, voltSnap.FullCapacity.Value, 0.001, "Voltronic FullCapacity");
            AssertFalse(voltSnap.CVVoltage.HasValue, "Voltronic Phase 0 keeps CVVoltage == null");
            AssertFalse(voltSnap.CutoffVoltage.HasValue, "Voltronic Phase 0 keeps CutoffVoltage == null");
            AssertFalse(voltSnap.Temperature.HasValue, "Voltronic Phase 0 keeps Temperature == null");
            AssertFalse(voltSnap.SOH.HasValue, "Voltronic Phase 0 keeps SOH == null");
            AssertFalse(voltSnap.RemainingCapacity.HasValue, "Voltronic Phase 0 keeps RemainingCapacity == null");
            AssertFalse(voltSnap.MaxChargeCurrent.HasValue, "Voltronic Phase 0 keeps MaxChargeCurrent == null");
            AssertFalse(voltSnap.MaxDischargeCurrent.HasValue, "Voltronic Phase 0 keeps MaxDischargeCurrent == null");
            AssertFalse(voltSnap.CycleCount.HasValue, "Voltronic Phase 0 keeps CycleCount == null");
            AssertFalse(voltSnap.CellCount.HasValue, "Voltronic Phase 0 keeps CellCount == null");
            AssertFalse(voltSnap.StatusChargeEnable.HasValue, "Voltronic Phase 0 keeps StatusChargeEnable == null");
            AssertFalse(voltSnap.ProtOverVolt.HasValue, "Voltronic Phase 0 keeps ProtOverVolt == null");
            AssertFalse(voltSnap.WarnSingleOverVolt.HasValue, "Voltronic Phase 0 keeps WarnSingleOverVolt == null");

            // 4. ProjectToLegacyModel only overwrites collected fields
            BmsDataModel legacyTarget = new BmsDataModel();
            legacyTarget.CVVoltage = 57.75;
            legacyTarget.CutoffVoltage = 43.25;
            legacyTarget.Temperature = 31.5;
            legacyTarget.CycleCount = 77;
            voltSnap.ProjectToLegacyModel(legacyTarget);

            AssertDoubleEqual(26.4, legacyTarget.Voltage, 0.001, "Projected Voltage");
            AssertDoubleEqual(7.5, legacyTarget.Current, 0.001, "Projected Current");
            AssertDoubleEqual(65.0, legacyTarget.SOC, 0.001, "Projected SOC");
            AssertDoubleEqual(90.0, legacyTarget.FullCapacity, 0.001, "Projected FullCapacity");
            AssertDoubleEqual(57.75, legacyTarget.CVVoltage, 0.001, "Unpolled CVVoltage preserved");
            AssertDoubleEqual(43.25, legacyTarget.CutoffVoltage, 0.001, "Unpolled CutoffVoltage preserved");
            AssertDoubleEqual(31.5, legacyTarget.Temperature, 0.001, "Unpolled Temperature preserved");
            AssertEqual(77, legacyTarget.CycleCount, "Unpolled CycleCount preserved");

            // 5. Slave BmsDataModel must remain completely unpolluted
            AssertDoubleEqual(26.4, slaveModel.Voltage, 0.001, "Slave Voltage intact");
            AssertDoubleEqual(28.8, slaveModel.CVVoltage, 0.001, "Slave CVVoltage intact");
            AssertDoubleEqual(21.0, slaveModel.CutoffVoltage, 0.001, "Slave CutoffVoltage intact");
            AssertEqual(123, slaveModel.CycleCount, "Slave CycleCount intact");
            AssertEqual(15, slaveModel.CellCount, "Slave CellCount intact");
        }

        private static void Suite4_Latency4D_Precision50ms_FragmentedFrame_And_P95Window()
        {
            // 1. 4D timing precision with 50ms first-byte delay + 20ms fragmented tail delay
            bool highResActive = SerialCommManager.BeginHighResTimer();
            try
            {
                CvteModbusHandler cvte = new CvteModbusHandler();
                BmsDataModel slaveModel = new BmsDataModel();
                slaveModel.Voltage = 53.45;
                LegacyHandlerMasterCodec codec = new LegacyHandlerMasterCodec(cvte);
                MasterPollRequest req = codec.BuildPollRequest(1, 0, PollProfile.Standard);
                byte[] fullResp = InvokeSlaveQuery(cvte, req.FrameBytes, slaveModel, 1);

                byte[] part1 = new byte[10];
                byte[] part2 = new byte[fullResp.Length - 10];
                Array.Copy(fullResp, 0, part1, 0, part1.Length);
                Array.Copy(fullResp, 10, part2, 0, part2.Length);

                FakeLoopbackTransport transport = new FakeLoopbackTransport();
                transport.BaudRate = 115200;
                transport.DataBits = 8;
                transport.Parity = Parity.None;
                transport.StopBits = StopBits.One;

                // Direct Read() timeout check
                byte[] probeBuf = new byte[8];
                transport.ReadTimeout = 15;
                bool threwTimeout = false;
                try { transport.Read(probeBuf, 0, probeBuf.Length); }
                catch (TimeoutException) { threwTimeout = true; }
                AssertTrue(threwTimeout, "FakeLoopbackTransport.Read throws TimeoutException when empty");

                transport.EnqueueResponse(
                    new ScheduledChunk(50, part1),
                    new ScheduledChunk(20, part2)
                );

                MasterPollingEngine engine = new MasterPollingEngine();
                PollTransaction tx = engine.ExecuteTransaction(transport, codec, req);

                AssertEqual(PollTransactionStatus.Completed, tx.Status, "4D timing tx completed");
                AssertTrue(tx.Timing.HasResponse, "4D timing HasResponse == true");
                AssertTrue(tx.Timing.TFirstRawMs >= 47.0 && tx.Timing.TFirstRawMs <= 55.0,
                    string.Format("TFirstRawMs={0:F2}ms expected in [47, 55]", tx.Timing.TFirstRawMs));
                double expectedTurnaround = 50.0 - tx.Timing.TxWireMs;
                AssertTrue(Math.Abs(tx.Timing.TTurnaroundEstMs - expectedTurnaround) <= 3.0,
                    string.Format("TTurnaroundEstMs={0:F2}ms vs expected {1:F2}ms (diff <= 3ms)", tx.Timing.TTurnaroundEstMs, expectedTurnaround));
                AssertTrue(tx.Timing.TFrameMs >= 17.0 && tx.Timing.TFrameMs <= 25.0,
                    string.Format("TFrameMs={0:F2}ms expected in [17, 25]", tx.Timing.TFrameMs));
                AssertTrue(tx.Timing.RttTotalMs >= 67.0 && tx.Timing.RttTotalMs <= 78.0,
                    string.Format("RttTotalMs={0:F2}ms expected in [67, 78]", tx.Timing.RttTotalMs));
            }
            finally
            {
                SerialCommManager.EndHighResTimer(highResActive);
            }

            // 2. TransactionTiming.ComputeTxWireMs for 8N1 / 8E1 / 8O1 (10B @ 9600bps)
            double w8n1 = TransactionTiming.ComputeTxWireMs(10, 9600, 8, Parity.None, StopBits.One);
            double w8e1 = TransactionTiming.ComputeTxWireMs(10, 9600, 8, Parity.Even, StopBits.One);
            double w8o1 = TransactionTiming.ComputeTxWireMs(10, 9600, 8, Parity.Odd, StopBits.One);
            AssertDoubleEqual(10.4166667, w8n1, 0.001, "10B @ 9600 8N1 TxWireMs");
            AssertDoubleEqual(11.4583333, w8e1, 0.001, "10B @ 9600 8E1 TxWireMs");
            AssertDoubleEqual(11.4583333, w8o1, 0.001, "10B @ 9600 8O1 TxWireMs");
            AssertDoubleEqual(0.0, TransactionTiming.ComputeTxWireMs(0, 9600, 8, Parity.None, StopBits.One), 0.0001, "0B TxWireMs");

            // 3. LatencyStatistics 512-point sliding window & P95 calculation (600 samples)
            LatencyStatistics stats = new LatencyStatistics();
            for (int i = 0; i < 88; i++)
            {
                stats.Record(new TransactionTiming { RttTotalMs = 999.0, TTurnaroundEstMs = 900.0, HasResponse = true });
            }
            for (int i = 1; i <= 512; i++)
            {
                stats.Record(new TransactionTiming { RttTotalMs = i, TTurnaroundEstMs = i * 0.5, HasResponse = true });
            }

            LatencyStatsSnapshot snap = stats.GetSnapshot();
            AssertEqual(600L, snap.SampleCount, "SampleCount == 600");
            AssertEqual(512, snap.WindowCount, "WindowCount == 512");
            AssertDoubleEqual(1.0, snap.MinRttMs, 0.001, "MinRttMs == 1.0");
            AssertDoubleEqual(999.0, snap.MaxRttMs, 0.001, "MaxRttMs == 999.0");
            AssertDoubleEqual(512.0, snap.LastRttMs, 0.001, "LastRttMs == 512.0");
            AssertDoubleEqual(256.5, snap.AvgRttMs, 0.001, "AvgRttMs == 256.5");
            // Ceiling(0.95 * 512) - 1 = 487 - 1 = 486 -> 487.0
            AssertDoubleEqual(487.0, snap.P95RttMs, 0.001, "P95RttMs == 487.0");
            AssertDoubleEqual(243.5, snap.P95TurnaroundEstMs, 0.001, "P95TurnaroundEstMs == 243.5");
        }

        private static void Suite4_CaptureRingBuffer_20000Bound_And_ZeroSilentDropAnomalies()
        {
            // 1. CaptureRingBuffer 20000 bound & SequenceId / SnapshotSince
            CaptureRingBuffer ring = new CaptureRingBuffer();
            AssertEqual(20000, ring.Capacity, "Default capacity == 20000");
            for (int i = 0; i < 20050; i++)
            {
                ring.Append(new CaptureRecord { Kind = CaptureRecordKind.TxRequest, Summary = "R" + i });
            }
            AssertEqual(20000, ring.Count, "Count == 20000");
            AssertEqual(20050L, ring.TotalWritten, "TotalWritten == 20050");
            AssertEqual(50L, ring.DroppedCount, "DroppedCount == 50");

            CaptureRecord[] all = ring.SnapshotAll();
            AssertEqual(20000, all.Length, "SnapshotAll length == 20000");
            AssertEqual(51L, all[0].SequenceId, "Oldest SequenceId == 51");
            AssertEqual(20050L, all[19999].SequenceId, "Newest SequenceId == 20050");

            long latestSeq;
            CaptureRecord[] since = ring.SnapshotSince(20040L, out latestSeq);
            AssertEqual(20050L, latestSeq, "SnapshotSince latestSequenceId == 20050");
            AssertEqual(10, since.Length, "SnapshotSince(20040) returns 10 records");
            AssertEqual(20041L, since[0].SequenceId, "First since SequenceId == 20041");
            AssertEqual(20050L, since[9].SequenceId, "Last since SequenceId == 20050");

            // 2. Inject 7 anomalies through MasterPollingEngine + FakeLoopbackTransport
            MasterPollingEngine engine = new MasterPollingEngine();
            FakeLoopbackTransport transport = new FakeLoopbackTransport();

            CvteModbusHandler cvte = new CvteModbusHandler();
            LegacyHandlerMasterCodec cvteCodec = new LegacyHandlerMasterCodec(cvte);
            BmsDataModel slaveModel = new BmsDataModel();
            slaveModel.Voltage = 52.50;
            MasterPollRequest cvteReq = cvteCodec.BuildPollRequest(1, 0, PollProfile.Standard);
            cvteReq.ResponseTimeoutMs = 70;
            byte[] validCvteResp = InvokeSlaveQuery(cvte, cvteReq.FrameBytes, slaveModel, 1);

            // (7) Pre-TX unsolicited bus noise + (1) Bad checksum frame
            byte[] preNoise = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF };
            transport.EnqueueNoise(preNoise);
            byte[] badCrcResp = (byte[])validCvteResp.Clone();
            badCrcResp[badCrcResp.Length - 1] ^= 0xFF;
            transport.EnqueueResponse(new ScheduledChunk(2, badCrcResp));
            PollTransaction tx1 = engine.ExecuteTransaction(transport, cvteCodec, cvteReq);
            AssertEqual(PollTransactionStatus.ChecksumError, tx1.Status, "(1) Bad checksum status");

            // (2) Truncated short packet (< 5B)
            transport.EnqueueResponse(new ScheduledChunk(2, new byte[] { 0x01, 0x03, 0x18 }));
            PollTransaction tx2 = engine.ExecuteTransaction(transport, cvteCodec, cvteReq);
            AssertEqual(PollTransactionStatus.ShortFrame, tx2.Status, "(2) Short frame status");

            // (3) 0-byte timeout
            PollTransaction tx3 = engine.ExecuteTransaction(transport, cvteCodec, cvteReq);
            AssertEqual(PollTransactionStatus.Timeout, tx3.Status, "(3) 0-byte timeout status");

            // (4) Modbus 0x83 exception frame
            byte[] modbusEx = BuildModbusArbitrary(new byte[] { 0x01, 0x83, 0x02 });
            transport.EnqueueResponse(new ScheduledChunk(2, modbusEx));
            PollTransaction tx4 = engine.ExecuteTransaction(transport, cvteCodec, cvteReq);
            AssertEqual(PollTransactionStatus.ExceptionResponse, tx4.Status, "(4) Modbus 0x83 exception status");

            // (5) Pylon RTN=02 exception frame
            PylontechAsciiHandler pylon = new PylontechAsciiHandler();
            LegacyHandlerMasterCodec pylonCodec = new LegacyHandlerMasterCodec(pylon);
            MasterPollRequest pylonReq = pylonCodec.BuildPollRequest(2, 0, PollProfile.Standard);
            pylonReq.ResponseTimeoutMs = 70;
            byte[] pylonEx = BuildPylonFrame("200246020000");
            transport.EnqueueResponse(new ScheduledChunk(2, pylonEx));
            PollTransaction tx5 = engine.ExecuteTransaction(transport, pylonCodec, pylonReq);
            AssertEqual(PollTransactionStatus.ExceptionResponse, tx5.Status, "(5) Pylon RTN=02 exception status");

            // Anomalies (1)~(5) and (7) must NOT pollute _masterSnapshot
            AssertFalse(engine.GetSnapshotCopy().HasAnyTelemetry, "Anomalies 1-5 & 7 must not pollute _masterSnapshot");

            // (6) Leading garbage + valid frame
            byte[] leadingGarbage = new byte[] { 0xFF, 0x00, 0xAA, 0x55 };
            byte[] combined = new byte[leadingGarbage.Length + validCvteResp.Length];
            Array.Copy(leadingGarbage, 0, combined, 0, leadingGarbage.Length);
            Array.Copy(validCvteResp, 0, combined, leadingGarbage.Length, validCvteResp.Length);
            transport.EnqueueResponse(new ScheduledChunk(2, combined));
            PollTransaction tx6 = engine.ExecuteTransaction(transport, cvteCodec, cvteReq);
            AssertEqual(PollTransactionStatus.Completed, tx6.Status, "(6) Leading noise + valid frame completes");

            // Only the valid frame's telemetry lands in snapshot; leading garbage does not pollute it
            MasterTelemetrySnapshot snapAfter = engine.GetSnapshotCopy();
            AssertDoubleEqual(52.50, snapAfter.Voltage.Value, 0.001, "Valid frame voltage decoded cleanly");
            AssertFalse(snapAfter.CutoffVoltage.HasValue, "Leading noise did not inject fake defaults");

            // Verify all 7 anomalies are captured in CaptureBuffer with IsErrorOrAnomaly == true
            CaptureRecord[] captured = engine.CaptureBuffer.SnapshotAll();
            bool sawBadChk = false, sawShort = false, sawTimeout = false, sawModbusEx = false, sawPylonEx = false, sawLeading = false, sawPreNoise = false;
            for (int i = 0; i < captured.Length; i++)
            {
                CaptureRecord r = captured[i];
                if (r.Kind == CaptureRecordKind.RxBadChecksum) { AssertTrue(r.IsErrorOrAnomaly, "BadChk IsErrorOrAnomaly"); sawBadChk = true; }
                else if (r.Kind == CaptureRecordKind.RxShortOrTruncated) { AssertTrue(r.IsErrorOrAnomaly, "Short IsErrorOrAnomaly"); sawShort = true; }
                else if (r.Kind == CaptureRecordKind.RxTimeout) { AssertTrue(r.IsErrorOrAnomaly, "Timeout IsErrorOrAnomaly"); sawTimeout = true; }
                else if (r.Kind == CaptureRecordKind.RxException && r.TransactionId == tx4.TransactionId) { AssertTrue(r.IsErrorOrAnomaly, "ModbusEx IsErrorOrAnomaly"); sawModbusEx = true; }
                else if (r.Kind == CaptureRecordKind.RxException && r.TransactionId == tx5.TransactionId) { AssertTrue(r.IsErrorOrAnomaly, "PylonEx IsErrorOrAnomaly"); sawPylonEx = true; }
                else if (r.Kind == CaptureRecordKind.BusNoise && r.TransactionId == tx6.TransactionId)
                {
                    AssertTrue(r.IsErrorOrAnomaly, "LeadingNoise IsErrorOrAnomaly");
                    AssertBytesEqual(leadingGarbage, r.RawBytes, "LeadingNoise exact bytes");
                    sawLeading = true;
                }
                else if (r.Kind == CaptureRecordKind.BusNoise && r.TransactionId == 0)
                {
                    AssertTrue(r.IsErrorOrAnomaly, "PreNoise IsErrorOrAnomaly");
                    AssertBytesEqual(preNoise, r.RawBytes, "PreNoise exact bytes");
                    sawPreNoise = true;
                }
            }
            AssertTrue(sawBadChk && sawShort && sawTimeout && sawModbusEx && sawPylonEx && sawLeading && sawPreNoise,
                "All 7 anomaly types recorded in CaptureBuffer");
        }

        private static void Suite4_MasterScanner_EchoRejection_JbdSingle_WrongId_AndCancel()
        {
            MasterPollingEngine engine = new MasterPollingEngine();
            CvteModbusHandler cvte = new CvteModbusHandler();
            LegacyHandlerMasterCodec cvteCodec = new LegacyHandlerMasterCodec(cvte);
            BmsDataModel slaveModel = new BmsDataModel();

            // 1. Exact echo of TX -> RunScan returns 0 packs
            FakeLoopbackTransport echoTransport = new FakeLoopbackTransport();
            echoTransport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, (byte[])tx.Clone()) };
            };
            List<byte> echoFound = engine.RunScan(echoTransport, cvteCodec, null, null, null, 15);
            AssertEqual(0, echoFound.Count, "Echo rejection returns 0 packs");

            // 2. JBD has single candidate (ID=1) -> normal response returns 1 pack (not 16)
            JbdBinaryHandler jbd = new JbdBinaryHandler();
            LegacyHandlerMasterCodec jbdCodec = new LegacyHandlerMasterCodec(jbd);
            byte[] jbdCandidates = jbdCodec.GetScanAddressCandidates();
            AssertEqual(1, jbdCandidates.Length, "JBD candidate count == 1");
            AssertEqual((byte)1, jbdCandidates[0], "JBD candidate[0] == 1");

            FakeLoopbackTransport jbdTransport = new FakeLoopbackTransport();
            jbdTransport.ResponseHandler = delegate(byte[] tx)
            {
                byte[] resp;
                string info;
                if (jbd.TryProcessQuery(tx, tx.Length, slaveModel, true, 1, out resp, out info) && resp != null)
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(1, resp) };
                }
                return null;
            };
            List<byte> jbdFound = engine.RunScan(jbdTransport, jbdCodec, null, null, null, 40);
            AssertEqual(1, jbdFound.Count, "JBD scan returns 1 pack");
            AssertEqual((byte)1, jbdFound[0], "JBD scan found ID=1");

            // 3. Modbus wrong slave ID response rejected -> 0 packs
            FakeLoopbackTransport wrongIdTransport = new FakeLoopbackTransport();
            wrongIdTransport.ResponseHandler = delegate(byte[] tx)
            {
                byte[] spoofQuery = (byte[])tx.Clone();
                spoofQuery[0] = 0x55;
                ushort crc = ModbusCrc.Calculate(spoofQuery, 6);
                spoofQuery[6] = (byte)(crc >> 8);
                spoofQuery[7] = (byte)(crc & 0xFF);
                byte[] resp;
                string info;
                if (cvte.TryProcessQuery(spoofQuery, spoofQuery.Length, slaveModel, true, 0x55, out resp, out info) && resp != null)
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(1, resp) };
                }
                return null;
            };
            List<byte> wrongIdFound = engine.RunScan(wrongIdTransport, cvteCodec, null, null, null, 15);
            AssertEqual(0, wrongIdFound.Count, "Modbus wrong slave ID rejected (0 packs)");

            // 4. Valid IDs (3 and 7) detected accurately
            FakeLoopbackTransport validTransport = new FakeLoopbackTransport();
            validTransport.ResponseHandler = delegate(byte[] tx)
            {
                byte id = tx[0];
                if (id != 3 && id != 7) return null;
                byte[] resp;
                string info;
                if (cvte.TryProcessQuery(tx, tx.Length, slaveModel, false, id, out resp, out info) && resp != null)
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(1, resp) };
                }
                return null;
            };
            List<byte> validFound = engine.RunScan(validTransport, cvteCodec, null, null, null, 15);
            AssertEqual(2, validFound.Count, "Valid IDs count == 2");
            AssertEqual((byte)3, validFound[0], "Found ID 3");
            AssertEqual((byte)7, validFound[1], "Found ID 7");

            // 5. Mid-scan cancellation stops immediately when shouldContinue returns false
            FakeLoopbackTransport cancelTransport = new FakeLoopbackTransport();
            int probeCalls = 0;
            cancelTransport.ResponseHandler = delegate(byte[] tx)
            {
                probeCalls++;
                return null;
            };
            List<byte> cancelFound = engine.RunScan(cancelTransport, cvteCodec, delegate() { return probeCalls < 2; }, null, null, 15);
            AssertEqual(0, cancelFound.Count, "Cancelled scan found 0 packs");
            AssertTrue(probeCalls <= 2, "Cancelled scan stopped immediately (probeCalls=" + probeCalls + ")");
        }

        private static void AssertProtocolLoopbackEndToEnd(IBmsProtocolHandler handler, byte targetId, BmsDataModel slaveModel, double expectedVoltage, double voltTol)
        {
            MasterPollingEngine engine = new MasterPollingEngine();
            LegacyHandlerMasterCodec codec = new LegacyHandlerMasterCodec(handler);
            FakeLoopbackTransport transport = new FakeLoopbackTransport();
            transport.ResponseHandler = delegate(byte[] tx)
            {
                byte[] resp;
                string info;
                if (handler.TryProcessQuery(tx, tx.Length, slaveModel, false, targetId, out resp, out info) && resp != null)
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(2, resp) };
                }
                return null;
            };

            int phases = codec.GetPhaseCount(PollProfile.Full);
            for (int p = 0; p < phases; p++)
            {
                MasterPollRequest req = codec.BuildPollRequest(targetId, p, PollProfile.Full);
                PollTransaction tx = engine.ExecuteTransaction(transport, codec, req);
                AssertEqual(PollTransactionStatus.Completed, tx.Status, handler.ProtocolName + " phase " + p + " Completed");
                AssertTrue(tx.Timing.HasResponse, handler.ProtocolName + " phase " + p + " HasResponse");
            }

            MasterTelemetrySnapshot snap = engine.GetSnapshotCopy();
            AssertTrue(snap.HasAnyTelemetry, handler.ProtocolName + " HasAnyTelemetry");
            AssertTrue(snap.Voltage.HasValue, handler.ProtocolName + " Voltage.HasValue");
            AssertDoubleEqual(expectedVoltage, snap.Voltage.Value, voltTol, handler.ProtocolName + " Voltage matches slave");
        }

        private static void Suite4_MasterPollingEngine_EndToEnd_SixProtocols_Loopback()
        {
            // 1. CVTE
            BmsDataModel cvteSlave = new BmsDataModel { Voltage = 52.34, Current = 12.50, SOC = 83.0 };
            AssertProtocolLoopbackEndToEnd(new CvteModbusHandler(), 1, cvteSlave, 52.34, 0.01);

            // 2. Growatt
            BmsDataModel growattSlave = new BmsDataModel { Voltage = 51.23, Current = -8.40, SOC = 67.0 };
            AssertProtocolLoopbackEndToEnd(new GrowattModbusHandler(), 2, growattSlave, 51.23, 0.01);

            // 3. Voltronic (0.1V resolution, 3 phases)
            BmsDataModel voltronicSlave = new BmsDataModel { Voltage = 54.6, Current = 15.2, SOC = 91.0, CVVoltage = 56.4, CutoffVoltage = 43.0 };
            AssertProtocolLoopbackEndToEnd(new VoltronicModbusHandler(), 1, voltronicSlave, 54.6, 0.05);

            // 4. Pylontech (ADR=0x02, 6 phases)
            BmsDataModel pylonSlave = new BmsDataModel { Voltage = 53.12, Current = 10.50, SOC = 88.0, RemainingCapacity = 88.0, FullCapacity = 100.0 };
            AssertProtocolLoopbackEndToEnd(new PylontechAsciiHandler(), 2, pylonSlave, 53.12, 0.01);

            // 5. Shengyang
            BmsDataModel sySlave = new BmsDataModel { Voltage = 52.80, Current = 14.30, SOC = 76.0 };
            AssertProtocolLoopbackEndToEnd(new LibModbusHandler(), 1, sySlave, 52.80, 0.01);

            // 6. JBD (2 phases)
            BmsDataModel jbdSlave = new BmsDataModel { Voltage = 51.85, Current = -5.60, SOC = 64.0, CellCount = 16 };
            AssertProtocolLoopbackEndToEnd(new JbdBinaryHandler(), 1, jbdSlave, 51.85, 0.01);
        }

        private static byte[] BuildStandardModbusReadResponse(byte id, byte fc, ushort[] regs)
        {
            int regCount = regs != null ? regs.Length : 0;
            byte[] body = new byte[3 + regCount * 2];
            body[0] = id;
            body[1] = fc;
            body[2] = (byte)(regCount * 2);
            for (int i = 0; i < regCount; i++)
            {
                body[3 + i * 2] = (byte)(regs[i] >> 8);
                body[3 + i * 2 + 1] = (byte)(regs[i] & 0xFF);
            }
            return BuildModbusArbitrary(body);
        }

        private static byte[] BuildVoltronicReadResponse(byte id, ushort[] regs)
        {
            int regCount = regs != null ? regs.Length : 0;
            byte[] body = new byte[4 + regCount * 2];
            body[0] = id;
            body[1] = 0x03;
            body[2] = (byte)(regCount >> 8);
            body[3] = (byte)(regCount & 0xFF);
            for (int i = 0; i < regCount; i++)
            {
                body[4 + i * 2] = (byte)(regs[i] >> 8);
                body[4 + i * 2 + 1] = (byte)(regs[i] & 0xFF);
            }
            return BuildModbusArbitrary(body);
        }

        private static List<PollTransaction> RunPollPhasesThroughSlave(MasterPollingEngine engine, IMasterProtocolCodec codec, IBmsProtocolHandler slave, BmsDataModel model, byte targetId, PollProfile profile)
        {
            FakeLoopbackTransport transport = new FakeLoopbackTransport();
            transport.ResponseHandler = delegate(byte[] tx)
            {
                byte[] resp;
                string info;
                if (slave.TryProcessQuery(tx, tx.Length, model, false, targetId, out resp, out info) && resp != null)
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(1, resp) };
                }
                return null;
            };

            List<PollTransaction> txs = new List<PollTransaction>();
            int phases = codec.GetPhaseCount(profile);
            for (int p = 0; p < phases; p++)
            {
                MasterPollRequest req = codec.BuildPollRequest(targetId, p, profile);
                PollTransaction tx = engine.ExecuteTransaction(transport, codec, req);
                AssertEqual(PollTransactionStatus.Completed, tx.Status, codec.ProtocolName + " phase " + p + " Completed");
                txs.Add(tx);
            }
            return txs;
        }

        private static void Suite4_CvteMasterCodec_FullProfile_CellsTempsIdentity_AndExceptions()
        {
            BmsDataModel model = new BmsDataModel();
            model.Voltage = 53.00;
            model.Current = 12.50;
            model.Temperature = 28.0;
            model.SOC = 100.0;
            model.SOH = 100.0;
            model.RemainingCapacity = 100.0;
            model.FullCapacity = 100.0;
            model.MaxChargeCurrent = 100.0;
            model.CVVoltage = 56.00;
            model.CycleCount = 50;
            model.CellCount = 16;
            model.CellImbalanceMv = 120;

            CvteModbusHandler slave = new CvteModbusHandler();
            CvteMasterCodec codec = new CvteMasterCodec();
            AssertEqual(5, codec.GetPhaseCount(PollProfile.Full), "CVTE Full profile has 5 phases");
            AssertEqual(1, codec.GetPhaseCount(PollProfile.Standard), "CVTE Standard profile has 1 phase");

            MasterPollingEngine engine = new MasterPollingEngine();
            RunPollPhasesThroughSlave(engine, codec, slave, model, 1, PollProfile.Full);

            MasterTelemetrySnapshot snap = engine.GetSnapshotCopy();
            AssertDoubleEqual(53.00, snap.Voltage.Value, 0.01, "CVTE Voltage");
            AssertDoubleEqual(12.50, snap.Current.Value, 0.01, "CVTE Current");
            AssertDoubleEqual(56.00, snap.CVVoltage.Value, 0.01, "CVTE CVVoltage");
            AssertEqual(16, snap.CellCount.Value, "CVTE CellCount == 16");
            AssertTrue(snap.CellVoltagesMv != null && snap.CellVoltagesMv.Length == 16, "CVTE 16S CellVoltagesMv");
            ushort minCell = ushort.MaxValue;
            ushort maxCell = 0;
            for (int i = 0; i < snap.CellVoltagesMv.Length; i++)
            {
                if (snap.CellVoltagesMv[i] < minCell) minCell = snap.CellVoltagesMv[i];
                if (snap.CellVoltagesMv[i] > maxCell) maxCell = snap.CellVoltagesMv[i];
            }
            AssertEqual(120, maxCell - minCell, "CVTE cell delta == 120mV");
            AssertEqual(maxCell.ToString(CultureInfo.InvariantCulture), snap.ExtraFields["MaxCellV_mV"], "CVTE MaxCellV_mV");
            AssertEqual(minCell.ToString(CultureInfo.InvariantCulture), snap.ExtraFields["MinCellV_mV"], "CVTE MinCellV_mV");
            AssertEqual("120", snap.ExtraFields["CellDiff_mV"], "CVTE CellDiff_mV");

            AssertEqual("28", snap.ExtraFields["EnvTemp_C"], "CVTE EnvTemp_C");
            AssertEqual("28", snap.ExtraFields["MosTemp1_C"], "CVTE MosTemp1_C");
            AssertEqual("28", snap.ExtraFields["MosTemp2_C"], "CVTE MosTemp2_C");
            AssertEqual("28", snap.ExtraFields["MosTemp3_C"], "CVTE MosTemp3_C");
            AssertEqual("4", snap.ExtraFields["NtcCount"], "CVTE NtcCount");
            AssertTrue(snap.TemperaturesC != null && snap.TemperaturesC.Length == 4, "CVTE 4 NTC channels");
            AssertDoubleEqual(28.0, snap.TemperaturesC[0], 0.01, "CVTE NTC1");
            AssertDoubleEqual(27.0, snap.TemperaturesC[1], 0.01, "CVTE NTC2 (min temp)");
            AssertDoubleEqual(28.0, snap.TemperaturesC[2], 0.01, "CVTE NTC3");
            AssertDoubleEqual(28.0, snap.TemperaturesC[3], 0.01, "CVTE NTC4");

            AssertEqual("CVTEBMS000000001", snap.SerialNumber, "CVTE SerialNumber");
            AssertEqual("V1.3", snap.FirmwareVersion, "CVTE FirmwareVersion");
            AssertEqual("CVTE_COM", snap.ExtraFields["ProtocolSignature"], "CVTE ProtocolSignature");
            AssertTrue(snap.RawBitmaps.ContainsKey("0x0020"), "CVTE RawBitmaps[0x0020] present");
            AssertTrue(snap.RawBitmaps.ContainsKey("0x0027"), "CVTE RawBitmaps[0x0027] present");
            AssertTrue(snap.RawBitmaps.ContainsKey("0x0028"), "CVTE RawBitmaps[0x0028] present");

            // Guard H5: 0x0028 Bit6=1 is reserved and must keep WarnLowCapacity == null
            byte[] h5Frame = BuildStandardModbusReadResponse(1, 0x03, new ushort[] { 0x0040 });
            MasterPollRequest h5Req = new MasterPollRequest
            {
                TargetId = 1,
                FunctionCode = 0x03,
                StartAddress = 0x0028,
                RegisterCount = 1,
                FrameBytes = BuildModbusRead(1, 0x03, 0x0028, 1)
            };
            MasterTelemetrySnapshot h5Snap = new MasterTelemetrySnapshot();
            MasterDecodeResult h5Dec = codec.DecodeResponse(h5Req, h5Frame, h5Frame.Length, h5Snap);
            AssertTrue(h5Dec.Success, "CVTE H5 0x0028 frame decode succeeded");
            AssertEqual("0x0040", h5Snap.RawBitmaps["0x0028"], "CVTE H5 RawBitmaps[0x0028] == 0x0040");
            AssertFalse(h5Snap.WarnLowCapacity.HasValue, "CVTE H5 Guard: WarnLowCapacity stays null for Bit6=1");
            AssertFalse(h5Snap.WarnSingleOverVolt.Value, "CVTE H5: Bit0 remains false");

            // 0x10 Write ACK returns Completed
            FakeLoopbackTransport slaveTransport = new FakeLoopbackTransport();
            slaveTransport.ResponseHandler = delegate(byte[] tx)
            {
                byte[] resp;
                string info;
                if (slave.TryProcessQuery(tx, tx.Length, model, false, 1, out resp, out info) && resp != null)
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(1, resp) };
                }
                return null;
            };
            MasterPollRequest writeReq = new MasterPollRequest
            {
                TargetId = 1,
                FunctionCode = 0x10,
                StartAddress = 0x00C8,
                RegisterCount = 1,
                FrameBytes = BuildModbusWriteMultiple(1, 0x00C8, new ushort[] { 0x0001 }),
                RequestTag = "FC=0x10 0x00C8+1"
            };
            PollTransaction writeTx = engine.ExecuteTransaction(slaveTransport, codec, writeReq);
            AssertEqual(PollTransactionStatus.Completed, writeTx.Status, "CVTE 0x10 write ACK Completed");

            // Modbus 0x83 exception frame returns ExceptionResponse and does not pollute snapshot
            FakeLoopbackTransport exTransport = new FakeLoopbackTransport();
            exTransport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, BuildModbusArbitrary(new byte[] { 0x01, 0x83, 0x02 })) };
            };
            PollTransaction exTx = engine.ExecuteTransaction(exTransport, codec, codec.BuildPollRequest(1, 0, PollProfile.Full));
            AssertEqual(PollTransactionStatus.ExceptionResponse, exTx.Status, "CVTE 0x83 returns ExceptionResponse");

            MasterTelemetrySnapshot afterEx = engine.GetSnapshotCopy();
            AssertEqual(1L, afterEx.ExceptionFrames, "CVTE ExceptionFrames == 1");
            AssertDoubleEqual(53.00, afterEx.Voltage.Value, 0.01, "CVTE Voltage preserved after 0x83");
            AssertEqual("CVTEBMS000000001", afterEx.SerialNumber, "CVTE SerialNumber preserved after 0x83");
            AssertEqual("V1.3", afterEx.FirmwareVersion, "CVTE FirmwareVersion preserved after 0x83");
            AssertEqual("CVTE_COM", afterEx.ExtraFields["ProtocolSignature"], "CVTE ProtocolSignature preserved after 0x83");
            AssertEqual(16, afterEx.CellVoltagesMv.Length, "CVTE CellVoltagesMv preserved after 0x83");
        }

        private static void Suite4_GrowattMasterCodec_Handshake10_FullProfile_AndChemistryBits()
        {
            BmsDataModel model = new BmsDataModel();
            model.Voltage = 53.00;
            model.Current = -10.00;
            model.Temperature = 27.0;
            model.SOC = 85.0;
            model.SOH = 99.0;
            model.CVVoltage = 56.20;
            model.CellCount = 16;
            model.CellImbalanceMv = 80;

            GrowattModbusHandler slave = new GrowattModbusHandler();
            GrowattMasterCodec codec = new GrowattMasterCodec();
            AssertEqual(4, codec.GetPhaseCount(PollProfile.Full), "Growatt Full profile has 4 phases");
            AssertEqual(1, codec.GetPhaseCount(PollProfile.Standard), "Growatt Standard profile has 1 phase");

            MasterPollingEngine engine = new MasterPollingEngine();
            List<PollTransaction> txs = RunPollPhasesThroughSlave(engine, codec, slave, model, 1, PollProfile.Full);

            // Verify Phase 0 handshake 0x10 0x0013 [0x0000] and 8B ACK
            MasterPollRequest req0 = codec.BuildPollRequest(1, 0, PollProfile.Full);
            AssertEqual((byte)0x10, req0.FunctionCode, "Growatt Phase 0 FC == 0x10");
            AssertEqual((ushort)0x0013, req0.StartAddress, "Growatt Phase 0 Start == 0x0013");
            AssertBytesEqual(BuildModbusWriteMultiple(1, 0x0013, new ushort[] { 0x0000 }), req0.FrameBytes, "Growatt Phase 0 handshake frame");
            AssertEqual(8, txs[0].RxBytes.Length, "Growatt Phase 0 8B ACK");
            AssertEqual((byte)0x10, txs[0].RxBytes[1], "Growatt Phase 0 ACK FC=0x10");

            MasterTelemetrySnapshot snap = engine.GetSnapshotCopy();
            AssertTrue(snap.CellVoltagesMv != null && snap.CellVoltagesMv.Length == 16, "Growatt 16S CellVoltagesMv (1mV)");
            AssertEqual((ushort)3352, snap.CellVoltagesMv[0], "Growatt Cell 1 == 3352mV");
            AssertEqual((ushort)3272, snap.CellVoltagesMv[1], "Growatt Cell 2 == 3272mV");
            AssertEqual("GROWATT1", snap.SerialNumber, "Growatt SerialNumber");
            AssertEqual("BMS:0x0100/PACK:0x0101", snap.ManufacturerName, "Growatt ManufacturerName");
            AssertEqual("5000", snap.ExtraFields["UsingCapacity_Wh"], "Growatt UsingCapacity_Wh == 5000");
            AssertEqual("80", snap.ExtraFields["DeltaCellV_mV"], "Growatt DeltaCellV_mV");
            AssertEqual("V2.1", snap.FirmwareVersion, "Growatt FirmwareVersion");

            // Custom 0x0013+23 frame: 0x0022 Bit14..15 = 01 (NCM = 0x4000), 0x0014 Bit10 = 1 (WarnVoltDiff = 0x0400)
            ushort[] customRegs = new ushort[23];
            customRegs[0x0014 - 0x0013] = 0x0400;
            customRegs[0x0016 - 0x0013] = 5300;
            customRegs[0x0022 - 0x0013] = 0x4000;
            FakeLoopbackTransport customTransport = new FakeLoopbackTransport();
            customTransport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, BuildStandardModbusReadResponse(1, 0x03, customRegs)) };
            };
            PollTransaction chemTx = engine.ExecuteTransaction(customTransport, codec, codec.BuildPollRequest(1, 1, PollProfile.Full));
            AssertEqual(PollTransactionStatus.Completed, chemTx.Status, "Growatt custom chemistry frame Completed");
            MasterTelemetrySnapshot chemSnap = engine.GetSnapshotCopy();
            AssertEqual("NCM", chemSnap.ExtraFields["BatteryChemistry"], "Growatt BatteryChemistry == NCM");
            AssertEqual(true, chemSnap.WarnVoltDiff.Value, "Growatt 0x0014 Bit10 WarnVoltDiff == true");

            // 0x83 and 0x90 exception frames must not pollute snapshot
            FakeLoopbackTransport ex83Transport = new FakeLoopbackTransport();
            ex83Transport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, BuildModbusArbitrary(new byte[] { 0x01, 0x83, 0x02 })) };
            };
            PollTransaction ex83Tx = engine.ExecuteTransaction(ex83Transport, codec, codec.BuildPollRequest(1, 1, PollProfile.Full));
            AssertEqual(PollTransactionStatus.ExceptionResponse, ex83Tx.Status, "Growatt 0x83 returns ExceptionResponse");

            FakeLoopbackTransport ex90Transport = new FakeLoopbackTransport();
            ex90Transport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, BuildModbusArbitrary(new byte[] { 0x01, 0x90, 0x03 })) };
            };
            PollTransaction ex90Tx = engine.ExecuteTransaction(ex90Transport, codec, codec.BuildPollRequest(1, 0, PollProfile.Full));
            AssertEqual(PollTransactionStatus.ExceptionResponse, ex90Tx.Status, "Growatt 0x90 returns ExceptionResponse");

            MasterTelemetrySnapshot afterEx = engine.GetSnapshotCopy();
            AssertEqual(2L, afterEx.ExceptionFrames, "Growatt ExceptionFrames == 2");
            AssertDoubleEqual(53.00, afterEx.Voltage.Value, 0.01, "Growatt Voltage preserved after exceptions");
            AssertEqual("GROWATT1", afterEx.SerialNumber, "Growatt SerialNumber preserved after exceptions");
            AssertEqual("NCM", afterEx.ExtraFields["BatteryChemistry"], "Growatt BatteryChemistry preserved after exceptions");
            AssertEqual(true, afterEx.WarnVoltDiff.Value, "Growatt WarnVoltDiff preserved after exceptions");
            AssertEqual("5000", afterEx.ExtraFields["UsingCapacity_Wh"], "Growatt UsingCapacity_Wh preserved after exceptions");
        }

        private static void Suite4_VoltronicMasterCodec_ContextDispatch_Short0070_C000_F0_AndFull()
        {
            BmsDataModel model = new BmsDataModel();
            model.Voltage = 52.8;
            model.Current = -20.0;
            model.Temperature = 28.0;
            model.SOC = 80.0;
            model.RemainingCapacity = 50.0;
            model.FullCapacity = 100.0;
            model.CVVoltage = 56.4;
            model.CutoffVoltage = 42.0;
            model.MaxChargeCurrent = 80.0;
            model.MaxDischargeCurrent = 90.0;
            model.CellCount = 16;

            VoltronicModbusHandler slave = new VoltronicModbusHandler();
            VoltronicMasterCodec codec = new VoltronicMasterCodec();
            AssertEqual(6, codec.GetPhaseCount(PollProfile.Full), "Voltronic Full profile has 6 phases");
            AssertEqual(4, codec.GetPhaseCount(PollProfile.Standard), "Voltronic Standard profile has 4 phases");

            MasterPollingEngine engine = new MasterPollingEngine();
            RunPollPhasesThroughSlave(engine, codec, slave, model, 1, PollProfile.Full);

            MasterTelemetrySnapshot snap = engine.GetSnapshotCopy();
            AssertDoubleEqual(52.8, snap.Voltage.Value, 0.05, "Voltronic Voltage");
            AssertDoubleEqual(-20.0, snap.Current.Value, 0.05, "Voltronic Current");
            AssertTrue(snap.TemperaturesC != null && snap.TemperaturesC.Length == 10, "Voltronic 10 temperature channels");
            for (int i = 0; i < snap.TemperaturesC.Length; i++)
            {
                AssertDoubleEqual(28.0, snap.TemperaturesC[i], 0.1, "Voltronic temp[" + i + "] ~28.0C");
            }
            AssertDoubleEqual(28.0, snap.Temperature.Value, 0.1, "Voltronic avg Temperature ~28.0C");
            AssertEqual("9000", snap.ExtraFields["RunTimeToEmptySec"], "Voltronic 0x0075..76 RunTimeToEmptySec == 9000");
            AssertEqual(16, snap.CellCount.Value, "Voltronic CellCount == 16");
            AssertTrue(snap.CellVoltagesMv != null && snap.CellVoltagesMv.Length == 16, "Voltronic 0x0010..24 16S CellVoltagesMv");
            AssertEqual("V1.0.0.1", snap.FirmwareVersion, "Voltronic 0x0001..06 FirmwareVersion");
            AssertEqual("H1.0.0.1", snap.HardwareVersion, "Voltronic 0x0001..06 HardwareVersion");

            // Context dispatch zero-collision: 0x0026..2F (len 10) vs 0x0060..69 (len 10)
            MasterTelemetrySnapshot ctxSnap = new MasterTelemetrySnapshot();
            ushort[] tenTempLikeRegs = new ushort[] { 3012, 3012, 0x0002, 0x0001, 0x0002, 0x0002, 0x0002, 0x0001, 0x0002, 0x00F0 };
            MasterPollRequest req0026 = new MasterPollRequest
            {
                TargetId = 1,
                FunctionCode = 0x03,
                StartAddress = 0x0026,
                RegisterCount = 10,
                FrameBytes = BuildModbusRead(1, 0x03, 0x0026, 10)
            };
            byte[] resp0026 = BuildVoltronicReadResponse(1, tenTempLikeRegs);
            MasterDecodeResult dec0026 = codec.DecodeResponse(req0026, resp0026, resp0026.Length, ctxSnap);
            AssertTrue(dec0026.Success, "Voltronic 0x0026 len 10 decoded");
            AssertFalse(ctxSnap.WarnGlobalOverVolt.HasValue, "Voltronic 0x0026 len 10 must not trigger alarm matrix");
            AssertFalse(ctxSnap.ProtSystemFault.HasValue, "Voltronic 0x0026 len 10 must not set ProtSystemFault");
            AssertEqual((ushort)3012, ctxSnap.RawRegisters["0x0026"], "Voltronic 0x0026 raw recorded");

            // 0x0060..69 with 0x0060 = 0x00F0 -> ProtSystemFault == true
            model.ProtSystemFault = true;
            MasterPollRequest req0060 = codec.BuildPollRequest(1, 2, PollProfile.Full);
            AssertEqual((ushort)0x0060, req0060.StartAddress, "Voltronic Phase 2 Start == 0x0060");
            byte[] resp0060 = InvokeSlaveQuery(slave, req0060.FrameBytes, model, 1);
            MasterDecodeResult dec0060 = codec.DecodeResponse(req0060, resp0060, resp0060.Length, ctxSnap);
            AssertTrue(dec0060.Success, "Voltronic 0x0060 len 10 decoded");
            AssertEqual(true, ctxSnap.ProtSystemFault.Value, "Voltronic 0x0060 = 0x00F0 sets ProtSystemFault == true");

            // Short 0x0070 response (len 3): CVVoltage / CutoffVoltage / MaxChargeCurrent all decoded
            MasterTelemetrySnapshot short0070Snap = new MasterTelemetrySnapshot();
            MasterPollRequest reqShort0070 = new MasterPollRequest
            {
                TargetId = 1,
                FunctionCode = 0x03,
                StartAddress = 0x0070,
                RegisterCount = 3,
                FrameBytes = BuildModbusRead(1, 0x03, 0x0070, 3)
            };
            byte[] respShort0070 = BuildVoltronicReadResponse(1, new ushort[] { 558, 435, 655 });
            MasterDecodeResult decShort0070 = codec.DecodeResponse(reqShort0070, respShort0070, respShort0070.Length, short0070Snap);
            AssertTrue(decShort0070.Success, "Voltronic short 0x0070 len 3 decoded");
            AssertDoubleEqual(55.8, short0070Snap.CVVoltage.Value, 0.01, "Voltronic short 0x0070 CVVoltage");
            AssertDoubleEqual(43.5, short0070Snap.CutoffVoltage.Value, 0.01, "Voltronic short 0x0070 CutoffVoltage");
            AssertDoubleEqual(65.5, short0070Snap.MaxChargeCurrent.Value, 0.01, "Voltronic short 0x0070 MaxChargeCurrent");
            AssertFalse(short0070Snap.MaxDischargeCurrent.HasValue, "Voltronic short 0x0070 leaves MaxDischargeCurrent null");

            // 0x0074 supports both 0x00C0 and 0xC000 (HighByteShifted)
            MasterPollRequest req0074 = new MasterPollRequest
            {
                TargetId = 1,
                FunctionCode = 0x03,
                StartAddress = 0x0074,
                RegisterCount = 1,
                FrameBytes = BuildModbusRead(1, 0x03, 0x0074, 1)
            };
            MasterTelemetrySnapshot snap00C0 = new MasterTelemetrySnapshot();
            byte[] resp00C0 = BuildVoltronicReadResponse(1, new ushort[] { 0x00C0 });
            AssertTrue(codec.DecodeResponse(req0074, resp00C0, resp00C0.Length, snap00C0).Success, "Voltronic 0x0074=0x00C0 decoded");
            AssertEqual(true, snap00C0.StatusChargeEnable.Value, "0x00C0 StatusChargeEnable");
            AssertEqual(true, snap00C0.StatusDischargeEnable.Value, "0x00C0 StatusDischargeEnable");
            AssertFalse(snap00C0.ExtraFields.ContainsKey("Status0074Format"), "0x00C0 does not set HighByteShifted");

            MasterTelemetrySnapshot snapC000 = new MasterTelemetrySnapshot();
            byte[] respC000 = BuildVoltronicReadResponse(1, new ushort[] { 0xC000 });
            AssertTrue(codec.DecodeResponse(req0074, respC000, respC000.Length, snapC000).Success, "Voltronic 0x0074=0xC000 decoded");
            AssertEqual(true, snapC000.StatusChargeEnable.Value, "0xC000 StatusChargeEnable");
            AssertEqual(true, snapC000.StatusDischargeEnable.Value, "0xC000 StatusDischargeEnable");
            AssertEqual("HighByteShifted", snapC000.ExtraFields["Status0074Format"], "0xC000 sets HighByteShifted");
        }

        private static void Suite4_ShengyangMasterCodec_FFFFSentinel_0x11Dynamic_AndBit1_8_9_12()
        {
            BmsDataModel model = new BmsDataModel();
            model.Voltage = 52.80;
            model.Current = 15.00;
            model.Temperature = 26.5;
            model.SOC = 76.0;
            model.SOH = 98.5;
            model.RemainingCapacity = 76.0;
            model.FullCapacity = 100.0;
            model.MaxChargeCurrent = 80.0;
            model.CVVoltage = 56.00;
            model.CycleCount = 42;
            model.CellCount = 16;
            model.CellImbalanceMv = 60;

            LibModbusHandler slave = new LibModbusHandler();
            ShengyangMasterCodec codec = new ShengyangMasterCodec();
            AssertEqual(2, codec.GetPhaseCount(PollProfile.Full), "Shengyang Full profile has 2 phases");

            MasterPollingEngine engine = new MasterPollingEngine();
            RunPollPhasesThroughSlave(engine, codec, slave, model, 1, PollProfile.Full);

            MasterTelemetrySnapshot snap = engine.GetSnapshotCopy();
            AssertDoubleEqual(52.80, snap.Voltage.Value, 0.01, "Shengyang Voltage");
            AssertEqual("26.5", snap.ExtraFields["EnvTemp_C"], "Shengyang 0x1004 EnvTemp_C");
            AssertEqual("3330", snap.ExtraFields["MaxCellV_mV"], "Shengyang 0x100D MaxCellV_mV");
            AssertEqual("3270", snap.ExtraFields["MinCellV_mV"], "Shengyang 0x100E MinCellV_mV");
            AssertEqual("26.5", snap.ExtraFields["MaxCellTemp_C"], "Shengyang 0x1010 MaxCellTemp_C");
            AssertEqual("26.5", snap.ExtraFields["MinCellTemp_C"], "Shengyang 0x1011 MinCellTemp_C");
            AssertEqual("26.5", snap.ExtraFields["FetTemp_C"], "Shengyang 0x1012 FetTemp_C");
            AssertEqual("100.00", snap.ExtraFields["DesignCapacity_Ah"], "Shengyang 0x1015 DesignCapacity_Ah");
            AssertEqual("false", snap.ExtraFields["TempSensorFault"], "Shengyang 0x1007 Bit1 == false");
            AssertEqual("true", snap.ExtraFields["Charging"], "Shengyang 0x1007 Bit8 Charging == true");
            AssertEqual("false", snap.ExtraFields["Discharging"], "Shengyang 0x1007 Bit9 Discharging == false");
            AssertEqual(true, snap.StatusChargeEnable.Value, "Shengyang 0x1007 Bit10 StatusChargeEnable");
            AssertEqual(true, snap.StatusDischargeEnable.Value, "Shengyang 0x1007 Bit11 StatusDischargeEnable");
            AssertEqual("true", snap.ExtraFields["ChgCurrentLimitOn"], "Shengyang 0x1007 Bit12 ChgCurrentLimitOn == true");
            AssertEqual("P16S50A-6232", snap.BatteryModel, "Shengyang 0x11 BatteryModel");
            AssertEqual("V1.00", snap.FirmwareVersion, "Shengyang 0x11 FirmwareVersion");
            AssertEqual("V1.20", snap.HardwareVersion, "Shengyang 0x11 HardwareVersion");
            AssertEqual("20161111011800400026", snap.SerialNumber, "Shengyang 0x11 SerialNumber");

            // Verify 0x1007 Bit1 (TempSensorFault) and Bit9 (Discharging) via slave
            BmsDataModel faultModel = new BmsDataModel();
            faultModel.Current = -12.0;
            faultModel.ProtSystemFault = true;
            faultModel.ProtHighTemp = true;
            MasterPollRequest req0 = codec.BuildPollRequest(1, 0, PollProfile.Full);
            byte[] faultResp = InvokeSlaveQuery(slave, req0.FrameBytes, faultModel, 1);
            MasterTelemetrySnapshot faultSnap = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req0, faultResp, faultResp.Length, faultSnap).Success, "Shengyang fault response decoded");
            AssertEqual("true", faultSnap.ExtraFields["TempSensorFault"], "Shengyang 0x1007 Bit1 TempSensorFault == true");
            AssertEqual("false", faultSnap.ExtraFields["Charging"], "Shengyang 0x1007 Bit8 Charging == false");
            AssertEqual("true", faultSnap.ExtraFields["Discharging"], "Shengyang 0x1007 Bit9 Discharging == true");

            // 0xFFFF sentinel handling: 0x1000=0xFFFF filtered (Voltage preserved), 0x1001=0xFFFF decoded as -0.01A
            ushort[] sentinelRegs = new ushort[23];
            sentinelRegs[0] = 0xFFFF; // 0x1000 unsigned invalid sentinel
            sentinelRegs[1] = 0xFFFF; // 0x1001 signed -0.01A
            sentinelRegs[8] = 760;    // 0x1008 SOC 76.0%
            FakeLoopbackTransport sentinelTransport = new FakeLoopbackTransport();
            sentinelTransport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, BuildStandardModbusReadResponse(1, 0x04, sentinelRegs)) };
            };
            PollTransaction sentinelTx = engine.ExecuteTransaction(sentinelTransport, codec, req0);
            AssertEqual(PollTransactionStatus.Completed, sentinelTx.Status, "Shengyang 0xFFFF sentinel frame Completed");
            MasterTelemetrySnapshot sentinelSnap = engine.GetSnapshotCopy();
            AssertDoubleEqual(52.80, sentinelSnap.Voltage.Value, 0.01, "Shengyang unsigned 0x1000=0xFFFF filtered (Voltage not 655.35V)");
            AssertTrue(sentinelSnap.ExtraFields["InvalidSentinelRegs"].Contains("0x1000"), "InvalidSentinelRegs contains 0x1000");
            AssertDoubleEqual(-0.01, sentinelSnap.Current.Value, 0.0001, "Shengyang signed 0x1001=0xFFFF decoded as -0.01A");
            AssertTrue(sentinelSnap.ExtraFields["SignedSentinelCollision"].Contains("0x1001"), "SignedSentinelCollision contains 0x1001");

            // Dynamic 0x11 response: short model "SY-LFP" (6B) + '*' + SW [0x02, 0x2A] + '*' + HW [0x01, 0x05] + '*' + 20B SN + '*'
            byte[] dynPayload = new byte[34];
            byte[] modelBytes = Encoding.ASCII.GetBytes("SY-LFP");
            Array.Copy(modelBytes, 0, dynPayload, 0, 6);
            dynPayload[6] = 0x2A;
            dynPayload[7] = 0x02;
            dynPayload[8] = 0x2A; // Embedded '*' byte in SW minor version
            dynPayload[9] = 0x2A;
            dynPayload[10] = 0x01;
            dynPayload[11] = 0x05;
            dynPayload[12] = 0x2A;
            byte[] snBytes = Encoding.ASCII.GetBytes("SN20BYTES_1234567890");
            Array.Copy(snBytes, 0, dynPayload, 13, 20);
            dynPayload[33] = 0x2A;

            byte[] dynBody = new byte[3 + dynPayload.Length];
            dynBody[0] = 1;
            dynBody[1] = 0x11;
            dynBody[2] = (byte)dynPayload.Length;
            Array.Copy(dynPayload, 0, dynBody, 3, dynPayload.Length);
            byte[] dynFrame = BuildModbusArbitrary(dynBody);

            MasterPollRequest req1 = codec.BuildPollRequest(1, 1, PollProfile.Full);
            MasterTelemetrySnapshot dynSnap = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req1, dynFrame, dynFrame.Length, dynSnap).Success, "Shengyang dynamic 0x11 decoded");
            AssertEqual("SY-LFP", dynSnap.BatteryModel, "Shengyang dynamic 0x11 BatteryModel");
            AssertEqual("V2.2A", dynSnap.FirmwareVersion, "Shengyang dynamic 0x11 SW with embedded 0x2A");
            AssertEqual("V1.05", dynSnap.HardwareVersion, "Shengyang dynamic 0x11 HardwareVersion");
            AssertEqual("SN20BYTES_1234567890", dynSnap.SerialNumber, "Shengyang dynamic 0x11 20B SN");
        }

        private static void Suite4_ModbusFourCodecs_DefaultRouting_And_ZeroFakeDefaults()
        {
            // 1. Default codec routing via MasterPollingEngine.CreateDefaultCodec
            IMasterProtocolCodec cvteCodec = MasterPollingEngine.CreateDefaultCodec(new CvteModbusHandler());
            IMasterProtocolCodec growattCodec = MasterPollingEngine.CreateDefaultCodec(new GrowattModbusHandler());
            IMasterProtocolCodec voltronicCodec = MasterPollingEngine.CreateDefaultCodec(new VoltronicModbusHandler());
            IMasterProtocolCodec shengyangCodec = MasterPollingEngine.CreateDefaultCodec(new LibModbusHandler());
            IMasterProtocolCodec pylonCodec = MasterPollingEngine.CreateDefaultCodec(new PylontechAsciiHandler());
            IMasterProtocolCodec jbdCodec = MasterPollingEngine.CreateDefaultCodec(new JbdBinaryHandler());

            AssertTrue(cvteCodec is CvteMasterCodec, "CvteModbusHandler -> CvteMasterCodec");
            AssertTrue(growattCodec is GrowattMasterCodec, "GrowattModbusHandler -> GrowattMasterCodec");
            AssertTrue(voltronicCodec is VoltronicMasterCodec, "VoltronicModbusHandler -> VoltronicMasterCodec");
            AssertTrue(shengyangCodec is ShengyangMasterCodec, "LibModbusHandler -> ShengyangMasterCodec");
            AssertTrue(pylonCodec is PylontechMasterCodec, "PylontechAsciiHandler -> PylontechMasterCodec");
            AssertTrue(jbdCodec is JbdMasterCodec, "JbdBinaryHandler -> JbdMasterCodec");

            // 2. All scan candidate IDs for all 6 default codecs must be <= 15
            IMasterProtocolCodec[] allSixCodecs = new IMasterProtocolCodec[] { cvteCodec, growattCodec, voltronicCodec, shengyangCodec, pylonCodec, jbdCodec };
            for (int c = 0; c < allSixCodecs.Length; c++)
            {
                byte[] ids = allSixCodecs[c].GetScanAddressCandidates();
                AssertTrue(ids != null && ids.Length >= 1, allSixCodecs[c].ProtocolName + " has scan candidates");
                for (int i = 0; i < ids.Length; i++)
                {
                    AssertTrue(ids[i] <= 15, allSixCodecs[c].ProtocolName + " scan candidate <= 15 (got " + ids[i] + ")");
                }
            }

            // 3. Zero fake defaults on fresh and polled snapshots (unpolled fields stay HasValue == false)
            MasterTelemetrySnapshot fresh = new MasterTelemetrySnapshot();
            AssertFreshSnapshotEmpty(fresh);

            BmsDataModel model = new BmsDataModel();
            model.Voltage = 52.80;
            model.Current = 10.0;

            MasterPollingEngine cvteEngine = new MasterPollingEngine();
            RunPollPhasesThroughSlave(cvteEngine, cvteCodec, new CvteModbusHandler(), model, 1, PollProfile.Full);
            MasterTelemetrySnapshot cvteSnap = cvteEngine.GetSnapshotCopy();
            AssertFalse(cvteSnap.CutoffVoltage.HasValue, "CVTE unpolled CutoffVoltage.HasValue == false");
            AssertFalse(cvteSnap.MaxDischargeCurrent.HasValue, "CVTE unpolled MaxDischargeCurrent.HasValue == false");
            AssertTrue(cvteSnap.HardwareVersion == null, "CVTE unpolled HardwareVersion == null");

            MasterPollingEngine growattEngine = new MasterPollingEngine();
            RunPollPhasesThroughSlave(growattEngine, growattCodec, new GrowattModbusHandler(), model, 1, PollProfile.Full);
            MasterTelemetrySnapshot growattSnap = growattEngine.GetSnapshotCopy();
            AssertFalse(growattSnap.CutoffVoltage.HasValue, "Growatt unpolled CutoffVoltage.HasValue == false");
            AssertTrue(growattSnap.TemperaturesC == null, "Growatt unpolled TemperaturesC == null");

            MasterPollingEngine voltronicEngine = new MasterPollingEngine();
            RunPollPhasesThroughSlave(voltronicEngine, voltronicCodec, new VoltronicModbusHandler(), model, 1, PollProfile.Full);
            MasterTelemetrySnapshot voltronicSnap = voltronicEngine.GetSnapshotCopy();
            AssertFalse(voltronicSnap.SOH.HasValue, "Voltronic unpolled SOH.HasValue == false");
            AssertFalse(voltronicSnap.RemainingCapacity.HasValue, "Voltronic unpolled RemainingCapacity.HasValue == false");
            AssertFalse(voltronicSnap.CycleCount.HasValue, "Voltronic unpolled CycleCount.HasValue == false");
            AssertTrue(voltronicSnap.SerialNumber == null, "Voltronic unpolled SerialNumber == null");

            MasterPollingEngine syEngine = new MasterPollingEngine();
            RunPollPhasesThroughSlave(syEngine, shengyangCodec, new LibModbusHandler(), model, 1, PollProfile.Full);
            MasterTelemetrySnapshot sySnap = syEngine.GetSnapshotCopy();
            AssertFalse(sySnap.CutoffVoltage.HasValue, "Shengyang unpolled CutoffVoltage.HasValue == false");
            AssertFalse(sySnap.MaxDischargeCurrent.HasValue, "Shengyang unpolled MaxDischargeCurrent.HasValue == false");
            AssertFalse(sySnap.CellCount.HasValue, "Shengyang unpolled CellCount.HasValue == false");
            AssertTrue(sySnap.CellVoltagesMv == null, "Shengyang unpolled CellVoltagesMv == null");
        }

        private static void Suite4_PylontechMasterCodec_TxFormat_FullProfile_And_H1ToH4()
        {
            PylontechMasterCodec codec = new PylontechMasterCodec();
            PylontechAsciiHandler slave = new PylontechAsciiHandler();

            // 1. Verify 60H..64H TX frames have LENGTH=0000 (D-H05) and ADR escaping/preservation
            byte[] systemCmds = new byte[] { 0x60, 0x61, 0x62, 0x63, 0x64 };
            for (int i = 0; i < systemCmds.Length; i++)
            {
                MasterPollRequest cmdReq = codec.BuildCommandRequest(2, systemCmds[i]);
                string cmdAscii = Encoding.ASCII.GetString(cmdReq.FrameBytes);
                AssertEqual(18, cmdAscii.Length, "Pylon 0x" + systemCmds[i].ToString("X2") + " TX length == 18");
                AssertEqual("0000", cmdAscii.Substring(9, 4), "Pylon 0x" + systemCmds[i].ToString("X2") + " LENGTH=0000");
                AssertTrue(PylonChecksum.Verify(cmdReq.FrameBytes), "Pylon 0x" + systemCmds[i].ToString("X2") + " TX checksum valid");
            }

            byte[] escapeIds = new byte[] { 0x00, 0x01, 0xFF };
            for (int i = 0; i < escapeIds.Length; i++)
            {
                MasterPollRequest escReq = codec.BuildCommandRequest(escapeIds[i], 0x61);
                string escAscii = Encoding.ASCII.GetString(escReq.FrameBytes);
                AssertEqual((byte)0x02, escReq.TargetId, "Pylon ADR 0x" + escapeIds[i].ToString("X2") + " escapes to 0x02");
                AssertEqual("02", escAscii.Substring(3, 2), "Pylon TX ADR field escapes to 02");
            }

            byte[] keepIds = new byte[] { 0x02, 0x12, 0x72 };
            for (int i = 0; i < keepIds.Length; i++)
            {
                MasterPollRequest keepReq = codec.BuildCommandRequest(keepIds[i], 0x42);
                string keepAscii = Encoding.ASCII.GetString(keepReq.FrameBytes);
                AssertEqual(keepIds[i], keepReq.TargetId, "Pylon ADR 0x" + keepIds[i].ToString("X2") + " preserved");
                AssertEqual(keepIds[i].ToString("X2"), keepAscii.Substring(3, 2), "Pylon TX ADR field preserved");
                AssertEqual("E002" + keepIds[i].ToString("X2"), keepAscii.Substring(9, 6), "Pylon 42H INFO preserved");
            }

            // 2. Run 12-phase PollProfile.Full loopback against PylontechAsciiHandler (targetId = 2)
            AssertEqual(4, codec.GetPhaseCount(PollProfile.Standard), "Pylontech Standard profile has 4 phases");
            AssertEqual(12, codec.GetPhaseCount(PollProfile.Full), "Pylontech Full profile has 12 phases");

            BmsDataModel model = new BmsDataModel();
            model.Voltage = 53.12;
            model.Current = 25.00;
            model.Temperature = 27.5;
            model.SOC = 85.0;
            model.SOH = 98.0;
            model.RemainingCapacity = 85.0;
            model.FullCapacity = 100.0;
            model.MaxChargeCurrent = 60.0;
            model.MaxDischargeCurrent = 80.0;
            model.CVVoltage = 56.40;
            model.CutoffVoltage = 42.50;
            model.CycleCount = 123;
            model.CellCount = 16;
            model.CellImbalanceMv = 40;
            model.StatusChargeEnable = true;
            model.StatusDischargeEnable = true;
            model.StatusForceCharge = true;
            model.StatusFullCharge = true;

            MasterPollingEngine engine = new MasterPollingEngine();
            List<PollTransaction> txs = RunPollPhasesThroughSlave(engine, codec, slave, model, 2, PollProfile.Full);
            AssertEqual(12, txs.Count, "Pylontech Full profile ran 12 phases");
            byte[] expectedCid2s = new byte[] { 0x61, 0x62, 0x63, 0x42, 0x44, 0x92, 0x60, 0x47, 0x4F, 0x51, 0x93, 0x96 };
            for (int p = 0; p < expectedCid2s.Length; p++)
            {
                AssertEqual(expectedCid2s[p], txs[p].FunctionCode, "Pylontech Full phase " + p + " CID2");
            }

            MasterTelemetrySnapshot snap = engine.GetSnapshotCopy();
            AssertDoubleEqual(53.12, snap.Voltage.Value, 0.01, "Pylontech Full Voltage");
            AssertDoubleEqual(85.0, snap.SOC.Value, 0.1, "Pylontech Full SOC");
            AssertDoubleEqual(98.0, snap.SOH.Value, 0.1, "Pylontech Full SOH");
            AssertEqual(123, snap.CycleCount.Value, "Pylontech Full CycleCount");
            AssertEqual(16, snap.CellCount.Value, "Pylontech Full CellCount");
            AssertTrue(snap.CellVoltagesMv != null && snap.CellVoltagesMv.Length == 16, "Pylontech 42H 16S CellVoltagesMv");
            AssertDoubleEqual(85.0, snap.RemainingCapacity.Value, 0.01, "Pylontech 42H RemCap");
            AssertDoubleEqual(100.0, snap.FullCapacity.Value, 0.01, "Pylontech 42H FullCap");

            // 61H 26 items & strict H1 0.01A signed current (+25.00A and -25.00A)
            AssertEqual("53120", snap.ExtraFields["Pylon61_Volt_mV"], "Pylon61_Volt_mV");
            AssertEqual("25.00", snap.ExtraFields["Pylon61_Curr_A"], "Pylon61_Curr_A +25.00A");
            AssertEqual("85", snap.ExtraFields["Pylon61_SOC_Pct"], "Pylon61_SOC_Pct");
            AssertEqual("123", snap.ExtraFields["Pylon61_AvgCycles"], "Pylon61_AvgCycles");
            AssertEqual("123", snap.ExtraFields["Pylon61_MaxCycles"], "Pylon61_MaxCycles");
            AssertEqual("98", snap.ExtraFields["Pylon61_AvgSOH_Pct"], "Pylon61_AvgSOH_Pct");
            AssertEqual("98", snap.ExtraFields["Pylon61_MinSOH_Pct"], "Pylon61_MinSOH_Pct");
            AssertTrue(snap.ExtraFields.ContainsKey("Pylon61_MaxCellV_mV"), "Pylon61_MaxCellV_mV present");
            AssertEqual("0002", snap.ExtraFields["Pylon61_MaxCellV_Mod"], "Pylon61_MaxCellV_Mod");
            AssertTrue(snap.ExtraFields.ContainsKey("Pylon61_MinCellV_mV"), "Pylon61_MinCellV_mV present");
            AssertEqual("0002", snap.ExtraFields["Pylon61_MinCellV_Mod"], "Pylon61_MinCellV_Mod");
            AssertEqual("40", snap.ExtraFields["CellDiff_mV"], "Pylon61 CellDiff_mV == 40");
            AssertEqual("27.5", snap.ExtraFields["Pylon61_AvgCellTemp_C"], "Pylon61_AvgCellTemp_C");
            AssertEqual("27.5", snap.ExtraFields["Pylon61_MaxCellTemp_C"], "Pylon61_MaxCellTemp_C");
            AssertEqual("0002", snap.ExtraFields["Pylon61_MaxCellTemp_Mod"], "Pylon61_MaxCellTemp_Mod");
            AssertEqual("27.5", snap.ExtraFields["Pylon61_MinCellTemp_C"], "Pylon61_MinCellTemp_C");
            AssertEqual("0002", snap.ExtraFields["Pylon61_MinCellTemp_Mod"], "Pylon61_MinCellTemp_Mod");
            AssertEqual("27.5", snap.ExtraFields["Pylon61_AvgMosTemp_C"], "Pylon61_AvgMosTemp_C");
            AssertEqual("27.5", snap.ExtraFields["Pylon61_MaxMosTemp_C"], "Pylon61_MaxMosTemp_C");
            AssertEqual("0002", snap.ExtraFields["Pylon61_MaxMosTemp_Mod"], "Pylon61_MaxMosTemp_Mod");
            AssertEqual("27.5", snap.ExtraFields["Pylon61_MinMosTemp_C"], "Pylon61_MinMosTemp_C");
            AssertEqual("0002", snap.ExtraFields["Pylon61_MinMosTemp_Mod"], "Pylon61_MinMosTemp_Mod");
            AssertEqual("27.5", snap.ExtraFields["Pylon61_AvgBmsTemp_C"], "Pylon61_AvgBmsTemp_C");
            AssertEqual("27.5", snap.ExtraFields["Pylon61_MaxBmsTemp_C"], "Pylon61_MaxBmsTemp_C");
            AssertEqual("0002", snap.ExtraFields["Pylon61_MaxBmsTemp_Mod"], "Pylon61_MaxBmsTemp_Mod");
            AssertEqual("27.5", snap.ExtraFields["Pylon61_MinBmsTemp_C"], "Pylon61_MinBmsTemp_C");
            AssertEqual("0002", snap.ExtraFields["Pylon61_MinBmsTemp_Mod"], "Pylon61_MinBmsTemp_Mod");

            BmsDataModel negCurrModel = new BmsDataModel { Voltage = 52.00, Current = -25.00, Temperature = 25.0, SOC = 60.0, SOH = 95.0 };
            MasterPollRequest req61 = codec.BuildCommandRequest(2, 0x61);
            byte[] resp61Pos = InvokeSlaveQuery(slave, req61.FrameBytes, model, 2);
            MasterTelemetrySnapshot snap61Pos = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req61, resp61Pos, resp61Pos.Length, snap61Pos).Success, "61H +25.00A decoded");
            AssertDoubleEqual(25.00, snap61Pos.Current.Value, 0.001, "61H H1 +25.00A");

            byte[] resp61Neg = InvokeSlaveQuery(slave, req61.FrameBytes, negCurrModel, 2);
            MasterTelemetrySnapshot snap61Neg = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req61, resp61Neg, resp61Neg.Length, snap61Neg).Success, "61H -25.00A decoded");
            AssertDoubleEqual(-25.00, snap61Neg.Current.Value, 0.001, "61H H1 -25.00A");
            AssertEqual("-25.00", snap61Neg.ExtraFields["Pylon61_Curr_A"], "Pylon61_Curr_A -25.00A");

            // 63H positive & negative MaxDisI (Math.Abs((int)(short))/10.0)
            MasterPollRequest req63 = codec.BuildCommandRequest(2, 0x63);
            byte[] resp63Pos = InvokeSlaveQuery(slave, req63.FrameBytes, model, 2);
            MasterTelemetrySnapshot snap63Pos = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req63, resp63Pos, resp63Pos.Length, snap63Pos).Success, "63H positive MaxDisI decoded");
            AssertDoubleEqual(80.0, snap63Pos.MaxDischargeCurrent.Value, 0.01, "63H positive MaxDisI == 80.0A");

            // Negative MaxDisI = -800 (0xFCE0 = -80.0A)
            string info63Neg = "DC50A6040258FCE0F0";
            int lchk63 = (~(((info63Neg.Length >> 8) & 0x0F) + ((info63Neg.Length >> 4) & 0x0F) + (info63Neg.Length & 0x0F)) + 1) & 0x0F;
            byte[] resp63Neg = BuildPylonFrame(string.Format("20024600{0:X1}{1:X3}{2}", lchk63, info63Neg.Length, info63Neg));
            MasterTelemetrySnapshot snap63Neg = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req63, resp63Neg, resp63Neg.Length, snap63Neg).Success, "63H negative MaxDisI decoded");
            AssertDoubleEqual(80.0, snap63Neg.MaxDischargeCurrent.Value, 0.01, "63H negative MaxDisI abs == 80.0A");

            // 92H (no INFOFLAG, StatusForceCharge, StatusFullCharge)
            MasterPollRequest req92 = codec.BuildCommandRequest(2, 0x92);
            byte[] resp92 = InvokeSlaveQuery(slave, req92.FrameBytes, model, 2);
            MasterTelemetrySnapshot snap92 = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req92, resp92, resp92.Length, snap92).Success, "92H decoded");
            AssertEqual("0x02", snap92.ExtraFields["Pylon92_CmdVal"], "92H Pylon92_CmdVal");
            AssertDoubleEqual(56.40, snap92.CVVoltage.Value, 0.01, "92H CVVoltage");
            AssertDoubleEqual(42.50, snap92.CutoffVoltage.Value, 0.01, "92H CutoffVoltage");
            AssertDoubleEqual(60.0, snap92.MaxChargeCurrent.Value, 0.01, "92H MaxChargeCurrent");
            AssertDoubleEqual(80.0, snap92.MaxDischargeCurrent.Value, 0.01, "92H negative MaxDisI abs == 80.0A");
            AssertEqual(true, snap92.StatusChargeEnable.Value, "92H StatusChargeEnable");
            AssertEqual(true, snap92.StatusDischargeEnable.Value, "92H StatusDischargeEnable");
            AssertEqual(true, snap92.StatusForceCharge.Value, "92H StatusForceCharge");
            AssertEqual(true, snap92.StatusFullCharge.Value, "92H StatusFullCharge");

            // 60H / 51H / 93H / 96H / 4FH / 47H fields from Full profile
            AssertEqual("Force_L", snap.BatteryModel, "60H/51H BatteryModel");
            AssertEqual("Pylon", snap.ManufacturerName, "60H/51H ManufacturerName");
            AssertEqual("1", snap.ExtraFields["Pylon60_PackCount"], "60H PackCount");
            AssertEqual("PYLON20260817001", snap.ExtraFields["Pylon60_Barcode1"], "60H Barcode1");
            AssertEqual("V2.0", snap.ExtraFields["ProtocolVersion"], "4FH ProtocolVersion");
            AssertEqual("0x02", snap.ExtraFields["Pylon93_CmdVal"], "93H CmdVal");
            AssertEqual("PYLON20260817001", snap.SerialNumber, "93H SerialNumber");
            AssertEqual("0x02", snap.ExtraFields["Pylon96_CmdVal"], "96H CmdVal");
            AssertEqual("V1.0", snap.FirmwareVersion, "96H FirmwareVersion");
            AssertEqual("000100", snap.ExtraFields["Pylon96_MainlineVer"], "96H MainlineVer");
            AssertEqual("0x00", snap.RawBitmaps["Pylon47_InfoFlag"], "47H InfoFlag");
            AssertEqual("3650", snap.ExtraFields["Pylon47_CellOV_mV"], "47H CellOV_mV");
            AssertEqual("3050", snap.ExtraFields["Pylon47_CellUVAlarm_mV"], "47H CellUVAlarm_mV");
            AssertEqual("2500", snap.ExtraFields["Pylon47_CellUVProt_mV"], "47H CellUVProt_mV");
            AssertEqual("55.0", snap.ExtraFields["Pylon47_ChgHT_C"], "47H ChgHT_C");
            AssertEqual("0.0", snap.ExtraFields["Pylon47_ChgLT_C"], "47H ChgLT_C");
            AssertEqual("60.0", snap.ExtraFields["Pylon47_MaxChgI_A"], "47H MaxChgI_A");
            AssertEqual("60.0", snap.ExtraFields["Pylon47_DisHT_C"], "47H DisHT_C");
            AssertEqual("-10.0", snap.ExtraFields["Pylon47_DisLT_C"], "47H DisLT_C");
            AssertEqual("-80.0", snap.ExtraFields["Pylon47_MaxDisI_A"], "47H MaxDisI_A");
            AssertEqual((ushort)3650, snap.RawRegisters["Pylon47_01"], "47H RawRegisters[Pylon47_01]");
            AssertEqual((ushort)0xFCE0, snap.RawRegisters["Pylon47_12"], "47H RawRegisters[Pylon47_12]");

            // 64H command ACK (BuildCommandRequest(2, 0x64))
            MasterPollRequest req64 = codec.BuildCommandRequest(2, 0x64);
            AssertEqual("0000", Encoding.ASCII.GetString(req64.FrameBytes).Substring(9, 4), "64H TX LENGTH=0000");
            FakeLoopbackTransport t64 = new FakeLoopbackTransport();
            t64.ResponseHandler = delegate(byte[] tx)
            {
                byte[] resp;
                string info;
                if (slave.TryProcessQuery(tx, tx.Length, model, false, 2, out resp, out info) && resp != null)
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(1, resp) };
                }
                return null;
            };
            PollTransaction tx64 = engine.ExecuteTransaction(t64, codec, req64);
            AssertEqual(PollTransactionStatus.Completed, tx64.Status, "64H command ACK Completed");
            AssertEqual("OK", engine.GetSnapshotCopy().ExtraFields["Pylon64_ShutdownAck"], "64H ShutdownAck == OK");
        }

        private static void Suite4_PylontechMasterCodec_ContextNoCollision_42HExtCap_44HNoClear62H_AndRtnEx()
        {
            PylontechMasterCodec codec = new PylontechMasterCodec();
            PylontechAsciiHandler slave = new PylontechAsciiHandler();
            BmsDataModel model = new BmsDataModel { Voltage = 52.80, Current = 10.0, SOC = 75.0, CellCount = 16 };

            // 1. Context-bound zero collision: 60H vs 61H (both 98 hex)
            MasterPollRequest req60 = codec.BuildCommandRequest(2, 0x60);
            MasterPollRequest req61 = codec.BuildCommandRequest(2, 0x61);
            byte[] resp60 = InvokeSlaveQuery(slave, req60.FrameBytes, model, 2);
            MasterTelemetrySnapshot snap60Only = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req60, resp60, resp60.Length, snap60Only).Success, "60H context decoded");
            AssertEqual("Force_L", snap60Only.BatteryModel, "60H sets BatteryModel");
            AssertFalse(snap60Only.Voltage.HasValue, "60H does not collide with 61H Voltage");
            AssertFalse(snap60Only.ExtraFields.ContainsKey("Pylon61_Volt_mV"), "60H does not populate Pylon61_*");

            // Craft a 61H frame starting with "4C31" (19505mV) that legacy heuristics misclassified as 60H
            byte[] resp61Real = InvokeSlaveQuery(slave, req61.FrameBytes, model, 2);
            string ascii61 = Encoding.ASCII.GetString(resp61Real);
            string info61Trick = "4C31" + ascii61.Substring(17, 94);
            byte[] resp61Trick = BuildPylonFrame("20024600" + ascii61.Substring(9, 4) + info61Trick);
            MasterTelemetrySnapshot snap61Only = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req61, resp61Trick, resp61Trick.Length, snap61Only).Success, "61H starting with 4C31 decoded via context");
            AssertDoubleEqual(19.505, snap61Only.Voltage.Value, 0.001, "61H context decodes 0x4C31 as 19.505V");
            AssertTrue(snap61Only.BatteryModel == null, "61H does not collide with 60H BatteryModel");

            // Context-bound zero collision: 42H vs 44H (both M-prefixed)
            MasterPollRequest req42 = codec.BuildCommandRequest(2, 0x42);
            MasterPollRequest req44 = codec.BuildCommandRequest(2, 0x44);
            byte[] resp42 = InvokeSlaveQuery(slave, req42.FrameBytes, model, 2);
            byte[] resp44 = InvokeSlaveQuery(slave, req44.FrameBytes, model, 2);

            MasterTelemetrySnapshot snap42Only = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req42, resp42, resp42.Length, snap42Only).Success, "42H context decoded");
            AssertEqual(16, snap42Only.CellCount.Value, "42H sets CellCount");
            AssertFalse(snap42Only.RawBitmaps.ContainsKey("Pylon44_DataFlag"), "42H does not populate Pylon44_DataFlag");

            MasterTelemetrySnapshot snap44Only = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req44, resp44, resp44.Length, snap44Only).Success, "44H context decoded");
            AssertTrue(snap44Only.RawBitmaps.ContainsKey("Pylon44_DataFlag"), "44H populates Pylon44_DataFlag");
            AssertFalse(snap44Only.CellCount.HasValue, "44H does not populate 42H CellCount");
            AssertTrue(snap44Only.CellVoltagesMv == null, "44H does not populate 42H CellVoltagesMv");

            // 2. 62H: Alarm2 Bit7 sets Pylon62_TempDiffWarn="true" and does NOT set WarnVoltDiff; Alarm2 Bit4 sets Pylon62_InternalCommErr="true"
            MasterPollRequest req62 = codec.BuildCommandRequest(2, 0x62);
            // INFO: Alarm1=0x00, Alarm2=0x90 (Bit7+Bit4), Protect1=0x00, Protect2=0x00; lenid=8 -> lchk=8 -> 8008
            byte[] resp62Warn = BuildPylonFrame("20024600800800900000");
            MasterTelemetrySnapshot snap62Warn = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req62, resp62Warn, resp62Warn.Length, snap62Warn).Success, "62H Alarm2 Bit7+Bit4 decoded");
            AssertEqual("true", snap62Warn.ExtraFields["Pylon62_TempDiffWarn"], "62H Alarm2 Bit7 sets Pylon62_TempDiffWarn");
            AssertFalse(snap62Warn.WarnVoltDiff.Value, "62H Alarm2 Bit7 must NOT set WarnVoltDiff");
            AssertEqual("true", snap62Warn.ExtraFields["Pylon62_InternalCommErr"], "62H Alarm2 Bit4 sets Pylon62_InternalCommErr");

            // 3. 44H non-clobber invariant: 62H sets ProtOverVolt=true & ProtSystemFault=true; normal 44H (with optional Status6) must NOT clear them
            // INFO: Alarm1=0x00, Alarm2=0x00, Protect1=0x80 (OV), Protect2=0x08 (SystemFault)
            byte[] resp62Prot = BuildPylonFrame("20024600800800008008");
            MasterTelemetrySnapshot mergeSnap = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req62, resp62Prot, resp62Prot.Length, mergeSnap).Success, "62H protection decoded");
            AssertEqual(true, mergeSnap.ProtOverVolt.Value, "62H sets ProtOverVolt == true");
            AssertEqual(true, mergeSnap.ProtSystemFault.Value, "62H sets ProtSystemFault == true");

            // Normal 44H with optional Status6 (0x5A): M=1, N=1, ChgI=0, ModV=0, DisI=0, St1=0, St2=0x06, St3=0, St4=0, St5=0, St6=0x5A (30 hex chars)
            string info44WithSt6 = "00020100010000000000060000005A";
            int lchk44 = (~(((info44WithSt6.Length >> 8) & 0x0F) + ((info44WithSt6.Length >> 4) & 0x0F) + (info44WithSt6.Length & 0x0F)) + 1) & 0x0F;
            byte[] resp44St6 = BuildPylonFrame(string.Format("20024600{0:X1}{1:X3}{2}", lchk44, info44WithSt6.Length, info44WithSt6));
            AssertTrue(codec.DecodeResponse(req44, resp44St6, resp44St6.Length, mergeSnap).Success, "Normal 44H with Status6 decoded");
            AssertEqual("0x5A", mergeSnap.RawBitmaps["Pylon44_Status6"], "44H optional Status6 recorded");
            AssertEqual(true, mergeSnap.ProtOverVolt.Value, "44H MUST NOT clear 62H ProtOverVolt");
            AssertEqual(true, mergeSnap.ProtSystemFault.Value, "44H MUST NOT clear 62H ProtSystemFault");

            // 4. 42H: INFOFLAG=0x11, 1mAh (UserDef=0x02), UserDef=0x04 24-bit (>65.535Ah), and NEVER overwrites SOC
            MasterTelemetrySnapshot snap42 = new MasterTelemetrySnapshot { SOC = 88.0 };
            // INFOFLAG=11, CmdVal=02, M=1(0D48=3400mV), N=1(0BA5=2981->25.0C), I=0064(10.0A), V=CE40(52.800V), Rem1=AFC8(45000mAh=45Ah), UserDef=02, Tot1=C350(50000mAh=50Ah), Cyc=001E(30)
            string info42Small = "1102010D48010BA50064CE40AFC802C350001E";
            int lchk42s = (~(((info42Small.Length >> 8) & 0x0F) + ((info42Small.Length >> 4) & 0x0F) + (info42Small.Length & 0x0F)) + 1) & 0x0F;
            byte[] resp42Small = BuildPylonFrame(string.Format("20024600{0:X1}{1:X3}{2}", lchk42s, info42Small.Length, info42Small));
            AssertTrue(codec.DecodeResponse(req42, resp42Small, resp42Small.Length, snap42).Success, "42H INFOFLAG=0x11 & UserDef=0x02 decoded");
            AssertEqual("0x11", snap42.RawBitmaps["Pylon42_InfoFlag"], "42H INFOFLAG == 0x11");
            AssertDoubleEqual(45.0, snap42.RemainingCapacity.Value, 0.001, "42H 1mAh UserDef=0x02 RemCap == 45.0Ah");
            AssertDoubleEqual(50.0, snap42.FullCapacity.Value, 0.001, "42H 1mAh UserDef=0x02 FullCap == 50.0Ah");
            AssertDoubleEqual(88.0, snap42.SOC.Value, 0.001, "42H UserDef=0x02 MUST NOT overwrite SOC");

            // UserDef=0x04 24-bit RemCap2=120000mAh (0x01D4C0 = 120.0Ah), TotCap2=150000mAh (0x0249F0 = 150.0Ah)
            string info42Ext = "1102010D48010BA50064CE40FFFF04FFFF001E01D4C00249F0";
            int lchk42e = (~(((info42Ext.Length >> 8) & 0x0F) + ((info42Ext.Length >> 4) & 0x0F) + (info42Ext.Length & 0x0F)) + 1) & 0x0F;
            byte[] resp42Ext = BuildPylonFrame(string.Format("20024600{0:X1}{1:X3}{2}", lchk42e, info42Ext.Length, info42Ext));
            AssertTrue(codec.DecodeResponse(req42, resp42Ext, resp42Ext.Length, snap42).Success, "42H UserDef=0x04 24-bit decoded");
            AssertDoubleEqual(120.0, snap42.RemainingCapacity.Value, 0.001, "42H 24-bit RemCap2 == 120.0Ah");
            AssertDoubleEqual(150.0, snap42.FullCapacity.Value, 0.001, "42H 24-bit TotCap2 == 150.0Ah");
            AssertDoubleEqual(88.0, snap42.SOC.Value, 0.001, "42H UserDef=0x04 MUST NOT overwrite SOC");

            // 5. RTN != "00" (01, 03, 04, 90, 91) and bad LCHKSUM / CHKSUM do not pollute snapshot
            long framesBefore = snap42.SuccessfulFrames;
            string[] errRtns = new string[] { "01", "03", "04", "90", "91" };
            for (int i = 0; i < errRtns.Length; i++)
            {
                byte[] rtnFrame = BuildPylonFrame("200246" + errRtns[i] + "0000");
                MasterDecodeResult rtnDec = codec.DecodeResponse(req61, rtnFrame, rtnFrame.Length, snap42);
                AssertFalse(rtnDec.Success, "Pylon RTN=" + errRtns[i] + " must fail");
                AssertTrue(rtnDec.IsProtocolException, "Pylon RTN=" + errRtns[i] + " IsProtocolException");
                AssertTrue(rtnDec.ErrorReason.Contains("RTN=" + errRtns[i]), "Pylon RTN=" + errRtns[i] + " ErrorReason");
            }

            // Bad LCHKSUM (LENID=0x000, wrong LCHK=1 -> "1000", valid outer CHKSUM)
            byte[] badLchkFrame = BuildPylonFrame("200246001000");
            MasterDecodeResult badLchkDec = codec.DecodeResponse(req61, badLchkFrame, badLchkFrame.Length, snap42);
            AssertFalse(badLchkDec.Success, "Bad LCHKSUM must fail");
            AssertTrue(badLchkDec.IsChecksumError, "Bad LCHKSUM sets IsChecksumError");

            // Bad outer CHKSUM
            byte[] badChkFrame = (byte[])resp61Real.Clone();
            badChkFrame[badChkFrame.Length - 2] = (byte)(badChkFrame[badChkFrame.Length - 2] == '0' ? '1' : '0');
            MasterDecodeResult badChkDec = codec.DecodeResponse(req61, badChkFrame, badChkFrame.Length, snap42);
            AssertFalse(badChkDec.Success, "Bad CHKSUM must fail");
            AssertTrue(badChkDec.IsChecksumError, "Bad CHKSUM sets IsChecksumError");

            AssertEqual(framesBefore, snap42.SuccessfulFrames, "RTN/checksum errors must not increment SuccessfulFrames");
            AssertDoubleEqual(88.0, snap42.SOC.Value, 0.001, "RTN/checksum errors must preserve SOC");
            AssertDoubleEqual(120.0, snap42.RemainingCapacity.Value, 0.001, "RTN/checksum errors must preserve RemainingCapacity");
        }

        private static void Suite4_JbdMasterCodec_FullProfile_CellsNtc_CallbackId_AlarmTailClear_And0x84()
        {
            JbdMasterCodec codec = new JbdMasterCodec();
            JbdBinaryHandler slave = new JbdBinaryHandler();

            AssertEqual(2, codec.GetPhaseCount(PollProfile.Standard), "JBD Standard profile has 2 phases");
            AssertEqual(8, codec.GetPhaseCount(PollProfile.Full), "JBD Full profile has 8 phases");

            // 1. 8-phase PollProfile.Full loopback against JbdBinaryHandler (Current=400A -> FET Bit7=1 100mA mode)
            BmsDataModel model = new BmsDataModel();
            model.Voltage = 52.40;
            model.Current = 400.0;
            model.Temperature = 27.5;
            model.SOC = 80.0;
            model.RemainingCapacity = 200.0;
            model.FullCapacity = 300.0;
            model.MaxChargeCurrent = 350.0;
            model.MaxDischargeCurrent = 400.0;
            model.CVVoltage = 56.00;
            model.CutoffVoltage = 42.00;
            model.CycleCount = 88;
            model.CellCount = 16;
            model.CellImbalanceMv = 64;
            model.StatusChargeEnable = true;
            model.StatusDischargeEnable = true;
            model.StatusBalancing = true;

            MasterPollingEngine engine = new MasterPollingEngine();
            List<PollTransaction> txs = RunPollPhasesThroughSlave(engine, codec, slave, model, 1, PollProfile.Full);
            AssertEqual(8, txs.Count, "JBD Full profile ran 8 phases");

            MasterTelemetrySnapshot snap = engine.GetSnapshotCopy();
            AssertDoubleEqual(52.40, snap.Voltage.Value, 0.01, "JBD 0x03 Voltage");
            AssertDoubleEqual(400.0, snap.Current.Value, 0.1, "JBD 0x03 FET Bit7=1 Current == 400.0A");
            AssertDoubleEqual(200.0, snap.RemainingCapacity.Value, 0.1, "JBD 0x03 FET Bit7=1 RemCap == 200.0Ah");
            AssertDoubleEqual(300.0, snap.FullCapacity.Value, 0.1, "JBD 0x03 FET Bit7=1 FullCap == 300.0Ah");
            AssertDoubleEqual(80.0, snap.SOC.Value, 0.1, "JBD 0x03 SOC");
            AssertEqual(88, snap.CycleCount.Value, "JBD 0x03 CycleCount");
            AssertEqual(true, snap.StatusBalancing.Value, "JBD 0x03 StatusBalancing");
            AssertEqual(true, snap.StatusChargeEnable.Value, "JBD 0x03 StatusChargeEnable");
            AssertEqual(true, snap.StatusDischargeEnable.Value, "JBD 0x03 StatusDischargeEnable");
            AssertEqual("0x83", snap.RawBitmaps["Jbd03_Fet"], "JBD 0x03 FET Bit7=1 == 0x83");
            AssertTrue(snap.TemperaturesC != null && snap.TemperaturesC.Length == 2, "JBD 0x03 2 NTCs from slave");
            AssertEqual("27.5", snap.ExtraFields["Ntc1_C"], "JBD 0x03 Ntc1_C");
            AssertEqual("27.5", snap.ExtraFields["Ntc2_C"], "JBD 0x03 Ntc2_C");

            AssertEqual(16, snap.CellCount.Value, "JBD 0x04 CellCount == 16");
            AssertTrue(snap.CellVoltagesMv != null && snap.CellVoltagesMv.Length == 16, "JBD 0x04 16S CellVoltagesMv");
            AssertEqual("64", snap.ExtraFields["CellDiff_mV"], "JBD 0x04 CellDiff_mV == 64");

            AssertEqual("JBD-UP16S012-V12", snap.HardwareVersion, "JBD 0x05 HardwareVersion");
            AssertEqual("JBD-UP16S012-V12", snap.BatteryModel, "JBD 0x05 BatteryModel");
            AssertEqual((ushort)1, snap.RawRegisters["JbdAA_11"], "JBD 0xAA ResetCount == 1");
            AssertEqual("1", snap.ExtraFields["JbdAA_ResetCount"], "JBD 0xAA ExtraFields ResetCount");
            AssertEqual((ushort)0x0000, snap.RawRegisters["Jbd00_Chip"], "JBD 0x00 Chip == 0x0000");
            AssertEqual("TI (0x0000)", snap.ExtraFields["Jbd00_ChipScheme"], "JBD 0x00 ChipScheme");

            AssertDoubleEqual(56.00, snap.CVVoltage.Value, 0.01, "JBD 0xFA 0x0000+32 CVVoltage");
            AssertDoubleEqual(42.00, snap.CutoffVoltage.Value, 0.01, "JBD 0xFA 0x0000+32 CutoffVoltage");
            AssertDoubleEqual(350.0, snap.MaxChargeCurrent.Value, 0.1, "JBD 0xFA 0x0000+32 MaxChargeCurrent");
            AssertDoubleEqual(400.0, snap.MaxDischargeCurrent.Value, 0.1, "JBD 0xFA 0x0000+32 MaxDischargeCurrent");
            AssertTrue(snap.RawBitmaps.ContainsKey("JbdFA_FuncConfig"), "JBD 0xFA 0x0000+32 FuncConfig");
            AssertTrue(snap.RawBitmaps.ContainsKey("JbdFA_NtcMask"), "JBD 0xFA 0x0000+32 NtcMask");
            AssertEqual("DGJBD", snap.ManufacturerName, "JBD 0xFA 0x0038 ManufacturerName");
            AssertEqual("SN2026110500123", snap.SerialNumber, "JBD 0xFA 0x0058 SerialNumber");

            // 0xFA 0x0048+16 BmsCode
            MasterPollRequest req0048 = codec.BuildReadParamRequest(0x0048, 16);
            byte[] resp0048 = InvokeSlaveQuery(slave, req0048.FrameBytes, model, 1);
            MasterTelemetrySnapshot snap0048 = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req0048, resp0048, resp0048.Length, snap0048).Success, "JBD 0xFA 0x0048 decoded");
            AssertEqual("JBD-BMS-V12-PROT", snap0048.ExtraFields["JbdFA_BmsCode"], "JBD 0xFA 0x0048 BmsCode");

            // Multi-NTC (4 NTCs) check on 0x03
            byte[] ntc4Data = new byte[23 + 4 * 2];
            ntc4Data[0] = 0x14; ntc4Data[1] = 0xA0; // 52.80V
            ntc4Data[19] = 85;  // SOC 85%
            ntc4Data[20] = 0x03;
            ntc4Data[21] = 16;
            ntc4Data[22] = 4;   // 4 NTCs
            ushort[] ntcKs = new ushort[] { 2981, 2996, 3011, 3036 }; // 25.0, 26.5, 28.0, 30.5 C
            for (int i = 0; i < 4; i++)
            {
                ntc4Data[23 + i * 2] = (byte)(ntcKs[i] >> 8);
                ntc4Data[24 + i * 2] = (byte)(ntcKs[i] & 0xFF);
            }
            byte[] ntc4Resp = JbdChecksum.BuildResponse(0x03, 0x00, ntc4Data);
            MasterTelemetrySnapshot ntc4Snap = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(codec.BuildPollRequest(1, 0, PollProfile.Standard), ntc4Resp, ntc4Resp.Length, ntc4Snap).Success, "JBD 4-NTC 0x03 decoded");
            AssertEqual(4, ntc4Snap.TemperaturesC.Length, "JBD 4-NTC array length == 4");
            AssertEqual("25.0", ntc4Snap.ExtraFields["Ntc1_C"], "JBD Ntc1_C");
            AssertEqual("26.5", ntc4Snap.ExtraFields["Ntc2_C"], "JBD Ntc2_C");
            AssertEqual("28.0", ntc4Snap.ExtraFields["Ntc3_C"], "JBD Ntc3_C");
            AssertEqual("30.5", ntc4Snap.ExtraFields["Ntc4_C"], "JBD Ntc4_C");
            AssertDoubleEqual(27.5, ntc4Snap.Temperature.Value, 0.1, "JBD 4-NTC avg temperature");

            // 2. End-to-end 4-byte CALLBACK_ID (0xAA, 0xBB, 0xCC, 0xDD) via MasterPollingEngine + FakeLoopbackTransport
            byte[] cbBytes = new byte[] { 0xAA, 0xBB, 0xCC, 0xDD };
            MasterPollingEngine cbEngine = new MasterPollingEngine();
            FakeLoopbackTransport cbTransport = new FakeLoopbackTransport();
            cbTransport.ResponseHandler = delegate(byte[] tx)
            {
                byte[] resp;
                string info;
                if (slave.TryProcessQuery(tx, tx.Length, model, false, 1, out resp, out info) && resp != null)
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(1, resp) };
                }
                return null;
            };
            MasterPollRequest cbReq = new MasterPollRequest
            {
                TargetId = 1,
                PollPhase = 0,
                TotalPhases = 1,
                FunctionCode = 0x03,
                RequestTag = "CMD=0x03+CB",
                FrameBytes = JbdChecksum.BuildRequest(0xA5, 0x03, new byte[0], cbBytes)
            };
            PollTransaction cbTx = cbEngine.ExecuteTransaction(cbTransport, codec, cbReq);
            AssertEqual(PollTransactionStatus.Completed, cbTx.Status, "JBD CALLBACK_ID tx Completed");
            AssertEqual("AABBCCDD", cbEngine.GetSnapshotCopy().ExtraFields["JbdCallbackId"], "JbdCallbackId == AABBCCDD");
            CaptureRecord[] cbRecords = cbEngine.CaptureBuffer.SnapshotAll();
            int busNoiseCount = 0;
            for (int i = 0; i < cbRecords.Length; i++)
            {
                if (cbRecords[i].Kind == CaptureRecordKind.BusNoise) busNoiseCount++;
            }
            AssertEqual(0, busNoiseCount, "JBD CALLBACK_ID produces 0 BusNoise records");

            // 3. 0x03 short frame (without 9B alarm tail)
            byte[] short03Data = new byte[23 + 2 * 2];
            short03Data[0] = 0x14; short03Data[1] = 0xA0; // 52.80V
            short03Data[19] = 77;
            short03Data[20] = 0x03;
            short03Data[21] = 16;
            short03Data[22] = 2;
            short03Data[23] = (byte)(2981 >> 8); short03Data[24] = (byte)(2981 & 0xFF);
            short03Data[25] = (byte)(2981 >> 8); short03Data[26] = (byte)(2981 & 0xFF);
            byte[] short03Resp = JbdChecksum.BuildResponse(0x03, 0x00, short03Data);
            MasterPollRequest req03 = codec.BuildPollRequest(1, 0, PollProfile.Standard);

            MasterTelemetrySnapshot freshShortSnap = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req03, short03Resp, short03Resp.Length, freshShortSnap).Success, "JBD short 0x03 on fresh snapshot decoded");
            AssertFalse(freshShortSnap.WarnSingleOverVolt.HasValue, "Fresh short 0x03 WarnSingleOverVolt == null");
            AssertFalse(freshShortSnap.WarnSingleUnderVolt.HasValue, "Fresh short 0x03 WarnSingleUnderVolt == null");
            AssertFalse(freshShortSnap.WarnGlobalOverVolt.HasValue, "Fresh short 0x03 WarnGlobalOverVolt == null");
            AssertFalse(freshShortSnap.WarnGlobalUnderVolt.HasValue, "Fresh short 0x03 WarnGlobalUnderVolt == null");
            AssertFalse(freshShortSnap.WarnOverCurrent.HasValue, "Fresh short 0x03 WarnOverCurrent == null");
            AssertFalse(freshShortSnap.WarnHighTemp.HasValue, "Fresh short 0x03 WarnHighTemp == null");
            AssertFalse(freshShortSnap.WarnLowTemp.HasValue, "Fresh short 0x03 WarnLowTemp == null");
            AssertFalse(freshShortSnap.WarnVoltDiff.HasValue, "Fresh short 0x03 WarnVoltDiff == null");
            AssertFalse(freshShortSnap.WarnLowCapacity.HasValue, "Fresh short 0x03 WarnLowCapacity == null");

            // Prior 0x03 with alarms -> subsequent short 0x03 without alarm tail clears Warn* to false
            BmsDataModel alarmModel = new BmsDataModel
            {
                Voltage = 53.00,
                SOC = 80.0,
                WarnSingleOverVolt = true,
                WarnVoltDiff = true,
                WarnHighTemp = true
            };
            byte[] alarm03Resp = InvokeSlaveQuery(slave, req03.FrameBytes, alarmModel, 1);
            MasterTelemetrySnapshot clearSnap = new MasterTelemetrySnapshot();
            AssertTrue(codec.DecodeResponse(req03, alarm03Resp, alarm03Resp.Length, clearSnap).Success, "JBD alarm 0x03 decoded");
            AssertEqual(true, clearSnap.WarnSingleOverVolt.Value, "JBD prior 0x03 WarnSingleOverVolt == true");
            AssertEqual(true, clearSnap.WarnVoltDiff.Value, "JBD prior 0x03 WarnVoltDiff == true");
            AssertTrue(clearSnap.RawBitmaps.ContainsKey("Jbd03_Alarm"), "JBD prior 0x03 Jbd03_Alarm present");

            AssertTrue(codec.DecodeResponse(req03, short03Resp, short03Resp.Length, clearSnap).Success, "JBD subsequent short 0x03 decoded");
            AssertEqual(false, clearSnap.WarnSingleOverVolt.Value, "JBD short 0x03 clears WarnSingleOverVolt to false");
            AssertEqual(false, clearSnap.WarnSingleUnderVolt.Value, "JBD short 0x03 clears WarnSingleUnderVolt to false");
            AssertEqual(false, clearSnap.WarnGlobalOverVolt.Value, "JBD short 0x03 clears WarnGlobalOverVolt to false");
            AssertEqual(false, clearSnap.WarnGlobalUnderVolt.Value, "JBD short 0x03 clears WarnGlobalUnderVolt to false");
            AssertEqual(false, clearSnap.WarnOverCurrent.Value, "JBD short 0x03 clears WarnOverCurrent to false");
            AssertEqual(false, clearSnap.WarnHighTemp.Value, "JBD short 0x03 clears WarnHighTemp to false");
            AssertEqual(false, clearSnap.WarnLowTemp.Value, "JBD short 0x03 clears WarnLowTemp to false");
            AssertEqual(false, clearSnap.WarnVoltDiff.Value, "JBD short 0x03 clears WarnVoltDiff to false");
            AssertEqual(false, clearSnap.WarnLowCapacity.Value, "JBD short 0x03 clears WarnLowCapacity to false");
            AssertFalse(clearSnap.RawBitmaps.ContainsKey("Jbd03_Alarm"), "JBD short 0x03 removes Jbd03_Alarm");

            // 4. 0x84 exception response (status == 0x84)
            MasterTelemetrySnapshot snap84 = engine.GetSnapshotCopy();
            long framesBefore84 = snap84.SuccessfulFrames;
            FakeLoopbackTransport ex84Transport = new FakeLoopbackTransport();
            ex84Transport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, JbdChecksum.BuildResponse(0x03, 0x84, new byte[0])) };
            };
            PollTransaction tx84 = engine.ExecuteTransaction(ex84Transport, codec, req03);
            AssertEqual(PollTransactionStatus.ExceptionResponse, tx84.Status, "JBD 0x84 returns ExceptionResponse");
            AssertTrue(tx84.DecodedSummary != null && tx84.DecodedSummary.Contains("修改工厂密码失败"), "JBD 0x84 summary mentions 修改工厂密码失败");
            MasterTelemetrySnapshot after84 = engine.GetSnapshotCopy();
            AssertEqual(framesBefore84, after84.SuccessfulFrames, "JBD 0x84 does not increment SuccessfulFrames");
            AssertEqual(1L, after84.ExceptionFrames, "JBD 0x84 increments ExceptionFrames");
            AssertDoubleEqual(52.40, after84.Voltage.Value, 0.01, "JBD 0x84 preserves Voltage");
            AssertEqual("SN2026110500123", after84.SerialNumber, "JBD 0x84 preserves SerialNumber");

            // 5. 0x00 TX echo rejection: echo DD A5 00 00 00 00 77 (and DD A5 00 00 FF FF 77) before real 0x00 response
            MasterPollRequest req00 = codec.BuildPollRequest(1, 4, PollProfile.Full);
            AssertEqual((byte)0x00, req00.FunctionCode, "JBD Full phase 4 == 0x00");
            byte[] real00Resp = InvokeSlaveQuery(slave, req00.FrameBytes, model, 1);

            byte[][] echoVariants = new byte[][]
            {
                new byte[] { 0xDD, 0xA5, 0x00, 0x00, 0x00, 0x00, 0x77 },
                new byte[] { 0xDD, 0xA5, 0x00, 0x00, 0xFF, 0xFF, 0x77 }
            };
            for (int v = 0; v < echoVariants.Length; v++)
            {
                MasterPollingEngine echo00Engine = new MasterPollingEngine();
                FakeLoopbackTransport echo00Transport = new FakeLoopbackTransport();
                byte[] echoBytes = echoVariants[v];
                echo00Transport.ResponseHandler = delegate(byte[] tx)
                {
                    return new List<ScheduledChunk>
                    {
                        new ScheduledChunk(1, echoBytes),
                        new ScheduledChunk(2, real00Resp)
                    };
                };
                MasterPollRequest req00Variant = new MasterPollRequest
                {
                    TargetId = 1,
                    PollPhase = 4,
                    TotalPhases = 8,
                    FunctionCode = 0x00,
                    RequestTag = "CMD=0x00",
                    FrameBytes = (byte[])echoBytes.Clone()
                };
                PollTransaction echo00Tx = echo00Engine.ExecuteTransaction(echo00Transport, codec, req00Variant);
                AssertEqual(PollTransactionStatus.Completed, echo00Tx.Status, "JBD 0x00 skips echo variant " + v + " and completes");
                MasterTelemetrySnapshot echo00Snap = echo00Engine.GetSnapshotCopy();
                AssertEqual((ushort)0x0000, echo00Snap.RawRegisters["Jbd00_Chip"], "JBD 0x00 echo variant " + v + " decoded real chip");
                AssertEqual("TI (0x0000)", echo00Snap.ExtraFields["Jbd00_ChipScheme"], "JBD 0x00 echo variant " + v + " decoded real scheme");
            }
        }

        private static void Suite4_SmartScanner_PylontechAndJbd_EchoSlowPacketRtnAndCancel()
        {
            MasterPollingEngine engine = new MasterPollingEngine();
            BmsDataModel model = new BmsDataModel { Voltage = 53.00, Current = 10.0, SOC = 80.0 };

            // 1. Pylontech Smart Scanner
            PylontechMasterCodec pylonCodec = new PylontechMasterCodec();
            PylontechAsciiHandler pylonSlave = new PylontechAsciiHandler();

            byte[] pylonDefaultIds = pylonCodec.GetScanAddressCandidates();
            AssertEqual(14, pylonDefaultIds.Length, "Pylon default scan candidates == 14");
            for (int i = 0; i < pylonDefaultIds.Length; i++)
            {
                AssertEqual((byte)(i + 2), pylonDefaultIds[i], "Pylon default candidate " + i);
                AssertTrue(pylonDefaultIds[i] <= 15, "Pylon default candidate <= 15");
            }

            byte[] pylonExtStatic = PylontechMasterCodec.GetExtendedScanAddressCandidates();
            AssertEqual(21, pylonExtStatic.Length, "Pylon static extended scan candidates == 21");
            pylonCodec.UseExtendedScanAddresses = true;
            byte[] pylonExtIds = pylonCodec.GetScanAddressCandidates();
            AssertEqual(21, pylonExtIds.Length, "Pylon UseExtendedScanAddresses == 21");
            byte[] expectedExtTail = new byte[] { 0x12, 0x22, 0x32, 0x42, 0x52, 0x62, 0x72 };
            for (int i = 0; i < expectedExtTail.Length; i++)
            {
                AssertEqual(expectedExtTail[i], pylonExtIds[14 + i], "Pylon extended candidate " + (14 + i));
            }
            pylonCodec.UseExtendedScanAddresses = false;

            // Echo -> 0 packs
            FakeLoopbackTransport pylonEchoTransport = new FakeLoopbackTransport();
            pylonEchoTransport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, (byte[])tx.Clone()) };
            };
            AssertEqual(0, engine.RunScan(pylonEchoTransport, pylonCodec, null, null, null, 15).Count, "Pylon echo -> 0 packs");

            // RTN != "00" -> 0 packs
            FakeLoopbackTransport pylonRtnTransport = new FakeLoopbackTransport();
            pylonRtnTransport.ResponseHandler = delegate(byte[] tx)
            {
                string adrHex = Encoding.ASCII.GetString(tx, 3, 2);
                return new List<ScheduledChunk> { new ScheduledChunk(1, BuildPylonFrame("20" + adrHex + "46040000")) };
            };
            AssertEqual(0, engine.RunScan(pylonRtnTransport, pylonCodec, null, null, null, 15).Count, "Pylon RTN!=00 -> 0 packs");

            // Slow/late packet from 0x02 arriving during 0x03 probe -> 0 ghost ID
            byte[] probe02Tx = pylonCodec.BuildPollRequest(2, 0, PollProfile.Standard).FrameBytes;
            byte[] late02Resp = InvokeSlaveQuery(pylonSlave, probe02Tx, model, 2);
            FakeLoopbackTransport pylonLateTransport = new FakeLoopbackTransport();
            pylonLateTransport.ResponseHandler = delegate(byte[] tx)
            {
                string adrHex = Encoding.ASCII.GetString(tx, 3, 2);
                if (adrHex == "03")
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(1, late02Resp) };
                }
                return null;
            };
            AssertEqual(0, engine.RunScan(pylonLateTransport, pylonCodec, null, null, null, 15).Count, "Pylon slow/late packet from 0x02 during 0x03 probe -> 0 ghost ID");

            // Valid packs [2, 5] -> [2, 5]
            FakeLoopbackTransport pylonValidTransport = new FakeLoopbackTransport();
            pylonValidTransport.ResponseHandler = delegate(byte[] tx)
            {
                string adrHex = Encoding.ASCII.GetString(tx, 3, 2);
                if (adrHex != "02" && adrHex != "05") return null;
                byte target = byte.Parse(adrHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                byte[] resp;
                string info;
                if (pylonSlave.TryProcessQuery(tx, tx.Length, model, false, target, out resp, out info) && resp != null)
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(1, resp) };
                }
                return null;
            };
            List<byte> pylonFound = engine.RunScan(pylonValidTransport, pylonCodec, null, null, null, 15);
            AssertEqual(2, pylonFound.Count, "Pylon valid packs count == 2");
            AssertEqual((byte)2, pylonFound[0], "Pylon found ID 2");
            AssertEqual((byte)5, pylonFound[1], "Pylon found ID 5");

            // Cancel stops immediately
            FakeLoopbackTransport pylonCancelTransport = new FakeLoopbackTransport();
            int pylonProbes = 0;
            pylonCancelTransport.ResponseHandler = delegate(byte[] tx) { pylonProbes++; return null; };
            List<byte> pylonCancelled = engine.RunScan(pylonCancelTransport, pylonCodec, delegate() { return pylonProbes < 2; }, null, null, 15);
            AssertEqual(0, pylonCancelled.Count, "Pylon cancelled scan -> 0 packs");
            AssertTrue(pylonProbes <= 2, "Pylon cancel stopped immediately (probes=" + pylonProbes + ")");

            // 2. JBD Smart Scanner
            JbdMasterCodec jbdCodec = new JbdMasterCodec();
            JbdBinaryHandler jbdSlave = new JbdBinaryHandler();

            byte[] jbdIds = jbdCodec.GetScanAddressCandidates();
            AssertEqual(1, jbdIds.Length, "JBD single candidate count == 1");
            AssertEqual((byte)1, jbdIds[0], "JBD single candidate == 1");

            // Echo -> 0 packs
            FakeLoopbackTransport jbdEchoTransport = new FakeLoopbackTransport();
            jbdEchoTransport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, (byte[])tx.Clone()) };
            };
            AssertEqual(0, engine.RunScan(jbdEchoTransport, jbdCodec, null, null, null, 15).Count, "JBD echo -> 0 packs");

            // status=0x80 -> 0 packs
            FakeLoopbackTransport jbdErrTransport = new FakeLoopbackTransport();
            jbdErrTransport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, JbdChecksum.BuildResponse(0x03, 0x80, new byte[0])) };
            };
            AssertEqual(0, engine.RunScan(jbdErrTransport, jbdCodec, null, null, null, 15).Count, "JBD status=0x80 -> 0 packs");

            // Wrong CMD response -> 0 packs
            FakeLoopbackTransport jbdWrongCmdTransport = new FakeLoopbackTransport();
            jbdWrongCmdTransport.ResponseHandler = delegate(byte[] tx)
            {
                return new List<ScheduledChunk> { new ScheduledChunk(1, JbdChecksum.BuildResponse(0x04, 0x00, new byte[] { 0x0C, 0xE4 })) };
            };
            AssertEqual(0, engine.RunScan(jbdWrongCmdTransport, jbdCodec, null, null, null, 15).Count, "JBD wrong CMD response -> 0 packs");

            // Valid 0x03 -> [1]
            FakeLoopbackTransport jbdValidTransport = new FakeLoopbackTransport();
            jbdValidTransport.ResponseHandler = delegate(byte[] tx)
            {
                byte[] resp;
                string info;
                if (jbdSlave.TryProcessQuery(tx, tx.Length, model, false, 1, out resp, out info) && resp != null)
                {
                    return new List<ScheduledChunk> { new ScheduledChunk(1, resp) };
                }
                return null;
            };
            List<byte> jbdFound = engine.RunScan(jbdValidTransport, jbdCodec, null, null, null, 20);
            AssertEqual(1, jbdFound.Count, "JBD valid 0x03 scan -> 1 pack");
            AssertEqual((byte)1, jbdFound[0], "JBD valid 0x03 scan -> ID 1");

            // Cancel stops immediately
            FakeLoopbackTransport jbdCancelTransport = new FakeLoopbackTransport();
            int jbdProbes = 0;
            jbdCancelTransport.ResponseHandler = delegate(byte[] tx) { jbdProbes++; return null; };
            List<byte> jbdCancelled = engine.RunScan(jbdCancelTransport, jbdCodec, delegate() { return false; }, null, null, 15);
            AssertEqual(0, jbdCancelled.Count, "JBD cancelled scan -> 0 packs");
            AssertEqual(0, jbdProbes, "JBD cancel stopped immediately before probe");
        }

        private static void AssertContains(string text, string expected, string msg)
        {
            if (text == null || text.IndexOf(expected, StringComparison.Ordinal) < 0)
                throw new Exception(string.Format("AssertContains failed ({0}): missing '{1}'", msg, expected));
        }

        private static void AssertNotContains(string text, string unexpected, string msg)
        {
            if (text != null && text.IndexOf(unexpected, StringComparison.Ordinal) >= 0)
                throw new Exception(string.Format("AssertNotContains failed ({0}): unexpected '{1}'", msg, unexpected));
        }

        private static string BytesToSpacedHex(byte[] data)
        {
            return BitConverter.ToString(data).Replace("-", " ");
        }

        private static void Suite5_ProtocolDissector_AntiHijack_And_ContextInjection()
        {
            // 1. Growatt 8B read (01 03 00 01 00 23 CRC) is NEVER hijacked by Voltronic
            byte[] grwRead = BuildModbusRead(1, 0x03, 0x0001, 0x0023);
            string grwFromVoltronicLog = ProtocolDissector.DissectLogLine("TX: " + BytesToSpacedHex(grwRead), "VOLTRONIC (Modbus 4B)");
            AssertContains(grwFromVoltronicLog, "GROWATT", "Growatt 0x0001+35 log under VOLTRONIC must identify as GROWATT");
            AssertNotContains(grwFromVoltronicLog, "VOLTRONIC", "Growatt 0x0001+35 must not be hijacked by VOLTRONIC");
            AssertContains(grwFromVoltronicLog, "0x0001", "Growatt 0x0001+35 shows 0x0001");
            AssertContains(grwFromVoltronicLog, "35 个寄存器", "Growatt 0x0001+35 shows 35 registers");

            string grwRaw = ProtocolDissector.DissectFrame(grwRead, null);
            AssertContains(grwRaw, "GROWATT", "Growatt 0x0001+35 raw frame identifies as GROWATT");
            AssertNotContains(grwRaw, "VOLTRONIC", "Growatt 0x0001+35 raw frame never hijacked by VOLTRONIC");

            // 2. CVTE 0x0011 read (01 03 00 11 00 0F CRC) is NEVER hijacked by Voltronic
            byte[] cvteRead = BuildModbusRead(1, 0x03, 0x0011, 0x000F);
            string cvteEmptyCtx = ProtocolDissector.DissectLogLine("TX: " + BytesToSpacedHex(cvteRead), "");
            AssertContains(cvteEmptyCtx, "CVTE", "CVTE 0x0011+15 identifies as CVTE");
            AssertNotContains(cvteEmptyCtx, "VOLTRONIC", "CVTE 0x0011+15 never hijacked by VOLTRONIC");
            AssertContains(cvteEmptyCtx, "0x0011", "CVTE 0x0011+15 shows 0x0011");
            AssertContains(cvteEmptyCtx, "15 个寄存器", "CVTE 0x0011+15 shows 15 registers");

            string cvteUnderGrw = ProtocolDissector.DissectLogLine("TX: " + BytesToSpacedHex(cvteRead), "GROWATT (Modbus RTU)");
            AssertContains(cvteUnderGrw, "CVTE", "CVTE 0x0011+15 under GROWATT still identifies as CVTE");
            AssertNotContains(cvteUnderGrw, "VOLTRONIC", "CVTE 0x0011+15 under GROWATT never hijacked by VOLTRONIC");

            // 3. Voltronic 1-reg 4B RX (0x0074 = 0x00C0 and 0xC000) via DissectCaptureRecord and DissectLogLine
            byte[] rx00C0 = BuildVoltronicReadResponse(1, new ushort[] { 0x00C0 });
            byte[] rxC000 = BuildVoltronicReadResponse(1, new ushort[] { 0xC000 });

            CaptureRecord rec00C0 = new CaptureRecord
            {
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "VOLTRONIC (Modbus 4B)",
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0074,
                RequestRegisterCount = 1,
                RawBytes = rx00C0
            };
            string rep00C0 = ProtocolDissector.DissectCaptureRecord(rec00C0);
            AssertContains(rep00C0, "Voltronic 双字节长度头", "Voltronic 1-reg 0x00C0 CaptureRecord header");
            AssertContains(rep00C0, "共 1 个 16-bit 寄存器字", "Voltronic 1-reg 0x00C0 register count");
            AssertContains(rep00C0, "0x0074", "Voltronic 1-reg 0x00C0 addr 0x0074");
            AssertContains(rep00C0, "0x00C0", "Voltronic 1-reg 0x00C0 raw value");
            AssertContains(rep00C0, "充放状态字: 0xC0", "Voltronic 1-reg 0x00C0 semantic");
            AssertContains(rep00C0, "放使能(Bit6)", "Voltronic 1-reg 0x00C0 Bit6");
            AssertContains(rep00C0, "充使能(Bit7)", "Voltronic 1-reg 0x00C0 Bit7");

            CaptureRecord recC000 = new CaptureRecord
            {
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "VOLTRONIC (Modbus 4B)",
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0074,
                RequestRegisterCount = 1,
                RawBytes = rxC000
            };
            string repC000 = ProtocolDissector.DissectCaptureRecord(recC000);
            AssertContains(repC000, "Voltronic 双字节长度头", "Voltronic 1-reg 0xC000 CaptureRecord header");
            AssertContains(repC000, "0x0074", "Voltronic 1-reg 0xC000 addr 0x0074");
            AssertContains(repC000, "0xC000", "Voltronic 1-reg 0xC000 raw value");
            AssertContains(repC000, "充放状态字: [高位偏移] 0xC0", "Voltronic 1-reg 0xC000 HighByteShifted tag");
            AssertContains(repC000, "放使能(Bit6)", "Voltronic 1-reg 0xC000 Bit6");
            AssertContains(repC000, "充使能(Bit7)", "Voltronic 1-reg 0xC000 Bit7");

            string log00C0 = "RX: " + BytesToSpacedHex(rx00C0) + " [VOLTRONIC 0x0074 应答]";
            string repLog00C0 = ProtocolDissector.DissectLogLine(log00C0, "VOLTRONIC (Modbus 4B)");
            AssertContains(repLog00C0, "Voltronic 双字节长度头", "Voltronic 1-reg 0x00C0 DissectLogLine header");
            AssertContains(repLog00C0, "0x0074", "Voltronic 1-reg 0x00C0 DissectLogLine addr");
            AssertContains(repLog00C0, "充放状态字: 0xC0", "Voltronic 1-reg 0x00C0 DissectLogLine semantic");
            AssertContains(repLog00C0, "放使能(Bit6)", "Voltronic 1-reg 0x00C0 DissectLogLine Bit6");
            AssertContains(repLog00C0, "充使能(Bit7)", "Voltronic 1-reg 0x00C0 DissectLogLine Bit7");

            string logC000 = "RX: " + BytesToSpacedHex(rxC000) + " [VOLTRONIC 0x0074 应答]";
            string repLogC000 = ProtocolDissector.DissectLogLine(logC000, "VOLTRONIC (Modbus 4B)");
            AssertContains(repLogC000, "Voltronic 双字节长度头", "Voltronic 1-reg 0xC000 DissectLogLine header");
            AssertContains(repLogC000, "[高位偏移] 0xC0", "Voltronic 1-reg 0xC000 DissectLogLine HighByteShifted");
            AssertContains(repLogC000, "放使能(Bit6)", "Voltronic 1-reg 0xC000 DissectLogLine Bit6");
            AssertContains(repLogC000, "充使能(Bit7)", "Voltronic 1-reg 0xC000 DissectLogLine Bit7");

            string logNoAddr = ProtocolDissector.DissectLogLine("RX: " + BytesToSpacedHex(rx00C0), "VOLTRONIC (Modbus 4B)");
            AssertContains(logNoAddr, "Voltronic 双字节长度头", "Voltronic 1-reg RX without addr still uses 4B header");
            AssertNotContains(logNoAddr, "读取数量", "Voltronic 1-reg RX must not be misread as 0x03 request");

            // 4. Voltronic 10-reg 0x0026 temperature block via DissectCaptureRecord maps to 0x0026..0x002F (NOT 0x0060)
            ushort[] tempRegs = new ushort[] { 2982, 2992, 3002, 3012, 3022, 3032, 3042, 3052, 3062, 3072 };
            byte[] rx0026 = BuildVoltronicReadResponse(1, tempRegs);
            CaptureRecord rec0026 = new CaptureRecord
            {
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "VOLTRONIC (Modbus 4B)",
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0026,
                RequestRegisterCount = 10,
                RawBytes = rx0026
            };
            string rep0026 = ProtocolDissector.DissectCaptureRecord(rec0026);
            AssertContains(rep0026, "0x0026", "Voltronic 10-reg 0x0026 start addr");
            AssertContains(rep0026, "0x002F", "Voltronic 10-reg 0x002F end addr");
            AssertContains(rep0026, "温度 #1:", "Voltronic 10-reg Temp #1");
            AssertContains(rep0026, "温度 #10:", "Voltronic 10-reg Temp #10");
            AssertNotContains(rep0026, "0x0060", "Voltronic 0x0026 must not map to 0x0060");
            AssertNotContains(rep0026, "总压OV", "Voltronic 0x0026 must not decode alarm matrix");
            AssertNotContains(rep0026, "系统故障", "Voltronic 0x0026 must not decode system fault");

            CaptureRecord rec0026TxCtx = new CaptureRecord
            {
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "VOLTRONIC (Modbus 4B)",
                TxContextBytes = BuildModbusRead(1, 0x03, 0x0026, 10),
                RawBytes = rx0026
            };
            string rep0026TxCtx = ProtocolDissector.DissectCaptureRecord(rec0026TxCtx);
            AssertContains(rep0026TxCtx, "0x0026", "Voltronic TxContextBytes injects 0x0026");
            AssertContains(rep0026TxCtx, "温度 #10:", "Voltronic TxContextBytes decodes Temp #10");
            AssertNotContains(rep0026TxCtx, "0x0060", "Voltronic TxContextBytes prevents 0x0060 collision");

            // 5. RxTimeout CaptureRecord with empty/null RawBytes handles gracefully and prints timing/error info
            TransactionTiming timeoutTiming = new TransactionTiming
            {
                TxWireMs = 8.33,
                RttTotalMs = 150.25,
                TFirstRawMs = 150.25,
                TTurnaroundEstMs = 0.0,
                TFrameMs = 0.0,
                HasResponse = false
            };
            CaptureRecord timeoutNull = new CaptureRecord
            {
                IsTx = false,
                Kind = CaptureRecordKind.RxTimeout,
                ProtocolName = "CVTE (Modbus RTU)",
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0020,
                RequestRegisterCount = 12,
                TxContextBytes = BuildModbusRead(1, 0x03, 0x0020, 12),
                RawBytes = null,
                Timing = timeoutTiming,
                Summary = "RX 超时",
                ErrorReason = "从机超时未应答 (150ms)"
            };
            string repTimeoutNull = ProtocolDissector.DissectCaptureRecord(timeoutNull);
            AssertContains(repTimeoutNull, "RxTimeout", "RxTimeout null shows kind");
            AssertContains(repTimeoutNull, "0 Bytes", "RxTimeout null shows 0 Bytes");
            AssertContains(repTimeoutNull, "RTT=150.25ms", "RxTimeout null shows timing");
            AssertContains(repTimeoutNull, "从机超时未应答 (150ms)", "RxTimeout null shows error reason");
            AssertContains(repTimeoutNull, "关联请求", "RxTimeout null shows TxContextBytes");
            AssertContains(repTimeoutNull, "无可解析的原始字节流", "RxTimeout null shows empty notice");

            timeoutNull.RawBytes = new byte[0];
            string repTimeoutEmpty = ProtocolDissector.DissectCaptureRecord(timeoutNull);
            AssertContains(repTimeoutEmpty, "RxTimeout", "RxTimeout empty shows kind");
            AssertContains(repTimeoutEmpty, "RTT=150.25ms", "RxTimeout empty shows timing");
            AssertContains(repTimeoutEmpty, "从机超时未应答 (150ms)", "RxTimeout empty shows error reason");
            AssertContains(ProtocolDissector.DissectCaptureRecord(null), "未选中有效抓包记录", "Null CaptureRecord handled");

            // 6. FrameAnatomyInspector delegates match ProtocolDissector
            AssertEqual(repLog00C0, FrameAnatomyInspector.DissectLogLine(log00C0, "VOLTRONIC (Modbus 4B)"), "FrameAnatomyInspector.DissectLogLine matches ProtocolDissector");
            string widthSample = "温度#1: 25.0 °C ✓✕•";
            AssertEqual(ProtocolDissector.GetDisplayWidth(widthSample), FrameAnatomyInspector.GetDisplayWidth(widthSample), "FrameAnatomyInspector.GetDisplayWidth matches ProtocolDissector");
            AssertEqual(2, FrameAnatomyInspector.GetCharDisplayWidth('温'), "CJK char width == 2");
            AssertEqual(1, FrameAnatomyInspector.GetCharDisplayWidth('A'), "ASCII char width == 1");
        }

        private static void Suite5_ProtocolDissector_Modbus10_And_BitfieldExpansions()
        {
            // 1. Growatt 0x10 handshake request (11B) & ACK (8B showing written register count, NOT 写入数值)
            byte[] grwReq = BuildModbusWriteMultiple(1, 0x0013, new ushort[] { 0x0000 });
            AssertEqual(11, grwReq.Length, "Growatt 0x10 handshake request is 11B");
            string repGrwReq = ProtocolDissector.DissectFrame(grwReq, new DissectContext { IsTx = true });
            AssertContains(repGrwReq, "GROWATT", "Growatt 0x10 request identifies as GROWATT");
            AssertContains(repGrwReq, "0x10 (写多个寄存器请求)", "Growatt 0x10 request function");
            AssertContains(repGrwReq, "0x0013", "Growatt 0x10 request address");
            AssertContains(repGrwReq, "写入数量: 1 寄存器 (2 Bytes)", "Growatt 0x10 request count");
            AssertContains(repGrwReq, "系统状态字: 0x0000 (模式:软起)", "Growatt 0x10 request semantic");

            GrowattModbusHandler grwSlave = new GrowattModbusHandler();
            byte[] grwAck = InvokeSlaveQuery(grwSlave, grwReq, new BmsDataModel(), 1);
            AssertEqual(8, grwAck.Length, "Growatt 0x10 ACK is 8B");
            string repGrwAck = ProtocolDissector.DissectFrame(grwAck, new DissectContext { ProtocolName = "GROWATT (Modbus RTU)", IsTx = false });
            AssertContains(repGrwAck, "0x10 (写多个寄存器 ACK)", "Growatt 0x10 ACK function");
            AssertContains(repGrwAck, "0x0013", "Growatt 0x10 ACK address");
            AssertContains(repGrwAck, "写入数量 (Reg Cnt ) : 1 个寄存器 (2 Bytes)", "Growatt 0x10 ACK shows written register count");
            AssertNotContains(repGrwAck, "写入数值", "Growatt 0x10 ACK must NOT show 写入数值");

            // 2. CVTE 0x10 0x00C8 write request
            byte[] cvteReq = BuildModbusWriteMultiple(1, 0x00C8, new ushort[] { 0x0001 });
            string repCvteReq = ProtocolDissector.DissectFrame(cvteReq, null);
            AssertContains(repCvteReq, "CVTE", "CVTE 0x10 0x00C8 identifies as CVTE");
            AssertContains(repCvteReq, "0x10 (写多个寄存器请求)", "CVTE 0x10 0x00C8 function");
            AssertContains(repCvteReq, "0x00C8", "CVTE 0x10 0x00C8 address");
            AssertContains(repCvteReq, "切从机缓存/OTA控制: 0x0001", "CVTE 0x10 0x00C8 semantic");

            // 3. Bitfield expansions: CVTE 0x0020, 0x0027, 0x0028 (H5: Bit6 is 保留, NOT 低电量)
            string cvte0020 = ProtocolRegisterMaps.FormatModbusRegisterSemantic("CVTE", 0x03, 0x0020, 0x1066, (short)0x1066);
            AssertEqual("运行状态字: 0x1066 (模式:充电|错误有效(Bit2)|放使能(Bit5)|充使能(Bit6)|强充(Bit12))", cvte0020, "CVTE 0x0020 bitfield");

            string cvte0027 = ProtocolRegisterMaps.FormatModbusRegisterSemantic("CVTE", 0x03, 0x0027, 0x01C1, (short)0x01C1);
            AssertEqual("故障保护字: 0x01C1 (过压(Bit0)|系统故障(压差)(Bit6)|系统故障(Bit7)|软起失败(Bit8))", cvte0027, "CVTE 0x0027 bitfield");

            string cvte0028Mix = ProtocolRegisterMaps.FormatModbusRegisterSemantic("CVTE", 0x03, 0x0028, 0x0041, (short)0x0041);
            AssertEqual("警告状态字: 0x0041 (过压(Bit0)|保留(Bit6))", cvte0028Mix, "CVTE 0x0028 Bit0+Bit6");
            AssertNotContains(cvte0028Mix, "低电量", "CVTE H5: 0x0028 Bit6 must not be 低电量");

            string cvte0028Bit6 = ProtocolRegisterMaps.FormatModbusRegisterSemantic("CVTE", 0x03, 0x0028, 0x0040, (short)0x0040);
            AssertEqual("警告状态字: 0x0040 (保留(Bit6))", cvte0028Bit6, "CVTE H5: 0x0028 Bit6 is 保留");
            AssertNotContains(cvte0028Bit6, "低电量", "CVTE H5: 0x0040 must not contain 低电量");

            // 4. Growatt 0x0013, 0x0014, 0x0022 (chemistry LFP/NCM/LTO)
            string grw0013 = ProtocolRegisterMaps.FormatModbusRegisterSemantic("GROWATT", 0x03, 0x0013, 0x006A, (short)0x006A);
            AssertEqual("系统状态字: 0x006A (模式:充电|均衡(Bit3)|放使能(Bit5)|充使能(Bit6))", grw0013, "Growatt 0x0013 bitfield");

            string grw0014 = ProtocolRegisterMaps.FormatModbusRegisterSemantic("GROWATT", 0x03, 0x0014, 0x0403, (short)0x0403);
            AssertEqual("故障保护字: 0x0403 (过流(Bit0)|短路(Bit1)|压差过大(Bit10))", grw0014, "Growatt 0x0014 bitfield");

            string grw0022Lfp = ProtocolRegisterMaps.FormatModbusRegisterSemantic("GROWATT", 0x03, 0x0022, 0x0001, (short)0x0001);
            AssertEqual("警告字[LFP]: 0x0001 (单体OV(Bit0))", grw0022Lfp, "Growatt 0x0022 LFP");

            string grw0022Ncm = ProtocolRegisterMaps.FormatModbusRegisterSemantic("GROWATT", 0x03, 0x0022, 0x6000, (short)0x6000);
            AssertEqual("警告字[NCM]: 0x2000 (低电量(Bit13))", grw0022Ncm, "Growatt 0x0022 NCM");

            string grw0022Lto = ProtocolRegisterMaps.FormatModbusRegisterSemantic("GROWATT", 0x03, 0x0022, 0x8000, unchecked((short)0x8000));
            AssertEqual("警告字[LTO]: 0x0000 (无告警)", grw0022Lto, "Growatt 0x0022 LTO");

            // 5. Voltronic 0x0060..0x0069 (including 0x00F0 system fault) and 0x0074 (including 0xC000)
            AssertEqual("总压OV: 系统故障 (0xF0)", ProtocolRegisterMaps.FormatModbusRegisterSemantic("VOLTRONIC", 0x03, 0x0060, 0x00F0, 0x00F0), "Voltronic 0x0060 0xF0");
            AssertEqual("总压UV: 欠压/低温 (0x01)", ProtocolRegisterMaps.FormatModbusRegisterSemantic("VOLTRONIC", 0x03, 0x0061, 0x0001, 0x0001), "Voltronic 0x0061 0x01");
            AssertEqual("单体OV: 过压/过流/高温 (0x02)", ProtocolRegisterMaps.FormatModbusRegisterSemantic("VOLTRONIC", 0x03, 0x0062, 0x0002, 0x0002), "Voltronic 0x0062 0x02");
            AssertEqual("MOS温: 正常 (0x00)", ProtocolRegisterMaps.FormatModbusRegisterSemantic("VOLTRONIC", 0x03, 0x0069, 0x0000, 0x0000), "Voltronic 0x0069 0x00");

            byte[] volt60Resp = BuildVoltronicReadResponse(1, new ushort[] { 0x00F0, 0x0001, 0x0002, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000, 0x0000 });
            string repVolt60 = ProtocolDissector.DissectCaptureRecord(new CaptureRecord
            {
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "VOLTRONIC (Modbus 4B)",
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0060,
                RequestRegisterCount = 10,
                RawBytes = volt60Resp
            });
            AssertContains(repVolt60, "总压OV: 系统故障 (0xF0)", "Voltronic 0x0060..0x0069 frame 0xF0");
            AssertContains(repVolt60, "MOS温: 正常 (0x00)", "Voltronic 0x0060..0x0069 frame 0x0069");

            AssertEqual("充放状态字: 0xC0 (放使能(Bit6)|充使能(Bit7))", ProtocolRegisterMaps.FormatVoltronic0074Bits(0x00C0), "Voltronic 0x0074 0x00C0");
            AssertEqual("充放状态字: [高位偏移] 0xC0 (放使能(Bit6)|充使能(Bit7))", ProtocolRegisterMaps.FormatVoltronic0074Bits(0xC000), "Voltronic 0x0074 0xC000");
            AssertEqual("充放状态字: 0x28 (满充请求(Bit3)|强充(Bit5))", ProtocolRegisterMaps.FormatVoltronic0074Bits(0x0028), "Voltronic 0x0074 0x0028");

            // 6. Shengyang 0x1005..0x1007, 0xFFFF unsigned invalid vs signed collision warning, and 0x11 dynamic '*' product info
            AssertEqual("告警字: 0x0801 (单体OV(Bit0)|低SOC(Bit11))",
                ProtocolRegisterMaps.FormatModbusRegisterSemantic("SHENGYANG", 0x04, 0x1005, 0x0801, 0x0801), "SY 0x1005");
            AssertEqual("保护字: 0x0011 (单体OV(Bit0)|短路(Bit4))",
                ProtocolRegisterMaps.FormatModbusRegisterSemantic("SHENGYANG", 0x04, 0x1006, 0x0011, 0x0011), "SY 0x1006");
            AssertEqual("故障状态字: 0x1F03 (系统故障(Bit0)|温感故障(Bit1)|充电中(Bit8)|放电中(Bit9)|充MOS开(Bit10)|放MOS开(Bit11)|充电限流开(Bit12))",
                ProtocolRegisterMaps.FormatModbusRegisterSemantic("SHENGYANG", 0x04, 0x1007, 0x1F03, 0x1F03), "SY 0x1007");

            AssertEqual("电池总电压: 无效值 (0xFFFF)",
                ProtocolRegisterMaps.FormatModbusRegisterSemantic("SHENGYANG", 0x04, 0x1000, 0xFFFF, -1), "SY 0x1000 0xFFFF unsigned invalid");
            AssertEqual("充放电电流: -0.01 A [警告: 0xFFFF无效哨兵碰撞]",
                ProtocolRegisterMaps.FormatModbusRegisterSemantic("SHENGYANG", 0x04, 0x1001, 0xFFFF, -1), "SY 0x1001 0xFFFF signed collision");
            AssertEqual("电芯平均温度: -0.1 °C [警告: 0xFFFF无效哨兵碰撞]",
                ProtocolRegisterMaps.FormatModbusRegisterSemantic("SHENGYANG", 0x04, 0x1003, 0xFFFF, -1), "SY 0x1003 0xFFFF signed collision");

            byte[] sy11Req = new byte[] { 0x01, 0x11, 0xC0, 0x2C };
            string repSy11Req = ProtocolDissector.DissectFrame(sy11Req, new DissectContext { IsTx = true });
            AssertContains(repSy11Req, "SHENGYANG", "SY 0x11 req protocol");
            AssertContains(repSy11Req, "0x11 (读设备/产品信息)", "SY 0x11 req description");

            byte[] dynPayload = new byte[34];
            byte[] modelBytes = Encoding.ASCII.GetBytes("SY-LFP");
            Array.Copy(modelBytes, 0, dynPayload, 0, 6);
            dynPayload[6] = 0x2A;
            dynPayload[7] = 0x02;
            dynPayload[8] = 0x2A;
            dynPayload[9] = 0x2A;
            dynPayload[10] = 0x01;
            dynPayload[11] = 0x05;
            dynPayload[12] = 0x2A;
            byte[] snBytes = Encoding.ASCII.GetBytes("SN20BYTES_1234567890");
            Array.Copy(snBytes, 0, dynPayload, 13, 20);
            dynPayload[33] = 0x2A;
            byte[] dynBody = new byte[3 + dynPayload.Length];
            dynBody[0] = 1;
            dynBody[1] = 0x11;
            dynBody[2] = (byte)dynPayload.Length;
            Array.Copy(dynPayload, 0, dynBody, 3, dynPayload.Length);
            byte[] dynFrame = BuildModbusArbitrary(dynBody);

            string repSy11Resp = ProtocolDissector.DissectFrame(dynFrame, new DissectContext { IsTx = false });
            AssertContains(repSy11Resp, "SHENGYANG", "SY 0x11 dyn resp protocol");
            AssertContains(repSy11Resp, "0x11 (读产品信息应答", "SY 0x11 dyn resp header");
            AssertContains(repSy11Resp, "SY-LFP", "SY 0x11 dyn resp model");
            AssertContains(repSy11Resp, "V2.2A", "SY 0x11 dyn resp SW with embedded 0x2A");
            AssertContains(repSy11Resp, "V1.05", "SY 0x11 dyn resp HW");
            AssertContains(repSy11Resp, "SN20BYTES_1234567890", "SY 0x11 dyn resp SN");
        }

        private static string DissectPylonSlaveExchange(PylontechAsciiHandler slave, BmsDataModel model, string reqBody, byte cid2)
        {
            byte[] tx = BuildPylonFrame(reqBody);
            byte[] rx = InvokeSlaveQuery(slave, tx, model, 2);
            CaptureRecord rec = new CaptureRecord
            {
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "PYLONTECH (RS485 ASCII)",
                RequestFunctionCode = cid2,
                TxContextBytes = tx,
                RawBytes = rx
            };
            return ProtocolDissector.DissectCaptureRecord(rec);
        }

        private static void Suite5_ProtocolDissector_PylontechV36_FullInfo_And_Rtn()
        {
            PylontechAsciiHandler slave = new PylontechAsciiHandler();
            BmsDataModel model = new BmsDataModel();
            model.Voltage = 53.12;
            model.Current = 25.00;
            model.Temperature = 27.5;
            model.SOC = 85.0;
            model.SOH = 98.0;
            model.RemainingCapacity = 51.8;
            model.FullCapacity = 74.0;
            model.MaxChargeCurrent = 60.0;
            model.MaxDischargeCurrent = 80.0;
            model.CVVoltage = 56.40;
            model.CutoffVoltage = 42.50;
            model.CycleCount = 123;
            model.CellCount = 16;
            model.CellImbalanceMv = 40;
            model.StatusChargeEnable = true;
            model.StatusDischargeEnable = true;
            model.StatusForceCharge = true;
            model.StatusFullCharge = true;

            // 1. LCHKSUM / LENID pass & fail detection
            string rep61Pass = DissectPylonSlaveExchange(slave, model, "200246610000", 0x61);
            AssertContains(rep61Pass, "[CHKSUM校验] : ✓ 校验通过 (PASS)", "Pylon 61H CHKSUM PASS");
            AssertContains(rep61Pass, "[LCHKSUM校验]: ✓ 长度校验通过 (PASS)", "Pylon 61H LCHKSUM PASS");

            byte[] badLchk = BuildPylonFrame("200246001000");
            string repBadLchk = ProtocolDissector.DissectFrame(badLchk, new DissectContext { IsTx = false });
            AssertContains(repBadLchk, "[CHKSUM校验] : ✓ 校验通过 (PASS)", "Bad LCHKSUM outer CHKSUM PASS");
            AssertContains(repBadLchk, "[LCHKSUM校验]: ✕ 长度校验失败 (FAIL)", "Bad LCHKSUM FAIL");

            byte[] lenMismatch = BuildPylonFrame("20024661E002");
            string repLenMismatch = ProtocolDissector.DissectFrame(lenMismatch, new DissectContext { IsTx = false });
            AssertContains(repLenMismatch, "[LCHKSUM校验]: ✕ 长度校验失败 (FAIL)", "LENID mismatch FAIL");

            byte[] valid61 = InvokeSlaveQuery(slave, BuildPylonFrame("200246610000"), model, 2);
            byte[] badChk = (byte[])valid61.Clone();
            badChk[badChk.Length - 2] = (byte)(badChk[badChk.Length - 2] == '0' ? '1' : '0');
            string repBadChk = ProtocolDissector.DissectFrame(badChk, new DissectContext { IsTx = false });
            AssertContains(repBadChk, "[CHKSUM校验] : ✕ 校验错误 (FAIL)", "Bad outer CHKSUM FAIL");

            // 2. CID2 descriptions for 4FH, 51H, 93H, 96H (and 60H-64H, 42H, 44H, 47H, 92H)
            string[] allCid2 = new string[] { "4F", "51", "93", "96", "60", "61", "62", "63", "64", "42", "44", "47", "92" };
            for (int i = 0; i < allCid2.Length; i++)
            {
                AssertTrue(ProtocolRegisterMaps.IsKnownPylonCid2(allCid2[i]), "IsKnownPylonCid2(" + allCid2[i] + ")");
                string desc = ProtocolRegisterMaps.GetPylonCid2Description(allCid2[i]);
                AssertContains(desc, "CID2=" + allCid2[i] + "H (", "GetPylonCid2Description(" + allCid2[i] + ")");
            }
            AssertContains(ProtocolDissector.DissectFrame(BuildPylonFrame("2002464F0000"), new DissectContext { IsTx = true }), "CID2=4FH (读通信协议版本号)", "4FH TX CID2");
            AssertContains(ProtocolDissector.DissectFrame(BuildPylonFrame("200246510000"), new DissectContext { IsTx = true }), "CID2=51H (读电池厂商信息)", "51H TX CID2");
            AssertContains(ProtocolDissector.DissectFrame(BuildPylonFrame("20024693E00202"), new DissectContext { IsTx = true }), "CID2=93H (读单包电池序列号)", "93H TX CID2");
            AssertContains(ProtocolDissector.DissectFrame(BuildPylonFrame("20024696E00202"), new DissectContext { IsTx = true }), "CID2=96H (读单包固件版本号)", "96H TX CID2");

            // 3. RTN error descriptions (01, 02, 03, 04, 05, 06, 90, 91)
            string[] rtns = new string[] { "01", "02", "03", "04", "05", "06", "90", "91" };
            string[] rtnKeywords = new string[] { "VER版本错", "CHKSUM校验错", "LCHKSUM长度校验错", "CID2无效", "命令格式错", "数据无效", "ADR地址错", "内部通信错" };
            for (int i = 0; i < rtns.Length; i++)
            {
                string rtnDesc = ProtocolRegisterMaps.GetPylonRtnDescription(rtns[i]);
                AssertContains(rtnDesc, "RTN=" + rtns[i] + "H", "RTN=" + rtns[i] + " code");
                AssertContains(rtnDesc, rtnKeywords[i], "RTN=" + rtns[i] + " keyword");

                byte[] errFrame = BuildPylonFrame("200246" + rtns[i] + "0000");
                string errRep = ProtocolDissector.DissectCaptureRecord(new CaptureRecord
                {
                    IsTx = false,
                    Kind = CaptureRecordKind.RxException,
                    ProtocolName = "PYLONTECH (RS485 ASCII)",
                    RequestFunctionCode = 0x61,
                    RawBytes = errFrame
                });
                AssertContains(errRep, "RTN=" + rtns[i] + "H (" + rtnKeywords[i] + ")", "DissectCaptureRecord RTN=" + rtns[i]);
            }

            // 4. Full INFO expansion via DissectCaptureRecord for all 13 commands
            // 60H
            string rep60 = DissectPylonSlaveExchange(slave, model, "200246600000", 0x60);
            AssertContains(rep60, "PYLON 60H 载荷解析", "60H table");
            AssertContains(rep60, "Force_L / Pylon", "60H model/mfg");
            AssertContains(rep60, "PYLON20260817001", "60H barcode");

            // 61H (0.01A H1 positive & negative)
            AssertContains(rep61Pass, "PYLON 61H 载荷解析", "61H table");
            AssertContains(rep61Pass, "系统总电流(H1)", "61H H1 label");
            AssertContains(rep61Pass, "25.00 A (0.01A精度, 原始=2500)", "61H +25.00A H1");

            BmsDataModel negModel = new BmsDataModel { Voltage = 52.00, Current = -25.00, Temperature = 25.0, SOC = 60.0, SOH = 95.0 };
            string rep61Neg = DissectPylonSlaveExchange(slave, negModel, "200246610000", 0x61);
            AssertContains(rep61Neg, "-25.00 A (0.01A精度, 原始=-2500)", "61H -25.00A H1");

            // 62H (Alarm2 Bit7 = 单芯温差一致性 H2)
            byte[] rx62Golden = BuildPylonFrame("20024600800800900008");
            string rep62 = ProtocolDissector.DissectCaptureRecord(new CaptureRecord
            {
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "PYLONTECH (RS485 ASCII)",
                RequestFunctionCode = 0x62,
                RawBytes = rx62Golden
            });
            AssertContains(rep62, "PYLON 62H 载荷解析", "62H table");
            AssertContains(rep62, "内部通信错(Bit4)", "62H Alarm2 Bit4");
            AssertContains(rep62, "单芯温差一致性(Bit7)", "62H H2 Alarm2 Bit7");
            AssertContains(rep62, "系统故障(Bit3)", "62H Protect2 Bit3");
            AssertEqual("0x90 (内部通信错(Bit4)|单芯温差一致性(Bit7))", ProtocolRegisterMaps.FormatPylon62Alarm2(0x90), "62H FormatPylon62Alarm2(0x90)");

            // 63H
            string rep63 = DissectPylonSlaveExchange(slave, model, "200246630000", 0x63);
            AssertContains(rep63, "PYLON 63H 载荷解析", "63H table");
            AssertContains(rep63, "充=60.0A 放=80.0A", "63H limits");
            AssertContains(rep63, "满充(Bit4)|强充(Bit5)|放使能(Bit6)|充使能(Bit7)", "63H status");

            // 42H (standard 16-bit UserDef=0x02 and UserDef=0x04 24-bit >65.535Ah)
            string rep42Ext = DissectPylonSlaveExchange(slave, model, "20024642E00202", 0x42);
            AssertContains(rep42Ext, "PYLON 42H 载荷解析", "42H ext table");
            AssertContains(rep42Ext, "电芯电压 (16串)", "42H 16S cells");
            AssertContains(rep42Ext, "UserDef=0x04", "42H UserDef=0x04");
            AssertContains(rep42Ext, "24b扩展容量(剩/满)", "42H 24-bit ext cap row");
            AssertContains(rep42Ext, "51.800 Ah / 74.000 Ah", "42H 24-bit ext cap values");

            BmsDataModel smallCapModel = new BmsDataModel { RemainingCapacity = 30.5, FullCapacity = 50.0, CellCount = 16 };
            string rep42Std = DissectPylonSlaveExchange(slave, smallCapModel, "20024642E00202", 0x42);
            AssertContains(rep42Std, "16b容量(剩/满)", "42H 16-bit std cap row");
            AssertContains(rep42Std, "30.500 Ah / 50.000 Ah", "42H 16-bit std cap values");

            // 44H (Status1..3)
            BmsDataModel st44Model = new BmsDataModel { Current = 15.0, ProtOverVolt = true, WarnOverCurrent = true, CellCount = 16 };
            string rep44 = DissectPylonSlaveExchange(slave, st44Model, "20024644E00202", 0x44);
            AssertContains(rep44, "PYLON 44H 载荷解析", "44H table");
            AssertContains(rep44, "Status1 (保护字)", "44H Status1 row");
            AssertContains(rep44, "过压保护(Bit0)", "44H Status1 OverVolt");
            AssertContains(rep44, "Status2 (使能字)", "44H Status2 row");
            AssertContains(rep44, "放使能(Bit2)|有效标志(Bit3)", "44H Status2 flags");
            AssertContains(rep44, "Status3 (充放态)", "44H Status3 row");
            AssertContains(rep44, "充电中(Bit7)", "44H Status3 charging");

            // 47H
            string rep47 = DissectPylonSlaveExchange(slave, model, "200246470000", 0x47);
            AssertContains(rep47, "PYLON 47H 载荷解析", "47H table");
            AssertContains(rep47, "单体过压门限(mV)", "47H item 1");
            AssertContains(rep47, "最大放电电流(A)", "47H item 12");
            AssertContains(rep47, "-80.0 A", "47H item 12 signed value");

            // 51H
            string rep51 = DissectPylonSlaveExchange(slave, model, "200246510000", 0x51);
            AssertContains(rep51, "PYLON 51H 载荷解析", "51H table");
            AssertContains(rep51, "Force_L / V1.0", "51H model/fw");
            AssertContains(rep51, "Pylon", "51H manufacturer");

            // 92H (signed MaxDisI & Bit4/Bit3)
            string rep92 = DissectPylonSlaveExchange(slave, model, "20024692E00202", 0x92);
            AssertContains(rep92, "PYLON 92H 载荷解析", "92H table");
            AssertContains(rep92, "放=-80.0 A (有符号)", "92H signed MaxDisI");
            AssertContains(rep92, "满充(Bit3)|强充1(Bit5)|放使能(Bit6)|充使能(Bit7)", "92H Bit3 status");

            string info92Bit4 = "02DC50A6040258FCE018";
            int lchk92 = (~(((info92Bit4.Length >> 8) & 0x0F) + ((info92Bit4.Length >> 4) & 0x0F) + (info92Bit4.Length & 0x0F)) + 1) & 0x0F;
            byte[] rx92Bit4 = BuildPylonFrame(string.Format("20024600{0:X1}{1:X3}{2}", lchk92, info92Bit4.Length, info92Bit4));
            string rep92Bit4 = ProtocolDissector.DissectCaptureRecord(new CaptureRecord
            {
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "PYLONTECH (RS485 ASCII)",
                RequestFunctionCode = 0x92,
                RawBytes = rx92Bit4
            });
            AssertContains(rep92Bit4, "满充(Bit3)|强充2(Bit4)", "92H Bit4+Bit3 status");

            // 93H
            string rep93 = DissectPylonSlaveExchange(slave, model, "20024693E00202", 0x93);
            AssertContains(rep93, "PYLON 93H 载荷解析", "93H table");
            AssertContains(rep93, "0x02 / PYLON20260817001", "93H serial");

            // 96H
            string rep96 = DissectPylonSlaveExchange(slave, model, "20024696E00202", 0x96);
            AssertContains(rep96, "PYLON 96H 载荷解析", "96H table");
            AssertContains(rep96, "0x02 / V1.0 / 000100", "96H firmware");

            // 64H & 4FH (slave returns LENGTH=0000; verify frame dissection + BuildPylonInfoRows direct mapping)
            string rep64 = DissectPylonSlaveExchange(slave, model, "200246640000", 0x64);
            AssertContains(rep64, "RTN=00H (正常应答)", "64H response RTN=00");
            AssertContains(rep64, "0x0000", "64H response LENGTH=0000");

            string rep4F = DissectPylonSlaveExchange(slave, model, "0002464F0000", 0x4F);
            AssertContains(rep4F, "协议版本号 (V20)", "4FH response VER=V20");
            AssertContains(rep4F, "RTN=00H (正常应答)", "4FH response RTN=00");

            List<string[]> rows64 = ProtocolRegisterMaps.BuildPylonInfoRows("64", "20", "");
            AssertEqual(1, rows64.Count, "BuildPylonInfoRows 64H row count");
            AssertEqual("关机控制应答", rows64[0][0], "BuildPylonInfoRows 64H key");
            AssertEqual("OK", rows64[0][1], "BuildPylonInfoRows 64H val");

            List<string[]> rows4F = ProtocolRegisterMaps.BuildPylonInfoRows("4F", "20", "");
            AssertEqual(1, rows4F.Count, "BuildPylonInfoRows 4FH row count");
            AssertEqual("协议版本", rows4F[0][0], "BuildPylonInfoRows 4FH key");
            AssertEqual("V20", rows4F[0][1], "BuildPylonInfoRows 4FH val");
        }

        private static string DissectJbdSlaveExchange(JbdBinaryHandler slave, BmsDataModel model, byte rw, byte cmd, byte[] payload, byte[] callbackId, ushort startAddr, ushort regCnt)
        {
            byte[] tx = JbdChecksum.BuildRequest(rw, cmd, payload, callbackId);
            byte[] rx = InvokeSlaveQuery(slave, tx, model, 1);
            CaptureRecord rec = new CaptureRecord
            {
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "JBD (RS485/UART V12)",
                RequestFunctionCode = cmd,
                RequestStartAddress = startAddr,
                RequestRegisterCount = regCnt,
                TxContextBytes = tx,
                RawBytes = rx
            };
            return ProtocolDissector.DissectCaptureRecord(rec);
        }

        private static void Suite5_ProtocolDissector_JbdV12_Fixes_And_Payloads()
        {
            JbdBinaryHandler slave = new JbdBinaryHandler();
            BmsDataModel model = new BmsDataModel();
            model.Voltage = 52.40;
            model.Current = 15.0;
            model.Temperature = 27.5;
            model.SOC = 80.0;
            model.RemainingCapacity = 45.0;
            model.FullCapacity = 50.0;
            model.MaxChargeCurrent = 60.0;
            model.MaxDischargeCurrent = 80.0;
            model.CVVoltage = 56.00;
            model.CutoffVoltage = 42.00;
            model.CycleCount = 88;
            model.CellCount = 16;
            model.CellImbalanceMv = 64;
            model.StatusChargeEnable = true;
            model.StatusDischargeEnable = true;
            model.StatusBalancing = true;
            model.WarnSingleOverVolt = true;
            model.WarnVoltDiff = true;

            // 1. 0x06 (蓝牙密码配对), 0x07 (修改蓝牙密码), 0x84 (修改工厂密码失败)
            string rep06Req = ProtocolDissector.DissectFrame(JbdChecksum.BuildRequest(0x5A, 0x06, new byte[] { 0x31, 0x32, 0x33, 0x34 }), new DissectContext { IsTx = true });
            AssertContains(rep06Req, "0x06 (蓝牙密码配对)", "JBD 0x06 request description");

            string rep07Req = ProtocolDissector.DissectFrame(JbdChecksum.BuildRequest(0x5A, 0x07, new byte[] { 0x35, 0x36, 0x37, 0x38 }), new DissectContext { IsTx = true });
            AssertContains(rep07Req, "0x07 (修改蓝牙密码)", "JBD 0x07 request description");

            string rep84Resp = ProtocolDissector.DissectFrame(JbdChecksum.BuildResponse(0x0B, 0x84, new byte[0]), new DissectContext { IsTx = false });
            AssertContains(rep84Resp, "0x0B (修改工厂密码响应)", "JBD 0x0B response description");
            AssertContains(rep84Resp, "0x84 (错误: 修改工厂密码失败)", "JBD 0x84 status description");

            // 2. 0x5A 0xFB MOS control request payload (YY=0x00/0x01/0x03/0x0A, XX=0x00/0x01)
            byte[] yys = new byte[] { 0x00, 0x01, 0x03, 0x0A };
            string[] yyLabels = new string[] { "放电MOS", "充电MOS", "预放电MOS", "全部MOS(充+放)" };
            for (int yi = 0; yi < yys.Length; yi++)
            {
                for (byte xx = 0; xx <= 1; xx++)
                {
                    byte[] fbReq = JbdChecksum.BuildRequest(0x5A, 0xFB, new byte[] { yys[yi], xx });
                    string fbRep = ProtocolDissector.DissectFrame(fbReq, new DissectContext { IsTx = true });
                    AssertContains(fbRep, "0xFB 控制载荷", "JBD 0xFB payload label");
                    AssertContains(fbRep, string.Format("YY=0x{0:X2} ({1})", yys[yi], yyLabels[yi]), "JBD 0xFB target " + yyLabels[yi]);
                    string actStr = xx == 0x00 ? "开启(解除软件锁)" : "关闭(软件锁死)";
                    AssertContains(fbRep, string.Format("XX=0x{0:X2} ({1})", xx, actStr), "JBD 0xFB action " + actStr);
                }
            }

            // 3. 0x03 full decode + 9B alarm/extCap/balCurr tail + CALLBACK_ID
            byte[] cbId = new byte[] { 0xAA, 0xBB, 0xCC, 0xDD };
            string rep03 = DissectJbdSlaveExchange(slave, model, 0xA5, 0x03, new byte[0], cbId, 0, 0);
            AssertContains(rep03, "CALLBACK", "JBD 0x03 CALLBACK row");
            AssertContains(rep03, "AA BB CC DD", "JBD 0x03 CALLBACK bytes");
            AssertContains(rep03, "0x03 状态遥测属性", "JBD 0x03 payload table");
            AssertContains(rep03, "52.40 V", "JBD 0x03 voltage");
            AssertContains(rep03, "环境湿度", "JBD 0x03 9B tail humidity");
            AssertContains(rep03, "告警状态字 (Alarm)", "JBD 0x03 9B tail alarm");
            AssertContains(rep03, "单体OV(Bit0)", "JBD 0x03 9B tail WarnSingleOverVolt");
            AssertContains(rep03, "压差大(Bit10)", "JBD 0x03 9B tail WarnVoltDiff");
            AssertContains(rep03, "尾部满充容量", "JBD 0x03 9B tail extFullCap");
            AssertContains(rep03, "尾部剩余容量", "JBD 0x03 9B tail extRemCap");
            AssertContains(rep03, "均衡电流", "JBD 0x03 9B tail balCurr");

            // 4. 0x04 cells, 0x05 HW version, 0xAA 12 protection counters, 0x00 chip scheme, 0xFA params/ASCII, 0xF6 cell IR
            string rep04 = DissectJbdSlaveExchange(slave, model, 0xA5, 0x04, new byte[0], null, 0, 0);
            AssertContains(rep04, "0x04 电芯电压", "JBD 0x04 table");
            AssertContains(rep04, "Cell #1", "JBD 0x04 Cell #1");
            AssertContains(rep04, "Cell #16", "JBD 0x04 Cell #16");

            string rep05 = DissectJbdSlaveExchange(slave, model, 0xA5, 0x05, new byte[0], null, 0, 0);
            AssertContains(rep05, "硬件型号 ASCII: JBD-UP16S012-V12", "JBD 0x05 HW version");

            string repAA = DissectJbdSlaveExchange(slave, model, 0xA5, 0xAA, new byte[0], null, 0, 0);
            AssertContains(repAA, "0xAA 保护历史统计", "JBD 0xAA table");
            for (int i = 0; i < ProtocolRegisterMaps.JbdAaCounterNames.Length; i++)
            {
                AssertContains(repAA, ProtocolRegisterMaps.JbdAaCounterNames[i], "JBD 0xAA counter " + i);
            }

            string rep00 = DissectJbdSlaveExchange(slave, model, 0xA5, 0x00, new byte[0], null, 0, 0);
            AssertContains(rep00, "芯片方案: TI 方案 (0x0000)", "JBD 0x00 TI chip scheme");

            string repFaParams = DissectJbdSlaveExchange(slave, model, 0xA5, 0xFA, new byte[] { 0x00, 0x00, 32 }, null, 0x0000, 32);
            AssertContains(repFaParams, "0xFA 配置参数", "JBD 0xFA numeric table");
            AssertContains(repFaParams, "Param 0x0000", "JBD 0xFA Param 0x0000");

            string repFa38 = DissectJbdSlaveExchange(slave, model, 0xA5, 0xFA, new byte[] { 0x00, 0x38, 16 }, null, 0x0038, 16);
            AssertContains(repFa38, "0xFA 字符串 (0x0038): DGJBD", "JBD 0xFA 0x0038 ASCII");

            string repFa48 = DissectJbdSlaveExchange(slave, model, 0xA5, 0xFA, new byte[] { 0x00, 0x48, 16 }, null, 0x0048, 16);
            AssertContains(repFa48, "0xFA 字符串 (0x0048): JBD-BMS-V12-PROT", "JBD 0xFA 0x0048 ASCII");

            string repFa58 = DissectJbdSlaveExchange(slave, model, 0xA5, 0xFA, new byte[] { 0x00, 0x58, 16 }, null, 0x0058, 16);
            AssertContains(repFa58, "0xFA 字符串 (0x0058): SN2026110500123", "JBD 0xFA 0x0058 ASCII");

            string repF6Read = DissectJbdSlaveExchange(slave, model, 0xA5, 0xF6, new byte[0], null, 0, 0);
            AssertContains(repF6Read, "0xF6 电芯内阻", "JBD 0xF6 table");
            AssertContains(repF6Read, "Cell #1 内阻", "JBD 0xF6 Cell #1 IR");
            AssertContains(repF6Read, "Cell #16 内阻", "JBD 0xF6 Cell #16 IR");
            AssertContains(repF6Read, "mΩ", "JBD 0xF6 unit mΩ");

            string repF6WriteAck = ProtocolDissector.DissectFrame(JbdChecksum.BuildResponse(0xF6, 0x00, new byte[0]), new DissectContext { IsTx = false });
            AssertContains(repF6WriteAck, "0xF6 写电芯内阻确认 OK", "JBD 0xF6 write ACK");
        }

        private sealed class StrictJsonValidator
        {
            private readonly string _s;
            private int _pos;

            public StrictJsonValidator(string s)
            {
                _s = s ?? "";
                _pos = 0;
            }

            public void Validate()
            {
                SkipWhitespace();
                ParseValue();
                SkipWhitespace();
                if (_pos != _s.Length)
                    throw new Exception("Unexpected trailing JSON content at index " + _pos);
            }

            private void SkipWhitespace()
            {
                while (_pos < _s.Length)
                {
                    char c = _s[_pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n') _pos++;
                    else break;
                }
            }

            private void ParseValue()
            {
                SkipWhitespace();
                if (_pos >= _s.Length) throw new Exception("Unexpected end of JSON");
                char c = _s[_pos];
                if (c == '{') ParseObject();
                else if (c == '[') ParseArray();
                else if (c == '"') ParseString();
                else if (c == 't') ExpectLiteral("true");
                else if (c == 'f') ExpectLiteral("false");
                else if (c == 'n') ExpectLiteral("null");
                else if (c == '-' || (c >= '0' && c <= '9')) ParseNumber();
                else throw new Exception("Invalid JSON token '" + c + "' at index " + _pos);
            }

            private void ExpectLiteral(string lit)
            {
                if (_pos + lit.Length > _s.Length || string.CompareOrdinal(_s, _pos, lit, 0, lit.Length) != 0)
                    throw new Exception("Expected '" + lit + "' at index " + _pos);
                _pos += lit.Length;
            }

            private void ParseObject()
            {
                _pos++;
                SkipWhitespace();
                if (_pos < _s.Length && _s[_pos] == '}') { _pos++; return; }
                while (true)
                {
                    SkipWhitespace();
                    if (_pos >= _s.Length || _s[_pos] != '"')
                        throw new Exception("Expected object key string at index " + _pos);
                    ParseString();
                    SkipWhitespace();
                    if (_pos >= _s.Length || _s[_pos] != ':')
                        throw new Exception("Expected ':' after object key at index " + _pos);
                    _pos++;
                    ParseValue();
                    SkipWhitespace();
                    if (_pos < _s.Length && _s[_pos] == ',') { _pos++; continue; }
                    if (_pos < _s.Length && _s[_pos] == '}') { _pos++; return; }
                    throw new Exception("Expected ',' or '}' in object at index " + _pos);
                }
            }

            private void ParseArray()
            {
                _pos++;
                SkipWhitespace();
                if (_pos < _s.Length && _s[_pos] == ']') { _pos++; return; }
                while (true)
                {
                    ParseValue();
                    SkipWhitespace();
                    if (_pos < _s.Length && _s[_pos] == ',') { _pos++; continue; }
                    if (_pos < _s.Length && _s[_pos] == ']') { _pos++; return; }
                    throw new Exception("Expected ',' or ']' in array at index " + _pos);
                }
            }

            private void ParseString()
            {
                _pos++;
                while (_pos < _s.Length)
                {
                    char c = _s[_pos++];
                    if (c == '"') return;
                    if (c < 0x20)
                        throw new Exception("Unescaped control char 0x" + ((int)c).ToString("X2") + " in JSON string at index " + (_pos - 1));
                    if (c == '\\')
                    {
                        if (_pos >= _s.Length) throw new Exception("Unterminated escape in JSON string");
                        char esc = _s[_pos++];
                        if (esc == '"' || esc == '\\' || esc == '/' || esc == 'b' || esc == 'f' || esc == 'n' || esc == 'r' || esc == 't')
                            continue;
                        if (esc == 'u')
                        {
                            if (_pos + 4 > _s.Length) throw new Exception("Incomplete \\u escape in JSON string");
                            for (int i = 0; i < 4; i++)
                            {
                                char h = _s[_pos++];
                                bool isHex = (h >= '0' && h <= '9') || (h >= 'a' && h <= 'f') || (h >= 'A' && h <= 'F');
                                if (!isHex) throw new Exception("Invalid hex digit in \\u escape at index " + (_pos - 1));
                            }
                            continue;
                        }
                        throw new Exception("Invalid escape '\\" + esc + "' in JSON string");
                    }
                }
                throw new Exception("Unterminated JSON string");
            }

            private void ParseNumber()
            {
                int start = _pos;
                if (_s[_pos] == '-') _pos++;
                if (_pos >= _s.Length) throw new Exception("Incomplete JSON number at index " + start);
                if (_s[_pos] == '0')
                {
                    _pos++;
                }
                else if (_s[_pos] >= '1' && _s[_pos] <= '9')
                {
                    while (_pos < _s.Length && _s[_pos] >= '0' && _s[_pos] <= '9') _pos++;
                }
                else
                {
                    throw new Exception("Invalid JSON number at index " + start);
                }
                if (_pos < _s.Length && _s[_pos] == '.')
                {
                    _pos++;
                    if (_pos >= _s.Length || _s[_pos] < '0' || _s[_pos] > '9')
                        throw new Exception("Invalid JSON fraction at index " + _pos);
                    while (_pos < _s.Length && _s[_pos] >= '0' && _s[_pos] <= '9') _pos++;
                }
                if (_pos < _s.Length && (_s[_pos] == 'e' || _s[_pos] == 'E'))
                {
                    _pos++;
                    if (_pos < _s.Length && (_s[_pos] == '+' || _s[_pos] == '-')) _pos++;
                    if (_pos >= _s.Length || _s[_pos] < '0' || _s[_pos] > '9')
                        throw new Exception("Invalid JSON exponent at index " + _pos);
                    while (_pos < _s.Length && _s[_pos] >= '0' && _s[_pos] <= '9') _pos++;
                }
            }
        }

        private static void Suite5_CaptureReportExporter_MdCsvJson_AndZeroFakeDefaults()
        {
            MasterTelemetrySnapshot snap = new MasterTelemetrySnapshot();
            snap.ProtocolName = "CVTE (Modbus RTU)";
            snap.TargetId = 1;
            snap.SuccessfulFrames = 10;
            snap.ExceptionFrames = 1;
            snap.Voltage = 53.20;
            snap.Current = -12.34;
            snap.SOC = 82.5;
            snap.CellCount = 4;
            snap.CellVoltagesMv = new ushort[] { 3310, 3325, 3305, 3330 };
            snap.TemperaturesC = new double[] { 25.5, 27.0 };
            snap.CVVoltage = double.NaN;
            snap.CutoffVoltage = double.PositiveInfinity;
            snap.RawRegisters["REG_0020"] = 0x1066;
            snap.RawBitmaps["STATUS_0020"] = "Charge|Discharge";
            snap.ExtraFields["EscapedNote"] = "Line1\nLine2\t\"Quote\"\\Slash\x01";

            LatencyStatistics stats = new LatencyStatistics();
            stats.Record(new TransactionTiming { TxWireMs = 0.83, RttTotalMs = 15.20, TFirstRawMs = 10.10, TTurnaroundEstMs = 9.27, TFrameMs = 5.10, HasResponse = true });
            stats.Record(new TransactionTiming { TxWireMs = 0.83, RttTotalMs = 25.40, TFirstRawMs = 18.00, TTurnaroundEstMs = 17.17, TFrameMs = 7.40, HasResponse = true });
            LatencyStatsSnapshot lat = stats.GetSnapshot();

            CaptureRecord txRec = new CaptureRecord
            {
                SequenceId = 1,
                TransactionId = 1,
                Timestamp = new DateTime(2026, 12, 8, 10, 30, 0, DateTimeKind.Utc),
                IsTx = true,
                Kind = CaptureRecordKind.TxRequest,
                ProtocolName = "CVTE (Modbus RTU)",
                TargetId = 1,
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0020,
                RequestRegisterCount = 12,
                RequestTag = "PollMain",
                RawBytes = new byte[] { 0x01, 0x03, 0x00, 0x20, 0x00, 0x0C, 0x45, 0xC5 },
                Timing = new TransactionTiming { TxWireMs = 0.83, HasResponse = false },
                Summary = "TX Poll 0x0020"
            };
            CaptureRecord rxOk = new CaptureRecord
            {
                SequenceId = 2,
                TransactionId = 1,
                Timestamp = new DateTime(2026, 12, 8, 10, 30, 0, DateTimeKind.Utc).AddMilliseconds(15),
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "CVTE (Modbus RTU)",
                TargetId = 1,
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0020,
                RequestRegisterCount = 12,
                RequestTag = "PollMain",
                TxContextBytes = txRec.RawBytes,
                RawBytes = new byte[] { 0x01, 0x03, 0x18, 0x10, 0x66, 0x14, 0xC8 },
                Timing = new TransactionTiming { TxWireMs = 0.83, RttTotalMs = 15.20, TFirstRawMs = 10.10, TTurnaroundEstMs = 9.27, TFrameMs = 5.10, HasResponse = true },
                Summary = "Read 0x0020, \"CVTE\" ok"
            };
            CaptureRecord rxBad = new CaptureRecord
            {
                SequenceId = 3,
                TransactionId = 2,
                Timestamp = new DateTime(2026, 12, 8, 10, 30, 1, DateTimeKind.Utc),
                IsTx = false,
                Kind = CaptureRecordKind.RxBadChecksum,
                ProtocolName = "CVTE (Modbus RTU)",
                TargetId = 1,
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0040,
                RequestRegisterCount = 12,
                RequestTag = "PollCells",
                RawBytes = new byte[] { 0x01, 0x03, 0x02, 0xAA, 0xBB, 0x00, 0x00 },
                Timing = new TransactionTiming { TxWireMs = 0.83, RttTotalMs = 25.40, TFirstRawMs = 18.00, TTurnaroundEstMs = 17.17, TFrameMs = 7.40, HasResponse = true },
                Summary = "Bad frame, \"test\"\\slash",
                ErrorReason = "CRC error, expected \"0x1234\"\nline2\t\x02"
            };

            CaptureReportContext ctx = new CaptureReportContext
            {
                GeneratedAt = new DateTime(2026, 12, 8, 10, 30, 5, DateTimeKind.Utc),
                PortName = "COM5",
                BaudRate = 9600,
                LineConfig = "8N1",
                ProtocolName = "CVTE (Modbus RTU)",
                TargetId = 1,
                Profile = PollProfile.Full,
                Snapshot = snap,
                Latency = lat,
                Records = new CaptureRecord[] { txRec, rxOk, rxBad },
                TotalWritten = 3,
                DroppedCount = 0
            };

            // 1. Markdown verification
            string md = CaptureReportExporter.ExportMarkdown(ctx);
            AssertContains(md, "01 03 00 20 00 0C 45 C5", "MD contains full TX raw HEX");
            AssertContains(md, "01 03 18 10 66 14 C8", "MD contains full RX raw HEX");
            AssertContains(md, "01 03 02 AA BB 00 00", "MD contains full bad frame HEX");
            AssertContains(md, "| 总往返 (RTT_total) | 25.40 | 15.20 | 20.30 | 25.40 | 25.40 |", "MD contains RTT_total 4D stats");
            AssertContains(md, "| 首字节 (T_first_raw) | 18.00 | -- | -- | -- | -- |", "MD contains T_first_raw");
            AssertContains(md, "| 从机周转 (T_turnaround_est) | 17.17 | -- | 13.22 | -- | 17.17 |", "MD contains T_turnaround_est");
            AssertContains(md, "| 帧宽 (T_frame) | 7.40 | -- | -- | -- | -- |", "MD contains T_frame");
            AssertContains(md, "Max = `3330 mV`, Min = `3305 mV`, ΔV = `25 mV` (4 节)", "MD contains cell summary");
            AssertContains(md, "| Cell #1 | 3310 | 3.310 |  |", "MD contains Cell #1");
            AssertContains(md, "| Cell #3 | 3305 | 3.305 | Min |", "MD contains Cell #3 Min");
            AssertContains(md, "| Cell #4 | 3330 | 3.330 | Max |", "MD contains Cell #4 Max");
            AssertContains(md, "| Temp #1 | 25.5 |", "MD contains Temp #1");
            AssertContains(md, "| Temp #2 | 27.0 |", "MD contains Temp #2");
            AssertContains(md, "| Register | REG_0020 | 0x1066 (4198) |", "MD contains register");
            AssertContains(md, "| Bitmap | STATUS_0020 | Charge\\|Discharge |", "MD contains escaped bitmap");
            AssertContains(md, "| SN | -- | 厂商 | -- |", "MD shows -- for missing SN/manufacturer");
            AssertContains(md, "| 固件版本 (FW) | -- | 硬件版本 (HW) | -- |", "MD shows -- for missing FW/HW");
            AssertContains(md, "| 电池型号 | -- | 串数 | 4S |", "MD shows -- for missing batteryModel");
            AssertContains(md, "| SOC | 82.5 % | SOH | -- |", "MD shows -- for missing SOH");
            AssertContains(md, "| 温度 | -- | 循环次数 | -- |", "MD shows -- for missing temperature/cycles");
            AssertContains(md, "| CV 恒压点 | -- | 放电截止点 | -- |", "MD shows -- for NaN/Infinity CV/Cutoff");
            AssertContains(md, "| 充/放使能 | -- / -- | 均衡 / 休眠 | -- / -- |", "MD shows -- for missing booleans");

            string emptyMd = CaptureReportExporter.ExportMarkdown(new CaptureReportContext());
            AssertContains(emptyMd, "| 串口 | -- |", "Empty MD port shows --");
            AssertContains(emptyMd, "| 波特率 | -- |", "Empty MD baud shows --");
            AssertContains(emptyMd, "| 总往返 (RTT_total) | -- | -- | -- | -- | -- |", "Empty MD latency shows --");
            AssertContains(emptyMd, "-- (未采集)", "Empty MD cells/temps show -- (未采集)");
            AssertContains(emptyMd, "-- (无原始寄存器或扩展字段)", "Empty MD raw shows --");
            AssertContains(emptyMd, "-- (无抓包记录)", "Empty MD captures show --");

            // 2. CSV RFC 4180 escaping verification
            string csv = CaptureReportExporter.ExportCsv(ctx);
            AssertContains(csv, "Seq,TransactionId,Timestamp,Direction,Kind,Protocol,TargetId,FuncCode,StartAddr,RegCount,RttMs,FirstRawMs,TurnaroundEstMs,FrameMs,TxWireMs,RawHex,Summary,ErrorReason", "CSV header");
            AssertContains(csv, "\"Read 0x0020, \"\"CVTE\"\" ok\"", "CSV RFC 4180 quotes & doubles quotes in Summary");
            AssertContains(csv, "\"Bad frame, \"\"test\"\"\\slash\"", "CSV RFC 4180 escapes quotes in bad Summary");
            AssertContains(csv, "\"CRC error, expected \"\"0x1234\"\"\nline2\t\x02\"", "CSV RFC 4180 escapes comma/quote/newline in ErrorReason");

            // 3. JSON validity, null for missing & NaN/Infinity, control/quote/backslash escaping
            string json = CaptureReportExporter.ExportJson(ctx);
            new StrictJsonValidator(json).Validate();
            AssertContains(json, "\"serialNumber\":null", "JSON missing serialNumber -> null");
            AssertContains(json, "\"firmwareVersion\":null", "JSON missing firmwareVersion -> null");
            AssertContains(json, "\"soh\":null", "JSON missing soh -> null");
            AssertContains(json, "\"cycleCount\":null", "JSON missing cycleCount -> null");
            AssertContains(json, "\"lastUpdatedUtc\":null", "JSON missing lastUpdatedUtc -> null");
            AssertContains(json, "\"statusChargeEnable\":null", "JSON missing bool -> null");
            AssertContains(json, "\"cvVoltage\":null", "JSON NaN cvVoltage -> null");
            AssertContains(json, "\"cutoffVoltage\":null", "JSON Infinity cutoffVoltage -> null");
            AssertContains(json, "\\\"Quote\\\"", "JSON escapes double quotes");
            AssertContains(json, "\\\\Slash", "JSON escapes backslash");
            AssertContains(json, "\\n", "JSON escapes newline");
            AssertContains(json, "\\t", "JSON escapes tab");
            AssertContains(json, "\\u0001", "JSON escapes 0x01 control char");
            AssertContains(json, "\\u0002", "JSON escapes 0x02 control char");
            AssertNotContains(json, "NaN", "JSON must never contain bare NaN");
            AssertNotContains(json, "Infinity", "JSON must never contain bare Infinity");

            MasterTelemetrySnapshot nanArrSnap = snap.Clone();
            nanArrSnap.TemperaturesC = new double[] { 25.5, double.NaN, double.PositiveInfinity, double.NegativeInfinity };
            CaptureReportContext nanArrCtx = new CaptureReportContext { Snapshot = nanArrSnap, Latency = new LatencyStatsSnapshot { SampleCount = 1, LastRttMs = double.NaN, AvgRttMs = double.PositiveInfinity } };
            string nanArrJson = CaptureReportExporter.ExportJson(nanArrCtx);
            new StrictJsonValidator(nanArrJson).Validate();
            AssertContains(nanArrJson, "\"temperaturesC\":[25.5,null,null,null]", "JSON array NaN/Infinity -> null");
            AssertContains(nanArrJson, "\"lastRttMs\":null", "JSON latency NaN -> null");
            AssertContains(nanArrJson, "\"avgRttMs\":null", "JSON latency Infinity -> null");

            // 4. SaveToFile UTF-8 without BOM verification & cleanup
            string tempPath = Path.Combine(Path.GetTempPath(), "bms_report_test_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                CaptureReportExporter.SaveToFile(tempPath, json);
                byte[] fileBytes = File.ReadAllBytes(tempPath);
                AssertTrue(fileBytes.Length >= 3, "Saved file has >= 3 bytes");
                bool hasUtf8Bom = (fileBytes[0] == 0xEF && fileBytes[1] == 0xBB && fileBytes[2] == 0xBF);
                AssertFalse(hasUtf8Bom, "SaveToFile must write UTF-8 WITHOUT BOM");
                AssertEqual((byte)'{', fileBytes[0], "JSON file starts with '{'");
                AssertEqual(json, Encoding.UTF8.GetString(fileBytes), "Saved UTF-8 content matches ExportJson");
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }

        private static void Suite5_CaptureFilter_NonDestructive_AndDissectorRecord()
        {
            CaptureRingBuffer ring = new CaptureRingBuffer(64);
            byte[] cvteReq = BuildModbusRead(1, 0x03, 0x0020, 12);
            byte[] cvteOk = new byte[] { 0x01, 0x03, 0x04, 0x10, 0x66, 0x14, 0xC8, 0xF5, 0x1A };
            byte[] badCrc = new byte[] { 0x01, 0x03, 0x04, 0xDE, 0xAD, 0xBE, 0xEF, 0x00, 0x00 };
            byte[] shortFrame = new byte[] { 0x01, 0x03 };
            byte[] pylonReq = BuildPylonFrame("200246610000");
            byte[] noise = new byte[] { 0x55, 0xAA, 0xCA, 0xFE };

            CaptureRecord rTx = ring.Append(new CaptureRecord { IsTx = true, Kind = CaptureRecordKind.TxRequest, ProtocolName = "CVTE (Modbus RTU)", TargetId = 1, RequestFunctionCode = 0x03, RequestStartAddress = 0x0020, RequestRegisterCount = 12, RawBytes = cvteReq, Summary = "TX CVTE read" });
            CaptureRecord rOk = ring.Append(new CaptureRecord { IsTx = false, Kind = CaptureRecordKind.RxValid, ProtocolName = "CVTE (Modbus RTU)", TargetId = 1, RequestFunctionCode = 0x03, RequestStartAddress = 0x0020, RequestRegisterCount = 2, TxContextBytes = cvteReq, RawBytes = cvteOk, Summary = "RX CVTE valid" });
            CaptureRecord rBadCrc = ring.Append(new CaptureRecord { IsTx = false, Kind = CaptureRecordKind.RxBadChecksum, ProtocolName = "CVTE (Modbus RTU)", TargetId = 1, RequestFunctionCode = 0x03, RequestStartAddress = 0x0020, RequestRegisterCount = 2, TxContextBytes = cvteReq, RawBytes = badCrc, Summary = "Bad checksum", ErrorReason = "CRC16 校验失败" });
            CaptureRecord rShort = ring.Append(new CaptureRecord { IsTx = false, Kind = CaptureRecordKind.RxShortOrTruncated, ProtocolName = "GROWATT (Modbus RTU)", TargetId = 1, RequestFunctionCode = 0x03, RequestStartAddress = 0x0014, RequestRegisterCount = 15, RawBytes = shortFrame, Summary = "Short frame", ErrorReason = "接收帧过短截断" });
            CaptureRecord rTimeout = ring.Append(new CaptureRecord { IsTx = false, Kind = CaptureRecordKind.RxTimeout, ProtocolName = "PYLONTECH (RS485 ASCII)", TargetId = 2, RequestFunctionCode = 0x61, TxContextBytes = pylonReq, RawBytes = null, Timing = new TransactionTiming { RttTotalMs = 150.0, TxWireMs = 1.5, HasResponse = false }, Summary = "Timeout waiting slave", ErrorReason = "从机超时未应答 (150ms)" });
            CaptureRecord rNoise = ring.Append(new CaptureRecord { IsTx = false, Kind = CaptureRecordKind.BusNoise, ProtocolName = "JBD (RS485/UART V12)", TargetId = 1, RawBytes = noise, Summary = "Idle bus noise", ErrorReason = "总线杂波干扰" });

            AssertEqual(6, ring.Count, "RingBuffer initial count == 6");
            CaptureRecord[] beforeSnap = ring.SnapshotAll();
            AssertEqual(6, beforeSnap.Length, "SnapshotAll initial length == 6");

            // Filter verification
            AssertFalse(CaptureReportExporter.MatchesCaptureFilter(null, false, "", ""), "Null record rejected");
            AssertFalse(CaptureReportExporter.MatchesCaptureFilter(rTx, true, "全部", ""), "errorsOnly excludes TxRequest");
            AssertFalse(CaptureReportExporter.MatchesCaptureFilter(rOk, true, "全部", ""), "errorsOnly excludes RxValid");
            AssertTrue(CaptureReportExporter.MatchesCaptureFilter(rBadCrc, true, "全部", ""), "errorsOnly includes RxBadChecksum");
            AssertTrue(CaptureReportExporter.MatchesCaptureFilter(rShort, true, "全部", ""), "errorsOnly includes RxShortOrTruncated");
            AssertTrue(CaptureReportExporter.MatchesCaptureFilter(rTimeout, true, "全部", ""), "errorsOnly includes RxTimeout");
            AssertTrue(CaptureReportExporter.MatchesCaptureFilter(rNoise, true, "全部", ""), "errorsOnly includes BusNoise");

            int cvteCount = 0;
            int cvteErrCount = 0;
            int allErrCount = 0;
            for (int i = 0; i < beforeSnap.Length; i++)
            {
                if (CaptureReportExporter.MatchesCaptureFilter(beforeSnap[i], false, "cvte", "")) cvteCount++;
                if (CaptureReportExporter.MatchesCaptureFilter(beforeSnap[i], true, "CVTE", "")) cvteErrCount++;
                if (CaptureReportExporter.MatchesCaptureFilter(beforeSnap[i], true, "全部", "")) allErrCount++;
            }
            AssertEqual(3, cvteCount, "Protocol filter 'cvte' matches 3 CVTE records");
            AssertEqual(1, cvteErrCount, "Protocol filter 'CVTE' + errorsOnly matches 1 record");
            AssertEqual(4, allErrCount, "errorsOnly + '全部' matches 4 anomaly records");

            // Keyword + HEX substring filtering
            AssertTrue(CaptureReportExporter.MatchesCaptureFilter(rBadCrc, false, "全部", "DE AD"), "Keyword matches uppercase HEX substring");
            AssertTrue(CaptureReportExporter.MatchesCaptureFilter(rNoise, false, "", "ca fe"), "Keyword matches lowercase HEX substring");
            AssertFalse(CaptureReportExporter.MatchesCaptureFilter(rOk, false, "全部", "DE AD"), "Keyword rejects non-matching HEX");
            AssertTrue(CaptureReportExporter.MatchesCaptureFilter(rTimeout, true, "PYLONTECH", "超时"), "Protocol + error keyword matches RxTimeout");
            AssertFalse(CaptureReportExporter.MatchesCaptureFilter(rShort, false, "GROWATT", "超时"), "Keyword mismatch returns false");

            // Non-destructive verification
            AssertEqual(6, ring.Count, "Filtering must not change RingBuffer.Count");
            AssertEqual(6L, ring.TotalWritten, "Filtering must not change RingBuffer.TotalWritten");
            CaptureRecord[] afterSnap = ring.SnapshotAll();
            AssertEqual(beforeSnap.Length, afterSnap.Length, "SnapshotAll length unchanged after filtering");
            for (int i = 0; i < beforeSnap.Length; i++)
            {
                AssertEqual(beforeSnap[i].SequenceId, afterSnap[i].SequenceId, "SequenceId preserved at " + i);
                AssertEqual(beforeSnap[i].Kind, afterSnap[i].Kind, "Kind preserved at " + i);
            }

            // Dissect abnormal/bad records
            string repBadCrc = ProtocolDissector.DissectCaptureRecord(rBadCrc);
            AssertContains(repBadCrc, "BMS 协议帧深度解剖报告", "Dissect bad CRC header");
            AssertContains(repBadCrc, "RxBadChecksum", "Dissect bad CRC kind");
            AssertContains(repBadCrc, "校验错误 (FAIL)", "Dissect bad CRC fail");
            AssertContains(repBadCrc, "CRC16 校验失败", "Dissect bad CRC error reason");

            string repShort = ProtocolDissector.DissectCaptureRecord(rShort);
            AssertContains(repShort, "BMS 协议帧深度解剖报告", "Dissect short header");
            AssertContains(repShort, "RxShortOrTruncated", "Dissect short kind");
            AssertContains(repShort, "2 Bytes", "Dissect short length");
            AssertContains(repShort, "帧长度不足 4 字节", "Dissect short notice");

            string repTimeout = ProtocolDissector.DissectCaptureRecord(rTimeout);
            AssertContains(repTimeout, "BMS 协议帧深度解剖报告", "Dissect timeout header");
            AssertContains(repTimeout, "RxTimeout", "Dissect timeout kind");
            AssertContains(repTimeout, "关联请求", "Dissect timeout TX context");
            AssertContains(repTimeout, "无可解析的原始字节流", "Dissect timeout empty payload notice");

            string repNoise = ProtocolDissector.DissectCaptureRecord(rNoise);
            AssertContains(repNoise, "BMS 协议帧深度解剖报告", "Dissect noise header");
            AssertContains(repNoise, "BusNoise", "Dissect noise kind");
            AssertContains(repNoise, "55 AA CA FE", "Dissect noise raw HEX");
            AssertContains(repNoise, "总线杂波干扰", "Dissect noise error reason");
        }

        private static void Suite5_MasterDashboardControl_ZeroFakeDefaults_InPlaceUpdate_AndDispose()
        {
            MasterDashboardControl dashRef;
            using (MasterDashboardControl dash = new MasterDashboardControl())
            {
                dashRef = dash;

                // 1. Feed empty snapshot -> zero fake defaults
                dash.UpdateData(new MasterTelemetrySnapshot(), new LatencyStatsSnapshot());
                AssertEqual(0, dash.CellRowCount, "Empty snapshot CellRowCount == 0");
                AssertEqual(0, dash.TempRowCount, "Empty snapshot TempRowCount == 0");
                AssertEqual(0, dash.RawRowCount, "Empty snapshot RawRowCount == 0");
                AssertContains(dash.SummaryIdentityText, "协议: --", "Empty SummaryIdentityText protocol is --");
                AssertContains(dash.SummaryIdentityText, "SN: --", "Empty SummaryIdentityText SN is --");
                AssertContains(dash.SummaryIdentityText, "总压: --", "Empty SummaryIdentityText voltage is --");
                AssertContains(dash.LatencySummaryText, "样本数: 0", "Empty LatencySummaryText samples == 0");
                AssertContains(dash.LatencySummaryText, "首字节 T_first_raw: -- ms", "Empty LatencySummaryText T_first_raw is --");
                AssertContains(dash.LatencySummaryText, "帧宽 T_frame: -- ms", "Empty LatencySummaryText T_frame is --");
                AssertContains(dash.LatencySummaryText, "总往返 RTT_total (最新/最小/平均/最大/P95): -- / -- / -- / -- / -- ms", "Empty LatencySummaryText RTT is --");
                AssertContains(dash.LatencySummaryText, "从机周转 T_turnaround_est (最新/平均/P95): -- / -- / -- ms", "Empty LatencySummaryText T_turnaround_est is --");
                AssertContains(dash.CellSummaryText, "Max: -- mV", "Empty CellSummaryText is --");

                // 2. Feed snapshot with 4 cells, 2 temps, registers & bitmaps
                MasterTelemetrySnapshot snap1 = new MasterTelemetrySnapshot();
                snap1.ProtocolName = "CVTE (Modbus RTU)";
                snap1.TargetId = 1;
                snap1.SuccessfulFrames = 12;
                snap1.ExceptionFrames = 1;
                snap1.SerialNumber = "SN-DASH-001";
                snap1.FirmwareVersion = "V1.02";
                snap1.HardwareVersion = "HW-2.0";
                snap1.ManufacturerName = "CVTE";
                snap1.BatteryModel = "LFP-16S";
                snap1.CellCount = 4;
                snap1.Voltage = 53.20;
                snap1.Current = 18.50;
                snap1.Temperature = 26.5;
                snap1.SOC = 85.0;
                snap1.SOH = 99;
                snap1.CellVoltagesMv = new ushort[] { 3300, 3320, 3310, 3340 };
                snap1.TemperaturesC = new double[] { 25.5, 28.0 };
                snap1.RawRegisters["REG_0020"] = 0x1066;
                snap1.RawRegisters["REG_0021"] = 0x14C8;
                snap1.RawBitmaps["STATUS"] = "Charge|Discharge";

                LatencyStatsSnapshot lat1 = new LatencyStatsSnapshot
                {
                    SampleCount = 3,
                    WindowCount = 3,
                    LastRttMs = 15.20,
                    MinRttMs = 12.10,
                    AvgRttMs = 14.00,
                    MaxRttMs = 16.50,
                    P95RttMs = 16.50,
                    LastFirstRawMs = 10.10,
                    LastTurnaroundEstMs = 9.20,
                    AvgTurnaroundEstMs = 8.90,
                    P95TurnaroundEstMs = 9.50,
                    LastFrameMs = 5.10
                };

                dash.UpdateData(snap1, lat1);
                AssertEqual(4, dash.CellRowCount, "Populated snapshot CellRowCount == 4");
                AssertEqual(2, dash.TempRowCount, "Populated snapshot TempRowCount == 2");
                AssertEqual(3, dash.RawRowCount, "Populated snapshot RawRowCount == 3");
                AssertContains(dash.SummaryIdentityText, "CVTE (Modbus RTU)", "SummaryIdentityText protocol");
                AssertContains(dash.SummaryIdentityText, "SN-DASH-001", "SummaryIdentityText SN");
                AssertContains(dash.SummaryIdentityText, "4S", "SummaryIdentityText CellCount");
                AssertContains(dash.SummaryIdentityText, "53.20V", "SummaryIdentityText Voltage");
                AssertContains(dash.SummaryIdentityText, "85.0%", "SummaryIdentityText SOC");
                AssertContains(dash.LatencySummaryText, "样本数: 3", "LatencySummaryText SampleCount");
                AssertContains(dash.LatencySummaryText, "首字节 T_first_raw: 10.10 ms", "LatencySummaryText LastFirstRawMs");
                AssertContains(dash.LatencySummaryText, "总往返 RTT_total (最新/最小/平均/最大/P95): 15.20 / 12.10 / 14.00 / 16.50 / 16.50 ms", "LatencySummaryText RTT");
                AssertContains(dash.LatencySummaryText, "从机周转 T_turnaround_est (最新/平均/P95): 9.20 / 8.90 / 9.50 ms", "LatencySummaryText TurnaroundEst");
                AssertContains(dash.CellSummaryText, "Max: 3340 mV", "CellSummaryText Max");
                AssertContains(dash.CellSummaryText, "Min: 3300 mV", "CellSummaryText Min");
                AssertContains(dash.CellSummaryText, "ΔV: 40 mV", "CellSummaryText Delta");

                // 3. Feed updated values with same keys -> in-place update, CellRowCount stays 4
                MasterTelemetrySnapshot snap2 = snap1.Clone();
                snap2.SuccessfulFrames = 13;
                snap2.Voltage = 53.60;
                snap2.CellVoltagesMv = new ushort[] { 3305, 3330, 3315, 3360 };
                snap2.TemperaturesC = new double[] { 26.0, 29.0 };
                snap2.RawRegisters["REG_0020"] = 0x1067;
                snap2.RawBitmaps["STATUS"] = "Charge";
                lat1.SampleCount = 4;
                lat1.LastRttMs = 16.00;

                dash.UpdateData(snap2, lat1);
                AssertEqual(4, dash.CellRowCount, "In-place update keeps CellRowCount == 4");
                AssertEqual(2, dash.TempRowCount, "In-place update keeps TempRowCount == 2");
                AssertEqual(3, dash.RawRowCount, "In-place update keeps RawRowCount == 3");
                AssertContains(dash.SummaryIdentityText, "53.60V", "In-place update reflects new Voltage");
                AssertContains(dash.LatencySummaryText, "样本数: 4", "In-place update reflects new SampleCount");
                AssertContains(dash.CellSummaryText, "Max: 3360 mV", "In-place update reflects new Max");
                AssertContains(dash.CellSummaryText, "Min: 3305 mV", "In-place update reflects new Min");

                // 4. ClearDisplay -> reverts to -- and CellRowCount == 0
                dash.ClearDisplay();
                AssertEqual(0, dash.CellRowCount, "ClearDisplay resets CellRowCount == 0");
                AssertEqual(0, dash.TempRowCount, "ClearDisplay resets TempRowCount == 0");
                AssertEqual(0, dash.RawRowCount, "ClearDisplay resets RawRowCount == 0");
                AssertContains(dash.SummaryIdentityText, "总压: --", "ClearDisplay resets Voltage to --");
                AssertContains(dash.LatencySummaryText, "样本数: 0", "ClearDisplay resets SampleCount to 0");
                AssertContains(dash.CellSummaryText, "Max: -- mV", "ClearDisplay resets CellSummaryText to --");
            }
            AssertTrue(dashRef.IsDisposed, "MasterDashboardControl disposed cleanly");
        }

        private static System.Windows.Forms.DataGridView FindGridByFirstHeader(System.Windows.Forms.Control root, string firstHeader)
        {
            if (root == null) return null;
            System.Windows.Forms.DataGridView dgv = root as System.Windows.Forms.DataGridView;
            if (dgv != null && dgv.Columns.Count > 0 && string.Equals(dgv.Columns[0].HeaderText, firstHeader, StringComparison.Ordinal))
            {
                return dgv;
            }
            System.Windows.Forms.TabControl tc = root as System.Windows.Forms.TabControl;
            if (tc != null)
            {
                for (int i = 0; i < tc.TabPages.Count; i++)
                {
                    System.Windows.Forms.DataGridView found = FindGridByFirstHeader(tc.TabPages[i], firstHeader);
                    if (found != null) return found;
                }
            }
            for (int i = 0; i < root.Controls.Count; i++)
            {
                System.Windows.Forms.DataGridView found = FindGridByFirstHeader(root.Controls[i], firstHeader);
                if (found != null) return found;
            }
            return null;
        }

        private static void Suite5_UxPolish_DashboardDissectorAndExporter()
        {
            // 1. MasterDashboardControl: NaN latency, temp >= 60 / <= 0 / NaN coloring, and warning/protection status summary
            using (MasterDashboardControl dash = new MasterDashboardControl())
            {
                LatencyStatsSnapshot nanLat = new LatencyStatsSnapshot
                {
                    SampleCount = 2,
                    WindowCount = 2,
                    LastRttMs = double.NaN,
                    MinRttMs = double.PositiveInfinity,
                    AvgRttMs = double.NaN,
                    MaxRttMs = double.NegativeInfinity,
                    P95RttMs = double.NaN,
                    LastFirstRawMs = double.NaN,
                    LastTurnaroundEstMs = double.NaN,
                    AvgTurnaroundEstMs = double.NaN,
                    P95TurnaroundEstMs = double.NaN,
                    LastFrameMs = double.NaN
                };

                string latLine = MasterDashboardControl.FormatLatencyLine(nanLat);
                AssertNotContains(latLine, "NaN", "FormatLatencyLine must not emit NaN");
                AssertNotContains(latLine, "Infinity", "FormatLatencyLine must not emit Infinity");
                AssertContains(latLine, "总往返 RTT_total:--ms", "FormatLatencyLine NaN RTT falls back to --");

                MasterTelemetrySnapshot snapWarn = new MasterTelemetrySnapshot();
                snapWarn.ProtocolName = "CVTE (Modbus RTU)";
                snapWarn.TargetId = 1;
                snapWarn.Voltage = double.NaN;
                snapWarn.Current = 12.50;
                snapWarn.Temperature = double.NaN;
                snapWarn.SOC = 78.0;
                snapWarn.TemperaturesC = new double[] { 60.0, 65.5, 0.0, -5.2, double.NaN, 25.0 };
                snapWarn.StatusChargeEnable = true;
                snapWarn.StatusDischargeEnable = false;
                snapWarn.WarnSingleOverVolt = true;
                snapWarn.WarnHighTemp = true;

                dash.UpdateData(snapWarn, nanLat);
                AssertEqual(6, dash.TempRowCount, "Dashboard TempRowCount == 6");
                AssertNotContains(dash.LatencySummaryText, "NaN", "Dashboard LatencySummaryText must not contain NaN");
                AssertNotContains(dash.LatencySummaryText, "Infinity", "Dashboard LatencySummaryText must not contain Infinity");
                AssertContains(dash.LatencySummaryText, "首字节 T_first_raw: -- ms", "Dashboard NaN T_first_raw shows --");
                AssertContains(dash.LatencySummaryText, "总往返 RTT_total (最新/最小/平均/最大/P95): -- / -- / -- / -- / -- ms", "Dashboard NaN RTT shows --");
                AssertNotContains(dash.SummaryIdentityText, "NaN", "Dashboard SummaryIdentityText must not contain NaN");
                AssertContains(dash.SummaryIdentityText, "总压: --", "Dashboard NaN Voltage shows --");
                AssertContains(dash.SummaryIdentityText, "温度: --", "Dashboard NaN Temperature shows --");
                AssertContains(dash.SummaryIdentityText, "状态: 存在告警", "Dashboard status summary reflects warning");
                AssertContains(dash.SummaryIdentityText, "充/放使能: 开 / 关", "Dashboard charge/discharge enable text");
                AssertContains(dash.SummaryIdentityText, "告警: 2", "Dashboard warning count == 2");
                AssertContains(dash.SummaryIdentityText, "保护: 0", "Dashboard protection count == 0");

                System.Windows.Forms.DataGridView tempGrid = FindGridByFirstHeader(dash, "探头");
                AssertTrue(tempGrid != null, "Dashboard temp grid located");
                AssertEqual("60.0", tempGrid.Rows[0].Cells[1].Value.ToString(), "Temp >= 60.0 value");
                AssertEqual("偏高", tempGrid.Rows[0].Cells[2].Value.ToString(), "Temp >= 60.0 state");
                AssertEqual(System.Drawing.Color.FromArgb(254, 226, 226), tempGrid.Rows[0].DefaultCellStyle.BackColor, "Temp >= 60.0 high-temp red highlight");
                AssertEqual("偏高", tempGrid.Rows[1].Cells[2].Value.ToString(), "Temp 65.5 state");
                AssertEqual(System.Drawing.Color.FromArgb(254, 226, 226), tempGrid.Rows[1].DefaultCellStyle.BackColor, "Temp 65.5 high-temp red highlight");
                AssertEqual("0.0", tempGrid.Rows[2].Cells[1].Value.ToString(), "Temp <= 0.0 value");
                AssertEqual("偏低", tempGrid.Rows[2].Cells[2].Value.ToString(), "Temp <= 0.0 state");
                AssertEqual(System.Drawing.Color.FromArgb(219, 234, 254), tempGrid.Rows[2].DefaultCellStyle.BackColor, "Temp <= 0.0 low-temp blue highlight");
                AssertEqual("偏低", tempGrid.Rows[3].Cells[2].Value.ToString(), "Temp -5.2 state");
                AssertEqual(System.Drawing.Color.FromArgb(219, 234, 254), tempGrid.Rows[3].DefaultCellStyle.BackColor, "Temp -5.2 low-temp blue highlight");
                AssertEqual("--", tempGrid.Rows[4].Cells[1].Value.ToString(), "Temp NaN value is --");
                AssertEqual("无效", tempGrid.Rows[4].Cells[2].Value.ToString(), "Temp NaN state is 无效");
                AssertEqual(System.Drawing.SystemColors.Window, tempGrid.Rows[4].DefaultCellStyle.BackColor, "Temp NaN uses default BackColor");
                AssertEqual("正常", tempGrid.Rows[5].Cells[2].Value.ToString(), "Temp 25.0 state is 正常");
                AssertEqual(System.Drawing.SystemColors.Window, tempGrid.Rows[5].DefaultCellStyle.BackColor, "Temp 25.0 uses default BackColor");

                MasterTelemetrySnapshot snapProt = snapWarn.Clone();
                snapProt.ProtOverVolt = true;
                snapProt.ProtHighTemp = true;
                dash.UpdateData(snapProt, nanLat);
                AssertContains(dash.SummaryIdentityText, "状态: 保护跳闸", "Dashboard status summary reflects protection trip");
                AssertContains(dash.SummaryIdentityText, "告警: 2", "Dashboard warning count preserved on trip");
                AssertContains(dash.SummaryIdentityText, "保护: 2", "Dashboard protection count == 2");
            }

            // 2. CaptureReportExporter: ExportMarkdown Section 3 local time & ExportCsv empty/NaN latencies
            DateTime utcUpdate = new DateTime(2026, 12, 8, 10, 45, 30, 123, DateTimeKind.Utc);
            string expectedLocal = utcUpdate.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            MasterTelemetrySnapshot expSnap = new MasterTelemetrySnapshot();
            expSnap.ProtocolName = "CVTE (Modbus RTU)";
            expSnap.TargetId = 1;
            expSnap.SuccessfulFrames = 5;
            expSnap.ExceptionFrames = 1;
            expSnap.LastUpdatedUtc = utcUpdate;

            CaptureRecord recTxNoResp = new CaptureRecord
            {
                SequenceId = 1,
                TransactionId = 1,
                Timestamp = utcUpdate,
                IsTx = true,
                Kind = CaptureRecordKind.TxRequest,
                ProtocolName = "CVTE (Modbus RTU)",
                TargetId = 1,
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0020,
                RequestRegisterCount = 12,
                RawBytes = new byte[] { 0x01, 0x03, 0x00, 0x20, 0x00, 0x0C, 0x45, 0xC5 },
                Timing = new TransactionTiming { HasResponse = false, TxWireMs = double.NaN },
                Summary = "TX poll"
            };
            CaptureRecord recRxTimeout = new CaptureRecord
            {
                SequenceId = 2,
                TransactionId = 1,
                Timestamp = utcUpdate.AddMilliseconds(150),
                IsTx = false,
                Kind = CaptureRecordKind.RxTimeout,
                ProtocolName = "CVTE (Modbus RTU)",
                TargetId = 1,
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0020,
                RequestRegisterCount = 12,
                RawBytes = null,
                Timing = new TransactionTiming { HasResponse = false, RttTotalMs = 150.0, TFirstRawMs = 150.0, TxWireMs = double.NaN },
                Summary = "Timeout",
                ErrorReason = "No response"
            };
            CaptureRecord recRxNan = new CaptureRecord
            {
                SequenceId = 3,
                TransactionId = 2,
                Timestamp = utcUpdate.AddMilliseconds(300),
                IsTx = false,
                Kind = CaptureRecordKind.RxValid,
                ProtocolName = "CVTE (Modbus RTU)",
                TargetId = 1,
                RequestFunctionCode = 0x03,
                RequestStartAddress = 0x0020,
                RequestRegisterCount = 4,
                RawBytes = new byte[] { 0x01, 0x03, 0x02, 0x12, 0x34 },
                Timing = new TransactionTiming
                {
                    HasResponse = true,
                    RttTotalMs = double.NaN,
                    TFirstRawMs = double.NaN,
                    TTurnaroundEstMs = double.PositiveInfinity,
                    TFrameMs = double.NaN,
                    TxWireMs = 0.83
                },
                Summary = "Valid with invalid timing"
            };

            CaptureReportContext expCtx = new CaptureReportContext
            {
                GeneratedAt = utcUpdate,
                PortName = "COM3",
                BaudRate = 9600,
                LineConfig = "8N1",
                ProtocolName = "CVTE (Modbus RTU)",
                TargetId = 1,
                Snapshot = expSnap,
                Records = new CaptureRecord[] { recTxNoResp, recRxTimeout, recRxNan },
                TotalWritten = 3,
                DroppedCount = 0
            };

            string mdReport = CaptureReportExporter.ExportMarkdown(expCtx);
            AssertContains(mdReport, "最后更新(本地)", "ExportMarkdown Section 3 contains 最后更新(本地)");
            AssertContains(mdReport, "| 最后更新(本地) | " + expectedLocal + " |", "ExportMarkdown formats LastUpdatedUtc in local time");

            string csvReport = CaptureReportExporter.ExportCsv(expCtx);
            AssertNotContains(csvReport, "NaN", "ExportCsv must not output NaN");
            AssertNotContains(csvReport, "Infinity", "ExportCsv must not output Infinity");
            string[] csvLines = csvReport.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            AssertEqual(4, csvLines.Length, "ExportCsv has header + 3 records");
            AssertContains(csvLines[1], ",12,,,,,,01 03 00 20 00 0C 45 C5,", "TX no-response record leaves all timing columns empty");
            AssertContains(csvLines[2], ",12,,,,,,,Timeout,", "RX timeout no-response record leaves all timing columns empty");
            AssertContains(csvLines[3], ",4,,,,,0.830,01 03 02 12 34,", "RX NaN/Infinity timing outputs empty RX cells and finite TxWireMs");

            // 3. ProtocolDissector: full headers for unknown start addr, known start addr, and 0x11 FW label
            byte[] modbusUnknown = BuildStandardModbusReadResponse(1, 0x03, new ushort[] { 0x1234, 0xFFFE });
            string repUnknown = ProtocolDissector.DissectFrame(modbusUnknown, new DissectContext
            {
                ProtocolName = "CVTE (Modbus RTU)",
                IsTx = false
            });
            AssertContains(repUnknown, "无符号十进制", "Unknown start addr dissector contains full 无符号十进制 header");
            AssertContains(repUnknown, "有符号十进制", "Unknown start addr dissector contains full 有符号十进制 header");
            AssertNotContains(repUnknown, "寄存器地址", "Unknown start addr dissector does not emit 寄存器地址 header");

            string repKnown = ProtocolDissector.DissectFrame(modbusUnknown, new DissectContext
            {
                ProtocolName = "CVTE (Modbus RTU)",
                IsTx = false,
                RequestFunctionCode = 0x03,
                HasRequestAddress = true,
                RequestStartAddress = 0x0020,
                RequestRegisterCount = 2
            });
            AssertContains(repKnown, "寄存器地址", "Known start addr dissector contains full 寄存器地址 header");
            AssertContains(repKnown, "0x0020", "Known start addr dissector starts at 0x0020");

            byte[] payload11 = new byte[18];
            byte[] m11 = Encoding.ASCII.GetBytes("BMS-UX");
            Array.Copy(m11, 0, payload11, 0, m11.Length);
            payload11[6] = 0x2A;
            payload11[7] = 0x02;
            payload11[8] = 0x03;
            payload11[9] = 0x2A;
            payload11[10] = 0x01;
            payload11[11] = 0x04;
            payload11[12] = 0x2A;
            byte[] sn11 = Encoding.ASCII.GetBytes("SN001");
            Array.Copy(sn11, 0, payload11, 13, sn11.Length);
            byte[] body11 = new byte[3 + payload11.Length];
            body11[0] = 1;
            body11[1] = 0x11;
            body11[2] = (byte)payload11.Length;
            Array.Copy(payload11, 0, body11, 3, payload11.Length);
            byte[] frame11 = BuildModbusArbitrary(body11);
            string rep11 = ProtocolDissector.DissectFrame(frame11, new DissectContext { IsTx = false });
            AssertContains(rep11, "固件版本 (FW)", "0x11 dissector contains 固件版本 (FW)");
            AssertContains(rep11, "V2.03", "0x11 dissector decodes FW version");
        }

        private static void Suite4_PylontechAndJbd_SentinelLeakProtection()
        {
            PylontechMasterCodec pylon = new PylontechMasterCodec();
            // 61H: uV=FFFF, sI=FFFF(-0.01A), SOC=FF, AvgCyc=FFFF, MaxCyc=FFFF, AvgSOH=FF, MinSOH=FF, MaxCv=FFFF/Mod=FFFF, MinCv=FFFF/Mod=FFFF, 3x temps=FFFF/Mod=FFFF
            string info61Sent = "FFFFFFFF0064FF" + "FFFFFFFF" + "FFFF" + "FFFFFFFF" + "FFFFFFFF" +
                                "FFFFFFFFFFFF" + "FFFFFFFFFFFF" + "FFFFFFFFFFFF" + "FFFFFFFF" + "FFFF" + "FFFFFFFF" + "FFFF";
            // Actually 61H INFO is 98 hex chars (49 bytes):
            // 0..3:uV(4), 4..7:sI(4), 8..9:SOC(2), 10..13:avgCyc(4), 14..17:maxCyc(4), 18..19:avgSoh(2), 20..21:minSoh(2),
            // 22..25:maxCv(4), 26..29:maxCvMod(4), 30..33:minCv(4), 34..37:minCvMod(4),
            // 38..57:cell(20), 58..77:mos(20), 78..97:bms(20)
            info61Sent = "FFFFFFFF" + "FF" + "FFFFFFFF" + "FFFF" + "FFFFFFFFFFFFFFFF" +
                         "FFFFFFFFFFFFFFFFFFFF" + "FFFFFFFFFFFFFFFFFFFF" + "FFFFFFFFFFFFFFFFFFFF";
            AssertEqual(98, info61Sent.Length, "61H sentinel INFO len == 98");
            int lchk61 = (~(((98 >> 8) & 0x0F) + ((98 >> 4) & 0x0F) + (98 & 0x0F)) + 1) & 0x0F;
            byte[] resp61 = BuildPylonFrame(string.Format("20024600{0:X1}{1:X3}{2}", lchk61, 98, info61Sent));
            MasterTelemetrySnapshot snap61 = new MasterTelemetrySnapshot();
            AssertTrue(pylon.DecodeResponse(pylon.BuildCommandRequest(2, 0x61), resp61, resp61.Length, snap61).Success, "61H sentinel decoded");
            AssertFalse(snap61.Voltage.HasValue, "61H 0xFFFF Voltage not leaked");
            AssertDoubleEqual(-0.01, snap61.Current.Value, 0.0001, "61H 0xFFFF signed current == -0.01A (not filtered)");
            AssertFalse(snap61.SOC.HasValue, "61H 0xFF SOC not leaked");
            AssertFalse(snap61.SOH.HasValue, "61H 0xFF SOH not leaked");
            AssertFalse(snap61.CycleCount.HasValue, "61H 0xFFFF CycleCount not leaked");
            AssertFalse(snap61.Temperature.HasValue, "61H 0xFFFF Temperature not leaked (no 6280.4)");
            AssertEqual("0xFFFF", snap61.ExtraFields["Pylon61_AvgCellTemp_C"], "61H AvgCellTemp 0xFFFF");
            AssertEqual("0xFFFF", snap61.ExtraFields["Pylon61_MaxCellV_Mod"], "61H MaxCellV_Mod 0xFFFF");
            AssertEqual("0xFF", snap61.ExtraFields["Pylon61_SOC_Pct"], "61H SOC 0xFF");

            // Dissector must show 未支持(0xFFFF) on 61H sentinel
            string rep61 = ProtocolDissector.DissectCaptureRecord(new CaptureRecord { IsTx = false, Kind = CaptureRecordKind.RxValid, ProtocolName = "PYLONTECH (RS485 ASCII)", RequestFunctionCode = 0x61, RawBytes = resp61 });
            AssertContains(rep61, "未支持(0xFFFF)", "Dissector 61H shows 未支持(0xFFFF)");
            AssertNotContains(rep61, "6280.4", "Dissector 61H never shows 6280.4");

            // 42H: M=2(3300, FFFF), N=2(FFFF, FFFF), I=FF9C(-10.0A), V=FFFF, Rem1=FFFF, UserDef=02, Tot1=FFFF, Cyc=FFFF
            string info42 = "0002020CE4FFFF02FFFFFFFF" + "FF9C" + "FFFF" + "FFFF" + "02" + "FFFF" + "FFFF";
            int lchk42 = (~(((info42.Length >> 8) & 0x0F) + ((info42.Length >> 4) & 0x0F) + (info42.Length & 0x0F)) + 1) & 0x0F;
            byte[] resp42 = BuildPylonFrame(string.Format("20024600{0:X1}{1:X3}{2}", lchk42, info42.Length, info42));
            MasterTelemetrySnapshot snap42 = new MasterTelemetrySnapshot();
            AssertTrue(pylon.DecodeResponse(pylon.BuildCommandRequest(2, 0x42), resp42, resp42.Length, snap42).Success, "42H sentinel decoded");
            AssertEqual(2, snap42.CellVoltagesMv.Length, "42H keeps fixed 2-slot array");
            AssertEqual((ushort)0xFFFF, snap42.CellVoltagesMv[1], "42H keeps 0xFFFF slot");
            AssertTrue(double.IsNaN(snap42.TemperaturesC[0]) && double.IsNaN(snap42.TemperaturesC[1]), "42H 0xFFFF temps become NaN");
            AssertFalse(snap42.Temperature.HasValue, "42H all-NaN temps do not set avg Temperature");
            AssertFalse(snap42.Voltage.HasValue, "42H 0xFFFF Voltage not leaked");
            AssertFalse(snap42.CycleCount.HasValue, "42H 0xFFFF CycleCount not leaked");

            // 63H: signed MaxDisI = -50.0A (0xFE0C), unsigned CV/Cut/MaxChg = 0xFFFF
            string info63 = "FFFFFFFFFFFFFE0CC0";
            int lchk63 = (~(((info63.Length >> 8) & 0x0F) + ((info63.Length >> 4) & 0x0F) + (info63.Length & 0x0F)) + 1) & 0x0F;
            byte[] resp63 = BuildPylonFrame(string.Format("20024600{0:X1}{1:X3}{2}", lchk63, info63.Length, info63));
            MasterTelemetrySnapshot snap63 = new MasterTelemetrySnapshot();
            AssertTrue(pylon.DecodeResponse(pylon.BuildCommandRequest(2, 0x63), resp63, resp63.Length, snap63).Success, "63H sentinel decoded");
            AssertFalse(snap63.CVVoltage.HasValue || snap63.CutoffVoltage.HasValue || snap63.MaxChargeCurrent.HasValue, "63H 0xFFFF unsigned params skipped");
            AssertDoubleEqual(50.0, snap63.MaxDischargeCurrent.Value, 0.01, "63H signed MaxDisI preserved");

            // 47H: 0xFFFF voltage & temp -> 0xFFFF, signed currents i==5,11 preserved
            StringBuilder sb47 = new StringBuilder("00");
            for (int i = 0; i < 12; i++) sb47.Append((i == 5 || i == 11) ? "FFFF" : "FFFF");
            string info47 = sb47.ToString();
            int lchk47 = (~(((info47.Length >> 8) & 0x0F) + ((info47.Length >> 4) & 0x0F) + (info47.Length & 0x0F)) + 1) & 0x0F;
            byte[] resp47 = BuildPylonFrame(string.Format("20024600{0:X1}{1:X3}{2}", lchk47, info47.Length, info47));
            MasterTelemetrySnapshot snap47 = new MasterTelemetrySnapshot();
            AssertTrue(pylon.DecodeResponse(pylon.BuildCommandRequest(2, 0x47), resp47, resp47.Length, snap47).Success, "47H sentinel decoded");
            AssertEqual("0xFFFF", snap47.ExtraFields["Pylon47_CellOV_mV"], "47H CellOV 0xFFFF");
            AssertEqual("0xFFFF", snap47.ExtraFields["Pylon47_ChgHT_C"], "47H ChgHT 0xFFFF");
            AssertEqual("-0.1", snap47.ExtraFields["Pylon47_MaxChgI_A"], "47H signed MaxChgI -0.1A preserved");

            // JBD 0x03 (SOC=0xFF, 2 NTCs 0x0000/0xFFFF, Hum=0xFF, BalCurr=0xFFFF) + 0x04 all-0xFFFF + 0xFA cells=0xFFFF & signed dis=-0.1A
            JbdMasterCodec jbd = new JbdMasterCodec();
            byte[] d03 = new byte[23 + 4 + 9];
            d03[0] = 0x14; d03[1] = 0xA0; d03[19] = 0xFF; d03[20] = 0x03; d03[21] = 16; d03[22] = 2;
            d03[23] = 0x00; d03[24] = 0x00; d03[25] = 0xFF; d03[26] = 0xFF;
            d03[27] = 0xFF; d03[34] = 0xFF; d03[35] = 0xFF;
            byte[] r03 = JbdChecksum.BuildResponse(0x03, 0x00, d03);
            MasterTelemetrySnapshot jSnap = new MasterTelemetrySnapshot();
            AssertTrue(jbd.DecodeResponse(jbd.BuildPollRequest(1, 0, PollProfile.Standard), r03, r03.Length, jSnap).Success, "JBD 0x03 sentinel decoded");
            AssertFalse(jSnap.SOC.HasValue, "JBD SOC 0xFF skipped");
            AssertTrue(double.IsNaN(jSnap.TemperaturesC[0]) && double.IsNaN(jSnap.TemperaturesC[1]), "JBD 0x0000/0xFFFF NTC -> NaN");
            AssertFalse(jSnap.Temperature.HasValue, "JBD all-NaN NTC does not set Temperature");
            AssertEqual("0xFF", jSnap.ExtraFields["Jbd03_HumidityPct"], "JBD Hum 0xFF");
            AssertEqual("0xFFFF", jSnap.ExtraFields["Jbd03_BalanceCurr_mA"], "JBD BalCurr 0xFFFF");

            byte[] r04 = JbdChecksum.BuildResponse(0x04, 0x00, new byte[] { 0xFF, 0xFF, 0x00, 0x00 });
            AssertTrue(jbd.DecodeResponse(jbd.BuildPollRequest(1, 1, PollProfile.Standard), r04, r04.Length, jSnap).Success, "JBD 0x04 invalid cells decoded");
            AssertFalse(jSnap.ExtraFields.ContainsKey("MaxCellV_mV"), "JBD 0x04 all-invalid does not emit 0-65535");

            byte[] faData = new byte[3 + 16];
            faData[0] = 0x00; faData[1] = 0x18; faData[2] = 8; // pAddr=24: idx24=FFFF, idx25=FFFF(-0.1A), idx29=FFFF(bitmap), idx30=FFFF(bitmap), idx31=FFFF(invalid cell count)
            for (int i = 0; i < 16; i++) faData[3 + i] = 0xFF;
            byte[] rFa = JbdChecksum.BuildResponse(0xFA, 0x00, faData);
            AssertTrue(jbd.DecodeResponse(jbd.BuildReadParamRequest(24, 8), rFa, rFa.Length, jSnap).Success, "JBD 0xFA sentinel decoded");
            AssertFalse(jSnap.MaxChargeCurrent.HasValue, "JBD 0xFA idx24=0xFFFF skipped");
            AssertTrue(jSnap.MaxDischargeCurrent.HasValue, "JBD 0xFA idx25=0xFFFF signed preserved");
            AssertEqual(2, jSnap.CellCount.Value, "JBD 0xFA idx31=0xFFFF must not overwrite CellCount=2");
            AssertTrue(jSnap.RawBitmaps.ContainsKey("JbdFA_FuncConfig"), "JBD 0xFA idx29 bitmap preserved");
        }

        private static void Suite4_VoltronicCvteGrowatt_SentinelAndBounds()
        {
            // 1. Voltronic 0x0025: 0x0000/0xFFFF -> NaN (never -273.15), NtcCount=0xFFFF -> 0
            VoltronicMasterCodec volt = new VoltronicMasterCodec();
            MasterPollRequest vReq = new MasterPollRequest { TargetId = 1, FunctionCode = 0x03, StartAddress = 0x0025, RegisterCount = 4, FrameBytes = BuildModbusRead(1, 0x03, 0x0025, 4) };
            byte[] vResp = BuildVoltronicReadResponse(1, new ushort[] { 3, 0x0000, 0xFFFF, 2982 });
            MasterTelemetrySnapshot vSnap = new MasterTelemetrySnapshot();
            AssertTrue(volt.DecodeResponse(vReq, vResp, vResp.Length, vSnap).Success, "Voltronic 0x0025 mixed sentinel decoded");
            AssertTrue(double.IsNaN(vSnap.TemperaturesC[0]) && double.IsNaN(vSnap.TemperaturesC[1]), "Voltronic 0x0000/0xFFFF -> NaN");
            AssertDoubleEqual(25.05, vSnap.TemperaturesC[2], 0.05, "Voltronic valid probe decoded");
            AssertDoubleEqual(25.05, vSnap.Temperature.Value, 0.05, "Voltronic avg excludes NaN");

            byte[] vCntBad = BuildVoltronicReadResponse(1, new ushort[] { 0xFFFF, 2982 });
            MasterTelemetrySnapshot vSnapBad = new MasterTelemetrySnapshot();
            AssertTrue(volt.DecodeResponse(vReq, vCntBad, vCntBad.Length, vSnapBad).Success, "Voltronic NtcCount=0xFFFF safe");
            AssertTrue(vSnapBad.TemperaturesC == null, "Voltronic NtcCount=0xFFFF yields no bogus temps");

            // 2. CVTE: NtcCount=0xFFFF safe, -1C (0xFFFF) & -0.01A (0xFFFF) NOT filtered!
            CvteMasterCodec cvte = new CvteMasterCodec();
            MasterPollRequest cReqNtc = new MasterPollRequest { TargetId = 1, FunctionCode = 0x03, StartAddress = 0x0060, RegisterCount = 7, FrameBytes = BuildModbusRead(1, 0x03, 0x0060, 7) };
            byte[] cRespNtc = BuildStandardModbusReadResponse(1, 0x03, new ushort[] { 0xFFFF, 0xFFFF, 25, 25, 0xFFFF, 25, 25 });
            MasterTelemetrySnapshot cSnap = new MasterTelemetrySnapshot();
            AssertTrue(cvte.DecodeResponse(cReqNtc, cRespNtc, cRespNtc.Length, cSnap).Success, "CVTE 0x0060 NtcCount=0xFFFF safe");
            AssertTrue(cSnap.TemperaturesC == null, "CVTE NtcCount=0xFFFF does not fabricate 10 NTCs");
            AssertEqual("-1", cSnap.ExtraFields["EnvTemp_C"], "CVTE EnvTemp -1C preserved");

            MasterPollRequest cReqCore = new MasterPollRequest { TargetId = 1, FunctionCode = 0x03, StartAddress = 0x0020, RegisterCount = 4, FrameBytes = BuildModbusRead(1, 0x03, 0x0020, 4) };
            byte[] cRespCore = BuildStandardModbusReadResponse(1, 0x03, new ushort[] { 0x0060, 5200, 0xFFFF, 0xFFFF });
            AssertTrue(cvte.DecodeResponse(cReqCore, cRespCore, cRespCore.Length, cSnap).Success, "CVTE core -0.01A/-1C decoded");
            AssertDoubleEqual(-0.01, cSnap.Current.Value, 0.0001, "CVTE -0.01A preserved");
            AssertDoubleEqual(-1.0, cSnap.Temperature.Value, 0.01, "CVTE -1C preserved");

            // 3. Growatt 0x0071: trims trailing 0 only, preserves middle 0 slot
            GrowattMasterCodec grow = new GrowattMasterCodec();
            MasterPollRequest gReq = new MasterPollRequest { TargetId = 1, FunctionCode = 0x03, StartAddress = 0x0071, RegisterCount = 5, FrameBytes = BuildModbusRead(1, 0x03, 0x0071, 5) };
            byte[] gResp = BuildStandardModbusReadResponse(1, 0x03, new ushort[] { 3300, 0, 3310, 0, 0 });
            MasterTelemetrySnapshot gSnap = new MasterTelemetrySnapshot();
            AssertTrue(grow.DecodeResponse(gReq, gResp, gResp.Length, gSnap).Success, "Growatt 0x0071 decoded");
            AssertEqual(3, gSnap.CellVoltagesMv.Length, "Growatt trims trailing 0s -> length 3");
            AssertEqual((ushort)0, gSnap.CellVoltagesMv[1], "Growatt preserves middle 0 slot without shifting");

            // 4. CaptureReportExporter Markdown: NaN temp -> --, invalid cell -> -- / 未支持
            MasterTelemetrySnapshot expSnap = new MasterTelemetrySnapshot { ProtocolName = "PYLONTECH (RS485 ASCII)", CellVoltagesMv = new ushort[] { 3300, 0xFFFF }, TemperaturesC = new double[] { double.NaN, 25.0 } };
            string md = CaptureReportExporter.ExportMarkdown(new CaptureReportContext { Snapshot = expSnap });
            AssertNotContains(md, "NaN", "ExportMarkdown never outputs literal NaN");
            AssertContains(md, "| Cell #2 | -- | -- | 未支持 |", "ExportMarkdown marks 0xFFFF cell as 未支持");
            AssertContains(md, "| Temp #1 | -- |", "ExportMarkdown formats NaN temp as --");
        }

        private static void Suite5_DashboardFieldCatalog_And_RefactoredMasterDashboard()
        {
            // 1. FormatPylonModuleCode 4 branches
            AssertEqual("未支持(0xFFFF)", DashboardFieldCatalog.FormatPylonModuleCode("FFFF"), "Mod FFFF");
            AssertEqual("组3·包4 (0x0034)", DashboardFieldCatalog.FormatPylonModuleCode("0034"), "Mod 0034");
            AssertEqual("单组·包2 (0x0002)", DashboardFieldCatalog.FormatPylonModuleCode("0002"), "Mod 0002");
            AssertEqual("组1·包2 (0x0102)", DashboardFieldCatalog.FormatPylonModuleCode("0102"), "Mod 0102");

            // 2. 32-bit Jbd03_Balance & 7th-protocol suffix fallback & negative CVTE not marked IsUnsupported
            MasterTelemetrySnapshot catSnap = new MasterTelemetrySnapshot { ProtocolName = "CVTE (Modbus RTU)" };
            catSnap.RawBitmaps["Jbd03_Balance"] = "0x80000001";
            catSnap.ExtraFields["CustomProbe_C"] = "28.5";
            catSnap.ExtraFields["Pylon61_Volt_mV"] = "0xFFFF";
            catSnap.RawRegisters["0x0023"] = 0xFFFF; // CVTE -1C
            List<DashboardDetailRow> rows = DashboardFieldCatalog.BuildDetailRows(catSnap);
            bool foundBal = false, foundFb = false, foundUnsup = false, foundCvteNeg = false;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].RowKey == "B:Jbd03_Balance") { foundBal = true; AssertContains(rows[i].DisplayValue, "#1, #32", "32-bit balance bits"); }
                if (rows[i].RowKey == "E:CustomProbe_C") { foundFb = true; AssertEqual("温度与热管理", rows[i].Group, "Suffix _C group"); AssertEqual("28.5 °C", rows[i].DisplayValue, "Suffix _C unit"); }
                if (rows[i].RowKey == "E:Pylon61_Volt_mV") { foundUnsup = true; AssertTrue(rows[i].IsUnsupported, "0xFFFF marked IsUnsupported"); }
                if (rows[i].RowKey == "R:0x0023") { foundCvteNeg = true; AssertFalse(rows[i].IsUnsupported, "CVTE 0xFFFF (-1C) not marked IsUnsupported"); }
            }
            AssertTrue(foundBal && foundFb && foundUnsup && foundCvteNeg, "All catalog row checks hit");

            // 3. MasterDashboardControl 4-Tab, 0xFFFF cell slot, deduplicated temps, Tab3 filter & SyncGridRows reorder
            using (MasterDashboardControl dash = new MasterDashboardControl())
            {
                AssertEqual(4, dash.LatencyRowCount, "Tab 4 LatencyRowCount == 4");
                MasterTelemetrySnapshot s = new MasterTelemetrySnapshot
                {
                    ProtocolName = "SHENGYANG (RS485 V1.30)",
                    TargetId = 1,
                    SuccessfulFrames = 5,
                    Voltage = 52.8,
                    Current = 10.0,
                    SOC = 80.0,
                    Temperature = 26.0,
                    CellVoltagesMv = new ushort[] { 3300, 0xFFFF, 3300 },
                    TemperaturesC = new double[] { 27.0, 25.0, 30.0 }
                };
                s.ExtraFields["EnvTemp_C"] = "24.0";
                s.ExtraFields["Pylon61_Volt_mV"] = "0xFFFF";
                s.ExtraFields["Z_Extra_A"] = "12.3";
                s.ExtraFields["A_Extra_A"] = "4.5";

                dash.UpdateData(s, new LatencyStatsSnapshot());
                AssertEqual(3, dash.CellRowCount, "Fixed 3 cell rows including 0xFFFF slot");
                AssertEqual(4, dash.TempRowCount, "Shengyang 3 named + EnvTemp == 4");
                System.Windows.Forms.DataGridView cellGrid = FindGridByFirstHeader(dash, "节号");
                AssertEqual("0", cellGrid.Rows[0].Cells[2].Value.ToString(), "Cell delta 0 normalized without +/-");
                AssertEqual("未支持", cellGrid.Rows[1].Cells[3].Value.ToString(), "Invalid cell marked 未支持");

                // Default D2 hideUnsupported = true hides Pylon61_Volt_mV (3 visible of 4 total)
                AssertEqual(3, dash.RawRowCount, "Tab 3 hides 1 unsupported item by default");
                AssertContains(dash.DetailCountText, "已隐藏 1 项", "DetailCountText reports hidden count");
                dash.SetDetailFilter("全部分组", "", false);
                AssertEqual(4, dash.RawRowCount, "Tab 3 shows all 4 items when hideUnsupported=false");
                dash.SetDetailFilter("温度与热管理", "环境", true);
                AssertEqual(1, dash.RawRowCount, "Tab 3 group + keyword filter");
                dash.SetDetailFilter("全部分组", "", true);

                // SyncGridRows order preservation when inserting a new earlier key
                MasterTelemetrySnapshot sReordered = s.Clone();
                sReordered.ExtraFields["00_First_A"] = "1.0";
                dash.UpdateData(sReordered, new LatencyStatsSnapshot());
                System.Windows.Forms.DataGridView rawGrid = FindGridByFirstHeader(dash, "分组");
                AssertEqual("00_First_A", rawGrid.Rows[0].Cells[1].Value.ToString(), "SyncGridRows inserts earlier key at exact sorted index");
            }

            // 4. TelemetryVersion increments on ResetTelemetryAndStats & ExecuteTransaction
            MasterPollingEngine eng = new MasterPollingEngine();
            long v0 = eng.TelemetryVersion;
            eng.ResetTelemetryAndStats();
            AssertTrue(eng.TelemetryVersion > v0, "TelemetryVersion increments on ResetTelemetryAndStats");
        }
    }
}
