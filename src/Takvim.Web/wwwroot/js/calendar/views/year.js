// Yıl görünümü: on iki küçük ay. Etkinliği olan günlerin altında nokta vardır.

import { classes, fill, h } from "../ui.js";
import { eventsBetween, state } from "../state.js";
import { addDays, format, toKey } from "../dates.js";
import { miniGrid } from "../mini-calendar.js";

export const range = (date) =>
    [new Date(date.getFullYear(), 0, 1), new Date(date.getFullYear() + 1, 0, 1)];

export function render(stage) {
    const [first, next] = range(state.date);
    const today = new Date();
    const scrollTop = stage.querySelector(".year")?.scrollTop ?? 0;

    // Her gün için ayrı arama yapmamak üzere dolu günler bir kez toplanır
    const busyDays = new Set();
    for (const ev of eventsBetween(first, addDays(next, -1))) {
        for (let day = ev.firstDay; day <= ev.lastDay; day = addDays(day, 1)) {
            busyDays.add(toKey(day));
        }
    }

    const months = Array.from({ length: 12 }, (_, i) => {
        const month = new Date(first.getFullYear(), i, 1);
        const isCurrent = month.getFullYear() === today.getFullYear() && i === today.getMonth();

        return h("section", { class: classes("mini-cal", { "is-current": isCurrent }) },
            h("header", null,
                h("button", { type: "button", "data-open-month": toKey(month) }, format.month(month))),
            miniGrid(month, { hasEvents: (day) => busyDays.has(toKey(day)) }));
    });

    const root = h("div", { class: "year" }, months);
    fill(stage, root);
    root.scrollTop = scrollTop;

    for (const day of root.querySelectorAll(".mini-day:not(.is-other)")) day.tabIndex = 0;
}
