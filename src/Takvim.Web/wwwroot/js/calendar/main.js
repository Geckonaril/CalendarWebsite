// Takvim uygulamasının giriş noktası: gezinme, görünüm seçimi, arama
// kutusu, klavye kısayolları ve modüllerin birbirine bağlanması.

import { closePopover, isPopoverOpen, openMenu, runToastAction, toast } from "./ui.js";
import { applyPrefs, changed, eventByKey, prefs, setPrefs, setRenderer, state } from "./state.js";
import { leaveCalendar, loadLists, moveEvent, onDataChange, reloadAll, showRange } from "./data.js";
import {
    addDays, addMonths, format, fromKey, isWeekend, startOfDay, toKey, weekNumber
} from "./dates.js";
import { initDrag, defaultSlot, isMoved } from "./drag.js";
import { askScope, openQuickCreate, setOnSaved } from "./editor.js";
import {
    editEvent, openDateJump, openDayCard, openEventCard, openEventMenu, removeEvent
} from "./cards.js";
import { initSidebar, renderSidebar } from "./sidebar.js";
import { editCalendar, editCategory, openSettings, openShortcuts } from "./manage.js";
import { initConnection } from "./connection.js";
import { initNotifier } from "./notifier.js";
import { loadAnnouncements } from "./announcements.js";
import * as month from "./views/month.js";
import * as year from "./views/year.js";
import * as agenda from "./views/agenda.js";
import * as events from "./views/events.js";
import * as reminders from "./views/reminders.js";
import { dayView, threeDayView, toggleAllDay, updateNowLine, weekView } from "./views/timegrid.js";

const stage = document.getElementById("stage");
const shell = document.getElementById("shell");
const title = document.getElementById("rangeTitleText");
const viewMenuButton = document.getElementById("viewMenuBtn");
const toolbar = document.getElementById("toolbar");
const searchBar = document.getElementById("searchBar");
const searchInput = document.getElementById("searchInput");
const listTitle = document.getElementById("listTitle");

const VIEWS = {
    day: { ...dayView, label: "Gün", step: stepDay },
    "3day": { ...threeDayView, label: "3 Gün", step: stepThreeDays },
    week: { ...weekView, label: "Hafta", step: (date, n) => addDays(date, 7 * n) },
    month: { ...month, label: "Ay", step: addMonths },
    year: { ...year, label: "Yıl", step: (date, n) => addMonths(date, 12 * n) },
    agenda: { ...agenda, label: "Ajanda", step: addMonths }
};

// Takvimin yerini alan listeler; kendi verilerini kendileri yükler
const LISTS = { events, reminders };

const currentList = () => LISTS[state.view];

/** Hafta sonu gizliyken gün görünümü de cumartesi ve pazarı atlar. */
function stepDay(date, n) {
    let next = addDays(date, n);
    while (!prefs.showWeekends && isWeekend(next)) next = addDays(next, n);
    return next;
}

function stepThreeDays(date, n) {
    for (let i = 0; i < 3; i++) date = stepDay(date, n);
    return date;
}

// ---------- Gezinme ----------

function navigate({ view = state.view, date = state.date }, { replace = false } = {}) {
    if (view !== state.view) currentList()?.leave();

    state.view = view;
    state.date = startOfDay(date);
    // Listeden dönülünce ve sonraki açılışta son takvim görünümü açılır
    if (view in VIEWS && prefs.view !== view) setPrefs({ view });

    // Görünüm, tarih ve arama adres satırındadır: yenileme, geri tuşu ve
    // bağlantı paylaşma aynı ekranı açar.
    const url = currentList()
        ? `?${currentList().toParams()}`
        : `?view=${view}&date=${toKey(state.date)}`;
    if (url !== location.search) {
        history[replace ? "replaceState" : "pushState"](null, "", url);
    }

    refresh();
}

function refresh() {
    if (currentList()) {
        leaveCalendar();
        currentList().load();
        return;
    }

    const [from, to] = VIEWS[state.view].range(state.date);
    showRange(from, to);
    changed();
}

function readUrl() {
    const params = new URLSearchParams(location.search);
    const view = params.get("view");

    if (view !== state.view) currentList()?.leave();

    state.view = view in VIEWS || view in LISTS ? view : calendarView();
    state.date = fromKey(params.get("date")) ?? startOfDay(new Date());
    currentList()?.fromParams(params);
    searchInput.value = events.getText();
}

const calendarView = () => (prefs.view in VIEWS ? prefs.view : "month");

const openDay = (day) => navigate({ view: "day", date: day });
const showInCalendar = (ev) => navigate({ view: calendarView(), date: ev.start });

// ---------- Çizim ----------

function render() {
    renderToolbar();
    document.getElementById("progress").hidden = !state.isLoading;

    const error = document.getElementById("stageError");
    error.hidden = !state.error;
    error.querySelector("span").textContent = state.error ?? "";

    if (currentList()) {
        currentList().render(stage);
        document.title = `${currentList().label} | Takvim+`;
        renderSidebar([state.date, state.date]);
        return;
    }

    const view = VIEWS[state.view];
    const [from, to] = view.range(state.date);
    const last = addDays(to, -1);

    // Yeniden çizimde klavye odağı aynı etkinlikte kalsın
    const focusedKey = stage.contains(document.activeElement) &&
        document.activeElement.dataset.key;

    view.render(stage);
    if (focusedKey) {
        stage.querySelector(`[data-key="${CSS.escape(focusedKey)}"]`)?.focus({ preventScroll: true });
    }

    title.textContent = titleOf(from, last);
    document.title = `${title.textContent} | Takvim+`;

    renderSidebar(
        state.view === "day" ? [from, from]
            : ["3day", "week"].includes(state.view) ? [from, last]
                : [state.date, state.date]);
}

/** Liste açıkken tarih düğmelerinin yerini arama kutusu veya başlık alır. */
function renderToolbar() {
    const list = currentList();

    toolbar.classList.toggle("is-list", Boolean(list));
    searchBar.hidden = list !== events;
    listTitle.hidden = list !== reminders;
    listTitle.textContent = list?.label ?? "";

    viewMenuButton.firstElementChild.textContent = (VIEWS[state.view] ?? VIEWS[calendarView()]).label;
    for (const button of document.querySelectorAll("#viewSwitch [data-view]")) {
        button.setAttribute("aria-pressed", String(button.dataset.view === state.view));
    }
}

const isNarrow = matchMedia("(max-width: 860px)");

function titleOf(from, last) {
    if (state.view === "year") return String(state.date.getFullYear());
    if (state.view === "day") {
        return isNarrow.matches ? format.dayMonth(state.date) : format.full(state.date);
    }
    if (state.view === "week" || state.view === "3day") {
        // Yılbaşında iki yıl da yazılırsa başlık dar ekrana sığmaz
        if (isNarrow.matches) {
            return from.getFullYear() === last.getFullYear()
                ? format.dayMonthShort.range(from, last)
                : `${format.dayMonthShort(from)} – ${format.dayMonthShort(last)}`;
        }

        const range = format.date.range(from, last);
        return state.view === "week" ? `${range} · ${weekNumber(addDays(from, 3))}. hafta` : range;
    }
    return format.monthYear(state.date);
}

// ---------- Takvim üzerindeki tıklamalar ----------

initDrag(stage, {
    onCreate: (when, anchor) => openQuickCreate(when, anchor),
    onMove: async (ev, when) => {
        if (!isMoved(ev, when)) return;

        const scope = await askScope(ev, "edit");
        if (scope !== null) moveEvent(ev, when, scope);
    }
});

const clickActions = {
    openDay: (value) => openDay(fromKey(value)),
    openWeek: (value) => navigate({ view: "week", date: fromKey(value) }),
    openMonth: (value) => navigate({ view: "month", date: fromKey(value) }),
    selectDay: (value) => navigate({ date: fromKey(value) }, { replace: true }),
    more: (value, el) => openDayCard(fromKey(value), el, { onOpenDay: openDay }),
    day: (value, el) => openDayCard(fromKey(value), el, { onOpenDay: openDay }),
    toggleAllDay: () => { toggleAllDay(); changed(); },
    agendaMore: (value) => { agenda.showMore(value); refresh(); }
};

stage.addEventListener("click", (e) => {
    const eventEl = e.target.closest("[data-key]");

    if (eventEl) {
        const ev = eventByKey(eventEl.dataset.key);
        // Geniş satırlarda balon satırın kenarında değil imlecin yanında açılır
        const isWide = eventEl.offsetWidth > 420 && e.detail > 0;
        if (ev) {
            openEventCard(ev, isWide ? { x: e.clientX, y: e.clientY } : eventEl,
                { onShow: currentList() && (() => showInCalendar(ev)) });
        }
        return;
    }

    const el = e.target.closest("button");
    const action = Object.keys(clickActions).find((name) => name in (el?.dataset ?? {}));
    if (action) clickActions[action](el.dataset[action], el);
});

stage.addEventListener("contextmenu", (e) => {
    const eventEl = e.target.closest("[data-key]");
    const ev = eventEl && eventByKey(eventEl.dataset.key);
    if (!ev) return;

    e.preventDefault();
    openEventMenu(ev, { x: e.clientX, y: e.clientY });
});

// Kaydedilen etkinlik ekrandaki tarihlerin dışındaysa oraya gitmeyi öner
setOnSaved((ev) => {
    if (currentList()) return;

    const [from, to] = VIEWS[state.view].range(state.date);
    if (ev.end > from && ev.start < to) return;

    toast(`${format.dayMonth(ev.start)} tarihine kaydedildi`, {
        action: "Göster",
        onAction: () => navigate({ date: ev.start })
    });
});

// ---------- Komutlar (düğmeler ve klavye) ----------

const rangeTitle = document.getElementById("rangeTitle");

function step(n) {
    if (!currentList()) navigate({ date: VIEWS[state.view].step(state.date, n) });
}

const commands = {
    today: () => navigate({ view: currentList() ? calendarView() : state.view, date: new Date() }),
    prev: () => step(-1),
    next: () => step(1),
    jump: () => currentList() || openDateJump(rangeTitle, (date) => navigate({ date })),
    search: () => {
        closeSidebarOnSmallScreen();
        openEvents();
        renderToolbar(); // kutu görünür olmadan odaklanılamaz
        searchInput.focus();
        searchInput.select();
    },
    events: () => {
        closeSidebarOnSmallScreen();
        openEvents();
    },
    reminders: () => {
        closeSidebarOnSmallScreen();
        navigate({ view: "reminders" });
    },
    "close-list": () => navigate({ view: calendarView() }),
    // Alt çubuktaki "Takvim": listeden döner, zaten takvimdeyse bugüne gider
    calendar: () => commands[currentList() ? "close-list" : "today"](),
    create: () => {
        // Bugün ekrandaysa bugüne, değilse görünen tarihe eklenir
        const [from, to] = VIEWS[state.view]?.range(state.date) ?? [];
        const now = new Date();
        const isTodayShown = currentList() || (state.view !== "day" && now >= from && now < to &&
            !stage.querySelector(".is-compact"));

        closeSidebarOnSmallScreen();
        openQuickCreate(defaultSlot(isTodayShown ? now : state.date),
            { x: innerWidth / 2 - 200, y: 120 });
    },
    "new-calendar": () => editCalendar(),
    "new-category": () => editCategory(),
    settings: () => openSettings(),
    shortcuts: () => openShortcuts(),
    retry: () => reloadAll()
};

document.addEventListener("click", (e) => {
    const button = e.target.closest("[data-command]");
    if (!button) return;

    const userMenu = document.getElementById("userMenu");
    if (userMenu.matches(":popover-open")) userMenu.hidePopover();

    commands[button.dataset.command]();
});

rangeTitle.addEventListener("click", commands.jump);

document.getElementById("viewSwitch").addEventListener("click", (e) => {
    const { view } = e.target.dataset;
    if (view) navigate({ view });
});

viewMenuButton.addEventListener("click", () => {
    openMenu(viewMenuButton, Object.entries(VIEWS).map(([view, { label }]) => ({
        label,
        isChecked: view === state.view,
        onSelect: () => navigate({ view })
    })));
});

// ---------- Arama kutusu ----------

/** Etkinliklerim'i boş ölçütlerle açar; zaten açıksa olduğu gibi bırakır. */
function openEvents() {
    if (currentList() === events) return;

    events.fromParams(new URLSearchParams());
    searchInput.value = "";
    navigate({ view: "events" });
}

let searchTimer;

searchInput.addEventListener("input", () => {
    clearTimeout(searchTimer);
    searchTimer = setTimeout(() => events.setQuery({ text: searchInput.value }), 250);
});

searchInput.addEventListener("keydown", (e) => {
    if (e.key !== "Escape") return;

    e.preventDefault();
    if (searchInput.value) {
        searchInput.value = "";
        events.setQuery({ text: "" });
    } else {
        commands["close-list"]();
    }
});

searchBar.addEventListener("submit", (e) => {
    e.preventDefault();
    clearTimeout(searchTimer);
    events.setQuery({ text: searchInput.value });
    searchInput.blur(); // telefonda klavye kapansın
});

events.setOnQueryChange(() => {
    clearTimeout(searchTimer);
    if (searchInput.value.trim() !== events.getText().trim()) searchInput.value = events.getText();
    // Her tuş vuruşu geri tuşunda ayrı bir adım olmasın
    navigate({}, { replace: true });
});

const SHORTCUTS = {
    t: "today", k: "prev", p: "prev", j: "next", n: "next", g: "jump", c: "create",
    "/": "search", r: "reminders", "?": "shortcuts"
};
const VIEW_KEYS = {
    1: "day", d: "day", x: "3day", 2: "week", w: "week", 3: "month", m: "month",
    4: "year", y: "year", 5: "agenda", a: "agenda"
};

document.addEventListener("keydown", (e) => {
    const isTyping = e.target.closest("input, select, textarea, dialog");
    if (isTyping || e.ctrlKey || e.metaKey || e.altKey) return;

    const key = e.key.toLocaleLowerCase("en");
    const eventKey = state.openKey ?? e.target.closest("[data-key]")?.dataset.key;
    const ev = eventKey && eventByKey(eventKey);

    if (ev && key === "e") editEvent(ev);
    else if (ev && (key === "delete" || key === "backspace")) removeEvent(ev);
    else if (key === "z") runToastAction();
    else if (VIEW_KEYS[key]) navigate({ view: VIEW_KEYS[key] });
    else if (SHORTCUTS[key]) commands[SHORTCUTS[key]]();
    else return;

    e.preventDefault();
});

// ---------- Telefonda parmakla kaydırarak gezinme ----------

let touch = null;

stage.addEventListener("touchstart", (e) => {
    const { clientX: x, clientY: y } = e.touches[0];
    touch = e.touches.length === 1 ? { x, y, time: Date.now() } : null;
}, { passive: true });

stage.addEventListener("touchend", (e) => {
    if (!touch || document.body.classList.contains("dragging")) return;

    const dx = e.changedTouches[0].clientX - touch.x;
    const dy = e.changedTouches[0].clientY - touch.y;
    const isSwipe = Math.abs(dx) > 60 && Math.abs(dx) > 2 * Math.abs(dy) &&
        Date.now() - touch.time < 600;

    if (!isSwipe || currentList()) return;

    commands[dx < 0 ? "next" : "prev"]();

    // Yeni tarih, kaydırılan yönden gelir
    if (matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    stage.animate(
        [{ transform: `translateX(${dx < 0 ? 36 : -36}px)`, opacity: 0.3 }, { transform: "none", opacity: 1 }],
        { duration: 180, easing: "ease-out" });
}, { passive: true });

// ---------- Kenar menüsü ----------

const isSmallScreen = matchMedia("(max-width: 1080px)");
const toggle = document.getElementById("sidebarToggle");

function setSidebar(isOpen) {
    shell.classList.toggle("sidebar-closed", !isOpen);
    toggle.setAttribute("aria-expanded", String(isOpen));
    changed(); // görünümün genişliği değişti
}

function closeSidebarOnSmallScreen() {
    if (isSmallScreen.matches) setSidebar(false);
}

toggle.addEventListener("click", () => {
    const isOpen = shell.classList.contains("sidebar-closed");
    if (!isSmallScreen.matches) setPrefs({ isSidebarOpen: isOpen });
    setSidebar(isOpen);
});

document.getElementById("sidebarBackdrop").addEventListener("click", closeSidebarOnSmallScreen);
isSmallScreen.addEventListener("change", () =>
    setSidebar(!isSmallScreen.matches && prefs.isSidebarOpen));

initSidebar((day) => {
    closeSidebarOnSmallScreen();
    navigate({ view: currentList() ? calendarView() : state.view, date: day });
});

// ---------- Beklenmeyen hatalar ----------

// Ekran sessizce donmuş görünmesin; ayrıntı tarayıcının konsolundadır
const reportCrash = () =>
    toast("Beklenmeyen bir sorun oluştu. Sayfayı yenilemeyi dene.", { isError: true });

addEventListener("error", (e) => { if (e.error) reportCrash(); });
addEventListener("unhandledrejection", reportCrash);

// ---------- Başlangıç ----------

addEventListener("popstate", () => {
    closePopover();
    readUrl();
    refresh();
});

new ResizeObserver(() => changed()).observe(stage);

setInterval(() => {
    // Gece yarısı geçildiyse "bugün" işareti de değişmelidir
    if (!updateNowLine(stage)) changed();
}, 30000);

// Sekmeye uzun süre sonra dönülünce başka cihazdaki değişiklikler alınır
let hiddenAt = 0;
document.addEventListener("visibilitychange", () => {
    if (document.hidden) hiddenAt = Date.now();
    else if (Date.now() - hiddenAt > 60000 && !isPopoverOpen()) {
        reloadAll();
        loadAnnouncements();
    }
});

applyPrefs();
readUrl();
setRenderer(render);
setSidebar(!isSmallScreen.matches && prefs.isSidebarOpen);
navigate({}, { replace: true });
onDataChange(() => currentList()?.load());
loadAnnouncements();
initNotifier((ev, el) => openEventCard(ev, el ?? { x: innerWidth / 2 - 190, y: 90 },
    { onShow: () => showInCalendar(ev) }));
initConnection(reloadAll);
loadLists();
