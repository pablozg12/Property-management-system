// Ventana para editar o eliminar un cliente
const clientModal = document.getElementById('clientModal');
const deleteForm = document.getElementById('deleteClientForm');
const field = name => document.getElementById(`Form_${name}`);

clientModal.addEventListener('show.bs.modal', event => {
    // Sin botón: se reabrió por un error y se conserva lo escrito
    const button = event.relatedTarget ?? document.querySelector(`.client-name[data-id="${field('Id').value}"]`);
    if (!button) return;
    const data = button.dataset;

    if (event.relatedTarget) {
        field('Id').value = data.id;
        field('Name').value = data.name;
        field('LastNamePaternal').value = data.paternal;
        field('LastNameMaternal').value = data.maternal ?? '';
        field('Email').value = data.email;
        field('PhoneNum').value = data.phone ?? '';
        clientModal.querySelectorAll('.field-validation-error, .validation-summary-errors').forEach(e => e.textContent = '');
    }

    // INE: enlaces para verla; si se elige otra foto, reemplaza a la actual
    clientModal.querySelectorAll('.id-file').forEach(input => input.value = '');
    for (const [link, url] of [['idFrontLink', data.idFront], ['idBackLink', data.idBack]]) {
        document.getElementById(link).hidden = !url;
        document.getElementById(link).href = url;
    }
    document.getElementById('idMissing').hidden = Boolean(data.idFront && data.idBack);

    const hasHistory = data.history === 'true';
    document.getElementById('clientDebt').textContent = data.debt;
    if (!deleteForm) return; // solo el superadmin puede eliminar

    clientModal.querySelector('.delete-button').disabled = hasHistory;
    clientModal.querySelector('.history-note').hidden = !hasHistory;
    deleteForm.elements.id.value = data.id;
    deleteForm.dataset.name = button.textContent;
});

deleteForm?.addEventListener('submit', event => {
    if (!confirm(`¿Eliminar a ${deleteForm.dataset.name}? Esta acción no se puede deshacer.`)) {
        event.preventDefault();
    }
});

if (clientModal.dataset.show === 'true') {
    bootstrap.Modal.getOrCreateInstance(clientModal).show();
}
