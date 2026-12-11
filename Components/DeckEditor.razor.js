export function scrollResult(id) {
    document.getElementById(id)?.scrollIntoView({ block: "nearest" });
}

export function openDialog(dialog) { dialog.showModal(); }

export function closeImport(dialog) { dialog.close(); }

export function showMenu(menu, x, y) {
    if (!x && !y) {
        const anchor = document.activeElement.getBoundingClientRect();
        x = anchor.left;
        y = anchor.bottom;
    }
    menu.showPopover();
    menu.style.left = Math.max(0, Math.min(x, innerWidth - menu.offsetWidth)) + "px";
    menu.style.top = Math.max(0, Math.min(y, innerHeight - menu.offsetHeight)) + "px";
    menu.querySelector("button").focus();
}

export function hideMenu(menu) { menu.hidePopover(); }
