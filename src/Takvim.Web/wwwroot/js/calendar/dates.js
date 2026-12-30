// Tarih hesapları ve Türkçe biçimlendirme. Bütün tarihler tarayıcının
// yerel saatindedir; UTC'ye çevirme yalnızca API sınırında yapılır.

const LOCALE = "tr-TR";
const DAY_MS = 24 * 60 * 60 * 1000;

export const browserZone = Intl.DateTimeFormat().resolvedOptions().timeZone;

// ---------- Hesaplar ----------

export const startOfDay = (d) =>
    new Date(d.getFullYear(), d.getMonth(), d.getDate());

/** Saati koruyarak gün ekler (yaz saati geçişlerinden etkilenmez). */
export const addDays = (d, n) =>
    new Date(d.getFullYear(), d.getMonth(), d.getDate() + n, d.getHours(), d.getMinutes());

export const addMinutes = (d, n) => new Date(d.getTime() + n * 60000);

/** Ay ekler; 31 Ocak + 1 ay gibi durumlarda ayın son gününde kalır. */
export function addMonths(d, n) {
    const lastDay = new Date(d.getFullYear(), d.getMonth() + n + 1, 0).getDate();
    return new Date(d.getFullYear(), d.getMonth() + n, Math.min(d.getDate(), lastDay));
}

export const startOfWeek = (d, weekStart) =>
    addDays(startOfDay(d), -((d.getDay() - weekStart + 7) % 7));

export const isSameDay = (a, b) =>
    a.getFullYear() === b.getFullYear() &&
    a.getMonth() === b.getMonth() &&
    a.getDate() === b.getDate();

export const isToday = (d) => isSameDay(d, new Date());

/** "Dün", "Bugün" veya "Yarın"; diğer günlerde null. */
export const relativeDay = (d) =>
    ({ "-1": "Dün", 0: "Bugün", 1: "Yarın" })[daysBetween(new Date(), d)] ?? null;

export const isWeekend = (d) => d.getDay() === 0 || d.getDay() === 6;

/** İki tarih arasındaki takvim günü sayısı. */
export const daysBetween = (a, b) =>
    Math.round((startOfDay(b) - startOfDay(a)) / DAY_MS);

export const minutesOf = (d) => d.getHours() * 60 + d.getMinutes();

/** Günün verilen dakikasındaki an (1440 ertesi günün 00:00'ıdır). */
export const atMinutes = (day, minutes) =>
    new Date(day.getFullYear(), day.getMonth(), day.getDate(), 0, minutes);

/** ISO 8601 hafta numarası. */
export function weekNumber(d) {
    // Haftanın perşembesi hangi yıldaysa hafta o yıla aittir
    const thursday = addDays(startOfDay(d), 3 - ((d.getDay() + 6) % 7));
    const firstThursday = new Date(thursday.getFullYear(), 0, 4);
    const monday = addDays(firstThursday, -((firstThursday.getDay() + 6) % 7));
    return 1 + Math.floor(daysBetween(monday, thursday) / 7);
}

/** Ay görünümündeki günler: haftalara tamamlanmış ay. */
export function monthGrid(d, weekStart) {
    const first = startOfWeek(new Date(d.getFullYear(), d.getMonth(), 1), weekStart);
    const last = new Date(d.getFullYear(), d.getMonth() + 1, 0);
    const weeks = Math.ceil((daysBetween(first, last) + 1) / 7);

    return Array.from({ length: weeks }, (_, week) =>
        Array.from({ length: 7 }, (_, day) => addDays(first, week * 7 + day)));
}

// ---------- Metin dönüşümleri ----------

const pad = (n) => String(n).padStart(2, "0");

/** "2026-12-25" (adres satırı, tarih alanları ve API için) */
export const toKey = (d) =>
    `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;

export function fromKey(key) {
    const [, y, m, d] = /^(\d{4})-(\d{2})-(\d{2})/.exec(key ?? "") ?? [];
    if (!y) return null;

    const date = new Date(+y, +m - 1, +d);
    return date.getMonth() === +m - 1 ? date : null;
}

/** "10:30" (saat alanları için) */
export const toTime = (d) => `${pad(d.getHours())}:${pad(d.getMinutes())}`;

const formatter = (options) => {
    const f = new Intl.DateTimeFormat(LOCALE, options);
    return Object.assign((d) => f.format(d), {
        range: (a, b) => f.formatRange(a, b)
    });
};

export const format = {
    time: formatter({ hour: "2-digit", minute: "2-digit" }),
    weekday: formatter({ weekday: "long" }),
    weekdayShort: formatter({ weekday: "short" }),
    month: formatter({ month: "long" }),
    monthYear: formatter({ month: "long", year: "numeric" }),
    dayMonth: formatter({ day: "numeric", month: "long" }),
    dayMonthShort: formatter({ day: "numeric", month: "short" }),
    date: formatter({ day: "numeric", month: "long", year: "numeric" }),
    full: formatter({ day: "numeric", month: "long", year: "numeric", weekday: "long" }),
    dateTime: formatter({ day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" })
};

/** "10:00 – 11:30", birden çok güne yayılıyorsa "25 Ara 22:00 – 26 Ara 01:00" */
export function formatTimes({ start, end }) {
    if (+start === +end) return format.time(start);

    return isSameDay(start, end)
        ? `${format.time(start)} – ${format.time(end)}`
        : `${format.dateTime(start)} – ${format.dateTime(end)}`;
}

/** Etkinliğin tarihini ve saatini tek satırda yazar. */
export function formatWhen(ev) {
    if (ev.allDay) {
        return isSameDay(ev.firstDay, ev.lastDay)
            ? format.full(ev.firstDay)
            : format.date.range(ev.firstDay, ev.lastDay);
    }

    return isSameDay(ev.start, ev.end)
        ? `${format.full(ev.start)} · ${formatTimes(ev)}`
        : formatTimes(ev);
}

/** Yerel saat diliminin kısaltması, ör. "GMT+3". */
export const zoneLabel = (d) =>
    new Intl.DateTimeFormat("en", { timeZoneName: "shortOffset" })
        .formatToParts(d)
        .find((part) => part.type === "timeZoneName")?.value ?? "";
