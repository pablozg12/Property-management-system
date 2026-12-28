// Ventana para registrar, editar o cancelar una renta
const rentModal = document.getElementById('rentModal');
const cancelForm = document.getElementById('cancelRentForm');
const rentNote = document.getElementById('rentNote');
const field = name => document.getElementById(`Form_${name}`);
const defaultMinimum = 6;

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
    rentNote.textContent = data?.locked === 'true' ? 'Ya tiene pagos: solo se puede cambiar el fin del contrato.' : '';

    // Al registrar, resume los cobros: el depósito solo se cobra con la primera mensualidad
    const amount = data ? 0 : Number(field('IdProperty').selectedOptions[0]?.dataset.amount ?? 0);
    const money = value => value.toLocaleString('es-MX', { style: 'currency', currency: 'MXN' });
    document.getElementById('rentCharges').hidden = !amount;
    document.getElementById('chargeMonth').textContent = money(amount);
    document.getElementById('chargeDeposit').textContent = money(amount);
    document.getElementById('chargeFirst').textContent = money(amount * 2);
    document.getElementById('chargeNext').textContent = money(amount);
}

// Al cambiar el inicio o el periodo mínimo, el contrato termina al cumplirse ese periodo. Después se puede alargar
function updateFinish() {
    const start = field('StartDate').value;
    const minimum = Number(field('MinimumMonths').value);
    if (start && minimum) {
        field('FinishDate').value = addMonths(start, minimum);
    }
    showCutoff();
}

// Un cliente solo puede tener una renta activa con cada dueño
function filterClients(owner) {
    for (const option of field('IdClient').options) {
        const busy = !option.classList.contains('current-client') && (option.dataset.busy ?? '').split(' ').includes(owner);
        option.hidden = option.disabled = busy;
        if (busy && option.selected) field('IdClient').value = '';
    }
}

const ownerOfProperty = () => field('IdProperty').selectedOptions[0]?.dataset.owner;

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
        const today = field('StartDate').dataset.today;
        field('Id').value = id ?? '';
        field('IdProperty').value = '';
        field('StartDate').value = data?.start ?? today;
        field('FinishDate').value = data?.finish ?? addMonths(today, defaultMinimum);
        field('MinimumMonths').value = data?.minimum ?? defaultMinimum;
        field('IdClient').value = data?.client ?? '';
        rentModal.querySelectorAll('.field-validation-error, .validation-summary-errors').forEach(e => e.textContent = '');
    } else if (data && !field('IdClient').value) {
        field('IdClient').value = data.client;
    }

    filterClients(data?.owner ?? ownerOfProperty());

    // Los campos deshabilitados no se envían: el servidor conserva su valor
    const locked = data?.locked === 'true';
    if (locked) {
        field('StartDate').value = data.start;
        field('MinimumMonths').value = data.minimum;
        field('IdClient').value = data.client;
    }
    // Una renta que ya empezó conserva su fecha; las demás no pueden empezar antes de hoy
    const today = field('StartDate').dataset.today;
    field('StartDate').min = data && data.start < today ? data.start : today;
    field('MinimumMonths').disabled = locked;
    field('StartDate').disabled = locked;
    field('IdClient').disabled = locked;
    field('IdProperty').disabled = editing;
    rentModal.querySelectorAll('.only-add').forEach(e => e.hidden = editing);
    rentModal.querySelectorAll('.only-edit').forEach(e => e.hidden = !editing);

    document.getElementById('rentModalTitle').textContent = data ? `Renta - ${data.property}` : 'Agregar renta';
    cancelForm.elements.id.value = id ?? '';
    cancelForm.dataset.property = data?.property ?? '';
    cancelForm.dataset.losesDeposit = data?.losesDeposit ?? '';
    cancelForm.dataset.minimum = data?.minimum ?? '';
    showCutoff();
    showNote(data);
});

field('StartDate').addEventListener('change', updateFinish);
field('MinimumMonths').addEventListener('change', updateFinish);
field('FinishDate').addEventListener('change', showCutoff);
field('IdProperty').addEventListener('change', () => {
    filterClients(ownerOfProperty());
    showNote();
});

// Con el periodo mínimo cumplido no se pregunta: lleva al formulario para liquidar el depósito
cancelForm.addEventListener('submit', event => {
    const { property, minimum, losesDeposit } = cancelForm.dataset;
    if (losesDeposit !== 'true') return;

    const period = minimum === '1' ? '1 mes' : `${minimum} meses`;
    if (!confirm(`¿Cancelar la renta de ${property}? No se ha cumplido el periodo mínimo de ${period}: el cliente pierde el depósito. Esta acción no se puede deshacer.`)) {
        event.preventDefault();
    }
});

if (rentModal.dataset.show === 'true') {
    bootstrap.Modal.getOrCreateInstance(rentModal).show();
}
