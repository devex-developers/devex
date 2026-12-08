namespace TalaWorks.Payroll.Models;

public record ShiftRecord(
    string EmployeeId,
    decimal HourlyRate,
    decimal TotalHours,
    decimal NightDifferentialHours,
    bool IsRegularHoliday
);

public record PayrollBreakdown(
    decimal RegularPay,
    decimal OvertimePay,
    decimal NightDifferentialPay,
    decimal TotalPay
);
