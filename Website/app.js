// Rendered by VRChat's package-list-action (Scriban); keep it free of double curly braces.
const listingUrl = document.getElementById('listing-url').value;

async function copyText(button, text, label) {
    await navigator.clipboard.writeText(text);
    button.textContent = 'Copied';
    setTimeout(() => button.textContent = label, 1500);
}

document.getElementById('copy-url').addEventListener('click', (e) => copyText(e.currentTarget, listingUrl, 'Copy'));

document.querySelectorAll('.add-to-vcc').forEach((button) => button.addEventListener('click', () => {
    window.location.assign('vcc://vpm/addRepo?url=' + encodeURIComponent(listingUrl));
}));

document.querySelectorAll('[data-dialog]').forEach((button) => button.addEventListener('click', () => {
    document.getElementById(button.dataset.dialog).showModal();
}));

document.querySelectorAll('[data-copy]').forEach((button) => button.addEventListener('click', () => {
    copyText(button, button.dataset.copy, 'Copy package ID');
}));

const rows = document.querySelectorAll('#package-rows tr.package');
const noResults = document.getElementById('no-results');
document.getElementById('search').addEventListener('input', (e) => {
    const query = e.target.value.trim().toLowerCase();
    let shown = 0;
    rows.forEach((row) => {
        row.hidden = !row.textContent.toLowerCase().includes(query);
        if (!row.hidden) shown++;
    });
    noResults.hidden = shown > 0;
});

// close an open "more" menu when clicking elsewhere
document.addEventListener('click', (e) => {
    document.querySelectorAll('details.menu[open]').forEach((menu) => {
        if (!menu.contains(e.target)) menu.removeAttribute('open');
    });
});
