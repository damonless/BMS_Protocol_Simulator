using System;
using System.Collections.Generic;
using System.IO.Ports;

namespace BMS_Protocol_Simulator
{
    public enum PollProfile { Standard = 0, Full = 1 }

    public enum CaptureRecordKind
    {
        TxRequest = 0, RxValid = 1, RxException = 2, RxBadChecksum = 3,
        RxShortOrTruncated = 4, RxTimeout = 5, RxDecodeFailed = 6, BusNoise = 7, ScanProbe = 8
    }

    public enum PollTransactionStatus
    {
        Pending = 0, Completed = 1, ExceptionResponse = 2, ChecksumError = 3,
        ShortFrame = 4, Timeout = 5, DecodeError = 6, Cancelled = 7, TransportError = 8
    }

    public struct TransactionTiming
    {
        public double TxWireMs;
        public double RttTotalMs;
        public double TFirstRawMs;
        public double TTurnaroundEstMs;
        public double TFrameMs;
        public bool HasResponse;

        public static double ComputeTxWireMs(int byteCount, int baudRate, int dataBits, Parity parity, StopBits stopBits)
        {
            if (byteCount <= 0) return 0.0;
            double parityBits = (parity == Parity.None) ? 0.0 : 1.0;
            double stopBitCount = (stopBits == StopBits.Two) ? 2.0 : ((stopBits == StopBits.OnePointFive) ? 1.5 : 1.0);
            double bitsPerByte = 1.0 + dataBits + parityBits + stopBitCount;
            return (byteCount * bitsPerByte * 1000.0) / Math.Max(1, baudRate);
        }
    }

    public sealed class PollTransaction
    {
        public long TransactionId { get; set; }
        public DateTime Timestamp { get; set; }
        public string ProtocolName { get; set; }
        public byte TargetId { get; set; }
        public int PollPhase { get; set; }
        public int TotalPhases { get; set; }
        public byte FunctionCode { get; set; }
        public ushort StartAddress { get; set; }
        public ushort RegisterCount { get; set; }
        public string RequestTag { get; set; }
        public byte[] TxBytes { get; set; }
        public byte[] RxBytes { get; set; }
        public PollTransactionStatus Status { get; set; }
        public TransactionTiming Timing { get; set; }
        public string DecodedSummary { get; set; }
        public string ErrorDetail { get; set; }
        public bool IsDisconnectError { get; set; }
    }

    public sealed class CaptureRecord
    {
        public long SequenceId { get; set; }
        public long TransactionId { get; set; }
        public DateTime Timestamp { get; set; }
        public bool IsTx { get; set; }
        public CaptureRecordKind Kind { get; set; }
        public string ProtocolName { get; set; }
        public byte TargetId { get; set; }
        public byte RequestFunctionCode { get; set; }
        public ushort RequestStartAddress { get; set; }
        public ushort RequestRegisterCount { get; set; }
        public string RequestTag { get; set; }
        public byte[] TxContextBytes { get; set; }
        public byte[] RawBytes { get; set; }
        public TransactionTiming Timing { get; set; }
        public string Summary { get; set; }
        public string ErrorReason { get; set; }

        public bool IsErrorOrAnomaly
        {
            get
            {
                return Kind != CaptureRecordKind.TxRequest &&
                       Kind != CaptureRecordKind.RxValid &&
                       Kind != CaptureRecordKind.ScanProbe;
            }
        }
    }

    public sealed class CaptureRingBuffer
    {
        public const int DefaultCapacity = 20000;

        private readonly object _lock = new object();
        private readonly CaptureRecord[] _buffer;
        private int _head;
        private int _count;
        private long _nextSequenceId;
        private long _totalWritten;
        private long _droppedCount;

        public CaptureRingBuffer(int capacity = DefaultCapacity)
        {
            _buffer = new CaptureRecord[capacity > 0 ? capacity : DefaultCapacity];
        }

        public int Capacity { get { return _buffer.Length; } }
        public int Count { get { lock (_lock) { return _count; } } }
        public long TotalWritten { get { lock (_lock) { return _totalWritten; } } }
        public long DroppedCount { get { lock (_lock) { return _droppedCount; } } }

        public CaptureRecord Append(CaptureRecord record)
        {
            if (record == null) return null;
            lock (_lock)
            {
                record.SequenceId = ++_nextSequenceId;
                if (_count == _buffer.Length)
                {
                    _buffer[_head] = record;
                    _head = (_head + 1) % _buffer.Length;
                    _droppedCount++;
                }
                else
                {
                    _buffer[(_head + _count) % _buffer.Length] = record;
                    _count++;
                }
                _totalWritten++;
            }
            return record;
        }

        public CaptureRecord[] SnapshotAll()
        {
            lock (_lock)
            {
                CaptureRecord[] result = new CaptureRecord[_count];
                for (int i = 0; i < _count; i++) result[i] = _buffer[(_head + i) % _buffer.Length];
                return result;
            }
        }

        public CaptureRecord[] SnapshotSince(long afterSequenceId, out long latestSequenceId)
        {
            lock (_lock)
            {
                latestSequenceId = _nextSequenceId;
                if (_count == 0) return new CaptureRecord[0];
                int firstOffset = _count;
                for (int i = _count - 1; i >= 0; i--)
                {
                    if (_buffer[(_head + i) % _buffer.Length].SequenceId <= afterSequenceId) break;
                    firstOffset = i;
                }
                int matchCount = _count - firstOffset;
                if (matchCount <= 0) return new CaptureRecord[0];
                CaptureRecord[] result = new CaptureRecord[matchCount];
                for (int i = 0; i < matchCount; i++) result[i] = _buffer[(_head + firstOffset + i) % _buffer.Length];
                return result;
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                Array.Clear(_buffer, 0, _buffer.Length);
                _head = 0; _count = 0; _totalWritten = 0; _droppedCount = 0;
            }
        }
    }

    public struct LatencyStatsSnapshot
    {
        public long SampleCount;
        public int WindowCount;
        public double LastRttMs;
        public double MinRttMs;
        public double MaxRttMs;
        public double AvgRttMs;
        public double P95RttMs;
        public double LastFirstRawMs;
        public double LastTurnaroundEstMs;
        public double AvgTurnaroundEstMs;
        public double P95TurnaroundEstMs;
        public double LastFrameMs;
    }

    public sealed class LatencyStatistics
    {
        public const int WindowSize = 512;

        private readonly object _lock = new object();
        private readonly double[] _rttWindow = new double[WindowSize];
        private readonly double[] _turnaroundWindow = new double[WindowSize];
        private long _sampleCount;
        private int _windowCount;
        private int _windowIndex;
        private double _minRttMs, _maxRttMs, _lastRttMs, _lastFirstRawMs, _lastTurnaroundEstMs, _lastFrameMs;

        public void Record(TransactionTiming timing)
        {
            lock (_lock)
            {
                _sampleCount++;
                _lastRttMs = timing.RttTotalMs;
                _lastFirstRawMs = timing.TFirstRawMs;
                _lastTurnaroundEstMs = timing.TTurnaroundEstMs;
                _lastFrameMs = timing.TFrameMs;
                if (_sampleCount == 1 || timing.RttTotalMs < _minRttMs) _minRttMs = timing.RttTotalMs;
                if (_sampleCount == 1 || timing.RttTotalMs > _maxRttMs) _maxRttMs = timing.RttTotalMs;
                _rttWindow[_windowIndex] = timing.RttTotalMs;
                _turnaroundWindow[_windowIndex] = timing.TTurnaroundEstMs;
                _windowIndex = (_windowIndex + 1) % WindowSize;
                if (_windowCount < WindowSize) _windowCount++;
            }
        }

        public LatencyStatsSnapshot GetSnapshot()
        {
            lock (_lock)
            {
                LatencyStatsSnapshot snap = new LatencyStatsSnapshot { SampleCount = _sampleCount, WindowCount = _windowCount };
                if (_sampleCount == 0 || _windowCount == 0) return snap;

                snap.LastRttMs = _lastRttMs; snap.MinRttMs = _minRttMs; snap.MaxRttMs = _maxRttMs;
                snap.LastFirstRawMs = _lastFirstRawMs; snap.LastTurnaroundEstMs = _lastTurnaroundEstMs; snap.LastFrameMs = _lastFrameMs;

                int n = _windowCount;
                double[] rttCopy = new double[n];
                double[] turnCopy = new double[n];
                double rttSum = 0.0, turnSum = 0.0;
                for (int i = 0; i < n; i++)
                {
                    rttCopy[i] = _rttWindow[i]; turnCopy[i] = _turnaroundWindow[i];
                    rttSum += rttCopy[i]; turnSum += turnCopy[i];
                }
                Array.Sort(rttCopy); Array.Sort(turnCopy);
                int idx = Math.Max(0, Math.Min(n - 1, (int)Math.Ceiling(0.95 * n) - 1));
                snap.AvgRttMs = rttSum / n; snap.P95RttMs = rttCopy[idx];
                snap.AvgTurnaroundEstMs = turnSum / n; snap.P95TurnaroundEstMs = turnCopy[idx];
                return snap;
            }
        }

        public void Reset()
        {
            lock (_lock)
            {
                Array.Clear(_rttWindow, 0, WindowSize);
                Array.Clear(_turnaroundWindow, 0, WindowSize);
                _sampleCount = 0; _windowCount = 0; _windowIndex = 0;
                _minRttMs = 0.0; _maxRttMs = 0.0; _lastRttMs = 0.0;
                _lastFirstRawMs = 0.0; _lastTurnaroundEstMs = 0.0; _lastFrameMs = 0.0;
            }
        }
    }

    public sealed class MasterTelemetrySnapshot
    {
        public double? Voltage { get; set; }
        public double? Current { get; set; }
        public double? Temperature { get; set; }
        public double? SOC { get; set; }
        public double? SOH { get; set; }
        public double? RemainingCapacity { get; set; }
        public double? FullCapacity { get; set; }
        public double? MaxChargeCurrent { get; set; }
        public double? MaxDischargeCurrent { get; set; }
        public double? CVVoltage { get; set; }
        public double? CutoffVoltage { get; set; }
        public int? CycleCount { get; set; }

        public bool? StatusChargeEnable { get; set; }
        public bool? StatusDischargeEnable { get; set; }
        public bool? StatusForceCharge { get; set; }
        public bool? StatusFullCharge { get; set; }
        public bool? StatusBalancing { get; set; }
        public bool? StatusSleep { get; set; }

        public bool? WarnSingleOverVolt { get; set; }
        public bool? WarnSingleUnderVolt { get; set; }
        public bool? WarnGlobalOverVolt { get; set; }
        public bool? WarnGlobalUnderVolt { get; set; }
        public bool? WarnOverCurrent { get; set; }
        public bool? WarnHighTemp { get; set; }
        public bool? WarnLowTemp { get; set; }
        public bool? WarnVoltDiff { get; set; }
        public bool? WarnLowCapacity { get; set; }

        public bool? ProtOverVolt { get; set; }
        public bool? ProtUnderVolt { get; set; }
        public bool? ProtOverCurrent { get; set; }
        public bool? ProtShortCircuit { get; set; }
        public bool? ProtHighTemp { get; set; }
        public bool? ProtUnderTemp { get; set; }
        public bool? ProtSystemFault { get; set; }
        public bool? ProtSoftStart { get; set; }

        public int? CellCount { get; set; }
        public ushort[] CellVoltagesMv { get; set; }
        public double[] TemperaturesC { get; set; }
        public string SerialNumber { get; set; }
        public string FirmwareVersion { get; set; }
        public string HardwareVersion { get; set; }
        public string ManufacturerName { get; set; }
        public string BatteryModel { get; set; }
        public Dictionary<string, ushort> RawRegisters { get; set; }
        public Dictionary<string, string> RawBitmaps { get; set; }
        public Dictionary<string, string> ExtraFields { get; set; }

        public DateTime? LastUpdatedUtc { get; set; }
        public string ProtocolName { get; set; }
        public byte? TargetId { get; set; }
        public long SuccessfulFrames { get; set; }
        public long ExceptionFrames { get; set; }

        public MasterTelemetrySnapshot()
        {
            RawRegisters = new Dictionary<string, ushort>();
            RawBitmaps = new Dictionary<string, string>();
            ExtraFields = new Dictionary<string, string>();
        }

        public bool HasAnyTelemetry
        {
            get
            {
                return SuccessfulFrames > 0 || Voltage.HasValue || Current.HasValue || Temperature.HasValue ||
                    SOC.HasValue || SOH.HasValue || RemainingCapacity.HasValue || FullCapacity.HasValue ||
                    MaxChargeCurrent.HasValue || MaxDischargeCurrent.HasValue || CVVoltage.HasValue ||
                    CutoffVoltage.HasValue || CycleCount.HasValue || CellCount.HasValue ||
                    StatusChargeEnable.HasValue || StatusDischargeEnable.HasValue || StatusForceCharge.HasValue ||
                    StatusFullCharge.HasValue || StatusBalancing.HasValue || StatusSleep.HasValue ||
                    WarnSingleOverVolt.HasValue || WarnSingleUnderVolt.HasValue || WarnGlobalOverVolt.HasValue ||
                    WarnGlobalUnderVolt.HasValue || WarnOverCurrent.HasValue || WarnHighTemp.HasValue ||
                    WarnLowTemp.HasValue || WarnVoltDiff.HasValue || WarnLowCapacity.HasValue ||
                    ProtOverVolt.HasValue || ProtUnderVolt.HasValue || ProtOverCurrent.HasValue ||
                    ProtShortCircuit.HasValue || ProtHighTemp.HasValue || ProtUnderTemp.HasValue ||
                    ProtSystemFault.HasValue || ProtSoftStart.HasValue ||
                    (CellVoltagesMv != null && CellVoltagesMv.Length > 0) || (TemperaturesC != null && TemperaturesC.Length > 0) ||
                    !string.IsNullOrEmpty(SerialNumber) || !string.IsNullOrEmpty(FirmwareVersion) ||
                    !string.IsNullOrEmpty(HardwareVersion) || !string.IsNullOrEmpty(ManufacturerName) ||
                    !string.IsNullOrEmpty(BatteryModel) || (RawRegisters != null && RawRegisters.Count > 0) ||
                    (RawBitmaps != null && RawBitmaps.Count > 0) || (ExtraFields != null && ExtraFields.Count > 0);
            }
        }

        public void Reset()
        {
            Voltage = null; Current = null; Temperature = null; SOC = null; SOH = null;
            RemainingCapacity = null; FullCapacity = null; MaxChargeCurrent = null; MaxDischargeCurrent = null;
            CVVoltage = null; CutoffVoltage = null; CycleCount = null; CellCount = null;
            StatusChargeEnable = null; StatusDischargeEnable = null; StatusForceCharge = null;
            StatusFullCharge = null; StatusBalancing = null; StatusSleep = null;
            WarnSingleOverVolt = null; WarnSingleUnderVolt = null; WarnGlobalOverVolt = null;
            WarnGlobalUnderVolt = null; WarnOverCurrent = null; WarnHighTemp = null;
            WarnLowTemp = null; WarnVoltDiff = null; WarnLowCapacity = null;
            ProtOverVolt = null; ProtUnderVolt = null; ProtOverCurrent = null;
            ProtShortCircuit = null; ProtHighTemp = null; ProtUnderTemp = null;
            ProtSystemFault = null; ProtSoftStart = null;
            CellVoltagesMv = null; TemperaturesC = null; SerialNumber = null; FirmwareVersion = null;
            HardwareVersion = null; ManufacturerName = null; BatteryModel = null;
            if (RawRegisters == null) RawRegisters = new Dictionary<string, ushort>(); else RawRegisters.Clear();
            if (RawBitmaps == null) RawBitmaps = new Dictionary<string, string>(); else RawBitmaps.Clear();
            if (ExtraFields == null) ExtraFields = new Dictionary<string, string>(); else ExtraFields.Clear();
            LastUpdatedUtc = null; ProtocolName = null; TargetId = null; SuccessfulFrames = 0; ExceptionFrames = 0;
        }

        public MasterTelemetrySnapshot Clone()
        {
            MasterTelemetrySnapshot c = new MasterTelemetrySnapshot();
            c.Voltage = Voltage; c.Current = Current; c.Temperature = Temperature; c.SOC = SOC; c.SOH = SOH;
            c.RemainingCapacity = RemainingCapacity; c.FullCapacity = FullCapacity; c.MaxChargeCurrent = MaxChargeCurrent;
            c.MaxDischargeCurrent = MaxDischargeCurrent; c.CVVoltage = CVVoltage; c.CutoffVoltage = CutoffVoltage;
            c.CycleCount = CycleCount; c.CellCount = CellCount;
            c.StatusChargeEnable = StatusChargeEnable; c.StatusDischargeEnable = StatusDischargeEnable;
            c.StatusForceCharge = StatusForceCharge; c.StatusFullCharge = StatusFullCharge;
            c.StatusBalancing = StatusBalancing; c.StatusSleep = StatusSleep;
            c.WarnSingleOverVolt = WarnSingleOverVolt; c.WarnSingleUnderVolt = WarnSingleUnderVolt;
            c.WarnGlobalOverVolt = WarnGlobalOverVolt; c.WarnGlobalUnderVolt = WarnGlobalUnderVolt;
            c.WarnOverCurrent = WarnOverCurrent; c.WarnHighTemp = WarnHighTemp;
            c.WarnLowTemp = WarnLowTemp; c.WarnVoltDiff = WarnVoltDiff; c.WarnLowCapacity = WarnLowCapacity;
            c.ProtOverVolt = ProtOverVolt; c.ProtUnderVolt = ProtUnderVolt; c.ProtOverCurrent = ProtOverCurrent;
            c.ProtShortCircuit = ProtShortCircuit; c.ProtHighTemp = ProtHighTemp; c.ProtUnderTemp = ProtUnderTemp;
            c.ProtSystemFault = ProtSystemFault; c.ProtSoftStart = ProtSoftStart;
            c.CellVoltagesMv = CellVoltagesMv != null ? (ushort[])CellVoltagesMv.Clone() : null;
            c.TemperaturesC = TemperaturesC != null ? (double[])TemperaturesC.Clone() : null;
            c.SerialNumber = SerialNumber; c.FirmwareVersion = FirmwareVersion; c.HardwareVersion = HardwareVersion;
            c.ManufacturerName = ManufacturerName; c.BatteryModel = BatteryModel;
            c.RawRegisters = RawRegisters != null ? new Dictionary<string, ushort>(RawRegisters) : new Dictionary<string, ushort>();
            c.RawBitmaps = RawBitmaps != null ? new Dictionary<string, string>(RawBitmaps) : new Dictionary<string, string>();
            c.ExtraFields = ExtraFields != null ? new Dictionary<string, string>(ExtraFields) : new Dictionary<string, string>();
            c.LastUpdatedUtc = LastUpdatedUtc; c.ProtocolName = ProtocolName; c.TargetId = TargetId;
            c.SuccessfulFrames = SuccessfulFrames; c.ExceptionFrames = ExceptionFrames;
            return c;
        }

        public void ProjectToLegacyModel(BmsDataModel target)
        {
            if (target == null) return;
            lock (target.SyncRoot)
            {
                if (CellCount.HasValue) target.CellCount = CellCount.Value;
                if (Voltage.HasValue) target.Voltage = Voltage.Value;
                if (Current.HasValue) target.Current = Current.Value;
                if (Temperature.HasValue) target.Temperature = Temperature.Value;
                if (SOC.HasValue) target.SOC = SOC.Value;
                if (SOH.HasValue) target.SOH = SOH.Value;
                if (RemainingCapacity.HasValue) target.RemainingCapacity = RemainingCapacity.Value;
                if (FullCapacity.HasValue) target.FullCapacity = FullCapacity.Value;
                if (MaxChargeCurrent.HasValue) target.MaxChargeCurrent = MaxChargeCurrent.Value;
                if (MaxDischargeCurrent.HasValue) target.MaxDischargeCurrent = MaxDischargeCurrent.Value;
                if (CVVoltage.HasValue) target.CVVoltage = CVVoltage.Value;
                if (CutoffVoltage.HasValue) target.CutoffVoltage = CutoffVoltage.Value;
                if (CycleCount.HasValue) target.CycleCount = CycleCount.Value;
                if (StatusChargeEnable.HasValue) target.StatusChargeEnable = StatusChargeEnable.Value;
                if (StatusDischargeEnable.HasValue) target.StatusDischargeEnable = StatusDischargeEnable.Value;
                if (StatusForceCharge.HasValue) target.StatusForceCharge = StatusForceCharge.Value;
                if (StatusFullCharge.HasValue) target.StatusFullCharge = StatusFullCharge.Value;
                if (StatusBalancing.HasValue) target.StatusBalancing = StatusBalancing.Value;
                if (StatusSleep.HasValue) target.StatusSleep = StatusSleep.Value;
                if (WarnSingleOverVolt.HasValue) target.WarnSingleOverVolt = WarnSingleOverVolt.Value;
                if (WarnSingleUnderVolt.HasValue) target.WarnSingleUnderVolt = WarnSingleUnderVolt.Value;
                if (WarnGlobalOverVolt.HasValue) target.WarnGlobalOverVolt = WarnGlobalOverVolt.Value;
                if (WarnGlobalUnderVolt.HasValue) target.WarnGlobalUnderVolt = WarnGlobalUnderVolt.Value;
                if (WarnOverCurrent.HasValue) target.WarnOverCurrent = WarnOverCurrent.Value;
                if (WarnHighTemp.HasValue) target.WarnHighTemp = WarnHighTemp.Value;
                if (WarnLowTemp.HasValue) target.WarnLowTemp = WarnLowTemp.Value;
                if (WarnVoltDiff.HasValue) target.WarnVoltDiff = WarnVoltDiff.Value;
                if (WarnLowCapacity.HasValue) target.WarnLowCapacity = WarnLowCapacity.Value;
                if (ProtOverVolt.HasValue) target.ProtOverVolt = ProtOverVolt.Value;
                if (ProtUnderVolt.HasValue) target.ProtUnderVolt = ProtUnderVolt.Value;
                if (ProtOverCurrent.HasValue) target.ProtOverCurrent = ProtOverCurrent.Value;
                if (ProtShortCircuit.HasValue) target.ProtShortCircuit = ProtShortCircuit.Value;
                if (ProtHighTemp.HasValue) target.ProtHighTemp = ProtHighTemp.Value;
                if (ProtUnderTemp.HasValue) target.ProtUnderTemp = ProtUnderTemp.Value;
                if (ProtSystemFault.HasValue) target.ProtSystemFault = ProtSystemFault.Value;
                if (ProtSoftStart.HasValue) target.ProtSoftStart = ProtSoftStart.Value;
            }
        }
    }
}
