// Ventana de agregar y editar propiedades
const modal = document.getElementById('propertyModal');
const field = name => document.getElementById(`Form_${name}`);
const deleteForm = document.getElementById('deletePropertyForm');
const preview = document.getElementById('photoPreview');

const photoList = document.getElementById('photoList');
let currentPhotos = [];

// Muestra las fotos guardadas, con la opción de quitarlas, y las que se acaban de elegir
function showPhotos() {
    const marked = [...photoList.querySelectorAll('input:checked')].map(input => input.value);
    const chosen = [...field('Photos').files].map(file => URL.createObjectURL(file));
    const first = currentPhotos[0] ?? chosen[0];
    preview.hidden = !first;
    if (first) preview.src = first;

    photoList.replaceChildren(...[...currentPhotos, ...chosen].map((url, i) => {
        const item = document.createElement('label');
        const image = document.createElement('img');
        image.src = url;
        image.alt = `Foto ${i + 1}`;
        item.append(image);

        if (i < currentPhotos.length) {
            const remove = document.createElement('input');
            remove.type = 'checkbox';
            remove.name = 'Form.RemovedPhotos';
            remove.value = url;
            remove.checked = marked.includes(url);
            item.append(remove, ' Quitar');
        } else {
            item.append('Nueva');
        }
        return item;
    }));
}

function loadPhotos(data) {
    currentPhotos = JSON.parse(data?.photos ?? '[]');
    photoList.replaceChildren();
    showPhotos();
}

// El botón de eliminar solo aparece al editar, y se bloquea si hay rentas
function setUpDelete(data) {
    if (!deleteForm) return; // solo el superadmin puede eliminar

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
        const saved = document.querySelector(`[data-id="${field('Id').value}"]`)?.dataset;
        setUpDelete(saved);
        loadPhotos(saved);
        return;
    }

    const data = button.dataset;
    setUpDelete(data);
    document.getElementById('propertyModalTitle').textContent = data.id ? 'Editar propiedad' : 'Agregar propiedad';
    field('Id').value = data.id ?? '';
    field('Name').value = data.name ?? '';
    field('Type').value = data.type ?? '';
    field('MonthlyPayment').value = data.payment ?? '';
    if (field('IdOwner')) field('IdOwner').value = data.owner ?? field('IdOwner').dataset.default; // solo el superadmin
    field('Description').value = data.description ?? '';
    field('Photos').value = '';
    loadPhotos(data);

    modal.querySelectorAll('.field-validation-error, .validation-summary-errors').forEach(e => e.textContent = '');
});

field('Photos').addEventListener('change', showPhotos);

deleteForm?.addEventListener('submit', event => {
    if (!confirm(`¿Eliminar ${deleteForm.dataset.name}? También se borrarán sus fotos. Esta acción no se puede deshacer.`)) {
        event.preventDefault();
    }
});

if (modal.dataset.show === 'true') {
    bootstrap.Modal.getOrCreateInstance(modal).show();
}
