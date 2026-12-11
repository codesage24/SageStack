export function openDecksPage() {
    const page = window.open(new URL("decks", document.baseURI), "_blank");
    if (!page) {
        return false;
    }
    // The same-origin window inherits the signed-in tab's session storage.
    page.opener = null;
    return true;
}
