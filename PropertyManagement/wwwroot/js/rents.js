// Ventana para registrar, editar o cancelar una renta
const rentModal = document.getElementById('rentModal');
const cancelForm = document.getElementById('cancelRentForm');
const rentNote = document.getElementById('rentNote');
const field = name => document.getElementById(`Form_${name}`);
const minimumMonths = Number(rentModal.dataset.minimumMonths);

// Las fechas se manejan como texto aaaa-mm-dd, igual que en los campos
const toText = date => [date.getFullYear(), date.getMonth() + 1, date.getDate()].map(n => String(n).padStart(2, '0')).join('-');

// Si el mes no tiene ese día, usa el último (31 de enero + 1 mes = 28 de febrero)
function addMonths(text, months) {
    const [year, month, day] = text.split('-').map(Number);
    const lastDay = new Date(year, month + months, 0).getDate();
    return toText(new Date(year, month - 1 + months, Math.min(day, lastDay)));
}

// Fecha de corte: día en que se cobra la siguiente mensualidad. La primera se paga al firmar
function showCutoff() {
    const start = field('StartDate').value;
    const finish = field('FinishDate').value;
    let text = '—';

    if (start >= '2000-01-01' && finish) {
        const today = toText(new Date());
        let months = 1;
        while (addMonths(start, months) <= today) months++;
        const cutoff = addMonths(start, months);
        text = cutoff < finish ? cutoff.split('-').reverse().join('/') : 'Sin más cobros';
    }
    document.getElementById('rentCutoff').textContent = text;
}

function showNote(data) {
    if (data) {
        rentNote.textContent = data.locked === 'true' ? 'Ya tiene pagos: solo se puede cambiar el fin del contrato.' : '';
        return;
    }
    const amount = Number(field('IdProperty').selectedOptions[0]?.dataset.amount ?? 0);
    const money = value => value.toLocaleString('es-MX', { style: 'currency', currency: 'MXN' });
    rentNote.textContent = amount ? `Al firmar se cobran ${money(amount * 2)}: primer mes y depósito de ${money(amount)} cada uno.` : '';
}

rentModal.addEventListener('show.bs.modal', event => {
    // Sin botón: se reabrió por un error y se conserva lo escrito
    const id = event.relatedTarget ? event.relatedTarget.dataset.id : field('Id').value;
    const data = id ? document.querySelector(`[data-bs-target="#rentModal"][data-id="${id}"]`)?.dataset : null;
    const editing = Boolean(id);

    // El cliente actual no está entre los disponibles: se añade solo al editar su renta
    field('IdClient').querySelector('.current-client')?.remove();
    if (data) {
        const option = new Option(data.clientName, data.client);
        option.className = 'current-client';
        field('IdClient').add(option, 1);
    }

    if (event.relatedTarget) {
        const today = toText(new Date());
        field('Id').value = id ?? '';
        field('IdProperty').value = '';
        field('PayMethod').value = '';
        field('StartDate').value = data?.start ?? today;
        field('FinishDate').value = data?.finish ?? addMonths(today, minimumMonths);
        field('IdClient').value = data?.client ?? '';
        rentModal.querySelectorAll('.field-validation-error, .validation-summary-errors').forEach(e => e.textContent = '');
    } else if (data && !field('IdClient').value) {
        field('IdClient').value = data.client;
    }

    // Los campos deshabilitados no se envían: el servidor conserva su valor
    const locked = data?.locked === 'true';
    if (locked) {
        field('StartDate').value = data.start;
        field('IdClient').value = data.client;
    }
    field('StartDate').disabled = locked;
    field('IdClient').disabled = locked;
    field('IdProperty').disabled = editing;
    field('PayMethod').disabled = editing;
    rentModal.querySelectorAll('.only-add').forEach(e => e.hidden = editing);
    rentModal.querySelectorAll('.only-edit').forEach(e => e.hidden = !editing);

    document.getElementById('rentModalTitle').textContent = data ? `Renta - ${data.property}` : 'Agregar renta';
    cancelForm.elements.id.value = id ?? '';
    cancelForm.dataset.property = data?.property ?? '';
    cancelForm.dataset.losesDeposit = data?.losesDeposit ?? '';
    showCutoff();
    showNote(data);
});

field('StartDate').addEventListener('change', () => {
    // El contrato no puede durar menos del mínimo
    const start = field('StartDate').value;
    if (start && field('FinishDate').value < addMonths(start, minimumMonths)) {
        field('FinishDate').value = addMonths(start, minimumMonths);
    }
    showCutoff();
});
field('FinishDate').addEventListener('change', showCutoff);
field('IdProperty').addEventListener('change', () => showNote());

cancelForm.addEventListener('submit', event => {
    const deposit = cancelForm.dataset.losesDeposit === 'true'
        ? `Como no se cumplen ${minimumMonths} meses, el cliente pierde el depósito.`
        : 'El depósito quedará pendiente de liquidar.';
    if (!confirm(`¿Cancelar la renta de ${cancelForm.dataset.property}? ${deposit} Esta acción no se puede deshacer.`)) {
        event.preventDefault();
    }
});

if (rentModal.dataset.show === 'true') {
    bootstrap.Modal.getOrCreateInstance(rentModal).show();
}
