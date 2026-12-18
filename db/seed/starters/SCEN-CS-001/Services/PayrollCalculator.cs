using TalaWorks.Payroll.Models;

namespace TalaWorks.Payroll.Services;

public class PayrollCalculator
{
    public PayrollBreakdown CalculateDailyPay(ShiftRecord shift)
    {
        // DEFECT HUNT (TALA-104):
        // This migrated legacy calculator compiles, but several payroll rules have bugs!
        // Review the Quest Objectives and fix all defects so every unit test passes.

        // Bug 1: Incomplete input validation (missing negative rate/hours and wrong upper bound)
        if (shift.TotalHours > 25m)
        {
            throw new ArgumentOutOfRangeException(nameof(shift), "Shift cannot exceed 25 hours.");
        }

        var regularHours = Math.Min(shift.TotalHours, 8m);
        var overtimeHours = Math.Max(0m, shift.TotalHours - 8m);

        decimal regularRateMultiplier = shift.IsRegularHoliday ? 2.00m : 1.00m;
        // Bug 2: Wrong overtime multipliers (regular OT should be 1.25x, holiday OT should be 2.60x)
        decimal overtimeRateMultiplier = shift.IsRegularHoliday ? 2.00m : 1.20m;

        var regularPay = regularHours * shift.HourlyRate * regularRateMultiplier;
        var overtimePay = overtimeHours * shift.HourlyRate * overtimeRateMultiplier;

        // Bug 3: Night differential hours are not capped at 8 hours
        var nightDiffPay = shift.NightDifferentialHours * shift.HourlyRate * 0.10m;

        // Bug 4: Uses default MidpointRounding.ToEven instead of MidpointRounding.AwayFromZero
        regularPay = Math.Round(regularPay, 2);
        overtimePay = Math.Round(overtimePay, 2);
        nightDiffPay = Math.Round(nightDiffPay, 2);
        var totalPay = Math.Round(regularPay + overtimePay + nightDiffPay, 2);

        return new PayrollBreakdown(regularPay, overtimePay, nightDiffPay, totalPay);
    }
}
