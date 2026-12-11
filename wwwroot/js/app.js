window.getElementRect = (element) => {
    if (!element) {
        return null;
    }
    const rect = element.getBoundingClientRect();
    return {
        x: rect.x,
        y: rect.y,
        width: rect.width,
        height: rect.height
    };
};



window.sageDecks = {
    list(owner) {
        const prefix = "SageStack.Decks/" + encodeURIComponent(owner) + "/";
        return Object.keys(localStorage)
            .filter(key => key.startsWith(prefix))
            .map(key => localStorage.getItem(key))
            .filter(value => value !== null);
    },

    async change(owner, id, revision, json) {
        const key = "SageStack.Decks/" + encodeURIComponent(owner) + "/" + id;
        return navigator.locks.request(key, () => {
            const saved = localStorage.getItem(key);
            const currentRevision = saved === null ? 0 : JSON.parse(saved).revision;
            if (currentRevision !== revision) {
                return false;
            }

            if (json === null) {
                localStorage.removeItem(key);
            }
            else {
                localStorage.setItem(key, json);
            }
            return true;
        });
    }
};
