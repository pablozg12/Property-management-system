// Ventana de agregar y editar propiedades
const modal = document.getElementById('propertyModal');
const field = name => document.getElementById(`Form_${name}`);
const preview = document.getElementById('photoPreview');

function showPhoto(url) {
    preview.hidden = !url;
    if (url) {
        preview.src = url;
    } else {
        preview.removeAttribute('src');
    }
}

modal.addEventListener('show.bs.modal', event => {
    const button = event.relatedTarget;
    if (!button) return; // se reabrió por un error: se conserva lo escrito

    const data = button.dataset;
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

if (modal.dataset.show === 'true') {
    bootstrap.Modal.getOrCreateInstance(modal).show();
}
