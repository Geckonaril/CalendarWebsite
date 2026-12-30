// Hatırlatıcı zamanları: Türkçe anlatımı, hazır seçenekler ve etkinlik
// formlarındaki alanları. Zaman, başlangıçtan kaç dakika önce olduğudur;
// tüm gün etkinliklerinde 00.00'a göredir (-540 = aynı gün 09.00).

import { fill, h, icon, iconButton } from "./ui.js";
import { prefs } from "./state.js";

const HOUR = 60;
const DAY = 24 * HOUR;
const WEEK = 7 * DAY;

const MAX_REMINDERS = 5;
const MAX_MINUTES = 4 * WEEK;

const PRESETS = [0, 5, 10, 15, 30, HOUR, 2 * HOUR, DAY, 2 * DAY, WEEK];
const ALL_DAY_PRESETS = [-540, 360, 900, DAY + 900, WEEK - 540];

const UNITS = [[1, "dakika"], [HOUR, "saat"], [DAY, "gün"], [WEEK, "hafta"]];

const pad = (n) => String(n).padStart(2, "0");

/** Tüm gün hatırlatıcısını gün sayısı ve saate ayırır: 900 → 1 gün önce, 09:00 */
function splitAllDay(minutes) {
    const days = Math.ceil(minutes / DAY);
    const time = days * DAY - minutes;
    return { days, time: `${pad(Math.floor(time / HOUR))}:${pad(time % HOUR)}` };
}

function joinAllDay(days, time) {
    const [hours, minutes] = time.split(":").map(Number);
    return days * DAY - (hours * HOUR + minutes);
}

/** Dakikayı en büyük tam birime çevirir: 120 → [2, 60, "saat"] */
const splitTimed = (minutes) => {
    const [size, name] = UNITS.findLast(([unit]) => minutes % unit === 0 && minutes >= unit) ?? UNITS[0];
    return [minutes / size, size, name];
};

export function describeReminder(minutes, isAllDay) {
    if (isAllDay) {
        const { days, time } = splitAllDay(minutes);
        const day = days === 0 ? "Aynı gün"
            : days % 7 === 0 ? `${days / 7} hafta önce`
                : `${days} gün önce`;
        return `${day} ${time}`;
    }

    if (minutes === 0) return "Etkinlik başlarken";

    const [amount, , unit] = splitTimed(minutes);
    return `${amount} ${unit} önce`;
}

export const describeReminders = (ev) => ev.reminders
    .map((r) => describeReminder(r.minutesBefore, ev.isAllDay) + (r.isEnabled ? "" : " (kapalı)"))
    .join(", ");

/** Yeni etkinliğe ayarlardaki varsayılan hatırlatıcı eklenir. */
export const defaultReminders = (isAllDay) =>
    [isAllDay ? prefs.defaultAllDayReminder : prefs.defaultReminder].filter((x) => x !== null);

/** Saatli etkinlik tüm güne (veya tersi) çevrilince en yakın karşılığı. */
const convert = (minutes, toAllDay) => toAllDay
    ? Math.floor(minutes / DAY) * DAY - 540
    : Math.max(0, Math.ceil(minutes / DAY)) * DAY;

/** Ayarlardaki varsayılan hatırlatıcı listelerini doldurur. */
export function fillReminderSelect(select, isAllDay) {
    select.replaceChildren(
        h("option", { value: "none" }, "Yok"),
        ...(isAllDay ? ALL_DAY_PRESETS : PRESETS).map((minutes) =>
            h("option", { value: minutes }, describeReminder(minutes, isAllDay))));
}

// ---------- Form alanları ----------

/**
 * Etkinliğin hatırlatıcılarını düzenler. Hazır seçeneklerden biri veya
 * "Özel…" ile herhangi bir zaman seçilebilir.
 */
export class ReminderFields {
    constructor(form, onChange = () => { }) {
        this.root = form.querySelector("[data-reminders]");
        this.onChange = onChange;
        this.rows = [];
        // Hızlı ekleme balonunda yer kaplamasın diye tek satır gösterilir
        this.max = form.dataset.compact === undefined ? MAX_REMINDERS : 1;

        form.elements.allDay.addEventListener("change", (e) => this.setAllDay(e.target.checked));
    }

    /** reminders: etkinliğin hatırlatıcıları veya yalnızca dakikaları. */
    set(reminders, isAllDay) {
        this.isAllDay = isAllDay;
        this.disabled = new Set(reminders
            .filter((r) => r.isEnabled === false)
            .map((r) => r.minutesBefore));
        this.rows = reminders
            .map((r) => ({ minutes: r.minutesBefore ?? r }))
            .filter((row) => Number.isFinite(row.minutes));
        this.render();
    }

    read() {
        return this.rows.map((row) => row.minutes);
    }

    validate() {
        const values = this.read();

        if (values.some(Number.isNaN)) return "Hatırlatma zamanını yaz.";
        if (values.some((x) => x > MAX_MINUTES)) return "Hatırlatma en fazla 4 hafta önce olabilir.";
        if (new Set(values).size < values.length) return "Aynı zamana iki hatırlatıcı eklenemez.";

        return null;
    }

    setAllDay(isAllDay) {
        if (isAllDay === this.isAllDay) return;

        const isDefault = this.read().join() === defaultReminders(this.isAllDay).join();
        const values = isDefault
            ? defaultReminders(isAllDay)
            : [...new Set(this.read().filter(Number.isFinite).map((x) => convert(x, isAllDay)))];

        this.set(values, isAllDay);
    }

    add() {
        const used = this.read();
        const presets = this.isAllDay ? ALL_DAY_PRESETS : PRESETS;
        const preferred = [...defaultReminders(this.isAllDay), ...(this.isAllDay ? [] : [10]), ...presets];

        this.rows.push({ minutes: preferred.find((x) => !used.includes(x)) });
        this.render();
        this.root.querySelector(".reminder-row:last-of-type select").focus();
        this.onChange();
    }

    render() {
        fill(this.root,
            this.rows.map((row) => this.renderRow(row)),
            this.rows.length < this.max && h("button", {
                type: "button", class: "btn btn-ghost add-reminder", onClick: () => this.add()
            }, icon("plus"), "Hatırlatıcı ekle"));
    }

    renderRow(row) {
        const presets = this.isAllDay ? ALL_DAY_PRESETS : PRESETS;
        const values = row.isCustom || presets.includes(row.minutes)
            ? presets
            : [...presets, row.minutes].sort((a, b) => a - b);

        const select = h("select", { class: "form-select", "aria-label": "Hatırlatma zamanı" },
            values.map((x) => h("option", { value: x },
                describeReminder(x, this.isAllDay) + (this.disabled.has(x) ? " (kapalı)" : ""))),
            h("option", { value: "custom" }, "Özel…"));

        select.value = row.isCustom ? "custom" : row.minutes;
        select.addEventListener("change", () => {
            row.isCustom = select.value === "custom";
            if (!row.isCustom) row.minutes = Number(select.value);

            this.render();
            if (row.isCustom) this.root.querySelectorAll(".reminder-row")[this.rows.indexOf(row)]
                .querySelector("input").select();
            this.onChange();
        });

        return h("div", { class: "reminder-row" },
            select,
            row.isCustom && this.renderCustom(row),
            iconButton("close", "Hatırlatıcıyı kaldır", () => {
                this.rows.splice(this.rows.indexOf(row), 1);
                this.render();
                (this.root.querySelector(".add-reminder") ?? this.root.querySelector("select"))?.focus();
                this.onChange();
            }));
    }

    renderCustom(row) {
        const number = (value, max) => h("input", {
            type: "number", class: "form-control", min: this.isAllDay ? 0 : 1, max, value, "aria-label": "Süre"
        });
        const read = (input) => input.value === "" || input.value < 0 ? NaN : Math.floor(input.value);
        const update = (getMinutes) => () => { row.minutes = getMinutes(); };

        if (this.isAllDay) {
            const { days, time } = splitAllDay(row.minutes);
            const dayInput = number(days, 28);
            const timeInput = h("input", { type: "time", class: "form-control", value: time, "aria-label": "Saat" });
            const save = update(() => timeInput.value ? joinAllDay(read(dayInput), timeInput.value) : NaN);

            dayInput.addEventListener("input", save);
            timeInput.addEventListener("input", save);

            return h("span", { class: "inline-fields" }, dayInput, h("span", null, "gün önce, saat"), timeInput);
        }

        const [amount, size] = splitTimed(row.minutes || 10);
        const amountInput = number(amount, 999);
        const unit = h("select", { class: "form-select", "aria-label": "Birim" },
            UNITS.map(([value, name]) => h("option", { value }, `${name} önce`)));
        const save = update(() => read(amountInput) * Number(unit.value));

        unit.value = size;
        amountInput.addEventListener("input", save);
        unit.addEventListener("change", save);
        save();

        return h("span", { class: "inline-fields" }, amountInput, unit);
    }
}
