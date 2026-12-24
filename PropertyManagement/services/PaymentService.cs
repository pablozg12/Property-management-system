namespace PropertyManagement.services;

using System.Data;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.data;
using PropertyManagement.models;

public class PaymentService{
    private readonly ApplicationDBContext _context;

    public PaymentService(ApplicationDBContext context){
        _context = context;
    }

    //Register a payment: sets the remaining balance of the rent (residue) and updates the client's debt
    public async Task addPaymentAsync(Payment payment){
        MoneyRules.ensureValid(payment.amount);

        // Serializable: two simultaneous payments can't exceed the balance
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rent = await _context.Rents.FindAsync(payment.IdRent);
        if (rent == null)
        {
            throw new InvalidOperationException("La renta no existe.");
        }

        var paid = await _context.Payments.Where(p => p.IdRent == rent.IdRent).SumAsync(p => p.amount);
        var balance = rent.amount - paid;

        if (payment.amount > balance)
        {
            throw new InvalidOperationException($"El pago supera el saldo pendiente ({balance:0.00}).");
        }

        payment.residue = balance - payment.amount;
        if (payment.payDate == default)
        {
            payment.payDate = DateTime.Now;
        }

        _context.Payments.Add(payment);
        await _context.SaveChangesAsync();

        await DebtCalculator.updateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
    }
}