using PropertyManagement.Models;
using PropertyManagement.Services;

namespace PropertyManagement.Tests;

public sealed class RentAndPaymentTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    private async Task<long> RentAsync(long client, long property, decimal amount = 500, int monthsAgo = 0, int months = 12, int minimum = 6)
    {
        using var context = _db.CreateContext();
        var today = DateTime.Today;
        var rent = new Rent { IdClient = client, IdProperty = property, Amount = amount, StartDate = today, FinishDate = today.AddMonths(months), MinimumMonths = minimum };
        await new RentService(context).AddRentAsync(rent);
        if (monthsAgo > 0)
        {
            var start = today.AddMonths(-monthsAgo);
            await _db.MoveRentAsync(rent.IdRent, start, start.AddMonths(months));
        }
        return rent.IdRent;
    }

    private async Task<Payment> PayAsync(long rent, decimal amount)
    {
        using var context = _db.CreateContext();
        var payment = new Payment { IdRent = rent, Amount = amount };
        await new PaymentService(context).AddPaymentAsync(payment);
        return payment;
    }

    private async Task<bool> SetStateAsync(long rent, RentState state)
    {
        using var context = _db.CreateContext();
        return await new RentService(context).ChangeRentStateAsync(rent, state);
    }

    private async Task<decimal> SettleAsync(long rent, params (DeductionConcept Concept, decimal Amount)[] deductions)
    {
        using var context = _db.CreateContext();
        return await new RentService(context).SettleDepositAsync(rent,
            deductions.Select(d => new DepositDeduction { Concept = d.Concept, Amount = d.Amount }).ToList());
    }

    private Rent GetRent(long rent)
    {
        using var context = _db.CreateContext();
        return context.Rents.Single(r => r.IdRent == rent);
    }

    private async Task<bool> DeleteRentAsync(long rent)
    {
        using var context = _db.CreateContext();
        return await new RentService(context).DeleteRentAsync(rent);
    }

    private async Task<bool> UpdateAsync(long rent, DateTime? start, DateTime finish, long? client = null)
    {
        using var context = _db.CreateContext();
        return await new RentService(context).UpdateRentAsync(rent, start, finish, null, client);
    }

    [Fact]
    public async Task CorrectingARentRecalculatesTheDebtOfBothClients()
    {
        var wrong = _db.AddClient("a@x.y");
        var right = _db.AddClient("b@x.y");
        var rent = await RentAsync(wrong, _db.AddProperty(), monthsAgo: 2);
        Assert.Equal(1000, _db.DebtOf(wrong));

        await UpdateAsync(rent, null, DateTime.Today.AddMonths(6), right);
        Assert.Equal(0, _db.DebtOf(wrong));
        Assert.Equal(1000, _db.DebtOf(right));

        await Assert.ThrowsAsync<InvalidOperationException>(() => UpdateAsync(rent, DateTime.Today.AddDays(-1), DateTime.Today.AddMonths(6)));
        await UpdateAsync(rent, DateTime.Today, DateTime.Today.AddMonths(6));
        Assert.Equal(0, _db.DebtOf(right));
    }

    [Fact]
    public async Task RentsCannotStartInThePast()
    {
        var rent = new Rent
        {
            IdClient = _db.AddClient("a@x.y"), IdProperty = _db.AddProperty(), Amount = 500,
            StartDate = DateTime.Today.AddDays(-1), FinishDate = DateTime.Today.AddMonths(12)
        };
        using var context = _db.CreateContext();

        await Assert.ThrowsAsync<InvalidOperationException>(() => new RentService(context).AddRentAsync(rent));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    public async Task TheMinimumPeriodIsChosenInTheContract(int minimum, int monthsAgo)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => RentAsync(_db.AddClient("b@x.y"), _db.AddProperty(), months: minimum - 1, minimum: minimum));
        await Assert.ThrowsAsync<InvalidOperationException>(() => RentAsync(_db.AddClient("c@x.y"), _db.AddProperty(), minimum: 0));
        var rent = await RentAsync(_db.AddClient("a@x.y"), _db.AddProperty(), monthsAgo: monthsAgo, minimum: minimum);

        await SetStateAsync(rent, RentState.NOT_ACTIVE);

        // Cumplido el periodo queda por liquidar; si no, se pierde
        Assert.Equal(monthsAgo >= minimum, GetRent(rent).DepositSettledAt == null);
    }

    [Fact]
    public async Task RentsWithPaymentsOnlyAllowChangingTheFinishDate()
    {
        var client = _db.AddClient("a@x.y");
        var busy = _db.AddClient("b@x.y");
        await RentAsync(busy, _db.AddProperty());
        var rent = await RentAsync(client, _db.AddProperty(), months: 12);
        var finish = DateTime.Today.AddMonths(12);

        await Assert.ThrowsAsync<InvalidOperationException>(() => UpdateAsync(rent, null, finish, busy)); // ya tiene otra renta
        await PayAsync(rent, 3500); // ocho meses en total

        await Assert.ThrowsAsync<InvalidOperationException>(() => UpdateAsync(rent, DateTime.Today.AddDays(1), finish));
        await Assert.ThrowsAsync<InvalidOperationException>(() => UpdateAsync(rent, null, DateTime.Today.AddMonths(7))); // pagó más meses
        Assert.True(await UpdateAsync(rent, DateTime.Today, DateTime.Today.AddMonths(8), client));
        Assert.Equal(DateTime.Today.AddMonths(8), GetRent(rent).FinishDate);

        await SetStateAsync(rent, RentState.NOT_ACTIVE);
        await Assert.ThrowsAsync<InvalidOperationException>(() => UpdateAsync(rent, null, finish));
    }

    [Fact]
    public async Task RentingCollectsFirstMonthAndDepositAndOccupiesProperty()
    {
        var client = _db.AddClient("a@x.y");
        var property = _db.AddProperty();

        var rent = await RentAsync(client, property);

        using var context = _db.CreateContext();
        var payment = Assert.Single(context.Payments.ToList());
        Assert.Equal(500, payment.Amount);
        Assert.Null(payment.PayMethod);
        Assert.Equal(0, payment.Residue);
        Assert.Equal(500, GetRent(rent).Deposit);
        Assert.Null(GetRent(rent).DepositSettledAt);
        Assert.Equal(0, _db.DebtOf(client)); // el depósito no cuenta como pago adelantado
        Assert.Equal(PropertyState.NOT_AVAILABLE, _db.StateOf(property));
    }

    [Theory]
    [InlineData(0, 12)]
    [InlineData(-5, 12)]
    [InlineData(10.005, 12)]
    [InlineData(500, 0)]
    [InlineData(500, -1)]
    [InlineData(500, 5)]
    public async Task RejectsInvalidAmountsAndDates(double amount, int months)
    {
        var client = _db.AddClient("a@x.y");
        var property = _db.AddProperty();

        await Assert.ThrowsAsync<InvalidOperationException>(() => RentAsync(client, property, (decimal)amount, months: months));
        Assert.Equal(PropertyState.AVAILABLE, _db.StateOf(property));
    }

    [Fact]
    public async Task RejectsOccupiedPropertyAndClientWithActiveRent()
    {
        var first = _db.AddClient("a@x.y");
        var second = _db.AddClient("b@x.y");
        var house = _db.AddProperty();
        var flat = _db.AddProperty("Piso");
        await RentAsync(first, house);

        await Assert.ThrowsAsync<InvalidOperationException>(() => RentAsync(second, house));
        await Assert.ThrowsAsync<InvalidOperationException>(() => RentAsync(first, flat));
    }

    [Fact]
    public async Task UnavailableClientsCannotRent()
    {
        var client = _db.AddClient("a@x.y");
        using var context = _db.CreateContext();
        await new UserService(context).ChangeClientStateAsync(client, ClientState.NOT_AVAILABLE);

        await Assert.ThrowsAsync<InvalidOperationException>(() => RentAsync(client, _db.AddProperty()));
    }

    [Fact]
    public async Task PaymentsReduceDebtAndCannotExceedIt()
    {
        var client = _db.AddClient("a@x.y");
        var rent = await RentAsync(client, _db.AddProperty(), 500.10m, monthsAgo: 2);
        Assert.Equal(1000.20m, _db.DebtOf(client)); // tres meses menos el primero, ya pagado

        var payment = await PayAsync(rent, 500.10m);

        Assert.Equal(500.10m, payment.Residue);
        Assert.Equal(500.10m, _db.DebtOf(client));
        await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(rent, 5001.01m));
        await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(rent, 0));
    }

    [Fact]
    public async Task FinishingKeepsDebtFreesPropertyAndIsFinal()
    {
        var client = _db.AddClient("a@x.y");
        var property = _db.AddProperty();
        var rent = await RentAsync(client, property, monthsAgo: 2);

        Assert.True(await SetStateAsync(rent, RentState.NOT_ACTIVE));

        Assert.Equal(1000, _db.DebtOf(client));
        Assert.Equal(PropertyState.AVAILABLE, _db.StateOf(property));
        await Assert.ThrowsAsync<InvalidOperationException>(() => SetStateAsync(rent, RentState.ACTIVE));
    }

    [Fact]
    public async Task RentsWithPaymentsCannotBeDeleted()
    {
        var rent = await RentAsync(_db.AddClient("a@x.y"), _db.AddProperty());
        Assert.False(await DeleteRentAsync(rent));

        await SetStateAsync(rent, RentState.NOT_ACTIVE);
        Assert.False(await DeleteRentAsync(rent)); // conserva el pago del primer mes
    }

    [Fact]
    public async Task ContractOfExactlySixMonthsIsAccepted()
    {
        var rent = await RentAsync(_db.AddClient("a@x.y"), _db.AddProperty(), months: 6);
        Assert.Equal(RentState.ACTIVE, GetRent(rent).State);
    }

    [Fact]
    public async Task CancellingBeforeSixMonthsForfeitsDeposit()
    {
        var rent = await RentAsync(_db.AddClient("a@x.y"), _db.AddProperty(), monthsAgo: 5);

        await SetStateAsync(rent, RentState.NOT_ACTIVE);

        Assert.Equal(0, GetRent(rent).DepositRefund);
        Assert.NotNull(GetRent(rent).DepositSettledAt);
        await Assert.ThrowsAsync<InvalidOperationException>(() => SettleAsync(rent));
    }

    [Fact]
    public async Task DepositIsRefundedMinusDeductionsAfterSixMonths()
    {
        var client = _db.AddClient("a@x.y");
        var rent = await RentAsync(client, _db.AddProperty(), monthsAgo: 6);
        await Assert.ThrowsAsync<InvalidOperationException>(() => SettleAsync(rent)); // sigue activa
        await SetStateAsync(rent, RentState.NOT_ACTIVE);
        Assert.Null(GetRent(rent).DepositSettledAt);
        var debt = _db.DebtOf(client);

        await Assert.ThrowsAsync<InvalidOperationException>(() => SettleAsync(rent, (DeductionConcept.WATER, -1)));
        var refund = await SettleAsync(rent, (DeductionConcept.ELECTRICITY, 80.50m), (DeductionConcept.CLEANING, 100));

        Assert.Equal(319.50m, refund);
        Assert.Equal(319.50m, GetRent(rent).DepositRefund);
        Assert.Equal(debt, _db.DebtOf(client));
        using var context = _db.CreateContext();
        Assert.Equal(2, context.DepositDeductions.Count(d => d.IdRent == rent));
        await Assert.ThrowsAsync<InvalidOperationException>(() => SettleAsync(rent)); // solo una vez
    }

    [Fact]
    public async Task DeductionsAboveTheDepositAreChargedToTheClient()
    {
        var client = _db.AddClient("a@x.y");
        var rent = await RentAsync(client, _db.AddProperty(), monthsAgo: 7);
        await PayAsync(rent, 3500); // al corriente
        await SetStateAsync(rent, RentState.NOT_ACTIVE);

        Assert.Equal(0, await SettleAsync(rent, (DeductionConcept.DAMAGE, 600), (DeductionConcept.WATER, 300)));

        Assert.Equal(400, _db.DebtOf(client)); // 900 de descuentos menos 500 de depósito
        await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(rent, 400.01m));
        var payment = await PayAsync(rent, 400);
        Assert.Equal(0, payment.Residue);
        Assert.Equal(0, _db.DebtOf(client));
    }

    [Fact]
    public async Task HistoryPreventsDeletingClientsAndProperties()
    {
        var client = _db.AddClient("a@x.y");
        var property = _db.AddProperty();
        await RentAsync(client, property);

        using var context = _db.CreateContext();
        Assert.False(await new UserService(context).DeleteUserAsync(client));
        Assert.False(await new UserService(context).DeleteClientAsync(client));
        Assert.False(await new PropertyService(context).DeletePropertyAsync(property));
        Assert.False(await new PropertyService(context).ChangePropertyStateAsync(property, PropertyState.AVAILABLE));
    }

    [Fact]
    public async Task AdvancePaymentsLeaveCreditUpToTheContractTotal(){
        var client = _db.AddClient("a@x.y");
        var rent = await RentAsync(client, _db.AddProperty()); // 12 meses de 500

        var payment = await PayAsync(rent, 1000); // el mes actual ya está pagado: son dos por adelantado

        Assert.Equal(-1000, payment.Residue);
        Assert.Equal(-1000, _db.DebtOf(client));
        await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(rent, 4500.01m));
        await PayAsync(rent, 4500);
        Assert.Equal(-5500, _db.DebtOf(client));
    }
}
