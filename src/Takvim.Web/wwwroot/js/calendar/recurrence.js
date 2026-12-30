// Tekrar kuralları (RFC 5545 RRULE). Kuralın hangi günlere denk geldiğini
// API hesaplar; burada yalnızca kural okunur, yazılır ve Türkçe anlatılır.

import { format, toKey, fromKey } from "./dates.js";

export const DAY_CODES = ["SU", "MO", "TU", "WE", "TH", "FR", "SA"];
export const WORKDAYS = ["MO", "TU", "WE", "TH", "FR"];

const MONDAY_FIRST = ["MO", "TU", "WE", "TH", "FR", "SA", "SU"];

export function parseRule(text) {
    if (!text) return null;

    const parts = Object.fromEntries(text.split(";").map((part) => part.split("=")));
    const [, week, day] = /^(-?\d)?(.*)$/.exec(parts.BYDAY ?? "");

    return {
        frequency: parts.FREQ,
        interval: Number(parts.INTERVAL ?? 1),
        days: parts.FREQ === "WEEKLY" ? parts.BYDAY.split(",") : [],
        nthWeekday: parts.FREQ === "MONTHLY" && week ? { week: Number(week), day } : null,
        count: parts.COUNT ? Number(parts.COUNT) : null,
        until: parts.UNTIL ? fromKey(parts.UNTIL.replace(/(....)(..)(..)/, "$1-$2-$3")) : null
    };
}

export function buildRule(rule) {
    if (!rule) return null;

    const parts = [`FREQ=${rule.frequency}`];

    if (rule.interval > 1) parts.push(`INTERVAL=${rule.interval}`);

    if (rule.frequency === "WEEKLY") {
        const days = MONDAY_FIRST.filter((day) => rule.days.includes(day));
        parts.push(`BYDAY=${days.join(",")}`);
    }

    if (rule.frequency === "MONTHLY" && rule.nthWeekday) {
        parts.push(`BYDAY=${rule.nthWeekday.week}${rule.nthWeekday.day}`);
    }

    if (rule.count) parts.push(`COUNT=${rule.count}`);
    if (rule.until) parts.push(`UNTIL=${toKey(rule.until).replaceAll("-", "")}`);

    return parts.join(";");
}

/** Tarihin ay içindeki yeri: "ayın son cuması", "ayın ikinci salısı"... */
export function nthWeekdayOf(date) {
    const daysInMonth = new Date(date.getFullYear(), date.getMonth() + 1, 0).getDate();

    return {
        week: date.getDate() > daysInMonth - 7 ? -1 : Math.ceil(date.getDate() / 7),
        day: DAY_CODES[date.getDay()]
    };
}

/** Art arda iki tekrar arasındaki en az gün sayısı. */
export function shortestGap({ frequency, interval, days }) {
    if (frequency === "DAILY") return interval;
    if (frequency === "MONTHLY") return 28 * interval;
    if (frequency === "YEARLY") return 365 * interval;

    // Haftanın son gününden sıradaki haftanın ilk gününe de bakılır
    const week = days.map((day) => (DAY_CODES.indexOf(day) + 6) % 7).sort((a, b) => a - b);
    return Math.min(...week.map((day, i) => (week[i + 1] ?? week[0] + 7 * interval) - day));
}

const ORDINALS = { 1: "ilk", 2: "ikinci", 3: "üçüncü", 4: "dördüncü", 5: "beşinci", "-1": "son" };
const EVERY = { DAILY: "Her gün", WEEKLY: "Her hafta", MONTHLY: "Her ay", YEARLY: "Her yıl" };
const PER = { DAILY: "günde", WEEKLY: "haftada", MONTHLY: "ayda", YEARLY: "yılda" };

// 2023-01-01 pazardır; gün kodundan gün adına ulaşmak için kullanılır
export const dayName = (code, style = "weekday") =>
    format[style](new Date(2023, 0, 1 + DAY_CODES.indexOf(code)));

export const describeNthWeekday = ({ week, day }) =>
    `ayın ${ORDINALS[week]} ${dayName(day)} günü`;

/** Kuralı okunur Türkçe cümleye çevirir. */
export function describeRule(text, start) {
    const rule = parseRule(text);
    if (!rule) return "";

    const { frequency, interval, days } = rule;
    let result = interval === 1
        ? EVERY[frequency]
        : `${interval} ${PER[frequency]} bir`;

    if (frequency === "WEEKLY") {
        const isWorkdays = WORKDAYS.length === days.length &&
            WORKDAYS.every((day) => days.includes(day));

        if (isWorkdays && interval === 1) result = "Hafta içi her gün";
        else if (days.length === 7 && interval === 1) result = "Her gün";
        else result += ` ${days.map((day) => dayName(day)).join(", ")}`;
    } else if (frequency === "MONTHLY") {
        result += rule.nthWeekday
            ? `, ${describeNthWeekday(rule.nthWeekday)}`
            : `, ayın ${start.getDate()}. günü`;
    } else if (frequency === "YEARLY") {
        result += `, ${format.dayMonth(start)}`;
    }

    if (rule.count) result += ` · ${rule.count} kez`;
    if (rule.until) result += ` · ${format.date(rule.until)} tarihine kadar`;

    return result;
}
