using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO.Ports;
using System.Text;
using System.Threading;

namespace BMS_Protocol_Simulator
{
    public interface ISerialTransport
    {
        bool IsOpen { get; }
        int BaudRate { get; }
        int DataBits { get; }
        Parity Parity { get; }
        StopBits StopBits { get; }
        int ReadTimeout { get; set; }
        int BytesToRead { get; }
        void DiscardInBuffer();
        void Write(byte[] buffer, int offset, int count);
        int Read(byte[] buffer, int offset, int count);
    }

    public sealed class SerialPortTransport : ISerialTransport
    {
        private readonly SerialPort _port;
        public SerialPortTransport(SerialPort port) { if (port == null) throw new ArgumentNullException("port"); _port = port; }
        public bool IsOpen { get { return _port.IsOpen; } }
        public int BaudRate { get { return _port.BaudRate; } }
        public int DataBits { get { return _port.DataBits; } }
        public Parity Parity { get { return _port.Parity; } }
        public StopBits StopBits { get { return _port.StopBits; } }
        public int ReadTimeout { get { return _port.ReadTimeout; } set { _port.ReadTimeout = value; } }
        public int BytesToRead { get { return _port.BytesToRead; } }
        public void DiscardInBuffer() { _port.DiscardInBuffer(); }
        public void Write(byte[] buffer, int offset, int count) { _port.Write(buffer, offset, count); }
        public int Read(byte[] buffer, int offset, int count) { return _port.Read(buffer, offset, count); }
    }

    public sealed class MasterPollRequest
    {
        public byte TargetId { get; set; } public int PollPhase { get; set; } public int TotalPhases { get; set; }
        public byte[] FrameBytes { get; set; } public byte FunctionCode { get; set; }
        public ushort StartAddress { get; set; } public ushort RegisterCount { get; set; }
        public string RequestTag { get; set; } public int ResponseTimeoutMs { get; set; }
        public MasterPollRequest() { ResponseTimeoutMs = MasterPollingEngine.DefaultResponseTimeoutMs; }
    }

    public sealed class MasterDecodeResult
    {
        public bool Success { get; set; } public bool IsProtocolException { get; set; } public bool IsChecksumError { get; set; }
        public string Summary { get; set; } public string ErrorReason { get; set; }
    }

    public interface IMasterProtocolCodec
    {
        string ProtocolName { get; }
        int GetPhaseCount(PollProfile profile);
        MasterPollRequest BuildPollRequest(byte targetId, int pollPhase, PollProfile profile);
        MasterDecodeResult DecodeResponse(MasterPollRequest request, byte[] rxFrame, int rxLength, MasterTelemetrySnapshot snapshot);
        byte[] GetScanAddressCandidates();
        bool ValidateScanResponse(byte probedId, byte[] txProbe, byte[] rxFrame, int rxLength, out byte confirmedId);
    }

    public sealed class LegacyHandlerMasterCodec : IMasterProtocolCodec
    {
        private const double SentinelNeg = -987654.321;
        private const double SentinelPos = 987654.321;
        private readonly IBmsProtocolHandler _handler;

        public LegacyHandlerMasterCodec(IBmsProtocolHandler handler) { if (handler == null) throw new ArgumentNullException("handler"); _handler = handler; }
        internal IBmsProtocolHandler InnerHandler { get { return _handler; } }
        public string ProtocolName { get { return _handler.ProtocolName; } }
        public int GetPhaseCount(PollProfile profile) { return Math.Max(1, _handler.MasterPollPhaseCount); }

        public MasterPollRequest BuildPollRequest(byte targetId, int pollPhase, PollProfile profile)
        {
            int total = GetPhaseCount(profile);
            int phase = ((pollPhase % total) + total) % total;
            byte[] frame = _handler.BuildMasterPollFrame(targetId, phase);
            byte fc = 0; ushort start = 0; ushort count = 0; string tag = "";

            if (_handler is PylontechAsciiHandler && frame != null && frame.Length >= 10)
            {
                string ascii = Encoding.ASCII.GetString(frame);
                string cid2 = ascii.Length >= 9 ? ascii.Substring(7, 2) : "61";
                byte.TryParse(cid2, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out fc);
                tag = "CID2=" + cid2 + "H";
            }
            else if (_handler is JbdBinaryHandler && frame != null && frame.Length >= 4)
            {
                fc = frame[2]; tag = "CMD=0x" + fc.ToString("X2");
            }
            else if (frame != null && frame.Length >= 8)
            {
                fc = frame[1]; start = (ushort)((frame[2] << 8) | frame[3]); count = (ushort)((frame[4] << 8) | frame[5]);
                tag = string.Format("FC=0x{0:X2} 0x{1:X4}+{2}", fc, start, count);
            }
            else if (frame != null && frame.Length >= 4)
            {
                fc = frame[1]; tag = "FC=0x" + fc.ToString("X2");
            }

            return new MasterPollRequest
            {
                TargetId = targetId, PollPhase = phase, TotalPhases = total, FrameBytes = frame,
                FunctionCode = fc, StartAddress = start, RegisterCount = count, RequestTag = tag
            };
        }

        public MasterDecodeResult DecodeResponse(MasterPollRequest request, byte[] rxFrame, int rxLength, MasterTelemetrySnapshot snapshot)
        {
            MasterDecodeResult res = new MasterDecodeResult();
            if (rxFrame == null || rxLength <= 0 || rxLength > rxFrame.Length) { res.ErrorReason = "Empty response frame"; return res; }
            byte[] exact = MasterPollingEngine.SliceCopy(rxFrame, 0, rxLength);
            if (!PrecheckIntegrityAndExceptions(exact, res)) return res;

            BmsDataModel probeA = CreateSentinelModel(SentinelNeg, -11111, -1, false);
            BmsDataModel probeB = CreateSentinelModel(SentinelPos, -22222, -2, true);
            string infoA, infoB;
            if (!_handler.TryDecodeMasterResponse(exact, exact.Length, probeA, out infoA) ||
                !_handler.TryDecodeMasterResponse(exact, exact.Length, probeB, out infoB))
            {
                res.ErrorReason = !string.IsNullOrEmpty(infoA) ? infoA : "Master decode failed";
                res.Summary = res.ErrorReason; return res;
            }
            if (snapshot != null)
            {
                ApplyDifferential(probeA, probeB, snapshot);
                snapshot.LastUpdatedUtc = DateTime.UtcNow;
                snapshot.ProtocolName = ProtocolName;
                if (request != null) snapshot.TargetId = request.TargetId;
                snapshot.SuccessfulFrames++;
            }
            res.Success = true; res.Summary = infoA; return res;
        }

        private bool PrecheckIntegrityAndExceptions(byte[] exact, MasterDecodeResult res)
        {
            if (_handler is PylontechAsciiHandler)
            {
                if (!PylonChecksum.Verify(exact)) { res.IsChecksumError = true; res.ErrorReason = "Pylontech checksum invalid"; return false; }
                string ascii = Encoding.ASCII.GetString(exact);
                string rtn = ascii.Length >= 9 ? ascii.Substring(7, 2) : "";
                if (rtn != "00")
                {
                    res.IsProtocolException = true; res.ErrorReason = "RTN=" + rtn;
                    res.Summary = string.Format("[PYLON] 从机异常返回 RTN={0}", rtn); return false;
                }
                return true;
            }
            if (_handler is JbdBinaryHandler)
            {
                int coreLen;
                if (!JbdChecksum.VerifyResponse(exact, 0, exact.Length, out coreLen)) { res.IsChecksumError = true; res.ErrorReason = "JBD checksum invalid"; return false; }
                if (exact[2] != 0x00)
                {
                    string errSummary;
                    _handler.TryDecodeMasterResponse(exact, exact.Length, new BmsDataModel(), out errSummary);
                    res.IsProtocolException = true;
                    res.Summary = string.IsNullOrEmpty(errSummary) ? string.Format("[JBD V12] 异常状态 0x{0:X2}", exact[2]) : errSummary;
                    res.ErrorReason = string.Format("JBD status 0x{0:X2}", exact[2]); return false;
                }
                return true;
            }
            if (exact.Length < 5) { res.ErrorReason = "Modbus frame too short"; return false; }
            if (!ModbusCrc.Check(exact, exact.Length)) { res.IsChecksumError = true; res.ErrorReason = "Modbus CRC invalid"; return false; }
            if ((exact[1] & 0x80) != 0 && exact.Length == 5)
            {
                res.IsProtocolException = true;
                res.Summary = string.Format("[Modbus] 从机异常响应 ID:{0:X2}, FC:0x{1:X2}, 错误码:0x{2:X2}", exact[0], exact[1], exact[2]);
                res.ErrorReason = string.Format("Modbus exception 0x{0:X2}", exact[2]); return false;
            }
            return true;
        }

        public byte[] GetScanAddressCandidates()
        {
            if (_handler is JbdBinaryHandler) return new byte[] { 1 };
            if (_handler is PylontechAsciiHandler)
            {
                byte[] p = new byte[14]; for (int i = 0; i < 14; i++) p[i] = (byte)(i + 2); return p;
            }
            byte[] list = new byte[(_handler is LibModbusHandler) ? 16 : 15];
            for (int i = 0; i < 15; i++) list[i] = (byte)(i + 1);
            if (_handler is LibModbusHandler) list[15] = 0;
            return list;
        }

        public bool ValidateScanResponse(byte probedId, byte[] txProbe, byte[] rxFrame, int rxLength, out byte confirmedId)
        {
            confirmedId = probedId;
            if (rxFrame == null || rxLength <= 0 || rxLength > rxFrame.Length) return false;
            if (txProbe != null && rxLength == txProbe.Length && MasterPollingEngine.IsExactEcho(txProbe, rxFrame, rxLength)) return false;

            byte[] exact = MasterPollingEngine.SliceCopy(rxFrame, 0, rxLength);
            if (_handler is PylontechAsciiHandler)
            {
                if (!PylonChecksum.Verify(exact)) return false;
                string ascii = Encoding.ASCII.GetString(exact);
                byte adr;
                if (ascii.Length < 18 || !byte.TryParse(ascii.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out adr)) return false;
                if (adr != probedId || ascii.Substring(7, 2) != "00") return false;
                confirmedId = adr; return true;
            }
            if (_handler is JbdBinaryHandler)
            {
                int coreLen;
                if (!JbdChecksum.VerifyResponse(exact, 0, exact.Length, out coreLen)) return false;
                if (txProbe == null || txProbe.Length < 3 || exact[1] != txProbe[2]) return false;
                confirmedId = 1; return true;
            }
            if (exact.Length < 5 || !ModbusCrc.Check(exact, exact.Length) || exact[0] != probedId) return false;
            confirmedId = exact[0]; return true;
        }

        private static BmsDataModel CreateSentinelModel(double num, int cycle, int cellCount, bool flag)
        {
            BmsDataModel m = new BmsDataModel { CellCount = cellCount, CycleCount = cycle };
            m.Voltage = num; m.Current = num; m.Temperature = num; m.SOC = num; m.SOH = num;
            m.RemainingCapacity = num; m.FullCapacity = num; m.MaxChargeCurrent = num; m.MaxDischargeCurrent = num; m.CVVoltage = num; m.CutoffVoltage = num;
            m.StatusChargeEnable = flag; m.StatusDischargeEnable = flag; m.StatusForceCharge = flag; m.StatusFullCharge = flag; m.StatusBalancing = flag; m.StatusSleep = flag;
            m.WarnSingleOverVolt = flag; m.WarnSingleUnderVolt = flag; m.WarnGlobalOverVolt = flag; m.WarnGlobalUnderVolt = flag; m.WarnOverCurrent = flag;
            m.WarnHighTemp = flag; m.WarnLowTemp = flag; m.WarnVoltDiff = flag; m.WarnLowCapacity = flag;
            m.ProtOverVolt = flag; m.ProtUnderVolt = flag; m.ProtOverCurrent = flag; m.ProtShortCircuit = flag;
            m.ProtHighTemp = flag; m.ProtUnderTemp = flag; m.ProtSystemFault = flag; m.ProtSoftStart = flag;
            return m;
        }

        private static void ApplyDifferential(BmsDataModel a, BmsDataModel b, MasterTelemetrySnapshot s)
        {
            if (Math.Abs(a.Voltage - b.Voltage) < 1e-6) s.Voltage = a.Voltage; if (Math.Abs(a.Current - b.Current) < 1e-6) s.Current = a.Current;
            if (Math.Abs(a.Temperature - b.Temperature) < 1e-6) s.Temperature = a.Temperature; if (Math.Abs(a.SOC - b.SOC) < 1e-6) s.SOC = a.SOC;
            if (Math.Abs(a.SOH - b.SOH) < 1e-6) s.SOH = a.SOH; if (Math.Abs(a.RemainingCapacity - b.RemainingCapacity) < 1e-6) s.RemainingCapacity = a.RemainingCapacity;
            if (Math.Abs(a.FullCapacity - b.FullCapacity) < 1e-6) s.FullCapacity = a.FullCapacity; if (Math.Abs(a.MaxChargeCurrent - b.MaxChargeCurrent) < 1e-6) s.MaxChargeCurrent = a.MaxChargeCurrent;
            if (Math.Abs(a.MaxDischargeCurrent - b.MaxDischargeCurrent) < 1e-6) s.MaxDischargeCurrent = a.MaxDischargeCurrent; if (Math.Abs(a.CVVoltage - b.CVVoltage) < 1e-6) s.CVVoltage = a.CVVoltage;
            if (Math.Abs(a.CutoffVoltage - b.CutoffVoltage) < 1e-6) s.CutoffVoltage = a.CutoffVoltage;
            if (a.CycleCount == b.CycleCount) s.CycleCount = a.CycleCount; if (a.CellCount == b.CellCount) s.CellCount = a.CellCount;
            if (a.StatusChargeEnable == b.StatusChargeEnable) s.StatusChargeEnable = a.StatusChargeEnable; if (a.StatusDischargeEnable == b.StatusDischargeEnable) s.StatusDischargeEnable = a.StatusDischargeEnable;
            if (a.StatusForceCharge == b.StatusForceCharge) s.StatusForceCharge = a.StatusForceCharge; if (a.StatusFullCharge == b.StatusFullCharge) s.StatusFullCharge = a.StatusFullCharge;
            if (a.StatusBalancing == b.StatusBalancing) s.StatusBalancing = a.StatusBalancing; if (a.StatusSleep == b.StatusSleep) s.StatusSleep = a.StatusSleep;
            if (a.WarnSingleOverVolt == b.WarnSingleOverVolt) s.WarnSingleOverVolt = a.WarnSingleOverVolt; if (a.WarnSingleUnderVolt == b.WarnSingleUnderVolt) s.WarnSingleUnderVolt = a.WarnSingleUnderVolt;
            if (a.WarnGlobalOverVolt == b.WarnGlobalOverVolt) s.WarnGlobalOverVolt = a.WarnGlobalOverVolt; if (a.WarnGlobalUnderVolt == b.WarnGlobalUnderVolt) s.WarnGlobalUnderVolt = a.WarnGlobalUnderVolt;
            if (a.WarnOverCurrent == b.WarnOverCurrent) s.WarnOverCurrent = a.WarnOverCurrent; if (a.WarnHighTemp == b.WarnHighTemp) s.WarnHighTemp = a.WarnHighTemp;
            if (a.WarnLowTemp == b.WarnLowTemp) s.WarnLowTemp = a.WarnLowTemp; if (a.WarnVoltDiff == b.WarnVoltDiff) s.WarnVoltDiff = a.WarnVoltDiff;
            if (a.WarnLowCapacity == b.WarnLowCapacity) s.WarnLowCapacity = a.WarnLowCapacity;
            if (a.ProtOverVolt == b.ProtOverVolt) s.ProtOverVolt = a.ProtOverVolt; if (a.ProtUnderVolt == b.ProtUnderVolt) s.ProtUnderVolt = a.ProtUnderVolt;
            if (a.ProtOverCurrent == b.ProtOverCurrent) s.ProtOverCurrent = a.ProtOverCurrent; if (a.ProtShortCircuit == b.ProtShortCircuit) s.ProtShortCircuit = a.ProtShortCircuit;
            if (a.ProtHighTemp == b.ProtHighTemp) s.ProtHighTemp = a.ProtHighTemp; if (a.ProtUnderTemp == b.ProtUnderTemp) s.ProtUnderTemp = a.ProtUnderTemp;
            if (a.ProtSystemFault == b.ProtSystemFault) s.ProtSystemFault = a.ProtSystemFault; if (a.ProtSoftStart == b.ProtSoftStart) s.ProtSoftStart = a.ProtSoftStart;
        }
    }

    public sealed class MasterPollingEngine
    {
        public const int BlockingReadTimeoutMs = 10;
        public const int DefaultResponseTimeoutMs = 280;
        public const int DefaultInterByteGapMs = 45;

        private struct ReadLoopOutcome
        {
            public byte[] ExtractedFrame, LeadingNoise, TrailingNoise, RawPartial;
            public bool HasFirstByte, Cancelled, TransportFailed, IsDisconnectError;
            public long FirstByteTicks, LastByteTicks;
            public string TransportError;
        }

        private readonly object _snapshotLock = new object();
        private readonly MasterTelemetrySnapshot _masterSnapshot = new MasterTelemetrySnapshot();
        private readonly LatencyStatistics _latencyStats = new LatencyStatistics();
        private volatile int _pollProfileInt = (int)PollProfile.Standard;
        private long _nextTransactionId = 0;
        private long _telemetryVersion = 0;

        public CaptureRingBuffer CaptureBuffer { get; private set; }
        public PollProfile PollProfile { get { return (PollProfile)_pollProfileInt; } set { _pollProfileInt = (int)value; } }
        public bool LastScanDisconnected { get; private set; }
        public string LastScanDisconnectReason { get; private set; }
        public MasterPollingEngine() : this(CaptureRingBuffer.DefaultCapacity) { }
        public MasterPollingEngine(int captureCapacity) { CaptureBuffer = new CaptureRingBuffer(captureCapacity); }
        public static IMasterProtocolCodec CreateDefaultCodec(IBmsProtocolHandler handler)
        {
            if (handler == null) throw new ArgumentNullException("handler");
            IMasterProtocolCodec codec = MasterModbusCodecs.TryCreate(handler) ?? MasterPylonJbdCodecs.TryCreate(handler);
            return codec != null ? codec : new LegacyHandlerMasterCodec(handler);
        }
        public long TelemetryVersion { get { return Interlocked.Read(ref _telemetryVersion); } }
        public MasterTelemetrySnapshot GetSnapshotCopy() { lock (_snapshotLock) { return _masterSnapshot.Clone(); } }
        public LatencyStatsSnapshot GetLatencyStats() { return _latencyStats.GetSnapshot(); }
        public void ResetTelemetryAndStats() { lock (_snapshotLock) { _masterSnapshot.Reset(); } _latencyStats.Reset(); Interlocked.Increment(ref _telemetryVersion); }
        public void ClearCaptureBuffer() { CaptureBuffer.Clear(); }

        public int DrainUnsolicitedBusNoise(ISerialTransport transport, string protocolName, byte targetId, Action<CaptureRecord> onCapture)
        {
            Exception ignored; return TryDrainUnsolicitedBusNoise(transport, protocolName, targetId, onCapture, out ignored);
        }

        private int TryDrainUnsolicitedBusNoise(ISerialTransport transport, string protocolName, byte targetId, Action<CaptureRecord> onCapture, out Exception fatalEx)
        {
            fatalEx = null;
            if (transport == null || !transport.IsOpen) return 0;
            int avail;
            try { avail = transport.BytesToRead; } catch (Exception ex) { if (IsFatalTransportException(ex, transport)) fatalEx = ex; return 0; }
            if (avail <= 0) return 0;
            byte[] buf = new byte[Math.Min(4096, avail)]; int total = 0;
            while (total < buf.Length)
            {
                int availNow; try { availNow = transport.BytesToRead; } catch (Exception ex) { if (IsFatalTransportException(ex, transport)) fatalEx = ex; break; }
                if (availNow <= 0) break;
                int n;
                try { n = transport.Read(buf, total, Math.Min(availNow, buf.Length - total)); }
                catch (TimeoutException) { break; }
                catch (Exception ex) { if (IsFatalTransportException(ex, transport)) fatalEx = ex; break; }
                if (n <= 0) break;
                total += n;
            }
            if (total > 0) RecordBusNoise(0, protocolName, targetId, SliceCopy(buf, 0, total), "Unsolicited bus data", onCapture);
            return total;
        }

        public PollTransaction ExecuteTransaction(ISerialTransport transport, IMasterProtocolCodec codec, MasterPollRequest request,
            Func<bool> shouldContinue = null, Action<CaptureRecord> onCapture = null)
        {
            if (codec == null) throw new ArgumentNullException("codec");
            if (request == null) throw new ArgumentNullException("request");

            long txId = Interlocked.Increment(ref _nextTransactionId);
            byte[] txBytes = request.FrameBytes != null ? (byte[])request.FrameBytes.Clone() : new byte[0];
            PollTransaction tx = new PollTransaction
            {
                TransactionId = txId, Timestamp = DateTime.Now, ProtocolName = codec.ProtocolName, TargetId = request.TargetId,
                PollPhase = request.PollPhase, TotalPhases = request.TotalPhases, FunctionCode = request.FunctionCode,
                StartAddress = request.StartAddress, RegisterCount = request.RegisterCount, RequestTag = request.RequestTag,
                TxBytes = txBytes, Status = PollTransactionStatus.Pending
            };
            if (transport == null || !transport.IsOpen || txBytes.Length == 0)
            {
                tx.Status = PollTransactionStatus.TransportError; tx.IsDisconnectError = (transport == null || !transport.IsOpen); tx.ErrorDetail = "Transport closed or empty TX"; return tx;
            }
            Exception drainEx; TryDrainUnsolicitedBusNoise(transport, codec.ProtocolName, request.TargetId, onCapture, out drainEx);
            if (drainEx != null) { tx.Status = PollTransactionStatus.TransportError; tx.IsDisconnectError = true; tx.ErrorDetail = drainEx.Message; return tx; }

            double txWireMs = TransactionTiming.ComputeTxWireMs(txBytes.Length, transport.BaudRate, transport.DataBits, transport.Parity, transport.StopBits);
            long txStartTicks = Stopwatch.GetTimestamp();
            try { transport.Write(txBytes, 0, txBytes.Length); }
            catch (Exception ex) { tx.Status = PollTransactionStatus.TransportError; tx.ErrorDetail = ex.Message; tx.IsDisconnectError = IsFatalTransportException(ex, transport); return tx; }

            string txSum = string.Format("[TX] ID:{0} Phase:{1}/{2} {3}", request.TargetId, request.PollPhase + 1, Math.Max(1, request.TotalPhases), request.RequestTag ?? "");
            AppendAndNotify(BuildRecord(txId, true, CaptureRecordKind.TxRequest, codec.ProtocolName, request.TargetId,
                request.FunctionCode, request.StartAddress, request.RegisterCount, request.RequestTag, txBytes, txBytes,
                new TransactionTiming { TxWireMs = txWireMs, HasResponse = false }, txSum, ""), onCapture);

            int timeoutMs = request.ResponseTimeoutMs > 0 ? request.ResponseTimeoutMs : DefaultResponseTimeoutMs;
            ReadLoopOutcome readOut = ReadResponseLoop(transport, codec, txBytes, timeoutMs, 2048, shouldContinue);
            if (readOut.TransportFailed) { tx.Status = PollTransactionStatus.TransportError; tx.ErrorDetail = readOut.TransportError; tx.IsDisconnectError = readOut.IsDisconnectError; return tx; }
            if (readOut.LeadingNoise != null && readOut.LeadingNoise.Length > 0)
                RecordBusNoise(txId, codec.ProtocolName, request.TargetId, readOut.LeadingNoise, "Leading bus noise", onCapture);

            TransactionTiming timing = BuildTiming(txWireMs, txStartTicks, readOut.HasFirstByte, readOut.FirstByteTicks, readOut.LastByteTicks);
            tx.Timing = timing;

            CaptureRecordKind rxKind; byte[] rxFinal; string summary; string err = "";
            if (readOut.ExtractedFrame != null)
            {
                rxFinal = readOut.ExtractedFrame;
                MasterDecodeResult dec;
                lock (_snapshotLock)
                {
                    dec = codec.DecodeResponse(request, rxFinal, rxFinal.Length, _masterSnapshot);
                    if (dec.IsProtocolException) _masterSnapshot.ExceptionFrames++;
                }
                if (dec.Success) { tx.Status = PollTransactionStatus.Completed; rxKind = CaptureRecordKind.RxValid; summary = dec.Summary; _latencyStats.Record(timing); Interlocked.Increment(ref _telemetryVersion); }
                else if (dec.IsProtocolException) { tx.Status = PollTransactionStatus.ExceptionResponse; rxKind = CaptureRecordKind.RxException; summary = dec.Summary; err = dec.ErrorReason; _latencyStats.Record(timing); Interlocked.Increment(ref _telemetryVersion); }
                else if (dec.IsChecksumError) { tx.Status = PollTransactionStatus.ChecksumError; rxKind = CaptureRecordKind.RxBadChecksum; err = dec.ErrorReason; summary = "[RX校验错误] " + err; }
                else { tx.Status = PollTransactionStatus.DecodeError; rxKind = CaptureRecordKind.RxDecodeFailed; err = dec.ErrorReason; summary = "[RX解码失败] " + err; }
            }
            else if (readOut.RawPartial != null && readOut.RawPartial.Length > 0)
            {
                rxFinal = readOut.RawPartial;
                bool badChk = IsLikelyBadChecksum(rxFinal, codec);
                tx.Status = badChk ? PollTransactionStatus.ChecksumError : PollTransactionStatus.ShortFrame;
                rxKind = badChk ? CaptureRecordKind.RxBadChecksum : CaptureRecordKind.RxShortOrTruncated;
                err = badChk ? "Checksum mismatch" : string.Format("Short/truncated frame ({0}B)", rxFinal.Length);
                summary = badChk ? "[RX校验错误] 帧校验未通过" : string.Format("[RX残帧/短包] 收到 {0} 字节", rxFinal.Length);
            }
            else
            {
                rxFinal = new byte[0];
                tx.Status = readOut.Cancelled ? PollTransactionStatus.Cancelled : PollTransactionStatus.Timeout;
                rxKind = CaptureRecordKind.RxTimeout;
                err = readOut.Cancelled ? "Cancelled" : string.Format("No response within {0}ms", timeoutMs);
                summary = readOut.Cancelled ? "[RX取消]" : string.Format("[RX超时] {0}ms 未收到应答", timeoutMs);
            }

            tx.RxBytes = rxFinal; tx.DecodedSummary = summary; tx.ErrorDetail = err;
            AppendAndNotify(BuildRecord(txId, false, rxKind, codec.ProtocolName, request.TargetId,
                request.FunctionCode, request.StartAddress, request.RegisterCount, request.RequestTag,
                txBytes, rxFinal, timing, summary, err), onCapture);
            if (readOut.TrailingNoise != null && readOut.TrailingNoise.Length > 0)
                RecordBusNoise(txId, codec.ProtocolName, request.TargetId, readOut.TrailingNoise, "Trailing bus noise", onCapture);
            return tx;
        }

        public List<byte> RunScan(ISerialTransport transport, IMasterProtocolCodec codec, Func<bool> shouldContinue = null,
            Action<int, int, byte, List<byte>> onProgress = null, Action<CaptureRecord> onCapture = null, int probeTimeoutMs = DefaultResponseTimeoutMs)
        {
            if (codec == null) throw new ArgumentNullException("codec");
            LastScanDisconnected = false; LastScanDisconnectReason = null;
            List<byte> found = new List<byte>();
            if (transport == null || !transport.IsOpen) return found;

            byte[] candidates = codec.GetScanAddressCandidates() ?? new byte[0];
            int timeoutMs = probeTimeoutMs > 0 ? probeTimeoutMs : DefaultResponseTimeoutMs;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (shouldContinue != null && !shouldContinue()) break;
                byte probeId = candidates[i];
                if (onProgress != null) { try { onProgress(i, candidates.Length, probeId, new List<byte>(found)); } catch { } }

                Exception drainEx; TryDrainUnsolicitedBusNoise(transport, codec.ProtocolName, probeId, onCapture, out drainEx);
                if (drainEx != null) { LastScanDisconnected = true; LastScanDisconnectReason = drainEx.Message; break; }

                MasterPollRequest req = codec.BuildPollRequest(probeId, 0, PollProfile.Standard);
                byte[] txBytes = req.FrameBytes ?? new byte[0];
                if (txBytes.Length == 0) continue;
                try { transport.Write(txBytes, 0, txBytes.Length); }
                catch (Exception ex)
                {
                    if (IsFatalTransportException(ex, transport) || !transport.IsOpen) { LastScanDisconnected = true; LastScanDisconnectReason = ex.Message; break; }
                    continue;
                }

                AppendAndNotify(BuildRecord(0, true, CaptureRecordKind.ScanProbe, codec.ProtocolName, probeId,
                    req.FunctionCode, req.StartAddress, req.RegisterCount, "SCAN:" + (req.RequestTag ?? ""),
                    txBytes, txBytes, new TransactionTiming(), string.Format("[扫描探测] ID:{0}", probeId), ""), onCapture);

                ReadLoopOutcome ro = ReadResponseLoop(transport, codec, txBytes, timeoutMs, 512, shouldContinue);
                if (ro.TransportFailed)
                {
                    if (ro.IsDisconnectError || !transport.IsOpen) { LastScanDisconnected = true; LastScanDisconnectReason = ro.TransportError; break; }
                    continue;
                }
                if (ro.ExtractedFrame != null)
                {
                    byte confirmedId;
                    bool valid = codec.ValidateScanResponse(probeId, txBytes, ro.ExtractedFrame, ro.ExtractedFrame.Length, out confirmedId);
                    AppendAndNotify(BuildRecord(0, false, valid ? CaptureRecordKind.RxValid : CaptureRecordKind.BusNoise,
                        codec.ProtocolName, valid ? confirmedId : probeId, req.FunctionCode, req.StartAddress, req.RegisterCount,
                        "SCAN:" + (req.RequestTag ?? ""), txBytes, ro.ExtractedFrame, new TransactionTiming(),
                        valid ? string.Format("[扫描命中] ID:{0}", confirmedId) : "[扫描非匹配响应]",
                        valid ? "" : "Scan validation mismatch"), onCapture);
                    if (valid && !found.Contains(confirmedId)) found.Add(confirmedId);
                }
                if (shouldContinue != null && !shouldContinue()) break;
                if (onProgress != null) { try { onProgress(i + 1, candidates.Length, probeId, new List<byte>(found)); } catch { } }
            }
            return found;
        }

        private static ReadLoopOutcome ReadResponseLoop(ISerialTransport transport, IMasterProtocolCodec codec, byte[] txContext,
            int totalTimeoutMs, int bufSize, Func<bool> shouldContinue)
        {
            ReadLoopOutcome o = new ReadLoopOutcome();
            byte[] rxBuf = new byte[bufSize]; int rxLen = 0;
            try { transport.ReadTimeout = BlockingReadTimeoutMs; } catch { }
            Stopwatch swTotal = Stopwatch.StartNew(), swGap = new Stopwatch();
            while (swTotal.ElapsedMilliseconds < totalTimeoutMs)
            {
                if (shouldContinue != null && !shouldContinue()) { o.Cancelled = true; break; }
                if (o.HasFirstByte && swGap.ElapsedMilliseconds >= DefaultInterByteGapMs) break;
                int space = rxBuf.Length - rxLen; if (space <= 0) break;
                int read = 0; bool timedOut = false;
                try { read = transport.Read(rxBuf, rxLen, space); }
                catch (TimeoutException) { timedOut = true; }
                catch (Exception ex) { o.TransportFailed = true; o.TransportError = ex.Message; o.IsDisconnectError = IsFatalTransportException(ex, transport); return o; }

                if (read > 0)
                {
                    long now = Stopwatch.GetTimestamp();
                    if (!o.HasFirstByte) { o.HasFirstByte = true; o.FirstByteTicks = now; }
                    o.LastByteTicks = now; rxLen += read; swGap.Restart();
                    o.ExtractedFrame = TryExtractCompleteResponseFrame(rxBuf, rxLen, codec, txContext, out o.LeadingNoise, out o.TrailingNoise);
                    if (o.ExtractedFrame != null) break;
                }
                else if (!timedOut) { if (swTotal.ElapsedMilliseconds >= totalTimeoutMs) break; Thread.Sleep(1); }
            }
            if (o.ExtractedFrame == null && rxLen > 0) o.RawPartial = SliceCopy(rxBuf, 0, rxLen);
            return o;
        }

        private static bool IsFatalTransportException(Exception ex, ISerialTransport transport)
        {
            return ex is System.IO.IOException || ex is UnauthorizedAccessException ||
                   ((ex is InvalidOperationException || ex is ObjectDisposedException) && (transport == null || !transport.IsOpen));
        }

        private void RecordBusNoise(long txId, string protocolName, byte targetId, byte[] bytes, string reason, Action<CaptureRecord> onCapture) { AppendAndNotify(BuildRecord(txId, false, CaptureRecordKind.BusNoise, protocolName, targetId, 0, 0, 0, null, null, bytes, new TransactionTiming(), string.Format("[总线杂包] {0} ({1}B)", reason, bytes.Length), reason), onCapture); }
        private void AppendAndNotify(CaptureRecord rec, Action<CaptureRecord> onCapture) { CaptureBuffer.Append(rec); if (onCapture != null && rec != null) { try { onCapture(rec); } catch { } } }

        private static CaptureRecord BuildRecord(long txId, bool isTx, CaptureRecordKind kind, string proto, byte targetId,
            byte fc, ushort start, ushort count, string tag, byte[] txCtx, byte[] raw, TransactionTiming timing, string sum, string err)
        { return new CaptureRecord { TransactionId = txId, Timestamp = DateTime.Now, IsTx = isTx, Kind = kind, ProtocolName = proto ?? "", TargetId = targetId, RequestFunctionCode = fc, RequestStartAddress = start, RequestRegisterCount = count, RequestTag = tag, TxContextBytes = txCtx, RawBytes = raw, Timing = timing, Summary = sum, ErrorReason = err }; }

        private static TransactionTiming BuildTiming(double txWireMs, long txStartTicks, bool hasFirst, long firstTicks, long lastTicks)
        {
            TransactionTiming t = new TransactionTiming { TxWireMs = txWireMs, HasResponse = hasFirst };
            if (!hasFirst) return t;
            double ticksToMs = 1000.0 / Stopwatch.Frequency;
            t.RttTotalMs = Math.Max(0.0, (lastTicks - txStartTicks) * ticksToMs); t.TFirstRawMs = Math.Max(0.0, (firstTicks - txStartTicks) * ticksToMs);
            t.TTurnaroundEstMs = Math.Max(0.0, t.TFirstRawMs - txWireMs); t.TFrameMs = Math.Max(0.0, t.RttTotalMs - t.TFirstRawMs);
            return t;
        }

        internal static byte[] SliceCopy(byte[] src, int offset, int length) { byte[] dst = new byte[length]; Array.Copy(src, offset, dst, 0, length); return dst; }
        internal static bool IsExactEcho(byte[] txProbe, byte[] rxBuf, int rxLen, int offset = 0) { if (txProbe == null || txProbe.Length == 0 || rxBuf == null || offset < 0 || offset + txProbe.Length > rxLen) return false; for (int i = 0; i < txProbe.Length; i++) { if (rxBuf[offset + i] != txProbe[i]) return false; } return true; }

        private static int GetProtocolFamily(IMasterProtocolCodec codec)
        {
            LegacyHandlerMasterCodec legacy = codec as LegacyHandlerMasterCodec;
            if (legacy != null) return (legacy.InnerHandler is PylontechAsciiHandler) ? 1 : ((legacy.InnerHandler is JbdBinaryHandler) ? 2 : 0);
            string name = (codec != null && codec.ProtocolName != null) ? codec.ProtocolName.ToUpperInvariant() : "";
            return name.Contains("PYLON") ? 1 : (name.Contains("JBD") ? 2 : 0);
        }

        private static byte[] TryExtractCompleteResponseFrame(byte[] rxBuf, int rxLen, IMasterProtocolCodec codec, byte[] txContext,
            out byte[] leadingNoise, out byte[] trailingNoise)
        {
            leadingNoise = null; trailingNoise = null;
            if (rxBuf == null || rxLen <= 0) return null;
            int family = GetProtocolFamily(codec), matchOffset = -1, matchLen = 0;

            if (family == 1)
            {
                for (int i = 0; i < rxLen && matchOffset < 0; i++)
                {
                    if (rxBuf[i] != (byte)'~') continue;
                    for (int j = i + 17; j < rxLen; j++)
                    {
                        if (rxBuf[j] != 0x0D) continue;
                        int len = j - i + 1;
                        byte[] candidate = SliceCopy(rxBuf, i, len);
                        if (txContext != null && len == txContext.Length && IsExactEcho(txContext, candidate, len)) break;
                        if (PylonChecksum.Verify(candidate)) { matchOffset = i; matchLen = len; }
                        break;
                    }
                }
            }
            else if (family == 2)
            {
                for (int i = 0; i <= rxLen - 7; i++)
                {
                    int coreLen;
                    if (rxBuf[i] == 0xDD && JbdChecksum.VerifyResponse(rxBuf, i, rxLen - i, out coreLen)) { int jLen = MasterPylonJbdCodecs.ResolveJbdResponseLength(rxBuf, i, rxLen - i, coreLen, txContext); if (jLen > 0) { matchOffset = i; matchLen = jLen; break; } }
                }
            }
            else
            {
                for (int i = 0; i <= rxLen - 5; i++)
                {
                    byte fc = rxBuf[i + 1]; int len = 0;
                    if ((fc == 0x03 || fc == 0x04 || fc == 0x11) && rxBuf[i + 2] > 0) len = 3 + rxBuf[i + 2] + 2;
                    else if (fc == 0x03 && rxBuf[i + 2] == 0x00 && rxBuf[i + 3] >= 1 && rxBuf[i + 3] <= 125) len = 4 + rxBuf[i + 3] * 2 + 2;
                    else if ((fc & 0x80) != 0) len = 5;
                    else if ((fc == 0x06 || fc == 0x10) && i + 8 <= rxLen) len = 8;
                    if (len >= 5 && i + len <= rxLen && ModbusCrc.Check(rxBuf, len, i))
                    {
                        if (fc != 0x06 && txContext != null && len == txContext.Length && IsExactEcho(txContext, rxBuf, rxLen, i)) continue;
                        matchOffset = i; matchLen = len; break;
                    }
                }
            }

            if (matchOffset < 0) return null;
            if (matchOffset > 0) leadingNoise = SliceCopy(rxBuf, 0, matchOffset);
            byte[] frame = SliceCopy(rxBuf, matchOffset, matchLen);
            int remain = rxLen - (matchOffset + matchLen);
            if (remain > 0) trailingNoise = SliceCopy(rxBuf, matchOffset + matchLen, remain);
            return frame;
        }

        private static bool IsLikelyBadChecksum(byte[] rx, IMasterProtocolCodec codec)
        {
            if (rx == null || rx.Length == 0) return false;
            int family = GetProtocolFamily(codec);
            if (family == 1) { int t = Array.IndexOf(rx, (byte)'~'), cr = Array.LastIndexOf(rx, (byte)0x0D); return t >= 0 && cr - t + 1 >= 18 && !PylonChecksum.Verify(SliceCopy(rx, t, cr - t + 1)); }
            if (family == 2) { int dd = Array.IndexOf(rx, (byte)0xDD); return dd >= 0 && rx.Length - dd >= 7 && rx.Length - dd >= 4 + rx[dd + 3] + 3 && rx[dd + 4 + rx[dd + 3] + 2] == 0x77; }
            if (rx.Length < 5) return false;
            byte fc = rx[1];
            bool fullLen = ((fc & 0x80) != 0 && rx.Length == 5) || ((fc == 0x03 || fc == 0x04 || fc == 0x11) && rx[2] > 0 && rx.Length == 3 + rx[2] + 2) ||
                           (fc == 0x03 && rx[2] == 0x00 && rx.Length == 4 + rx[3] * 2 + 2) || ((fc == 0x06 || fc == 0x10) && rx.Length == 8);
            return fullLen && !ModbusCrc.Check(rx, rx.Length);
        }
    }
}
