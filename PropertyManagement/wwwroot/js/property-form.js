// Formulario de propiedades: lo que se pide depende del tipo
const APARTMENT = '0';
const typeField = document.getElementById('Type');
const apartments = document.getElementById('apartments');

// Muestra solo lo del tipo elegido. Lo oculto se deshabilita, para que no se exija ni se envíe
function showByType() {
    document.querySelectorAll('[data-types]').forEach(section => {
        const visible = section.dataset.types.split(' ').includes(typeField.value);
        section.hidden = !visible;
        section.querySelectorAll('input, select, textarea, button').forEach(control => control.disabled = !visible);
    });

    // Al agregar un edificio, empieza con un departamento vacío
    if (typeField.tagName === 'SELECT' && typeField.value === APARTMENT && apartments.children.length === 0) {
        addApartment();
    }
}

// El servidor lee los departamentos por su número: Apartments[0], Apartments[1]...
function numberApartments() {
    [...apartments.children].forEach((row, i) => {
        const prefix = `Apartments[${i}]`;
        row.querySelectorAll('[data-field]').forEach(input => input.name = `${prefix}.${input.dataset.field}`);
        row.querySelectorAll('[data-for]').forEach(input => input.value = `${prefix}.${input.dataset.for}`);
    });
}

function addApartment() {
    apartments.append(document.getElementById('apartmentTemplate').content.cloneNode(true));
    numberApartments();
    return apartments.lastElementChild;
}

if (apartments) {
    document.getElementById('addApartment').addEventListener('click', () => {
        addApartment().querySelector('[data-field="Name"]').focus();
    });
    apartments.addEventListener('click', event => {
        const button = event.target.closest('.remove-apartment');
        if (!button) return;
        button.closest('.apartment-row').remove();
        numberApartments();
    });
}

typeField.addEventListener('change', showByType);
showByType();

// Muestra las fotos elegidas antes de guardarlas
const photosInput = document.getElementById('Photos');
photosInput.addEventListener('change', () => {
    document.getElementById('newPhotos').replaceChildren(...[...photosInput.files].map(file => {
        const item = document.createElement('div');
        const image = document.createElement('img');
        image.src = URL.createObjectURL(file);
        image.alt = file.name;
        item.append(image, 'Nueva');
        return item;
    }));
});

const deleteForm = document.getElementById('deletePropertyForm');
deleteForm?.addEventListener('submit', event => {
    if (!confirm(`¿Eliminar ${deleteForm.dataset.name}? También se borrarán sus fotos. Esta acción no se puede deshacer.`)) {
        event.preventDefault();
    }
});
