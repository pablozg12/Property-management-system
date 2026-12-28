// Ventana para editar un administrador
const adminModal = document.getElementById('adminModal');
const field = name => document.getElementById(`Form_${name}`);

adminModal.addEventListener('show.bs.modal', event => {
    // Sin botón: se reabrió por un error y se conserva lo escrito
    const button = event.relatedTarget ?? document.querySelector(`.client-name[data-id="${field('Id').value}"]`);
    if (!button) return;
    const data = button.dataset;
    const isMe = data.me === 'true';

    if (event.relatedTarget) {
        field('Id').value = data.id;
        field('Name').value = data.name;
        field('LastNamePaternal').value = data.paternal;
        field('LastNameMaternal').value = data.maternal ?? '';
        field('Email').value = data.email;
        field('PhoneNum').value = data.phone ?? '';
        field('NewPassword').value = '';
        field('IsSuperAdmin').checked = data.super === 'true';
        adminModal.querySelectorAll('.field-validation-error, .validation-summary-errors').forEach(e => e.textContent = '');
    } else if (isMe) {
        field('IsSuperAdmin').checked = true;
    }

    field('IsSuperAdmin').disabled = isMe;
    document.getElementById('ownAccount').hidden = !isMe;
});

if (adminModal.dataset.show === 'true') {
    bootstrap.Modal.getOrCreateInstance(adminModal).show();
}
