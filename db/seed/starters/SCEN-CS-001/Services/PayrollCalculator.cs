using TalaWorks.Payroll.Models;

namespace TalaWorks.Payroll.Services;

public class PayrollCalculator
{
    public PayrollBreakdown CalculateDailyPay(ShiftRecord shift)
    {
        // TODO (TALA-104):
        // 1. Validate hourlyRate >= 0 and totalHours between 0 and 24 (throw ArgumentOutOfRangeException).
        // 2. Standard 8-hour shift at 100% base rate; regular overtime (>8 hrs) at 125%.
        // 3. Regular holiday: 200% base rate and 260% overtime rate.
        // 4. Flat 10% night differential (10:00 PM - 6:00 AM) up to 8 hours.
        // 5. Round final monetary amounts to 2 decimal places using MidpointRounding.AwayFromZero.
        throw new NotImplementedException("Implement daily payroll calculation.");
    }
}
