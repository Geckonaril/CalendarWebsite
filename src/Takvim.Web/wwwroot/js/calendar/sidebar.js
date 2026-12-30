// Kenar menüsü: küçük takvim, takvim ve kategori listeleri.

import { classes, fill, h, icon, openMenu, toast } from "./ui.js";
import { changed, prefs, setPrefs, state } from "./state.js";
import { api } from "./api.js";
import { MiniCalendar } from "./mini-calendar.js";
import {
    editCalendar, editCategory, makeDefault, removeCalendar, removeCategory
} from "./manage.js";

const calendarList = document.getElementById("calendarList");
const categoryList = document.getElementById("categoryList");

let miniCalendar;
let shownMonth = "";

export function initSidebar(onPickDay) {
    miniCalendar = new MiniCalendar(document.getElementById("sidebarMiniCalendar"), onPickDay);
}

/** range: ekranda görünen [ilk gün, son gün]; küçük takvimde vurgulanır. */
export function renderSidebar(range) {
    // Kullanıcı küçük takvimde başka aya bakıyorsa her çizimde geri dönülmez
    const key = [state.view, +state.date].join();
    const month = key === shownMonth ? miniCalendar.month : state.date;
    shownMonth = key;
    miniCalendar.show(month, range);

    // Kenar menüsündeki ve telefonda alttaki bölümler
    const section = ["events", "reminders"].includes(state.view) ? state.view : "calendar";
    for (const link of document.querySelectorAll(".side-nav [data-command], .tab-bar [data-command]")) {
        if (link.dataset.command === section) link.setAttribute("aria-current", "page");
        else link.removeAttribute("aria-current");
    }

    fill(calendarList, state.calendars.map(calendarItem), holidayItem());
    fill(categoryList, state.categories.map(categoryItem));
}

const item = ({ color, name, mark, isChecked, onToggle, menu }) =>
    h("li", { class: classes("side-item", { "is-off": !isChecked }), style: { "--c": color } },
        h("label", { title: name },
            h("input", {
                type: "checkbox",
                checked: isChecked,
                onChange: (e) => onToggle(e.target.checked)
            }),
            h("span", { class: "name" }, name),
            mark),
        menu && h("button", {
            type: "button", class: "icon-btn icon-btn-sm",
            "aria-label": `${name} seçenekleri`, "aria-haspopup": "menu", "aria-expanded": "false",
            onClick: (e) => openMenu(e.currentTarget, menu())
        }, icon("more")));

// ---------- Takvimler ----------

const calendarItem = (calendar) => item({
    color: calendar.colorHex,
    name: calendar.name,
    mark: calendar.isDefault && defaultMark(),
    isChecked: calendar.isVisible,
    onToggle: (isVisible) => setVisible([calendar], () => isVisible),
    menu: () => [
        {
            label: "Yalnızca bunu göster", icon: "eye",
            onSelect: () => setVisible(state.calendars, (c) => c.id === calendar.id)
        },
        { label: "Düzenle", icon: "edit", onSelect: () => editCalendar(calendar) },
        !calendar.isDefault && {
            label: "Varsayılan yap", icon: "star", onSelect: () => makeDefault(calendar)
        },
        "-",
        {
            colors: {
                value: calendar.colorHex,
                onSelect: (colorHex) => saveCalendar(calendar, { colorHex })
            }
        },
        !calendar.isDefault && "-",
        !calendar.isDefault && {
            label: "Sil", icon: "trash", isDanger: true, onSelect: () => removeCalendar(calendar)
        }
    ].filter(Boolean)
});

/** Resmî tatiller salt okunur bir takvim gibi listelenir. */
const holidayItem = () => item({
    color: "var(--holiday)",
    name: "Resmî tatiller",
    isChecked: prefs.showHolidays,
    onToggle: (showHolidays) => setPrefs({ showHolidays })
});

const defaultMark = () => {
    const mark = icon("star");
    mark.classList.add("default-mark");
    return mark;
};

/** Değişiklik hemen gösterilir; kaydedilemezse geri alınır. */
async function saveCalendar(calendar, changes) {
    const old = { ...calendar };
    Object.assign(calendar, changes);
    changed();

    try {
        await api.calendars.update(calendar.id, calendar);
    } catch (error) {
        Object.assign(calendar, old);
        changed();
        toast(error.message, { isError: true });
    }
}

const setVisible = (calendars, isVisible) =>
    Promise.all(calendars
        .filter((c) => c.isVisible !== isVisible(c))
        .map((c) => saveCalendar(c, { isVisible: isVisible(c) })));

// ---------- Kategoriler ----------

const categoryItem = (category) => item({
    color: category.colorHex,
    name: category.name,
    isChecked: !prefs.hiddenCategories.includes(category.id),
    onToggle: (isShown) => setPrefs({
        hiddenCategories: isShown
            ? prefs.hiddenCategories.filter((id) => id !== category.id)
            : [...prefs.hiddenCategories, category.id]
    }),
    // Hazır kategoriler bütün kullanıcılara ortaktır, düzenlenemez
    menu: category.isSystem ? null : () => [
        { label: "Düzenle", icon: "edit", onSelect: () => editCategory(category) },
        { label: "Sil", icon: "trash", isDanger: true, onSelect: () => removeCategory(category) }
    ]
});
