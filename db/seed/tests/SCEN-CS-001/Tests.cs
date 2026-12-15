using TalaWorks.Payroll.Models;
using TalaWorks.Payroll.Services;

namespace DevEx.TestHarness;

public static class ScenarioTests
{
    public static IReadOnlyList<DevExTestCase> GetTests() =>
    [
        new(
            "T1",
            "Regular 8-hour shift pays 100% base rate",
            "FR-01",
            () =>
            {
                var calc = new PayrollCalculator();
                var result = calc.CalculateDailyPay(new ShiftRecord("EMP-01", 200m, 8m, 0m, false));
                DevExAssert.Equal(1600.00m, result.RegularPay, "RegularPay");
                DevExAssert.Equal(0.00m, result.OvertimePay, "OvertimePay");
                DevExAssert.Equal(0.00m, result.NightDifferentialPay, "NightDifferentialPay");
                DevExAssert.Equal(1600.00m, result.TotalPay, "TotalPay");
            }),

        new(
            "T2",
            "Zero-hour shift returns zero breakdown",
            "FR-01",
            () =>
            {
                var calc = new PayrollCalculator();
                var result = calc.CalculateDailyPay(new ShiftRecord("EMP-02", 150m, 0m, 0m, false));
                DevExAssert.Equal(0.00m, result.TotalPay, "TotalPay");
            }),

        new(
            "T3",
            "Regular overtime (>8 hrs) pays 125% of hourly rate",
            "FR-01",
            () =>
            {
                var calc = new PayrollCalculator();
                var result = calc.CalculateDailyPay(new ShiftRecord("EMP-03", 200m, 10m, 0m, false));
                DevExAssert.Equal(1600.00m, result.RegularPay, "RegularPay");
                DevExAssert.Equal(500.00m, result.OvertimePay, "OvertimePay (2h * 200 * 1.25)");
                DevExAssert.Equal(2100.00m, result.TotalPay, "TotalPay");
            }),

        new(
            "T4",
            "Regular holiday pays 200% base and 260% overtime",
            "FR-02",
            () =>
            {
                var calc = new PayrollCalculator();
                var result = calc.CalculateDailyPay(new ShiftRecord("EMP-04", 100m, 10m, 0m, true));
                DevExAssert.Equal(1600.00m, result.RegularPay, "Holiday RegularPay (8h * 100 * 2.00)");
                DevExAssert.Equal(520.00m, result.OvertimePay, "Holiday OvertimePay (2h * 100 * 2.60)");
                DevExAssert.Equal(2120.00m, result.TotalPay, "TotalPay");
            }),

        new(
            "T5",
            "Night differential adds 10% base rate capped at 8 hours",
            "FR-02",
            () =>
            {
                var calc = new PayrollCalculator();
                var result = calc.CalculateDailyPay(new ShiftRecord("EMP-05", 100m, 10m, 10m, false));
                DevExAssert.Equal(80.00m, result.NightDifferentialPay, "NightDiff capped at 8h * 100 * 0.10");
            }),

        new(
            "T6",
            "Midpoint monetary values round away from zero",
            "FR-03",
            () =>
            {
                var calc = new PayrollCalculator();
                // 100.005 -> 100.01 with AwayFromZero (100.00 with ToEven)
                var result = calc.CalculateDailyPay(new ShiftRecord("EMP-06", 12.500625m, 8m, 0m, false));
                DevExAssert.Equal(100.01m, result.RegularPay, "RegularPay MidpointRounding.AwayFromZero");
                DevExAssert.Equal(100.01m, result.TotalPay, "TotalPay MidpointRounding.AwayFromZero");
            }),

        new(
            "T7",
            "Negative hourly rate throws ArgumentOutOfRangeException",
            "FR-03",
            () =>
            {
                var calc = new PayrollCalculator();
                DevExAssert.Throws<ArgumentOutOfRangeException>(() =>
                    calc.CalculateDailyPay(new ShiftRecord("EMP-07", -50m, 8m, 0m, false)));
            }),

        new(
            "T8",
            "Shift exceeding 24 hours throws ArgumentOutOfRangeException",
            "FR-03",
            () =>
            {
                var calc = new PayrollCalculator();
                DevExAssert.Throws<ArgumentOutOfRangeException>(() =>
                    calc.CalculateDailyPay(new ShiftRecord("EMP-08", 100m, 24.5m, 0m, false)));
            })
    ];
}
