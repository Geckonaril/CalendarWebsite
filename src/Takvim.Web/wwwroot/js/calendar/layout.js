// Çakışan etkinliklerin ekrana yerleştirilmesi. Bu dosyada DOM yoktur;
// yalnızca hangi etkinliğin nereye geleceği hesaplanır.

import { startOfDay, addDays, minutesOf, isSameDay } from "./dates.js";

// Çok kısa etkinlikler de okunabilsin diye en az bu kadar yer kaplar
const MIN_MINUTES = 20;

/**
 * Saat çizelgesinde bir günün etkinliklerini yan yana sütunlara dağıtır.
 * Sonuç: { ev, start, end } dakika, { left, width } yüzde cinsinden.
 */
export function layoutDay(events, day) {
    const dayStart = startOfDay(day);
    const nextDay = addDays(dayStart, 1);

    const items = events
        .map((ev) => ({
            ev,
            start: ev.start < dayStart ? 0 : minutesOf(ev.start),
            end: ev.end >= nextDay ? 1440 : minutesOf(ev.end)
        }))
        .map((item) => ({ ...item, bottom: Math.max(item.end, item.start + MIN_MINUTES) }))
        .sort((a, b) => a.start - b.start || b.bottom - a.bottom);

    let cluster = [];
    let clusterEnd = -1;

    for (const item of items) {
        // Zincirleme çakışan etkinlikler tek grup oluşturur
        if (item.start >= clusterEnd) {
            placeCluster(cluster);
            cluster = [];
        }

        cluster.push(item);
        clusterEnd = Math.max(clusterEnd, item.bottom);
    }

    placeCluster(cluster);
    return items;
}

function placeCluster(cluster) {
    const columns = [];

    for (const item of cluster) {
        let index = columns.findIndex((column) => column.at(-1).bottom <= item.start);

        if (index === -1) index = columns.push([]) - 1;

        columns[index].push(item);
        item.column = index;
    }

    for (const item of cluster) {
        // Sağındaki sütunlar boşsa etkinlik o tarafa doğru genişler
        let span = 1;
        while (item.column + span < columns.length &&
            columns[item.column + span].every((other) =>
                other.bottom <= item.start || other.start >= item.bottom)) {
            span++;
        }

        item.left = (item.column / columns.length) * 100;
        item.width = (span / columns.length) * 100;
    }
}

/**
 * Ay görünümünün bir haftasında (veya tüm gün satırında) etkinlikleri
 * satırlara dağıtır. days ardışık günlerdir.
 */
export function layoutRow(events, days) {
    const items = [];

    for (const ev of events) {
        const from = days.findIndex((day) => day >= ev.firstDay);
        const to = days.findLastIndex((day) => day <= ev.lastDay);

        if (from === -1 || to === -1 || from > to) continue;

        items.push({
            ev,
            from,
            span: to - from + 1,
            isBar: ev.allDay || !isSameDay(ev.firstDay, ev.lastDay),
            startsBefore: ev.firstDay < days[from],
            endsAfter: ev.lastDay > days[to]
        });
    }

    // Uzun etkinlikler üstte, aynı gündekiler saat sırasında. Henüz
    // kaydedilmemiş taslak "+N daha"nın arkasında kalmasın diye en üsttedir.
    items.sort((a, b) =>
        a.from - b.from ||
        Boolean(b.ev.isDraft) - Boolean(a.ev.isDraft) ||
        b.isBar - a.isBar ||
        b.span - a.span ||
        a.ev.start - b.ev.start ||
        a.ev.title.localeCompare(b.ev.title, "tr"));

    const lanes = [];

    for (const item of items) {
        let lane = lanes.findIndex((lastDay) => lastDay < item.from);

        if (lane === -1) lane = lanes.push(-1) - 1;

        lanes[lane] = item.from + item.span - 1;
        item.lane = lane;
    }

    return { items, laneCount: lanes.length };
}

/**
 * Satır sayısı yetmediğinde hangi etkinliklerin gizleneceğini ve
 * her güne yazılacak "+N daha" sayısını bulur.
 */
export function limitRow({ items, laneCount }, visibleLanes, dayCount) {
    const hiddenPerDay = new Array(dayCount).fill(0);

    if (laneCount <= visibleLanes) return { visible: items, hiddenPerDay };

    const covers = (item, day) => day >= item.from && day < item.from + item.span;
    const overflows = (day) =>
        items.some((item) => item.lane >= visibleLanes && covers(item, day));

    const overflowing = hiddenPerDay.map((_, day) => overflows(day));

    // Son satır "+N daha" yazısına ayrılır; o satırdaki etkinlik taşan
    // bir günü kapsıyorsa bütün günlerinde gizlenir.
    const visible = items.filter((item) => {
        const isHidden = item.lane >= visibleLanes ||
            (item.lane === visibleLanes - 1 &&
                overflowing.some((isOver, day) => isOver && covers(item, day)));

        if (isHidden) {
            for (let day = item.from; day < item.from + item.span; day++) {
                hiddenPerDay[day]++;
            }
        }

        return !isHidden;
    });

    return { visible, hiddenPerDay };
}
