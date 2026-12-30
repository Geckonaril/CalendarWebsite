// Yıl görünümü: on iki küçük ay. Etkinliği olan günlerin altında nokta vardır.

import { classes, fill, h } from "../ui.js";
import { eventsOn, state } from "../state.js";
import { format, toKey } from "../dates.js";
import { miniGrid } from "../mini-calendar.js";

export const range = (date) =>
    [new Date(date.getFullYear(), 0, 1), new Date(date.getFullYear() + 1, 0, 1)];

export function render(stage) {
    const year = state.date.getFullYear();
    const today = new Date();
    const scrollTop = stage.querySelector(".year")?.scrollTop ?? 0;

    const months = Array.from({ length: 12 }, (_, i) => {
        const month = new Date(year, i, 1);
        const isCurrent = month.getFullYear() === today.getFullYear() && i === today.getMonth();

        return h("section", { class: classes("mini-cal", { "is-current": isCurrent }) },
            h("header", null,
                h("button", { type: "button", "data-open-month": toKey(month) }, format.month(month))),
            miniGrid(month, { hasEvents: (day) => eventsOn(day).length > 0 }));
    });

    const root = h("div", { class: "year" }, months);
    fill(stage, root);
    root.scrollTop = scrollTop;

    for (const day of root.querySelectorAll(".mini-day:not(.is-other)")) day.tabIndex = 0;
}
