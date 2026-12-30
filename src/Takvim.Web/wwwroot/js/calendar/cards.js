// Takvimde bir şeye tıklayınca açılan balonlar: etkinlik ayrıntısı,
// günün bütün etkinlikleri, tarihe git ve sağ tık menüsü.

import { closePopover, fill, h, icon, iconButton, openMenu, openPopover } from "./ui.js";
import {
    calendarOf, categoryOf, changed, colorOf, eventsOn, holidaysOn, state
} from "./state.js";
import { format, formatWhen, isToday } from "./dates.js";
import { describeRule } from "./recurrence.js";
import { describeReminders } from "./reminders.js";
import { deleteEvent, setEventColor } from "./data.js";
import { askScope, openEditor } from "./editor.js";
import { MiniCalendar } from "./mini-calendar.js";
import { eventChip } from "./views/parts.js";

const card = (className, label) =>
    h("div", { class: `popover-card ${className}`, role: "dialog", "aria-label": label, tabindex: -1 });

// ---------- Etkinlik ayrıntısı ----------

const eventCard = card("event-card", "Etkinlik ayrıntısı");

/** onShow verilirse kartta "Takvimde göster" düğmesi bulunur. */
export function openEventCard(ev, anchor, { onShow } = {}) {
    const calendar = calendarOf(ev.calendarId);
    const category = categoryOf(ev.categoryId);

    const row = (iconName, ...content) =>
        h("div", { class: "card-row" }, icon(iconName), h("div", null, content));

    fill(eventCard,
        h("div", { class: "popover-actions" },
            onShow && iconButton("today", "Takvimde göster", () => { closePopover(); onShow(); }),
            iconButton("edit", "Düzenle (E)", () => editEvent(ev)),
            iconButton("copy", "Çoğalt", () => duplicateEvent(ev)),
            iconButton("trash", "Sil (Delete)", () => removeEvent(ev)),
            iconButton("close", "Kapat", closePopover)),

        h("div", { class: "card-row", style: { "--c": colorOf(ev), "margin-top": 0 } },
            h("span", { class: "swatch-mark" }),
            h("h2", null, ev.title)),

        row("clock", formatWhen(ev),
            ev.recurrenceRule && h("small", null, describeRule(ev.recurrenceRule, ev.start))),

        ev.reminders.length > 0 && row("bell", describeReminders(ev)),
        ev.location && row("pin", ev.location),
        ev.description && row("text", h("p", null, linkify(ev.description))),
        category && row("tag", h("span", { class: "tag", style: { "--c": category.colorHex } }, category.name)),
        calendar && row("calendar", calendar.name));

    openPopover(eventCard, anchor, {
        onClose: () => {
            state.openKey = null;
            changed();
        }
    });

    // Önceki balonun onClose'u bu değeri silmesin diye açıldıktan sonra yazılır
    state.openKey = ev.key;
    changed();
    eventCard.focus({ preventScroll: true });
}

/** Metindeki web adreslerini bağlantıya çevirir (HTML yorumlanmaz). */
function linkify(text) {
    return text.split(/(https?:\/\/[^\s<>"]+)/).map((part, i) =>
        i % 2 === 1
            ? h("a", { href: part, target: "_blank", rel: "noopener noreferrer" }, part)
            : part);
}

// ---------- Etkinlik işlemleri ----------

export function editEvent(ev) {
    closePopover();
    openEditor(ev);
}

function duplicateEvent(ev) {
    closePopover();

    // Yeni kayıt olarak açılır; seriye bağlılığı ve tekrarı taşınmaz
    const { title, description, location, start, end, allDay, calendarId, categoryId, colorHex, reminders } = ev;
    openEditor({ title, description, location, start, end, allDay, calendarId, categoryId, colorHex, reminders });
}

export async function removeEvent(ev) {
    closePopover();

    const scope = await askScope(ev, "delete");
    if (scope !== null) deleteEvent(ev, scope);
}

async function recolorEvent(ev, color) {
    const scope = await askScope(ev, "edit");
    if (scope !== null) setEventColor(ev, color, scope);
}

export function openEventMenu(ev, point) {
    closePopover();
    openMenu(point, [
        { label: "Düzenle", icon: "edit", onSelect: () => editEvent(ev) },
        { label: "Çoğalt", icon: "copy", onSelect: () => duplicateEvent(ev) },
        "-",
        {
            colors: {
                value: ev.colorHex,
                defaultLabel: "Varsayılan renk",
                onSelect: (color) => recolorEvent(ev, color)
            }
        },
        "-",
        { label: "Sil", icon: "trash", isDanger: true, onSelect: () => removeEvent(ev) }
    ]);
}

// ---------- Günün bütün etkinlikleri ----------

const dayCard = card("day-card", "Günün etkinlikleri");

export function openDayCard(day, anchor, { onOpenDay }) {
    const events = eventsOn(day);
    const holidays = holidaysOn(day);

    fill(dayCard,
        h("header", null,
            h("button", { type: "button", title: "Gün görünümünde aç", onClick: () => { closePopover(); onOpenDay(day); } },
                h("span", null, format.weekday(day), isToday(day) && " · Bugün"),
                h("strong", null, format.dayMonth(day))),
            iconButton("close", "Kapat", closePopover)),
        holidays.map((x) => h("div", { class: "agenda-holiday" }, x.name)),
        events.map((ev) => eventChip(ev)),
        !events.length && !holidays.length && h("div", { class: "agenda-empty" }, "Bu gün için plan yok."));

    openPopover(dayCard, anchor);
}

// Balondaki etkinliğe tıklayınca ayrıntısı aynı yerde açılır
dayCard.addEventListener("click", (e) => {
    const el = e.target.closest("[data-key]");
    if (!el) return;

    const rect = dayCard.getBoundingClientRect();
    const ev = state.events.find((x) => x.key === el.dataset.key);
    if (ev) openEventCard(ev, { x: rect.left - 8, y: rect.top });
});

// ---------- Tarihe git ----------

const jumpCard = card("date-jump", "Tarihe git");
let jumpCalendar = null;

export function openDateJump(anchor, onPick) {
    jumpCalendar ??= new MiniCalendar(jumpCard, (day) => {
        closePopover();
        jumpCalendar.onJump(day);
    });

    jumpCalendar.onJump = onPick;
    jumpCalendar.show(state.date, [state.date, state.date]);

    const rect = anchor.getBoundingClientRect();
    openPopover(jumpCard, { x: rect.left - 8, y: rect.bottom + 6 });
    jumpCalendar.focus();
}
