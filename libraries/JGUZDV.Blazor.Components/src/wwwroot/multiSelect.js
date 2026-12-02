const navigationKeys = ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'];
export function preventArrowKeyScrolling(element) {
    console.log('preventArrowKeyScrolling registered', element);
    if (!element) {
        return;
    }
    element.addEventListener('keydown', (event) => {
        console.log('keydown on items container', event.key);
        if (navigationKeys.includes(event.key)) {
            event.preventDefault();
        }
    });
}
export function scrollToActiveItem(element, index) {
    if (!element)
        return;
    if (index == 0) {
        const popover = element.closest(".multi-select-overlay");
        if (popover) {
            popover.scrollTop = 0;
            return;
        }
    }
    const activeItem = element.querySelector(".keyboard-active");
    activeItem?.scrollIntoView({
        block: "nearest"
    });
}
export function registerScrollResetOnOpen(element) {
    const popover = element.closest(".multi-select-overlay");
    if (!popover)
        return;
    popover.addEventListener("toggle", () => {
        if (popover.matches(":popover-open")) {
            popover.scrollTop = 0;
        }
    });
}
