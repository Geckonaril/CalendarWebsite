// Gün, 3 gün ve hafta görünümü: üstte tüm gün etkinlikleri, altta saat çizelgesi.

import { classes, fill, h, icon } from "../ui.js";
import { eventsBetween, isLong, prefs, state } from "../state.js";
import {
    addDays, atMinutes, format, formatTimes, isToday, isWeekend, minutesOf,
    startOfDay, startOfWeek, toKey, zoneLabel
} from "../dates.js";
import { layoutDay, layoutRow, limitRow } from "../layout.js";
import { dayFlags, dayNumber, draftStyle, eventChip, eventProps, holidayLabel } from "./parts.js";

const COLLAPSED_LANES = 3;

let isAllDayExpanded = false;
let shownDays = "";

export const dayView = {
    days: (date) => [startOfDay(date)]
};

/** Telefonda yedi sütun dar kalır; üç günde başlıklar okunur. */
export const threeDayView = {
    days: (date) => {
        const days = [];
        for (let day = startOfDay(date); days.length < 3; day = addDays(day, 1)) {
            if (prefs.showWeekends || !isWeekend(day)) days.push(day);
        }
        return days;
    }
};

export const weekView = {
    days: (date) => {
        const first = startOfWeek(date, prefs.weekStart);
        const week = Array.from({ length: 7 }, (_, i) => addDays(first, i));
        return prefs.showWeekends ? week : week.filter((day) => !isWeekend(day));
    }
};

for (const view of [dayView, threeDayView, weekView]) {
    view.range = (date) => {
        const days = view.days(date);
        return [days[0], addDays(days.at(-1), 1)];
    };
    view.render = (stage) => render(stage, view.days(state.date), view === weekView);
}

function render(stage, days, isWeek) {
    const events = eventsBetween(days[0], days.at(-1));
    const { draft } = state;

    const oldGrid = stage.querySelector(".time-grid");
    const isSameRange = oldGrid && shownDays === days.join();
    const scrollTop = oldGrid?.scrollTop;
    shownDays = days.join();

    const grid = h("div", {
        class: classes("time-grid", { "week-view": isWeek }),
        style: { "--cols": days.length }
    },
        h("div", { class: "time-inner" },
            h("div", { class: "time-head" },
                h("div", { class: "time-row" },
                    h("div", { class: "time-zone" }, zoneLabel(days[0])),
                    days.map(dayHeader)),
                allDayRow(days, events.filter(isLong), draft?.allDay ? draft : null)),
            h("div", { class: "time-row" },
                h("div", { "aria-hidden": "true" }, Array.from({ length: 24 }, (_, hour) =>
                    h("div", { class: "hour-label" },
                        h("span", null, `${String(hour).padStart(2, "0")}:00`)))),
                days.map((day) => column(day,
                    events.filter((ev) => !isLong(ev) && ev.firstDay <= day && ev.lastDay >= day))))));

    fill(stage, grid);

    // Aynı günler yeniden çizildiyse kaydırma korunur, yoksa güne uygun saate inilir
    grid.scrollTop = isSameRange ? scrollTop : firstHour(days, events) * hourHeight(grid) - 12;
}

const hourHeight = (el) => parseFloat(getComputedStyle(el).getPropertyValue("--hour"));

function firstHour(days, events) {
    if (days.some(isToday)) return Math.max(0, new Date().getHours() - 2);

    const hours = events.filter((ev) => !isLong(ev)).map((ev) => ev.start.getHours());
    return Math.min(8, ...hours);
}

const dayHeader = (day) =>
    h("div", { class: classes("time-day", dayFlags(day)) },
        h("span", null, format.weekdayShort(day)),
        dayNumber(day),
        holidayLabel(day));

// ---------- Tüm gün satırı ----------

function allDayRow(days, events, draft) {
    const items = draft ? [...events, { ...draft, isDraft: true }] : events;
    const layout = layoutRow(items, days);
    const canCollapse = layout.laneCount > COLLAPSED_LANES;
    const { visible, hiddenPerDay } = canCollapse && !isAllDayExpanded
        ? limitRow(layout, COLLAPSED_LANES, days.length)
        : { visible: layout.items, hiddenPerDay: [] };

    return h("div", { class: "time-row all-day", "data-days": days.map(toKey).join() },
        h("div", { class: "all-day-label" }, canCollapse
            ? h("button", {
                type: "button", class: "all-day-toggle", "data-toggle-all-day": "",
                "aria-expanded": String(isAllDayExpanded)
            }, "tüm gün", icon("down"))
            : "tüm gün"),

        days.map((day, i) => h("div", {
            "data-date": toKey(day),
            class: classes("all-day-cell", { "is-weekend": isWeekend(day) }),
            style: { "grid-column": i + 2 }
        })),

        h("div", { class: "all-day-events" },
            visible.map(({ ev, from, span, lane, startsBefore, endsAfter }) => {
                const style = { "grid-area": `${lane + 1} / ${from + 1} / auto / span ${span}` };

                return ev.isDraft
                    ? h("div", { class: "chip draft is-bar", style: { ...style, ...draftStyle() } },
                        h("b", null, ev.title))
                    : eventChip(ev, {
                        style,
                        flags: { "from-before": startsBefore, "to-after": endsAfter }
                    });
            }),
            hiddenPerDay.map((count, i) => count > 0 && h("button", {
                type: "button", class: "more-btn", "data-toggle-all-day": "",
                style: { "grid-area": `${COLLAPSED_LANES} / ${i + 1}` }
            }, `+${count} daha`))));
}

export function toggleAllDay() {
    isAllDayExpanded = !isAllDayExpanded;
}

// ---------- Saat çizelgesi ----------

const column = (day, events) =>
    h("div", {
        class: classes("time-col", { "is-weekend": isWeekend(day) }),
        "data-date": toKey(day)
    },
        layoutDay(events, day).map(block),
        draftBlock(day),
        isToday(day) && nowLine());

/** Başlık ve saat alt alta sığmıyorsa tek satıra yazılır. */
const isShort = (minutes) => minutes < (prefs.density === "compact" ? 50 : 45);

const position = ({ start, end, left = 0, width = 100 }) => ({
    "--s": start, "--e": end, "--l": left, "--w": width
});

const block = (item) => {
    const { ev, start, end } = item;

    return h("button", eventProps(ev, "block", {
        "is-short": isShort(end - start)
    }, position(item)),
        h("b", null, ev.title),
        h("span", null, formatTimes(ev), end - start >= 75 && ev.location && ` · ${ev.location}`),
        // Ertesi güne taşan etkinlik son gününden uzatılır
        ev.lastDay <= startOfDay(ev.start) && h("span", { class: "resize", "data-resize": "" }));
};

function draftBlock(day) {
    const { draft } = state;
    if (!draft || draft.allDay || draft.firstDay > day || draft.lastDay < day) return null;

    return previewBlock(day, draft, { ...draftStyle(), title: draft.title });
}

/** Taslak ve sürükleme sırasında etkinliğin yeni yerini gösteren kutu. */
export function previewBlock(day, { start, end }, { title, ...style }) {
    const from = start < day ? 0 : minutesOf(start);
    const to = end >= addDays(day, 1) ? 1440 : minutesOf(end);

    return h("div", {
        class: classes("block draft", { "is-short": isShort(to - from) }),
        style: { ...position({ start: from, end: to }), ...style }
    },
        h("b", null, title),
        h("span", null, formatTimes({ start, end })));
}

const nowLine = () =>
    h("div", { class: "now-line", "data-now": "", style: { "--s": minutesOf(new Date()) } });

/** Şu anki saat çizgisini ilerletir; gün değiştiyse false döner. */
export function updateNowLine(stage) {
    const line = stage.querySelector("[data-now]");
    if (!line) return true;

    const now = new Date();
    line.style.setProperty("--s", minutesOf(now));

    return line.closest(".time-col").dataset.date === toKey(now);
}

/** Çizelgede tıklanan noktadan varsayılan süreli etkinlik zamanı üretir. */
export const slotAt = (day, minutes) => {
    const start = Math.min(Math.floor(minutes / 30) * 30, 1440 - 30);
    return {
        start: atMinutes(day, start),
        end: atMinutes(day, start + prefs.defaultMinutes),
        allDay: false
    };
};
