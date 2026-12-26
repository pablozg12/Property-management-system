// Ventana con los datos del cliente
const clientModal = document.getElementById('clientModal');
const deleteForm = document.getElementById('deleteClientForm');

clientModal.addEventListener('show.bs.modal', event => {
    const data = event.relatedTarget.dataset;
    clientModal.querySelectorAll('[data-field]').forEach(e => e.textContent = data[e.dataset.field]);

    const hasHistory = data.history === 'true';
    deleteForm.elements.id.value = data.id;
    deleteForm.querySelector('button').disabled = hasHistory;
    document.getElementById('clientHistoryNote').hidden = !hasHistory;
});

deleteForm.addEventListener('submit', event => {
    const name = clientModal.querySelector('[data-field="name"]').textContent;
    if (!confirm(`¿Eliminar a ${name}? Esta acción no se puede deshacer.`)) {
        event.preventDefault();
    }
});
