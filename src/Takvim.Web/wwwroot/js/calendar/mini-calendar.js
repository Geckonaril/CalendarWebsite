// Küçük ay takvimi: kenar menüsünde ve "tarihe git" balonunda kullanılır.
// Yıl görünümü de aynı gün ızgarasını çizer.

import { classes, h, iconButton } from "./ui.js";
import { holidaysOn, prefs } from "./state.js";
import {
    addDays, addMonths, format, fromKey, isSameDay, isToday, monthGrid, toKey, weekNumber
} from "./dates.js";

/** range: vurgulanacak [ilk gün, son gün]; hasEvents: günün altına nokta. */
export function miniGrid(month, { range, hasEvents } = {}) {
    const weeks = monthGrid(month, prefs.weekStart);
    const cells = [];

    if (prefs.showWeekNumbers) cells.push(h("span"));

    for (const day of weeks[0]) {
        cells.push(h("span", { "aria-hidden": "true" },
            format.weekday(day).slice(0, 1).toLocaleUpperCase("tr")));
    }

    for (const week of weeks) {
        if (prefs.showWeekNumbers) {
            cells.push(h("span", { class: "week-no" }, weekNumber(addDays(week[0], 3))));
        }

        for (const day of week) {
            const holiday = holidaysOn(day).map((x) => x.name).join(", ");
            const inRange = range && day >= range[0] && day <= range[1];

            cells.push(h("button", {
                type: "button",
                tabindex: -1,
                "data-day": toKey(day),
                "aria-label": [format.full(day), holiday].filter(Boolean).join(", "),
                title: holiday || null,
                class: classes("mini-day", {
                    "is-other": day.getMonth() !== month.getMonth(),
                    "is-today": isToday(day),
                    "is-holiday": holiday,
                    "in-range": inRange,
                    "range-start": inRange && (isSameDay(day, range[0]) || day === week[0]),
                    "range-end": inRange && (isSameDay(day, range[1]) || day === week[6]),
                    "has-events": hasEvents?.(day)
                })
            }, h("b", null, day.getDate())));
        }
    }

    return h("div", {
        class: classes("mini-grid", { "with-weeks": prefs.showWeekNumbers })
    }, cells);
}

export class MiniCalendar {
    constructor(container, onPick) {
        this.root = h("div", { class: "mini-cal" });
        this.onPick = onPick;
        container.append(this.root);

        this.root.addEventListener("click", (e) => {
            const day = e.target.closest("[data-day]");
            if (day) this.onPick(fromKey(day.dataset.day));
        });

        this.root.addEventListener("keydown", (e) => this.onKeyDown(e));
    }

    /** Ayı ve vurguyu değiştirir. */
    show(month, range) {
        this.month = new Date(month.getFullYear(), month.getMonth(), 1);
        this.range = range;
        this.focused = null;
        this.render();
    }

    render() {
        const move = (n) => {
            this.month = addMonths(this.month, n);
            this.focused = null;
            this.render();
        };

        this.root.replaceChildren(
            h("header", null,
                h("h2", { "aria-live": "polite" }, format.monthYear(this.month)),
                iconButton("left", "Önceki ay", () => move(-1)),
                iconButton("right", "Sonraki ay", () => move(1))),
            miniGrid(this.month, { range: this.range }));

        // Izgara tek bir sekme durağıdır; içinde ok tuşlarıyla gezilir.
        // Durak sırasıyla: gezilen gün, seçili gün, bugün, ayın ilk günü.
        const target = [
            this.focused && `[data-day="${toKey(this.focused)}"]`,
            ".in-range:not(.is-other)",
            ".is-today:not(.is-other)",
            ".mini-day:not(.is-other)"
        ].map((selector) => selector && this.root.querySelector(selector)).find(Boolean);

        target.tabIndex = 0;
        return target;
    }

    focus() {
        this.root.querySelector('[tabindex="0"]').focus({ preventScroll: true });
    }

    onKeyDown(e) {
        const day = fromKey(e.target.dataset?.day);
        const step = {
            ArrowLeft: (d) => addDays(d, -1),
            ArrowRight: (d) => addDays(d, 1),
            ArrowUp: (d) => addDays(d, -7),
            ArrowDown: (d) => addDays(d, 7),
            PageUp: (d) => addMonths(d, -1),
            PageDown: (d) => addMonths(d, 1)
        }[e.key];

        if (!day || !step) return;

        e.preventDefault();
        e.stopPropagation();

        this.focused = step(day);
        this.month = new Date(this.focused.getFullYear(), this.focused.getMonth(), 1);
        this.render().focus({ preventScroll: true });
    }
}
