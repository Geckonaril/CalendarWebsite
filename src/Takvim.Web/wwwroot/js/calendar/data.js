// Verinin API'den okunması ve değiştirilmesi. Arayüz değişikliği hemen
// gösterir; istek başarısız olursa eski hâline döner ve kullanıcıya bildirir.

import { api } from "./api.js";
import { state, changed } from "./state.js";
import { closeToast, toast } from "./ui.js";
import { reportLoad } from "./connection.js";
import {
    addDays, addMinutes, browserZone, daysBetween, fromKey, startOfDay, toKey
} from "./dates.js";

// ---------- API ↔ arayüz dönüşümü ----------

export function toEvent(dto) {
    // Tüm gün etkinlikleri saate değil güne bağlıdır; başka bir saat
    // diliminden bakıldığında kaymamaları için tarihleri kullanılır.
    const start = dto.isAllDay ? fromKey(dto.startDate) : new Date(dto.startAtUtc);
    const end = dto.isAllDay ? fromKey(dto.endDate) : new Date(dto.endAtUtc);

    return withTimes({
        ...dto,
        key: `${dto.seriesId ?? dto.id}@${dto.occurrenceStartUtc ?? ""}`
    }, start, end, dto.isAllDay);
}

/** Etkinliğin zamanlarını ve buna bağlı gün bilgilerini yeniler. */
function withTimes(ev, start, end, allDay) {
    return {
        ...ev,
        start,
        end,
        allDay,
        firstDay: startOfDay(start),
        // Bitiş hariç tutulur: 00:00'da biten etkinlik o güne taşmaz
        lastDay: startOfDay(end > start ? addMinutes(end, -1) : start)
    };
}

function toRequest(ev, changes = {}) {
    const v = { ...ev, ...changes };
    const isAllDay = v.allDay;

    return {
        title: v.title,
        description: v.description || null,
        location: v.location || null,
        startAtUtc: v.start.toISOString(),
        endAtUtc: v.end.toISOString(),
        isAllDay,
        timeZoneId: isAllDay || ev.allDay ? browserZone : ev.timeZoneId ?? browserZone,
        calendarId: v.calendarId ?? null,
        categoryId: v.categoryId ?? null,
        colorHex: v.colorHex ?? null,
        recurrenceRule: v.recurrenceRule ?? null,
        // Verilmezse etkinliğin mevcut hatırlatıcıları korunur
        reminders: changes.reminders ?? null
    };
}

// ---------- Okuma ----------

let loaded = null;    // { from, to } bellekteki aralık
let visible = null;   // ekranda gereken aralık
let requestId = 0;

const listeners = [];

/** Etkinlikler değiştiğinde (kaydetme, silme, yenileme) çağrılacak işlev. */
export const onDataChange = (listener) => listeners.push(listener);

const notifyChange = () => Promise.all(listeners.map((listener) => listener()));

/** Takvim yerine bir liste gösterilirken bellekteki aralık yenilenmez. */
export function leaveCalendar() {
    visible = null;
    requestId++;
    state.isLoading = false;
}

/**
 * Verilen günlerin (son gün hariç) etkinliklerini hazırlar. Komşu günler de
 * birlikte alınır; böylece ileri/geri gezinmek çoğu zaman beklemesizdir.
 */
export async function showRange(from, to, force = false) {
    visible = { from, to };

    const id = ++requestId; // yolda olan eski istekler artık geçersiz

    if (!force && loaded && loaded.from <= from && loaded.to >= to) {
        state.isLoading = false;
        return;
    }

    const padding = Math.min(Math.max(daysBetween(from, to), 7), 42);
    const range = { from: addDays(from, -padding), to: addDays(to, padding) };

    state.isLoading = true;
    changed();

    try {
        const [events, holidays] = await Promise.all([
            api.events.list(range.from, range.to),
            api.holidays.list(toKey(range.from), toKey(range.to))
        ]);

        // Bu arada başka bir tarihe geçildiyse eski yanıt atılır
        if (id !== requestId) return;

        loaded = range;
        state.events = events.map(toEvent);
        state.holidays = Map.groupBy(holidays, (h) => h.date);
        state.isLoading = false;
        hidePendingDeletes();
        reportLoad("view");
    } catch (error) {
        if (id !== requestId) return;

        loaded = null;
        state.isLoading = false;
        reportLoad("view", error);
    }
}

function reload() {
    loaded = null;
    return visible && showRange(visible.from, visible.to);
}

/** Kaydedilmemiş etkinliğin saatine denk gelen diğer etkinlikler. */
export async function findConflicts({ start, end }, except) {
    const isLoaded = loaded && loaded.from <= start && loaded.to >= end;
    const events = isLoaded ? state.events : (await api.events.list(start, end)).map(toEvent);

    return events.filter((ev) =>
        !ev.allDay && !ev.isDeleted && ev.start < end && ev.end > start &&
        ev.key !== except?.key);
}

/** Takvim ve kategorileri okur. Hata fırlatmaz, ekranda bildirir. */
export async function loadLists() {
    try {
        const [calendars, categories] = await Promise.all([
            api.calendars.list(),
            api.categories.list()
        ]);

        state.calendars = calendars;
        state.categories = categories;
        reportLoad("lists");
    } catch (error) {
        reportLoad("lists", error);
    }
}

/** Takvim, kategori ve etkinlikleri baştan okur. */
export async function reloadAll() {
    await flushDeletes();
    await Promise.all([loadLists(), reload(), notifyChange()]);
}

// ---------- Etkinlik oluşturma ve güncelleme ----------

/**
 * Kaydetme isteğini bekler. Yanıt gelmediyse (504) veya kayıt bu arada başka
 * cihazda değiştiyse (404, 409) ekrana sunucudaki gerçek durum getirilir.
 */
async function save(request) {
    try {
        return toEvent(await request);
    } catch (error) {
        if ([404, 409, 504].includes(error.status)) reloadAll();
        throw error;
    }
}

export async function createEvent(values) {
    const created = await save(api.events.create(toRequest(values, values)));

    await reloadAll();
    showUndo("Etkinlik eklendi", () => api.events.remove(created, "all"));

    return created;
}

export async function updateEvent(ev, values, scope) {
    await flushDeletes();

    const saved = await save(api.events.update(ev, toRequest(ev, values), scope));

    await reloadAll();

    return saved;
}

/** Sürükleme gibi yalnızca zamanı değiştiren işlemler. */
export async function moveEvent(ev, { start, end, allDay }, scope) {
    const moved = withTimes(ev, start, end, allDay);

    state.events = state.events.map((x) => (x.key === ev.key ? moved : x));
    changed();

    try {
        const saved = await updateEvent(ev, { start, end, allDay }, scope);

        const isMoved = +start !== +ev.start || allDay !== ev.allDay;
        const message = !isMoved ? "Süre değiştirildi"
            : scope === "all" ? "Seri taşındı" : "Etkinlik taşındı";

        // Bölünen seri eski hâline tek istekle dönemez
        if (scope === "following") return toast(message);

        // Seri taşındıysa tekrarın yeni yeri, tek tekrar ise kendi kaydı geri alınır
        const target = scope === "all"
            ? { ...ev, occurrenceStartUtc: start.toISOString() }
            : saved;

        const old = { reminders: ev.reminders.map((r) => r.minutesBefore) };
        showUndo(message, () => api.events.update(target, toRequest(ev, old), scope));
    } catch (error) {
        toast(error.message, { isError: true });
        await reload();
    }
}

export async function setEventColor(ev, colorHex, scope) {
    try {
        await updateEvent(ev, { colorHex }, scope);
    } catch (error) {
        toast(error.message, { isError: true });
    }
}

function showUndo(message, undo) {
    toast(message, {
        action: "Geri al",
        onAction: async () => {
            try {
                await undo();
                await reloadAll();
            } catch (error) {
                toast(error.message, { isError: true });
            }
        }
    });
}

// ---------- Etkinlik silme ----------

// Silinen etkinlik ekrandan hemen kalkar, istek ise bildirim kapanınca
// gönderilir. Böylece "Geri al" serilerde de hiçbir şey kaybettirmez.
const pendingDeletes = new Set();

export function deleteEvent(ev, scope) {
    const job = {
        ev,
        scope,
        matches: (x) =>
            !ev.seriesId || scope === "this" ? x.key === ev.key
                : x.seriesId === ev.seriesId &&
                    (scope === "all" || x.occurrenceStartUtc >= ev.occurrenceStartUtc)
    };

    // Önceki bildirim kapanır ve bekleyen silme varsa tamamlanır
    toast(scope === "this" || !ev.seriesId ? "Etkinlik silindi" : "Etkinlikler silindi", {
        action: "Geri al",
        onAction: () => {
            pendingDeletes.delete(job);
            hidePendingDeletes();
            changed();
        },
        onClose: () => commitDelete(job)
    });

    pendingDeletes.add(job);
    hidePendingDeletes();
    changed();
}

export function hidePendingDeletes() {
    for (const ev of [...state.events, ...state.results]) {
        ev.isDeleted = [...pendingDeletes].some((job) => job.matches(ev));
    }
}

/** Silme isteğini bir kez gönderir; sonraki çağrılar aynı isteği bekler. */
function commitDelete(job, keepalive = false) {
    job.request ??= sendDelete(job, keepalive);
    return job.request;
}

async function sendDelete(job, keepalive) {
    if (!pendingDeletes.has(job)) return; // geri alındı

    try {
        await api.events.remove(job.ev, job.scope, keepalive).catch((error) => {
            // Başka cihazda zaten silinmişse yapılacak bir şey kalmamıştır
            if (error.status !== 404) throw error;
        });
        state.events = state.events.filter((ev) => !job.matches(ev));
        await Promise.all([loadLists(), notifyChange()]);
    } catch (error) {
        toast(`${job.ev.title} silinemedi. ${error.message}`, { isError: true });
    }

    pendingDeletes.delete(job);
    hidePendingDeletes();
    changed();
}

/** Bekleyen silmeleri hemen tamamlar (başka bir değişiklikten önce). */
async function flushDeletes() {
    if (pendingDeletes.size === 0) return;

    closeToast();
    await Promise.all([...pendingDeletes].map((job) => commitDelete(job)));
}

// Sekme kapanırken bekleyen silme varsa yarım kalmasın
addEventListener("pagehide", () => {
    for (const job of pendingDeletes) commitDelete(job, true);
});
