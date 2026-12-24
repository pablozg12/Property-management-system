namespace PropertyManagement.Services;

public static class MoneyRules{
    // Mayor importe que cabe en una columna decimal(10,2)
    private const decimal Max = 99_999_999.99m;

    public static void EnsureValid(decimal amount)
    {
        if (amount <= 0 || amount > Max)
        {
            throw new InvalidOperationException("El importe debe ser mayor que cero y no superar 99,999,999.99.");
        }

        if (decimal.Round(amount, 2) != amount)
        {
            throw new InvalidOperationException("El importe no puede tener más de dos decimales.");
        }
    }
}
