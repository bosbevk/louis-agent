// Focus for what Blazor has just drawn (the framework's, CL31): a dialog, so Esc reaches it and a screen reader starts
// there, or a field such as the rename box, with its text selected when asked.
export function focus(selector, select) {
    const field = document.querySelector(selector);
    if (!field) return;
    field.focus();
    if (select) field.select();
}

// The heading of a page that took another's place, such as the admin page after the operator's sign-in. A page that
// draws its heading only once it has read is waited for, and nothing is taken from a person who has moved on.
export function focusHeading() {
    const take = () => {
        const heading = document.querySelector("main h1");
        if (!heading) return false;
        if (document.activeElement === document.body) {
            heading.tabIndex = -1;
            heading.focus({ preventScroll: true });
        }
        return true;
    };
    if (take()) return;
    const watch = new MutationObserver(() => { if (take()) watch.disconnect(); });
    watch.observe(document.body, { childList: true, subtree: true });
    setTimeout(() => watch.disconnect(), 10000);
}
