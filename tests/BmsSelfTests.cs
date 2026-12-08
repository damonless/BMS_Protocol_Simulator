using System;
using System.IO;
using System.Text;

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

            // Suite 2: Framer Baseline Seams
            RunTest("Suite2_TryExtractSlaveFrame_CleanFrames", Suite2_TryExtractSlaveFrame_CleanFrames);
            RunTest("Suite2_TryExtractSlaveFrame_IdleAndReset", Suite2_TryExtractSlaveFrame_IdleAndReset);
            RunTest("Suite2_TryExtractMasterResponseFrame_CleanFrames", Suite2_TryExtractMasterResponseFrame_CleanFrames);

            // Suite 3: BmsDataModel & INI Persistence
            RunTest("Suite3_BmsDataModel_ProfilesAndProtection", Suite3_BmsDataModel_ProfilesAndProtection);
            RunTest("Suite3_SimulatorDefaultsConfig_IniRoundTrip", Suite3_SimulatorDefaultsConfig_IniRoundTrip);

            // Suite 5: ParameterValidator, H9 & Interlocks
            RunTest("Suite5_ParameterValidator_CoreBounds", Suite5_ParameterValidator_CoreBounds);
            RunTest("Suite5_ParameterValidator_H9_ConditionalCutoff", Suite5_ParameterValidator_H9_ConditionalCutoff);
            RunTest("Suite5_ParameterValidator_ProtocolBounds", Suite5_ParameterValidator_ProtocolBounds);
            RunTest("Suite5_ParameterValidator_RoundingAndLimits", Suite5_ParameterValidator_RoundingAndLimits);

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
                CurrentCutoffVolt = 42M,
                IsCutoffEnabled = true,
                ProtocolType = BmsProtocolType.PYLONTECH_ASCII,
                WorkMode = WorkMode.SlaveSimulator
            };
            AssertFalse(ParameterValidator.ValidateNumericValue(NumericParamKind.CVVoltage, 25M, ctxEnabled, out msg), "H9: CV<=Cutoff rejected when enabled");

            ValidationContext ctxDisabled = new ValidationContext
            {
                CurrentCutoffVolt = 42M,
                IsCutoffEnabled = false,
                ProtocolType = BmsProtocolType.CVTE,
                WorkMode = WorkMode.SlaveSimulator
            };
            AssertTrue(ParameterValidator.ValidateNumericValue(NumericParamKind.CVVoltage, 28.8M, ctxDisabled, out msg), "H9: CV<=Cutoff allowed when Cutoff disabled");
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
    }
}
