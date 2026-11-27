// Rendered by VRChat's package-list-action (Scriban); keep it free of double curly braces.
const listingUrl = document.getElementById('listing-url').value;

document.getElementById('copy-url').addEventListener('click', async (event) => {
    const button = event.currentTarget;
    await navigator.clipboard.writeText(listingUrl);
    button.textContent = 'Copied';
    setTimeout(() => button.textContent = 'Copy URL', 1500);
});

document.getElementById('add-to-vcc').addEventListener('click', () => {
    window.location.assign('vcc://vpm/addRepo?url=' + encodeURIComponent(listingUrl));
});
