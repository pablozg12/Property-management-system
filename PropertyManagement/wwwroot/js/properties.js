// Ventana de agregar y editar propiedades
const modal = document.getElementById('propertyModal');
const field = name => document.getElementById(`Form_${name}`);
const deleteForm = document.getElementById('deletePropertyForm');
const preview = document.getElementById('photoPreview');

function showPhoto(url) {
    preview.hidden = !url;
    if (url) {
        preview.src = url;
    } else {
        preview.removeAttribute('src');
    }
}

// El botón de eliminar solo aparece al editar, y se bloquea si hay rentas
function setUpDelete(data) {
    const hasHistory = data?.history === 'true';
    const deleteButton = modal.querySelector('.delete-button');
    deleteButton.hidden = !data?.id;
    deleteButton.disabled = hasHistory;
    modal.querySelector('.history-note').hidden = !hasHistory;
    deleteForm.elements.id.value = data?.id ?? '';
    deleteForm.dataset.name = data?.name ?? '';
}

modal.addEventListener('show.bs.modal', event => {
    const button = event.relatedTarget;
    if (!button) {
        // Se reabrió por un error: se conserva lo escrito
        setUpDelete(document.querySelector(`[data-id="${field('Id').value}"]`)?.dataset);
        return;
    }

    const data = button.dataset;
    setUpDelete(data);
    document.getElementById('propertyModalTitle').textContent = data.id ? 'Editar propiedad' : 'Agregar propiedad';
    field('Id').value = data.id ?? '';
    field('Name').value = data.name ?? '';
    field('Type').value = data.type ?? '';
    field('MonthlyPayment').value = data.payment ?? '';
    field('Description').value = data.description ?? '';
    field('Photo').value = '';
    showPhoto(data.photo);

    modal.querySelectorAll('.field-validation-error, .validation-summary-errors').forEach(e => e.textContent = '');
});

field('Photo').addEventListener('change', event => {
    const file = event.target.files[0];
    if (file) showPhoto(URL.createObjectURL(file));
});

deleteForm.addEventListener('submit', event => {
    if (!confirm(`¿Eliminar ${deleteForm.dataset.name}? También se borrará su foto. Esta acción no se puede deshacer.`)) {
        event.preventDefault();
    }
});

if (modal.dataset.show === 'true') {
    bootstrap.Modal.getOrCreateInstance(modal).show();
}
