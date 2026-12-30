// Etkinlik formlarının ortak alanları. Hızlı ekleme balonu ve ayrıntılı
// pencere aynı alanları kullandığı için davranışları da burada ortaktır.

import { h } from "./ui.js";
import { state, colorOf, defaultCalendar } from "./state.js";
import {
    addDays, addMinutes, daysBetween, format, fromKey, startOfDay, toKey, toTime
} from "./dates.js";
import {
    DAY_CODES, WORKDAYS, buildRule, dayName, describeNthWeekday, nthWeekdayOf, parseRule, shortestGap
} from "./recurrence.js";

// ---------- Başlangıç, bitiş ve tüm gün ----------

export class WhenFields {
    constructor(form, onChange = () => { }) {
        this.form = form;
        this.fields = form.elements;
        this.onChange = onChange;

        for (const name of ["startDate", "startTime"]) {
            this.fields[name].addEventListener("change", () => this.moveEnd());
        }

        for (const name of ["endDate", "endTime"]) {
            this.fields[name].addEventListener("change", () => this.update());
        }

        this.fields.allDay.addEventListener("change", () => this.toggleAllDay());
    }

    set({ start, end, allDay }) {
        const f = this.fields;

        f.allDay.checked = allDay;
        f.startDate.value = toKey(start);
        // Tüm gün etkinliğinde bitiş hariç tutulur, formda ise son gün yazar
        f.endDate.value = toKey(allDay ? addDays(end, -1) : end);

        if (!allDay) {
            f.startTime.value = toTime(start);
            f.endTime.value = toTime(end);
        }

        this.update();
    }

    /** Alanlar eksikse null döner. */
    read() {
        const f = this.fields;
        const allDay = f.allDay.checked;
        const start = fromKey(f.startDate.value);
        const end = fromKey(f.endDate.value);

        if (!start || !end) return null;
        if (allDay) return { start, end: addDays(end, 1), allDay };
        if (!f.startTime.value || !f.endTime.value) return null;

        return {
            start: withTime(start, f.startTime.value),
            end: withTime(end, f.endTime.value),
            allDay
        };
    }

    /** Hata varsa mesajını, yoksa null döndürür. */
    validate() {
        const value = this.read();

        if (!value) return "Tarih ve saat alanlarını doldur.";
        if (value.end < value.start || (value.allDay && +value.end === +value.start)) {
            return "Bitiş, başlangıçtan önce olamaz.";
        }
        if (daysBetween(value.start, value.end) > 366) return "Etkinlik en fazla bir yıl sürebilir.";

        return null;
    }

    /** Başlangıç değişince etkinliğin süresi korunur. */
    moveEnd() {
        const { start, end, allDay } = this.last ?? {};
        const now = this.read();

        if (!now || !start) return this.update();

        this.set({
            start: now.start,
            end: allDay
                ? addDays(now.start, daysBetween(start, end))
                : addMinutes(now.start, (end - start) / 60000),
            allDay
        });
    }

    toggleAllDay() {
        const f = this.fields;

        if (!f.allDay.checked && !f.startTime.value) {
            f.startTime.value = "09:00";
            f.endTime.value = "10:00";
        }

        this.update();
    }

    update() {
        const f = this.fields;
        const allDay = f.allDay.checked;
        const value = this.read();

        f.startTime.hidden = f.endTime.hidden = allDay;

        // Aynı gün içinde biten etkinlikte ikinci tarih yer kaplamasın
        f.endDate.hidden = !allDay && f.startDate.value === f.endDate.value &&
            this.form.dataset.compact !== undefined;

        if (value && value.end >= value.start) this.last = value;

        this.onChange(value);
    }
}

function withTime(day, time) {
    const [hours, minutes] = time.split(":").map(Number);
    return new Date(day.getFullYear(), day.getMonth(), day.getDate(), hours, minutes);
}

// ---------- Takvim ve kategori ----------

export function fillCalendars(select, selectedId) {
    select.replaceChildren(...state.calendars.map((c) =>
        h("option", { value: c.id }, c.name)));
    select.value = selectedId ?? defaultCalendar()?.id;

    const showColor = () => {
        const color = state.calendars.find((c) => c.id === Number(select.value))?.colorHex;
        select.parentElement.style.setProperty("--c", color);
    };

    select.onchange = showColor;
    showColor();
}

export function fillCategories(container, name, selectedId) {
    const chip = (id, label, color) =>
        h("label", { class: id ? "" : "is-none", style: color && { "--c": color } },
            h("input", { type: "radio", name, value: id ?? "", checked: id === (selectedId ?? null) }),
            h("span", null, label));

    container.replaceChildren(
        chip(null, "Kategorisiz"),
        ...state.categories.map((c) => chip(c.id, c.name, c.colorHex)));
}

/** Seçili takvim ve kategoriye göre etkinliğin alacağı renk. */
export const previewColor = (form, categoryField, colorHex = null) => colorOf({
    colorHex,
    calendarId: Number(form.elements.calendarId.value),
    categoryId: Number(form.elements[categoryField].value) || null
});

// ---------- Tekrar ----------

/** Başlangıç tarihine göre önerilen hazır tekrarlar. */
function presetsFor(start, nth) {
    const day = DAY_CODES[start.getDay()];
    const base = { interval: 1, days: [], nthWeekday: null, count: null, until: null };

    return [
        ["daily", "Her gün", { ...base, frequency: "DAILY" }],
        ["weekly", `Her hafta ${dayName(day)}`, { ...base, frequency: "WEEKLY", days: [day] }],
        ["workdays", "Hafta içi her gün", { ...base, frequency: "WEEKLY", days: WORKDAYS }],
        ["monthly", `Her ay, ayın ${start.getDate()}. günü`, { ...base, frequency: "MONTHLY" }],
        ["nth", `Her ay, ${describeNthWeekday(nth)}`, { ...base, frequency: "MONTHLY", nthWeekday: nth }],
        ["yearly", `Her yıl, ${format.dayMonth(start)}`, { ...base, frequency: "YEARLY" }]
    ];
}

export class RepeatFields {
    constructor(form) {
        this.form = form;
        this.fields = form.elements;
        this.custom = form.querySelector("[data-repeat-custom]");
        this.end = form.querySelector("[data-repeat-end]");
        this.weekdays = form.querySelector("[data-weekdays]");

        this.weekdays.append(...[...WORKDAYS, "SA", "SU"].map((code) =>
            h("label", { title: dayName(code) },
                h("input", { type: "checkbox", value: code, "aria-label": dayName(code) }),
                h("span", null, dayName(code, "weekdayShort")))));

        for (const name of ["repeat", "frequency", "endMode"]) {
            this.fields[name].addEventListener("change", () => this.update());
        }
    }

    /** Formu etkinliğin kuralına göre doldurur. */
    set(ruleText, start) {
        const rule = parseRule(ruleText);
        const f = this.fields;

        this.rule = rule;
        this.start = start;
        this.fillOptions();

        const pattern = buildRule(rule && { ...rule, count: null, until: null });
        const preset = this.presets().find(([, , r]) => buildRule(r) === pattern);

        f.repeat.value = !rule ? "none" : preset ? preset[0] : "custom";

        const shown = rule ?? { frequency: "WEEKLY", interval: 1, days: [] };
        f.interval.value = shown.interval;
        f.frequency.value = shown.frequency;
        f.monthMode.value = shown.nthWeekday ? "nth" : "day";
        this.setWeekdays(shown.days.length ? shown.days : [DAY_CODES[start.getDay()]]);

        f.endMode.value = rule?.count ? "count" : rule?.until ? "until" : "never";
        f.count.value = rule?.count ?? 10;
        f.until.value = toKey(rule?.until ?? defaultUntil(start));

        this.update();
    }

    /** Başlangıç günü değişince seçeneklerin metni ve anlamı güncellenir. */
    setStart(start) {
        const oldDay = DAY_CODES[this.start.getDay()];
        const { repeat, monthMode, until } = this.fields;
        const selected = [repeat.value, monthMode.value];

        this.start = start;
        this.fillOptions();
        [repeat.value, monthMode.value] = selected;

        // Yalnızca eski başlangıcın günü seçiliyse yeni güne taşınır
        if (this.getWeekdays().join() === oldDay) {
            this.setWeekdays([DAY_CODES[start.getDay()]]);
        }

        if (fromKey(until.value) < startOfDay(start)) until.value = toKey(defaultUntil(start));

        this.update();
    }

    /** Seçime karşılık gelen kural metni; tekrar yoksa null. */
    read() {
        const f = this.fields;
        if (f.repeat.value === "none") return null;

        const rule = f.repeat.value === "custom"
            ? {
                frequency: f.frequency.value,
                interval: Number(f.interval.value),
                days: this.getWeekdays(),
                nthWeekday: f.monthMode.value === "nth" ? this.nthWeekday() : null
            }
            : this.presets().find(([id]) => id === f.repeat.value)[2];

        return buildRule({
            ...rule,
            count: f.endMode.value === "count" ? Number(f.count.value) : null,
            until: f.endMode.value === "until" ? fromKey(f.until.value) : null
        });
    }

    /** when: etkinliğin zamanı; süresi iki tekrar arasını aşmamalıdır. */
    validate(when) {
        const f = this.fields;
        if (f.repeat.value === "none") return null;

        if (f.repeat.value === "custom") {
            if (!f.interval.checkValidity() || !f.interval.value) {
                return "Tekrar aralığı 1 ile 99 arasında olmalı.";
            }
            if (f.frequency.value === "WEEKLY" && this.getWeekdays().length === 0) {
                return "En az bir gün seç.";
            }
        }

        if (f.endMode.value === "count" && (!f.count.checkValidity() || !f.count.value)) {
            return "Tekrar sayısı 1 ile 730 arasında olmalı.";
        }

        if (f.endMode.value === "until") {
            const until = fromKey(f.until.value);
            if (!until) return "Son tekrar tarihini seç.";
            if (until < startOfDay(this.start)) return "Son tekrar, başlangıçtan önce olamaz.";
        }

        if (when) {
            const gap = shortestGap(parseRule(this.read()));
            const isTooLong = when.allDay
                ? daysBetween(when.start, when.end) > gap
                : when.end > addDays(when.start, gap);

            if (isTooLong) return "Etkinlik, bir sonraki tekrarı başlamadan bitmeli.";
        }

        return null;
    }

    /**
     * Ayın dördüncü cuması kimi aylarda aynı zamanda son cumadır. Düzenlenen
     * kural başlangıç gününe uyuyorsa kullanıcının ilk seçimi korunur.
     */
    nthWeekday() {
        const fromStart = nthWeekdayOf(this.start);
        const fromRule = this.rule?.nthWeekday;
        const isSame = fromRule?.day === fromStart.day &&
            fromRule.week === Math.ceil(this.start.getDate() / 7);

        return isSame ? fromRule : fromStart;
    }

    presets() {
        return presetsFor(this.start, this.nthWeekday());
    }

    fillOptions() {
        const option = (value, label) => h("option", { value }, label);

        this.fields.repeat.replaceChildren(
            option("none", "Tekrarlanmaz"),
            ...this.presets().map(([id, label]) => option(id, label)),
            option("custom", "Özel…"));

        const nth = describeNthWeekday(this.nthWeekday());
        this.fields.monthMode.replaceChildren(
            option("day", `Ayın ${this.start.getDate()}. günü`),
            option("nth", nth.charAt(0).toLocaleUpperCase("tr") + nth.slice(1)));
    }

    getWeekdays() {
        return [...this.weekdays.querySelectorAll("input:checked")].map((x) => x.value);
    }

    setWeekdays(days) {
        for (const input of this.weekdays.querySelectorAll("input")) {
            input.checked = days.includes(input.value);
        }
    }

    update() {
        const f = this.fields;
        const isCustom = f.repeat.value === "custom";

        this.custom.hidden = !isCustom;
        this.weekdays.hidden = f.frequency.value !== "WEEKLY";
        f.monthMode.hidden = f.frequency.value !== "MONTHLY";

        this.end.hidden = f.repeat.value === "none";
        f.until.hidden = f.endMode.value !== "until";
        f.count.parentElement.hidden = f.endMode.value !== "count";
    }
}

const defaultUntil = (start) =>
    new Date(start.getFullYear(), start.getMonth() + 3, start.getDate());
