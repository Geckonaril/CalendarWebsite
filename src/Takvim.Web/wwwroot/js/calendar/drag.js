// Fare ve dokunmayla etkinlik oluşturma, taşıma ve uzatma.
// Farede birkaç piksel hareket, dokunmatikte basılı tutma sürüklemeyi başlatır.

import { classes, wasDismissedBy } from "./ui.js";
import { colorOf, DEFAULT_COLOR, eventByKey, prefs } from "./state.js";
import { addDays, addMinutes, atMinutes, daysBetween, fromKey, startOfDay, toKey } from "./dates.js";
import { previewBlock, slotAt } from "./views/timegrid.js";

const SNAP = 15; // dakika
const LONG_PRESS = 350;

const snap = (minutes) => Math.round(minutes / SNAP) * SNAP;

/**
 * onCreate(when, anchor) boş alana tıklanınca veya sürüklenince,
 * onMove(ev, when) etkinlik yeni yerine bırakılınca çağrılır.
 */
export function initDrag(stage, { onCreate, onMove }) {
    let isDragging = false;

    // ---------- Ekrandaki noktanın takvimdeki karşılığı ----------

    const find = (selector, test) => {
        const items = [...stage.querySelectorAll(selector)];
        return items.find((el) => test(el.getBoundingClientRect())) ?? items.at(-1);
    };

    /** Saat çizelgesinde bir nokta: { day, minutes, column }. */
    function timeAt(x, y) {
        const column = find(".time-col", (rect) => x < rect.right);
        const rect = column.getBoundingClientRect();
        const minutes = ((y - rect.top) / rect.height) * 1440;

        return {
            column,
            day: fromKey(column.dataset.date),
            minutes: Math.max(0, Math.min(minutes, 1440))
        };
    }

    /** Ay hücresi veya tüm gün satırındaki hücre. */
    function cellAt(x, y) {
        const row = find("[data-days]", (rect) => y < rect.bottom);
        const cells = [...row.querySelectorAll("[data-date]")];
        return cells.find((el) => x < el.getBoundingClientRect().right) ?? cells.at(-1);
    }

    const dayAt = (x, y) => fromKey(cellAt(x, y).dataset.date);

    const isOverHeader = (y) => {
        const head = stage.querySelector(".time-head");
        return !head || y < head.getBoundingClientRect().bottom;
    };

    // ---------- Önizleme ----------

    function clearPreview() {
        for (const el of stage.querySelectorAll(".is-preview")) el.remove();
        for (const el of stage.querySelectorAll(".is-target")) el.classList.remove("is-target");
    }

    function showPreview(when, title, color) {
        clearPreview();

        const first = startOfDay(when.start);
        const last = startOfDay(when.end > when.start ? addMinutes(when.end, -1) : when.start);
        const isTimed = !when.allDay && stage.querySelector(".time-col");

        for (const el of stage.querySelectorAll(isTimed ? ".time-col" : "[data-days] [data-date]")) {
            const day = fromKey(el.dataset.date);
            if (day < first || day > last) continue;

            if (isTimed) {
                const block = previewBlock(day, when, { title, "--c": color });
                block.classList.add("is-preview");
                el.append(block);
            } else {
                el.classList.add("is-target");
            }
        }
    }

    // ---------- Sürükleme türleri: { move(x, y), drop() } ----------

    function createInTime(x, y) {
        const from = timeAt(x, y);
        const anchor = Math.floor(from.minutes / SNAP) * SNAP;
        let when;

        return {
            move: (_, y2) => {
                const to = snap(timeAt(x, y2).minutes);
                const [start, end] = to > anchor
                    ? [anchor, to]
                    : [Math.min(to, anchor), anchor + SNAP];

                when = {
                    start: atMinutes(from.day, start),
                    end: atMinutes(from.day, end),
                    allDay: false
                };
                showPreview(when, "(Başlıksız)", DEFAULT_COLOR);
            },
            drop: () => onCreate(when, anchorIn(from.column, when.start))
        };
    }

    function createInDays(x, y) {
        const from = dayAt(x, y);
        let when;
        let cell;

        return {
            move: (x2, y2) => {
                cell = cellAt(x2, y2);
                const to = fromKey(cell.dataset.date);
                const [first, last] = from <= to ? [from, to] : [to, from];

                when = { start: first, end: addDays(last, 1), allDay: true };
                showPreview(when);
            },
            drop: () => onCreate(when, cell.getBoundingClientRect())
        };
    }

    function moveBlock(ev, x, y) {
        // Etkinlik, tutulduğu noktadan taşınır
        const at = timeAt(x, y);
        const offset = (atMinutes(at.day, at.minutes) - ev.start) / 60000;
        const length = (ev.end - ev.start) / 60000;
        let when;

        return {
            move: (x2, y2) => {
                if (isOverHeader(y2)) {
                    const day = dayAt(x2, y2);
                    when = { start: day, end: addDays(day, 1), allDay: true };
                } else {
                    const { day, minutes } = timeAt(x2, y2);
                    const start = atMinutes(day, snap(minutes - offset));
                    when = { start, end: addMinutes(start, length), allDay: false };
                }

                showPreview(when, ev.title, colorOf(ev));
            },
            drop: () => onMove(ev, when)
        };
    }

    function resizeBlock(ev) {
        const day = startOfDay(ev.start);
        let when;

        return {
            move: (x, y) => {
                const { column } = timeAt(x, y);
                const rect = column.getBoundingClientRect();
                const minutes = snap(((y - rect.top) / rect.height) * 1440);
                const min = (ev.start - day) / 60000 + SNAP;

                when = {
                    start: ev.start,
                    end: atMinutes(day, Math.max(min, Math.min(minutes, 1440))),
                    allDay: false
                };
                showPreview(when, ev.title, colorOf(ev));
            },
            drop: () => onMove(ev, when)
        };
    }

    function moveChip(ev, x, y, chip) {
        const from = dayAt(x, y);
        const ghost = chip.cloneNode(true);
        let when;

        ghost.className = classes(chip.className, { "drag-ghost": true });
        ghost.style.removeProperty("grid-area");
        document.body.append(ghost);

        return {
            move: (x2, y2) => {
                ghost.style.left = `${x2 + 10}px`;
                ghost.style.top = `${y2 + 8}px`;

                if (isOverHeader(y2)) {
                    const days = daysBetween(from, dayAt(x2, y2));
                    when = {
                        start: addDays(ev.start, days),
                        end: addDays(ev.end, days),
                        allDay: ev.allDay
                    };
                } else {
                    // Tüm gün etkinliği çizelgeye bırakılırsa saatli olur
                    const { day, minutes } = timeAt(x2, y2);
                    const start = atMinutes(day, snap(minutes));
                    when = { start, end: addMinutes(start, prefs.defaultMinutes), allDay: false };
                }

                showPreview(when, ev.title, colorOf(ev));
            },
            drop: () => onMove(ev, when),
            end: () => ghost.remove()
        };
    }

    const anchorIn = (column, start) => {
        const rect = column.getBoundingClientRect();
        const top = rect.top + ((start - startOfDay(start)) / 86400000) * rect.height;
        return new DOMRect(rect.left, top, rect.width, 0);
    };

    function startDrag(ev, el, isResize, x, y) {
        if (ev) {
            if (isResize) return resizeBlock(ev);
            return el.matches(".block") ? moveBlock(ev, x, y) : moveChip(ev, x, y, el);
        }

        return isOverHeader(y) ? createInDays(x, y) : createInTime(x, y);
    }

    // ---------- Boş alana tıklama ----------

    function clickEmpty(x, y, target) {
        const column = target.closest(".time-col");

        if (column) {
            const { day, minutes } = timeAt(x, y);
            const when = slotAt(day, minutes);
            return onCreate(when, anchorIn(column, when.start));
        }

        const cell = cellAt(x, y);
        const day = fromKey(cell.dataset.date);
        const when = target.closest(".all-day")
            ? { start: day, end: addDays(day, 1), allDay: true }
            : defaultSlot(day);

        onCreate(when, cell.getBoundingClientRect());
    }

    // ---------- Olaylar ----------

    stage.addEventListener("pointerdown", (down) => {
        const el = down.target.closest("[data-key]");
        const ev = el && eventByKey(el.dataset.key);
        const isEmpty = !el && !down.target.closest("button") &&
            down.target.closest(".time-col, [data-days]");

        if (down.button !== 0 || (!ev && !isEmpty)) return;
        if (ev && !el.matches(".block, .chip")) return; // ajanda satırı taşınmaz
        if (isEmpty && wasDismissedBy(down)) return;

        const isTouch = down.pointerType === "touch";
        const isResize = Boolean(down.target.closest("[data-resize]"));
        let last = { x: down.clientX, y: down.clientY };
        let drag = null;
        let frame = 0;

        const begin = () => {
            isDragging = true;
            drag = startDrag(ev, el, isResize, down.clientX, down.clientY);
            document.body.classList.add("dragging");
            document.body.classList.toggle("resizing", isResize);

            for (const item of ev ? stage.querySelectorAll(`[data-key="${CSS.escape(ev.key)}"]`) : []) {
                item.classList.add("is-dragging");
            }

            navigator.vibrate?.(10);
            drag.move(last.x, last.y);
            autoScroll();
        };

        const pressTimer = isTouch ? setTimeout(begin, LONG_PRESS) : 0;

        const onPointerMove = (e) => {
            last = { x: e.clientX, y: e.clientY };
            if (drag) return drag.move(last.x, last.y);

            const distance = Math.hypot(last.x - down.clientX, last.y - down.clientY);

            // Dokunmatikte basılı tutmadan kaydırmak sayfayı kaydırır
            if (isTouch ? distance > 10 : distance > 4) {
                if (isTouch) finish();
                else begin();
            }
        };

        const onPointerUp = (e) => {
            const dropped = drag;
            finish();

            if (dropped) {
                ignoreClick();
                dropped.drop();
            } else if (isEmpty) {
                clickEmpty(e.clientX, e.clientY, down.target);
            }
        };

        const onKeyDown = (e) => {
            if (e.key !== "Escape" || !drag) return;
            e.stopPropagation();
            finish();
            addEventListener("pointerup", ignoreClick, { once: true });
        };

        // Çizelgenin kenarına gelince kendiliğinden kaydırır
        const autoScroll = () => {
            const grid = stage.querySelector(".time-grid");
            if (!grid || !drag) return;

            const rect = grid.getBoundingClientRect();
            const top = stage.querySelector(".time-head").getBoundingClientRect().bottom;
            const speed = last.y > rect.bottom - 40 ? 9
                : last.y < top + 30 && last.y > top ? -9 : 0;

            if (speed) {
                grid.scrollTop += speed;
                drag.move(last.x, last.y);
            }

            frame = requestAnimationFrame(autoScroll);
        };

        function finish() {
            clearTimeout(pressTimer);
            cancelAnimationFrame(frame);
            controller.abort();

            if (drag) {
                clearPreview();
                drag.end?.();
                document.body.classList.remove("dragging", "resizing");
                for (const item of stage.querySelectorAll(".is-dragging")) {
                    item.classList.remove("is-dragging");
                }
            }

            drag = null;
            isDragging = false;
        }

        const controller = new AbortController();
        const options = { signal: controller.signal };

        addEventListener("pointermove", onPointerMove, options);
        addEventListener("pointerup", onPointerUp, options);
        addEventListener("pointercancel", finish, options);
        addEventListener("keydown", onKeyDown, { ...options, capture: true });
    });

    // Basılı tutup sürüklerken sayfa kaymasın, uzun basma menüsü açılmasın
    stage.addEventListener("touchmove", (e) => {
        if (isDragging) e.preventDefault();
    }, { passive: false });

    stage.addEventListener("contextmenu", (e) => {
        if (isDragging) {
            e.preventDefault();
            e.stopImmediatePropagation();
        }
    });
}

/** Sürükleme biterken oluşan tıklama, bırakılan yerdeki etkinliği açmasın. */
function ignoreClick() {
    const stop = (e) => {
        e.preventDefault();
        e.stopPropagation();
    };

    addEventListener("click", stop, { capture: true, once: true });
    setTimeout(() => removeEventListener("click", stop, { capture: true }));
}

/** Saat belirtilmeden eklenen etkinlik: bugünse sıradaki saat, değilse 09.00. */
export function defaultSlot(day) {
    const now = new Date();
    const hour = toKey(day) === toKey(now) ? Math.min(now.getHours() + 1, 23) : 9;
    const start = atMinutes(day, hour * 60);

    return { start, end: addMinutes(start, prefs.defaultMinutes), allDay: false };
}

/** Bırakılan yer eskisinden farklı mı? */
export const isMoved = (ev, when) =>
    +ev.start !== +when.start || +ev.end !== +when.end || ev.allDay !== when.allDay;
