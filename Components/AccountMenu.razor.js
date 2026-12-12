export function signInFields(form) {
    const fields = new FormData(form);
    return [fields.get("username"), fields.get("password"), fields.get("email"), fields.get("confirm")];
}
