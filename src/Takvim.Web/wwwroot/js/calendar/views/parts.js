// Görünümlerin ortak parçaları.

import { classes, h, textOn } from "../ui.js";
import { colorOf, holidaysOn, isPast, state } from "../state.js";
import { format, formatWhen, isSameDay, isToday, isWeekend, relativeDay, toKey } from "../dates.js";

/** Etkinliğe tıklama ve sürükleme data-key üzerinden bulunur. */
export function eventProps(ev, className, flags = {}, style = {}) {
    const color = colorOf(ev);

    return {
        type: "button",
        "data-key": ev.key,
        "aria-label": `${ev.title}, ${formatWhen(ev)}`,
        class: classes(className, {
            "is-past": isPast(ev),
            "is-open": state.openKey === ev.key,
            ...flags
        }),
        style: { "--c": color, "--on": textOn(color), ...style }
    };
}

/** Ay görünümündeki ve tüm gün satırındaki tek satırlık etkinlik. */
export function eventChip(ev, { flags, style } = {}) {
    const isBar = ev.allDay || !isSameDay(ev.firstDay, ev.lastDay);

    return h("button", eventProps(ev, "chip", { "is-bar": isBar, ...flags }, style),
        !isBar && h("span", { class: "dot" }),
        !ev.allDay && h("time", null, format.time(ev.start)),
        h("b", null, ev.title));
}

export const draftStyle = () => ({
    "--c": state.draft.color,
    "--on": textOn(state.draft.color)
});

/** Günün numarası; tıklanınca gün görünümü açılır. */
export const dayNumber = (day) =>
    h("button", {
        type: "button", class: "day-num", "data-open-day": toKey(day),
        "aria-label": `${format.full(day)}, gün görünümünü aç`
    }, day.getDate());

/** Gün hücrelerinin ortak sınıfları. */
export const dayFlags = (day) => ({
    "is-today": isToday(day),
    "is-weekend": isWeekend(day),
    "is-holiday": holidaysOn(day).some((x) => !x.isHalfDay)
});

/** Liste görünümlerinde bir gün: solda tarih, sağda o güne düşenler. */
export const listDay = (day, ...content) =>
    h("section", { class: classes("agenda-day", dayFlags(day)), "aria-label": format.full(day) },
        h("div", { class: "agenda-date" },
            dayNumber(day),
            h("div", null,
                h("strong", null, relativeDay(day) ?? format.weekday(day)),
                h("span", null, format.monthYear(day)))),
        h("div", { class: "agenda-list" }, content.flat()));

export const holidayLabel = (day) => {
    const names = holidaysOn(day).map((x) => x.name).join(" · ");
    return names && h("span", { class: "holiday-name", title: names }, names);
};
