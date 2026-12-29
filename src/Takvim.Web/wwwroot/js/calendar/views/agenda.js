// Ajanda: seçili tarihten itibaren etkinliklerin gün gün listesi.

import { classes, fill, h, icon } from "../ui.js";
import { categoryOf, eventsBetween, eventsOn, holidaysOn, state } from "../state.js";
import { addDays, daysBetween, format, formatTimes, isSameDay, isToday, startOfDay, toKey } from "../dates.js";
import { dayFlags, dayNumber, eventProps } from "./parts.js";

const STEP = 60; // tek seferde gösterilen gün sayısı

let anchor = null;      // listenin açıldığı tarih
let before = 0;         // öncesinden gösterilen gün sayısı
let after = STEP;

export function range(date) {
    if (!anchor || !isSameDay(anchor, date)) {
        anchor = startOfDay(date);
        before = 0;
        after = STEP;
    }

    return [addDays(anchor, -before), addDays(anchor, after)];
}

export function showMore(direction) {
    if (direction === "before") before += STEP;
    else after += STEP;
}

export function render(stage) {
    const [first, end] = range(state.date);
    const oldList = stage.querySelector(".agenda");
    const oldHeight = oldList?.scrollHeight ?? 0;
    const oldFirst = oldList?.dataset.first;
    let scrollTop = oldList?.scrollTop ?? 0;

    const days = Array.from({ length: daysBetween(first, end) }, (_, i) => addDays(first, i))
        .filter((day) => isToday(day) || eventsOn(day).length || holidaysOn(day).length);
    const isEmpty = eventsBetween(first, addDays(end, -1)).length === 0;

    const root = h("div", { class: "agenda", "data-first": toKey(first) },
        h("div", { class: "agenda-inner" },
            h("button", { type: "button", class: "btn btn-ghost agenda-more", "data-agenda-more": "before" },
                "Önceki günleri göster"),
            days.map(dayRow),
            isEmpty && h("p", { class: "agenda-empty" },
                `${format.date(addDays(end, -1))} tarihine kadar etkinlik yok.`),
            h("button", { type: "button", class: "btn btn-ghost agenda-more", "data-agenda-more": "after" },
                "Daha sonrasını göster")));

    fill(stage, root);

    // Üste gün eklenince okunan yer kaymasın
    if (oldFirst && oldFirst > toKey(first)) scrollTop += root.scrollHeight - oldHeight;
    root.scrollTop = oldFirst ? scrollTop : 0;
}

const dayRow = (day) => {
    const events = eventsOn(day);

    return h("section", { class: classes("agenda-day", dayFlags(day)), "aria-label": format.full(day) },
        h("div", { class: "agenda-date" },
            dayNumber(day),
            h("div", null,
                h("strong", null, isToday(day) ? "Bugün" : format.weekday(day)),
                h("span", null, format.monthYear(day)))),
        h("div", { class: "agenda-list" },
            holidaysOn(day).map((x) => h("div", { class: "agenda-holiday" }, x.name)),
            events.map((ev) => agendaItem(ev, day)),
            isToday(day) && !events.length && h("div", { class: "agenda-empty" }, "Bugün için plan yok.")));
};

/** Ajandada ve telefondaki gün listesinde bir etkinlik satırı. */
export function agendaItem(ev, day) {
    const category = categoryOf(ev.categoryId);
    const length = daysBetween(ev.firstDay, ev.lastDay) + 1;
    const time = ev.allDay ? "Tüm gün"
        : length > 1 ? partOfLongEvent(ev, day) : formatTimes(ev);

    return h("button", eventProps(ev, "agenda-item"),
        h("span", { class: "dot" }),
        h("time", null, time),
        h("span", { class: "agenda-text" },
            h("b", null, ev.title, " ", ev.recurrenceRule && icon("repeat")),
            (ev.location || length > 1) && h("small", null, [
                length > 1 && `${daysBetween(ev.firstDay, day) + 1}. gün / ${length}`,
                ev.location
            ].filter(Boolean).join(" · "))),
        category && h("span", { class: "tag", style: { "--c": category.colorHex } }, category.name));
}

/** Birden çok güne yayılan saatli etkinliğin o güne düşen kısmı. */
const partOfLongEvent = (ev, day) =>
    isSameDay(ev.start, day) ? `${format.time(ev.start)} →`
        : isSameDay(ev.lastDay, day) ? `→ ${format.time(ev.end)}`
            : "Tüm gün";
