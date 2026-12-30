// Hatırlatıcılar: önümüzdeki 30 günün hatırlatmaları. Buradan açılıp
// kapatılabilir; bildirim izni de burada istenir.

import { fill, h, icon, toast } from "../ui.js";
import { api } from "../api.js";
import { calendarOf, changed, prefs, setPrefs, state } from "../state.js";
import { hidePendingDeletes, reloadAll, toEvent } from "../data.js";
import { reportLoad } from "../connection.js";
import { addDays, format, fromKey, toKey } from "../dates.js";
import { describeRule } from "../recurrence.js";
import { describeReminder } from "../reminders.js";
import { canNotify, enableNotifications, permission, sendTestNotification } from "../notifier.js";
import { eventProps, listDay } from "./parts.js";

export const label = "Hatırlatıcılar";

const DAYS = 30;

let reminders = null;
let requestId = 0;

export const toParams = () => new URLSearchParams({ view: "reminders" });
export const fromParams = () => { };

export async function load() {
    const id = ++requestId;
    const now = new Date();

    state.isLoading = true;
    changed();

    try {
        const occurrences = await api.reminders.list(now, addDays(now, DAYS));
        if (id !== requestId) return;

        // Serinin her tekrarı ayrı gelir; listede en yakını yeterlidir
        const nearest = new Map();
        for (const x of occurrences) if (!nearest.has(x.reminderId)) nearest.set(x.reminderId, x);

        reminders = [...nearest.values()].map((x) => ({
            ...x, remindAt: new Date(x.remindAtUtc), event: toEvent(x.event)
        }));
        state.results = reminders.map((x) => x.event);
        state.isLoading = false;
        hidePendingDeletes();
        reportLoad("view");
    } catch (error) {
        if (id !== requestId) return;
        state.isLoading = false;
        reportLoad("view", error);
    }
}

export function leave() {
    requestId++;
    state.results = [];
    reminders = null;
}

// ---------- Çizim ----------

const banner = h("div");
const list = h("div", { class: "result-list" });
const root = h("div", { class: "list-view" }, h("div", { class: "list-inner" }, banner, list));

export function render(stage) {
    if (root.parentElement !== stage) {
        fill(stage, root);
        root.scrollTop = 0;
    }

    fill(banner, notificationBanner());

    const items = (reminders ?? []).filter((x) => !x.event.isDeleted);
    const days = Map.groupBy(items, (x) => toKey(x.remindAt));

    fill(list,
        [...days].map(([key, xs]) => listDay(fromKey(key), xs.map(reminderItem))),
        reminders && items.length === 0 && h("div", { class: "empty-state" },
            icon("bell"),
            h("strong", null, "Yaklaşan hatırlatıcı yok"),
            h("p", null, "Etkinlik eklerken veya düzenlerken hatırlatıcı seçebilirsin.")),
        items.length > 0 && h("p", { class: "list-note" }, `Önümüzdeki ${DAYS} gün gösteriliyor.`));
}

function reminderItem(x) {
    const ev = x.event;
    const details = [
        describeReminder(x.minutesBefore, ev.isAllDay),
        !ev.allDay && `Etkinlik ${format.dateTime(ev.start)}`,
        ev.recurrenceRule && describeRule(ev.recurrenceRule, ev.start),
        calendarOf(ev.calendarId)?.name
    ].filter(Boolean).join(" · ");

    return h("div", { class: `reminder-item ${x.isEnabled ? "" : "is-off"}` },
        h("button", eventProps(ev, "agenda-item"),
            h("span", { class: "dot" }),
            h("time", null, format.time(x.remindAt)),
            h("span", { class: "agenda-text" }, h("b", null, ev.title), h("small", null, details))),
        h("label", { class: "switch", title: x.isEnabled ? "Hatırlatıcıyı kapat" : "Hatırlatıcıyı aç" },
            h("input", {
                type: "checkbox", role: "switch", checked: x.isEnabled,
                "aria-label": `${ev.title} hatırlatıcısı`,
                onChange: (e) => setEnabled(x, e.target.checked)
            })));
}

async function setEnabled(x, isEnabled) {
    x.isEnabled = isEnabled;
    changed();

    try {
        await api.reminders.update(x.reminderId, { minutesBefore: x.minutesBefore, isEnabled });
        if (x.event.seriesId === x.event.id) {
            toast(isEnabled ? "Serinin bütün tekrarlarında açıldı" : "Serinin bütün tekrarlarında kapatıldı");
        }
        await reloadAll();
    } catch (error) {
        x.isEnabled = !isEnabled;
        changed();
        toast(error.message, { isError: true });
    }
}

// ---------- Bildirim izni ----------

function notificationBanner() {
    const status = permission();
    const row = (text, ...buttons) => h("div", { class: "notice" }, icon("bell"), h("p", null, text), buttons);
    const button = (text, onClick) => h("button", { type: "button", class: "btn btn-outline", onClick }, text);

    if (status === "unsupported") {
        return row("Bu tarayıcı masaüstü bildirimi göstermiyor. Hatırlatmalar Takvim+ açıkken sayfanın köşesinde görünür.");
    }

    if (status === "denied") {
        return row("Tarayıcı bu sitenin bildirimlerini engelliyor. Adres çubuğunun solundaki simgeden izin verebilirsin. Hatırlatmalar yine de sayfada görünür.");
    }

    if (!canNotify()) {
        return row("Başka bir sekmedeyken de haberin olsun: masaüstü bildirimlerini aç.",
            button("Bildirimleri aç", async () => {
                if (await enableNotifications()) sendTestNotification();
                changed();
            }));
    }

    return prefs.isNoticeSeen ? null : row(
        "Bildirimler açık. Hatırlatmaların gelmesi için Takvim+ bir sekmede açık kalmalı.",
        button("Deneme gönder", sendTestNotification),
        button("Anladım", () => setPrefs({ isNoticeSeen: true })));
}
