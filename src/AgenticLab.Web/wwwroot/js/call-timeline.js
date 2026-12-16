// Keep hover local to the browser and outside the horizontally scrolling plot.
class CallTimeline extends HTMLElement {
    connectedCallback() {
        this.events = new AbortController();
        const options = { signal: this.events.signal };
        this.addEventListener("pointerover", event => {
            if (event.pointerType !== "touch") this.show(event.target);
        }, options);
        this.addEventListener("focusin", event => this.show(event.target), options);
        for (const name of ["pointerleave", "focusout", "click"]) {
            this.addEventListener(name, () => this.hide(), options);
        }
        document.addEventListener("keydown", event => {
            if (event.key === "Escape") this.hide();
        }, options);
        document.addEventListener("scroll", () => this.hide(), { ...options, capture: true });
        window.addEventListener("resize", () => this.hide(), options);
    }

    disconnectedCallback() {
        this.events.abort();
        this.hide();
    }

    show(target) {
        const button = target.closest("button");
        const tip = button?.querySelector('[role="tooltip"]');
        if (tip === this.tip) return;
        this.hide();
        if (!tip) return;

        this.tip = tip;
        tip.showPopover();
        const rect = button.getBoundingClientRect();
        const x = rect.right + 8 + tip.offsetWidth <= innerWidth
            ? rect.right + 8 : rect.left - tip.offsetWidth - 8;
        tip.style.left = `${Math.max(4, x)}px`;
        tip.style.top = `${Math.max(4, Math.min(rect.top, innerHeight - tip.offsetHeight - 4))}px`;
    }

    hide() {
        this.tip?.hidePopover();
        this.tip = null;
    }
}

customElements.define("call-timeline", CallTimeline);
