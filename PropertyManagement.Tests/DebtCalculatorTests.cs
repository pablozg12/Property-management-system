using PropertyManagement.Models;
using PropertyManagement.Services;

namespace PropertyManagement.Tests;

public class DebtCalculatorTests
{
    [Theory]
    [InlineData("2026-01-15", "2027-01-15", "2026-01-14", 0)]  // todavía no empieza
    [InlineData("2026-01-15", "2027-01-15", "2026-01-15", 1)]  // se cobra por adelantado
    [InlineData("2026-01-15", "2027-01-15", "2026-02-14", 1)]
    [InlineData("2026-01-15", "2027-01-15", "2026-02-15", 2)]
    [InlineData("2026-01-15", "2027-01-15", "2030-01-01", 12)] // deja de cobrar en la fecha final
    [InlineData("2026-01-31", "2027-01-31", "2026-02-28", 2)]  // mes sin día 31
    [InlineData("2026-01-31", "2027-01-31", "2026-03-30", 2)]
    public void CountsMonthsDue(string start, string finish, string today, int expected)
    {
        var rent = new Rent { StartDate = DateTime.Parse(start), FinishDate = DateTime.Parse(finish) };

        Assert.Equal(expected, DebtCalculator.MonthsDue(rent, DateTime.Parse(today)));
    }
}
