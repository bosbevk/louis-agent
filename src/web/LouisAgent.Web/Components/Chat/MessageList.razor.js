// The message list's scrolling, beside MessageList: follows the stream to its end until the reader scrolls up
// themselves, so reading back isn't interrupted. Whether to follow is the reader's: a scroll they make up leaves it,
// one back to the bottom takes it up again, and a new turn (force) always follows. A distance from the bottom can't
// decide it, since an answer that arrives a paragraph at a time leaves the list far behind after one draw.
const following = new WeakMap();

// Scrolls the list to its end when it is following, or when told to. An answer that ends in choice cards stops the
// list at its first line: the browser never scrolls past the end, so the nearer of the two places wins.
export function scrollToBottom(element, force) {
    if (!element) return;
    watch(element);
    if (force) following.set(element, true);
    if (following.get(element) === false) return;
    element.dataset.ownScroll = "1";
    element.scrollTop = Math.min(element.scrollHeight, startOfCardAnswer(element));
}

// Where the last answer starts in the list when it ends in choice cards, so its words stay in view above them in a
// box too short for both. Any other answer, and a list with no turn, gives no place to stop at.
const startOfCardAnswer = (element) => {
    const answer = element.querySelector(".turn:last-child .assistant-message");
    if (!answer?.querySelector(".offer")) return Infinity;
    return element.scrollTop + answer.getBoundingClientRect().top - element.getBoundingClientRect().top;
};

// Hears the reader's own scrolls, once per list: the one this module makes is skipped, and any other sets whether
// to follow.
const watch = (element) => {
    if (element.dataset.watched) return;
    element.dataset.watched = "1";
    element.addEventListener("scroll", () => {
        if (element.dataset.ownScroll) {
            delete element.dataset.ownScroll;
            return;
        }
        following.set(element, element.scrollHeight - element.scrollTop - element.clientHeight < 40);
    }, { passive: true });
};
