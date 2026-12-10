// The section index's own behaviour (F118, a module beside its component, ADR 0093): the entries in the order their
// sections stand on the page, whatever order they registered in, and the one in view marked as the page scrolls.
// The frame's module scrolls a section into view on a click; this one only reads the page.
const $$ = (s, r = document) => [...r.querySelectorAll(s)];
let listeners = [];
let activeClass = "active";
let follows = false;
const on = (target, type, fn, opts) => {
    target.addEventListener(type, fn, opts);
    listeners.push(() => target.removeEventListener(type, fn, opts));
};

// The ids in the order their elements stand in the document; one not on the page yet keeps its place, at the end.
export function order(ids) {
    const present = ids.filter(id => document.getElementById(id));
    const follows = (a, b) => document.getElementById(a).compareDocumentPosition(document.getElementById(b)) & Node.DOCUMENT_POSITION_FOLLOWING;
    present.sort((a, b) => follows(a, b) ? -1 : 1);
    return [...present, ...ids.filter(id => !present.includes(id))];
}

// The link whose section fills the most of the screen, under the header, is the one in view (FX151, Louis's pick of
// three: "check that what you see on the page is marked correctly"): what is lit is what the visitor is looking at.
// A line the section's top had to pass (F118) never lit a short section near the end of a scrolling page, since the
// page ran out before its top got there. On a page of slides each section is a screen, so the two rules agree; a
// short first section at the top of the page still fills the most, so it is lit (F118: "that one never activates").
// At the page's end the last section is the one in view, however little room it takes (FX82).
const shownOf = (section, from) => {
    const r = section.getBoundingClientRect();
    return Math.min(r.bottom, innerHeight) - Math.max(r.top, from);
};
const spy = () => {
    const links = $$(".site-index a");
    const underHeader = document.querySelector(".site-header")?.getBoundingClientRect().bottom ?? 0;
    let active = links.length ? 0 : -1, most = 0;
    links.forEach((a, k) => {
        const s = document.getElementById(a.dataset.section);
        const shown = s ? shownOf(s, underHeader) : 0;
        if (shown > most) { most = shown; active = k; }
    });
    if (links.length && scrollY + innerHeight >= document.documentElement.scrollHeight - 2) active = links.length - 1;
    links.forEach((a, k) => a.classList.toggle(activeClass, k === active));
    if (!follows || active < 0) return;
    if (!within(document.getElementById(links[active].dataset.section))) follow(links[active].getAttribute("href"));
};

// The address already names a place inside the section in view (ADR 0107): an open card in it, or a page of it paged
// sideways. That address stays while the section does.
const within = (section) => {
    if (!section) return false;
    const words = location.pathname.split("/").filter(Boolean);
    const last = words[words.length - 1] ?? "";
    // A number names a page of the section before it, or of the page's first section, which is the page itself.
    if (/^\d+$/.test(last)) return words[words.length - 2] === section.id || section.id === "top";
    const card = last ? document.getElementById(last) : null;
    return !!card && card.matches("[data-card][aria-expanded='true']") && section.contains(card);
};

// The address bar follows the section in view (F118, ADR 0107, Louis: "we should have it in the url"): each link is
// the section's own address, /proof/rand, so one someone copies opens on that section. It replaces the entry and
// keeps the router's state, so the back button still goes to the page before, and the router never hears of it.
// While the frame holds the address (a page arriving on a place, a card just opened, a page just turned) it waits.
// It follows only on a page whose places have addresses: elsewhere a link is "#id", which only scrolls, and the bar
// stays on the page's own address.
const follow = (href) => {
    if (Number(document.documentElement.dataset.addressHeld ?? 0) > Date.now()) return;
    if (location.pathname === href) return;
    history.replaceState(history.state, "", href);
};

// Hangs the listeners once, under the class the component's styles light, and marks what is in view now; called
// after every draw, since a mark made while the page was still short points at the wrong link once it has grown.
// It is told whether the address bar follows the section in view on this page.
export function attach(cls, barFollows) {
    activeClass = cls;
    follows = barFollows;
    if (listeners.length === 0) {
        on(window, "scroll", spy, { passive: true });
        on(window, "resize", spy);
    }
    spy();
}

// Takes the listeners down when the index goes.
export function detach() {
    listeners.forEach(off => off());
    listeners = [];
}
