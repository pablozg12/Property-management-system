// Muestra las fotos elegidas antes de guardarlas
const photosInput = document.getElementById('Photos');
const newPhotos = document.getElementById('newPhotos');

photosInput.addEventListener('change', () => {
    newPhotos.replaceChildren(...[...photosInput.files].map(file => {
        const item = document.createElement('div');
        const image = document.createElement('img');
        image.src = URL.createObjectURL(file);
        image.alt = file.name;
        item.append(image, 'Nueva');
        return item;
    }));
});
