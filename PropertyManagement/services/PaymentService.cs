namespace PropertyManagement.Services;

using System.Data;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

public class PaymentService{
    private readonly ApplicationDBContext _context;

    public PaymentService(ApplicationDBContext context){
        _context = context;
    }

    // Registrar un pago: guarda el saldo restante de la renta (Residue) y actualiza la deuda del cliente
    public async Task AddPaymentAsync(Payment payment){
        MoneyRules.EnsureValid(payment.Amount);

        // Serializable: evita que dos pagos simultáneos superen el saldo
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rent = await _context.Rents.FindAsync(payment.IdRent);
        if (rent == null)
        {
            throw new InvalidOperationException("La renta no existe.");
        }

        var balance = await DebtCalculator.GetBalanceAsync(_context, rent);

        var remaining = await DebtCalculator.GetRemainingTotalAsync(_context, rent);

        if (payment.Amount > remaining){
            throw new InvalidOperationException($"El pago supera lo que falta por pagar del contrato ({remaining:0.00}).");
        }

        payment.Residue = balance - payment.Amount;
        if (payment.PayDate == default)
        {
            payment.PayDate = DateTime.Now;
        }

        _context.Payments.Add(payment);
        await _context.SaveChangesAsync();

        await DebtCalculator.UpdateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
    }
}