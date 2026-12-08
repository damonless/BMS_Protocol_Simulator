using System;
using System.Globalization;

namespace BMS_Protocol_Simulator
{
    public enum NumericParamKind
    {
        Voltage,
        Current,
        Temperature,
        SOC,
        SOH,
        RemainingCapacity,
        FullCapacity,
        MaxChargeCurrent,
        MaxDischargeCurrent,
        CVVoltage,
        CutoffVoltage,
        CycleCount
    }

    public class ValidationContext
    {
        public decimal CurrentFullCap { get; set; }
        public decimal CurrentRemCap { get; set; }
        public decimal CurrentCvVolt { get; set; }
        public decimal CurrentCutoffVolt { get; set; }
        public bool IsCutoffEnabled { get; set; }
        public BmsProtocolType ProtocolType { get; set; }
        public WorkMode WorkMode { get; set; }
    }

    public static class ParameterValidator
    {
        public static bool ValidateNumericValue(NumericParamKind kind, decimal value, ValidationContext ctx, out string message)
        {
            message = string.Empty;
            CultureInfo inv = CultureInfo.InvariantCulture;

            if (kind == NumericParamKind.RemainingCapacity)
            {
                if (ctx != null && value > ctx.CurrentFullCap)
                {
                    message = string.Format(inv, "非法输入: 剩余容量 ({0}Ah) 不能大于满充总容量 ({1}Ah)！", value, ctx.CurrentFullCap);
                    return false;
                }
            }
            else if (kind == NumericParamKind.FullCapacity)
            {
                if (value <= 0M)
                {
                    message = "非法输入: 满充总容量必须大于 0Ah！";
                    return false;
                }
                if (ctx != null && value < ctx.CurrentRemCap)
                {
                    message = string.Format(inv, "非法输入: 满充总容量 ({0}Ah) 不能小于当前剩余容量 ({1}Ah)！", value, ctx.CurrentRemCap);
                    return false;
                }
            }
            else if (kind == NumericParamKind.SOC)
            {
                if (value < 0M || value > 100M)
                {
                    message = "非法输入: SOC 百分比必须在 0% ~ 100% 之间！";
                    return false;
                }
            }
            else if (kind == NumericParamKind.SOH)
            {
                if (value < 0M || value > 100M)
                {
                    message = "非法输入: SOH 健康度必须在 0% ~ 100% 之间！";
                    return false;
                }
            }
            else if (kind == NumericParamKind.Voltage)
            {
                if (value <= 0M)
                {
                    message = "非法输入: 电池总电压必须大于 0V！";
                    return false;
                }
            }
            else if (kind == NumericParamKind.CVVoltage)
            {
                if (value <= 10M)
                {
                    message = "非法输入: CV 恒压充电点必须大于 10V！";
                    return false;
                }
                if (ctx != null && ctx.IsCutoffEnabled && value <= ctx.CurrentCutoffVolt)
                {
                    message = string.Format(inv, "非法输入: CV 恒压点 ({0:F2}V) 必须大于放电截止点 ({1:F2}V)！", value, ctx.CurrentCutoffVolt);
                    return false;
                }
            }
            else if (kind == NumericParamKind.CutoffVoltage)
            {
                if (value <= 0M)
                {
                    message = "非法输入: 放电截止点必须大于 0V！";
                    return false;
                }
                if (ctx != null && ctx.IsCutoffEnabled && value >= ctx.CurrentCvVolt)
                {
                    message = string.Format(inv, "非法输入: 放电截止点 ({0:F2}V) 不能大于或等于 CV 恒压点 ({1:F2}V)！", value, ctx.CurrentCvVolt);
                    return false;
                }
            }
            else if (kind == NumericParamKind.CycleCount)
            {
                if (value < 0M)
                {
                    message = "非法输入: 循环次数不能为负数！";
                    return false;
                }
            }

            if (ctx != null && ctx.WorkMode == WorkMode.SlaveSimulator)
            {
                if (ctx.ProtocolType == BmsProtocolType.LIB_MODBUS)
                {
                    if (kind == NumericParamKind.Current && (value < -327.68M || value > 327.67M))
                    {
                        message = "非法输入: 圣阳协议电流寄存器 (0x1001, signed 0.01A) 有效范围为 -327.68A ~ +327.67A！";
                        return false;
                    }
                    if (kind == NumericParamKind.MaxChargeCurrent && (value < 0M || value > 327.67M))
                    {
                        message = "非法输入: 圣阳协议最大充电电流 (0x100C) 有效范围为 0 ~ 327.67A！";
                        return false;
                    }
                    if ((kind == NumericParamKind.RemainingCapacity || kind == NumericParamKind.FullCapacity) && value > 655.35M)
                    {
                        message = "非法输入: 圣阳协议容量寄存器 (0.01Ah, uint16) 最大支持 655.35Ah！";
                        return false;
                    }
                    if ((kind == NumericParamKind.Voltage || kind == NumericParamKind.CVVoltage) && value > 655.35M)
                    {
                        message = "非法输入: 圣阳协议电压寄存器 (0.01V, uint16) 最大支持 655.35V！";
                        return false;
                    }
                }
                else if (ctx.ProtocolType == BmsProtocolType.JBD)
                {
                    if (kind == NumericParamKind.Voltage && value > 655.35M)
                    {
                        message = "非法输入: JBD 协议总压寄存器 (0.01V, uint16) 最大支持 655.35V！";
                        return false;
                    }
                    if ((kind == NumericParamKind.RemainingCapacity || kind == NumericParamKind.FullCapacity) && value > 6553.5M)
                    {
                        message = "非法输入: JBD 协议容量即使切换 FET Bit7=1 (0.1Ah) 最大仅支持 6553.5Ah！";
                        return false;
                    }
                }
            }

            return true;
        }

        public static decimal RoundToPrecision(decimal value, int decimalPlaces)
        {
            if (decimalPlaces < 0) decimalPlaces = 0;
            return Math.Round(value, decimalPlaces, MidpointRounding.AwayFromZero);
        }

        public static bool TryParseNumericText(string text, int decimalPlaces, out decimal parsed)
        {
            parsed = 0M;
            if (string.IsNullOrEmpty(text)) return false;

            NumberStyles style = NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite |
                                 NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
            decimal raw;
            CultureInfo current = CultureInfo.CurrentCulture;
            if (decimal.TryParse(text, style, CultureInfo.InvariantCulture, out raw) ||
                (current.NumberFormat.NumberDecimalSeparator != "." && decimal.TryParse(text, style, current, out raw)))
            {
                parsed = RoundToPrecision(raw, decimalPlaces);
                return true;
            }
            return false;
        }

        public static bool ApplyConfiguredCurrentLimit(BmsDataModel model, bool isCharge, double requestedLimit,
            out bool autoEnabledStatus, out double effectiveLimit)
        {
            autoEnabledStatus = false;
            effectiveLimit = 0.0;
            if (model == null) return false;

            double clamped = requestedLimit > 0.0 ? requestedLimit : 0.0;
            lock (model.SyncRoot)
            {
                if (clamped <= 0.0)
                {
                    if (isCharge) model.MaxChargeCurrent = 0.0;
                    else model.MaxDischargeCurrent = 0.0;
                    return false;
                }

                bool blocked = isCharge ? model.HasChargeBlockingProtection : model.HasDischargeBlockingProtection;
                if (blocked)
                {
                    if (isCharge) model.MaxChargeCurrent = 0.0;
                    else model.MaxDischargeCurrent = 0.0;
                    return true;
                }

                bool enabled = isCharge ? model.StatusChargeEnable : model.StatusDischargeEnable;
                if (!enabled)
                {
                    if (isCharge) model.StatusChargeEnable = true;
                    else model.StatusDischargeEnable = true;
                    autoEnabledStatus = true;
                }

                effectiveLimit = clamped;
                if (isCharge) model.MaxChargeCurrent = effectiveLimit;
                else model.MaxDischargeCurrent = effectiveLimit;
                return false;
            }
        }

        public static void ComputeEffectiveLimits(BmsDataModel model, double configuredMaxChg, double configuredMaxDis,
            out bool canCharge, out bool canDischarge, out double effectiveMaxChg, out double effectiveMaxDis)
        {
            if (model == null)
            {
                canCharge = false;
                canDischarge = false;
                effectiveMaxChg = 0.0;
                effectiveMaxDis = 0.0;
                return;
            }

            canCharge = model.CanCharge;
            canDischarge = model.CanDischarge;
            effectiveMaxChg = canCharge ? Math.Max(0.0, configuredMaxChg) : 0.0;
            effectiveMaxDis = canDischarge ? Math.Max(0.0, configuredMaxDis) : 0.0;
        }
    }
}
