const navigationKeys = ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'];

export function preventArrowKeyScrolling(element: HTMLElement | null): void {
    console.log('preventArrowKeyScrolling registered', element);

    if (!element) {
        return;
    }

    element.addEventListener('keydown', (event: KeyboardEvent): void => {
        console.log('keydown on items container', event.key);

        if (navigationKeys.includes(event.key)) {
            event.preventDefault();
        }
    });
}

export function scrollToActiveItem(element: HTMLElement, index: number) {
    if (!element) return;

    if (index == 0) {
        const popover = element.closest<HTMLElement>(".multi-select-overlay");

        if (popover) {
            popover.scrollTop = 0;
            return;
        }
    }

    const activeItem = element.querySelector(".keyboard-active");

    activeItem?.scrollIntoView({
        block: "nearest"
    })
}

export function registerScrollResetOnOpen(element: HTMLElement) {
    const popover = element.closest<HTMLElement>(".multi-select-overlay");

    if (!popover) return;

    popover.addEventListener("toggle", () => {
        if (popover.matches(":popover-open")) {
            popover.scrollTop = 0;
        }
    });
}