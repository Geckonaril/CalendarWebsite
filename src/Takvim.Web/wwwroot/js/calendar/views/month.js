// Ay görünümü. Geniş ekranda etkinlikler günlerin içinde, telefonda ise
// noktalarla gösterilir; seçili günün etkinlikleri altta, telefon yan
// çevrilince sağda listelenir.

import { classes, fill, h } from "../ui.js";
import { colorOf, eventsBetween, eventsOn, holidaysOn, prefs, state } from "../state.js";
import { addDays, format, isSameDay, isWeekend, monthGrid, toKey, weekNumber } from "../dates.js";
import { layoutRow, limitRow } from "../layout.js";
import { agendaItem } from "./agenda.js";
import { dayFlags, dayNumber, draftStyle, eventChip, holidayLabel } from "./parts.js";

const COMPACT_WIDTH = 620;
const COMPACT_HEIGHT = 330; // yan çevrilmiş telefon
const DAY_HEADER = 34; // hücrede gün numarasının kapladığı yükseklik

/** Görünen günler; hafta sonu gizliyse haftalar beş gündür. */
const weeksOf = (date) => monthGrid(date, prefs.weekStart).map((week) =>
    prefs.showWeekends ? week : week.filter((day) => !isWeekend(day)));

export const range = (date) => {
    const weeks = monthGrid(date, prefs.weekStart);
    return [weeks[0][0], addDays(weeks.at(-1)[6], 1)];
};

export function render(stage) {
    const weeks = weeksOf(state.date);
    const isNarrow = stage.clientWidth < COMPACT_WIDTH;
    const isCompact = isNarrow || stage.clientHeight < COMPACT_HEIGHT;

    const head = h("div", { class: "month-head" },
        h("div", { class: "month-cols" },
            weeks[0].map((day) => h("span", null, format.weekdayShort(day)))));

    const root = h("div", {
        class: classes("month", {
            "is-compact": isCompact,
            "is-split": isCompact && !isNarrow,
            "with-weeks": prefs.showWeekNumbers && !isCompact
        }),
        style: { "--cols": weeks[0].length }
    }, head);

    const body = h("div", { class: "month-body" });
    fill(stage, root);

    if (isCompact) {
        body.append(...weeks.map(compactWeek));
        root.replaceChildren(h("div", { class: "month-days" }, head, body), dayList());
        return;
    }

    root.append(body);

    // Kaç etkinlik satırı sığacağı gerçek yükseklikten hesaplanır
    body.append(...weeks.map(week));
    const lane = parseFloat(getComputedStyle(root).getPropertyValue("--lane")) + 2;

    body.childNodes.forEach((row, i) => {
        const lanes = Math.floor((row.clientHeight - DAY_HEADER) / lane);
        row.append(weekEvents(weeks[i], Math.max(lanes, 1)));
    });
}

const cell = (day, ...children) =>
    h("div", {
        "data-date": toKey(day),
        class: classes("month-cell", {
            ...dayFlags(day),
            "is-other": day.getMonth() !== state.date.getMonth(),
            "is-selected": isSameDay(day, state.date)
        })
    }, children);

const week = (days) =>
    h("div", { class: "month-week", "data-days": days.map(toKey).join() },
        prefs.showWeekNumbers && h("button", {
            type: "button", class: "week-no", "data-open-week": toKey(days[0]),
            "aria-label": "Haftayı aç"
        }, weekNumber(addDays(days[0], 3))),
        h("div", { class: "month-cols" },
            days.map((day) => cell(day, dayNumber(day), holidayLabel(day)))));

function weekEvents(days, laneLimit) {
    const events = eventsBetween(days[0], days.at(-1));

    // Taslak da yerleşime katılır; böylece diğer etkinliklerin üstüne binmez
    if (state.draft) events.push({ ...state.draft, isDraft: true });

    const { visible, hiddenPerDay } =
        limitRow(layoutRow(events, days), laneLimit, days.length);

    const chips = visible.map(({ ev, from, span, lane, startsBefore, endsAfter }) => {
        const style = { "grid-area": `${lane + 1} / ${from + 1} / auto / span ${span}` };

        if (ev.isDraft) {
            return h("div", { class: "chip draft is-bar", style: { ...style, ...draftStyle() } },
                h("b", null, ev.title));
        }

        return eventChip(ev, {
            style,
            flags: { "from-before": startsBefore, "to-after": endsAfter }
        });
    });

    const more = hiddenPerDay.map((count, i) => count > 0 && h("button", {
        type: "button",
        class: "more-btn",
        "data-more": toKey(days[i]),
        "aria-label": `${format.dayMonth(days[i])}: ${count} etkinlik daha`,
        style: { "grid-area": `${laneLimit} / ${i + 1}` }
    }, `+${count} daha`));

    return h("div", { class: "month-events" }, chips, more);
}

// ---------- Telefon ----------

const compactWeek = (days) =>
    h("div", { class: "month-week" },
        h("div", { class: "month-cols" }, days.map((day) => {
            // Aynı renkteki etkinlikler tek nokta sayılır
            const colors = [...new Set(eventsOn(day).map(colorOf))].slice(0, 4);

            return cell(day,
                h("button", {
                    type: "button", class: "day-num", "data-select-day": toKey(day),
                    "aria-label": format.full(day)
                }, day.getDate()),
                h("span", { class: "month-dots" },
                    colors.map((color) => h("i", { style: { "--c": color } }))));
        })));

const dayList = () => {
    const events = eventsOn(state.date);
    const holidays = holidaysOn(state.date);

    return h("div", { class: "month-day-list" },
        h("h2", null, format.full(state.date)),
        holidays.map((x) => h("div", { class: "agenda-holiday" }, x.name)),
        events.map((ev) => agendaItem(ev, state.date)),
        !events.length && !holidays.length &&
            h("div", { class: "agenda-empty" }, "Bu gün için plan yok."));
};
