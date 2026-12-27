// Calcula lo que se regresa del depósito mientras se escriben los descuentos
const settleForm = document.getElementById('settleForm');
const inputs = [...settleForm.querySelectorAll('.deduction')];
const show = (id, value) => {
    document.getElementById(id).textContent = value.toLocaleString('es-MX', { style: 'currency', currency: 'MXN' });
};

function showTotal() {
    const deposit = Number(settleForm.dataset.deposit);
    const deductions = inputs.reduce((sum, input) => sum + (input.valueAsNumber || 0), 0);

    show('settleDeductions', deductions);
    show('settleRefund', Math.max(0, deposit - deductions));
    show('settleExcess', Math.max(0, deductions - deposit));
    document.getElementById('settleExcessRow').hidden = deductions <= deposit;
}

inputs.forEach(input => input.addEventListener('input', showTotal));
showTotal();

settleForm.addEventListener('submit', event => {
    const action = settleForm.dataset.active === 'true' ? 'Cancelar la renta y liquidar' : 'Liquidar';
    const refund = document.getElementById('settleRefund').textContent;
    if (!confirm(`¿${action} el depósito de ${settleForm.dataset.property}? Total a regresar: ${refund}. Esta acción no se puede deshacer.`)) {
        event.preventDefault();
    }
});
