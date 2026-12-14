using TalaWorks.Payroll.Models;
using TalaWorks.Payroll.Services;

namespace DevEx.TestHarness;

public static class ScenarioEntry
{
    public static void Run()
    {
        var calculator = new PayrollCalculator();
        var samples = new[]
        {
            new ShiftRecord("EMP-101", 200m, 8m, 0m, false),
            new ShiftRecord("EMP-102", 200m, 10m, 4m, false),
            new ShiftRecord("EMP-103", 150m, 10m, 10m, true)
        };

        Console.WriteLine("=== DevEx BPO Payroll Sample Run ===");
        foreach (var shift in samples)
        {
            var pay = calculator.CalculateDailyPay(shift);
            Console.WriteLine(
                $"{shift.EmployeeId} ({shift.TotalHours}h, Holiday={shift.IsRegularHoliday}, Night={shift.NightDifferentialHours}h) => " +
                $"Regular={pay.RegularPay:F2}, OT={pay.OvertimePay:F2}, NightDiff={pay.NightDifferentialPay:F2}, Total={pay.TotalPay:F2}");
        }
    }
}
