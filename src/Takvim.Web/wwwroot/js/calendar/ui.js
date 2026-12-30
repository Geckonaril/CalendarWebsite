// Ortak arayüz parçaları: öğe oluşturma, balon, menü, pencere ve bildirim.

import { PALETTE } from "./state.js";

// ---------- Öğe oluşturma ----------

/**
 * h("button", { class: "chip", style: { "--c": "#fff" }, onClick: fn }, "Metin")
 * Metinler her zaman metin düğümü olarak eklenir; HTML yorumlanmaz.
 */
export function h(tag, props, ...children) {
    const el = document.createElement(tag);

    for (const [name, value] of Object.entries(props ?? {})) {
        if (value == null || value === false) continue;

        if (name === "class") el.className = value;
        else if (name === "style") {
            for (const [key, v] of Object.entries(value)) el.style.setProperty(key, v);
        } else if (name.startsWith("on")) {
            el.addEventListener(name.slice(2).toLowerCase(), value);
        } else if (typeof value === "boolean" && name in el) el[name] = value;
        else el.setAttribute(name, value);
    }

    el.append(...present(children));
    return el;
}

/** Koşullu çocuklar (null, false, "") atlanır. */
const present = (children) => children.flat().filter(
    (child) => child != null && child !== false && child !== "");

/** Öğenin içeriğini değiştirir. */
export const fill = (el, ...children) => el.replaceChildren(...present(children));

export function icon(name) {
    const ns = "http://www.w3.org/2000/svg";
    const svg = document.createElementNS(ns, "svg");
    const use = document.createElementNS(ns, "use");

    svg.setAttribute("class", "icon");
    svg.setAttribute("aria-hidden", "true");
    use.setAttribute("href", `#i-${name}`);
    svg.append(use);

    return svg;
}

/** Sınıf adlarını koşullu birleştirir: classes("a", { b: true, c: false }) → "a b" */
export const classes = (base, flags) =>
    [base, ...Object.keys(flags).filter((name) => flags[name])].join(" ");

export const iconButton = (name, label, onClick) =>
    h("button", {
        type: "button", class: "icon-btn", "aria-label": label, title: label, onClick
    }, icon(name));

/** Metindeki web adreslerini bağlantıya çevirir (HTML yorumlanmaz). */
export function linkify(text) {
    return text.split(/(https?:\/\/[^\s<>"]+)/).map((part, i) =>
        i % 2 === 1
            ? h("a", { href: part, target: "_blank", rel: "noopener noreferrer" }, part)
            : part);
}

/** Düz renk üzerinde okunacak yazı rengi (WCAG kontrastına göre). */
export function textOn(hex) {
    const [r, g, b] = [1, 3, 5].map((i) => {
        const c = parseInt(hex.slice(i, i + 2), 16) / 255;
        return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
    });
    const luminance = 0.2126 * r + 0.7152 * g + 0.0722 * b;

    return 1.05 / (luminance + 0.05) >= 4.5 ? "#FFFFFF" : "#141A26";
}

// ---------- Balon ----------

let popover = null;
let menu = null;
let dismissedBy = null;

/**
 * Bir öğenin yanında balon açar (anchor için bkz. rectOf).
 * Aynı anda tek balon açıktır; dışarı tıklamak ve Esc kapatır.
 */
export function openPopover(el, anchor, { onClose } = {}) {
    closePopover();

    el.popover = "manual";
    if (!el.isConnected) document.body.append(el);

    // Balon açılınca anchor yeniden çizilebilir; konumu şimdiden alınır
    const rect = rectOf(anchor);
    const returnFocus = document.activeElement;

    el.showPopover();
    place(el, rect);
    popover = { el, rect, onClose, returnFocus };
}

export function closePopover() {
    closeMenu();
    if (!popover) return;

    const { el, onClose, returnFocus } = popover;
    popover = null;

    const hadFocus = el.contains(document.activeElement);
    el.hidePopover();
    onClose?.();

    if (hadFocus && returnFocus?.isConnected) returnFocus.focus({ preventScroll: true });
}

export const isPopoverOpen = () => popover !== null;

/** İçeriği değişen açık balonu ekranda kalacak biçimde yeniden konumlandırır. */
export function repositionPopover() {
    if (popover) place(popover.el, popover.rect);
}

/** anchor: öğe, dikdörtgen veya { x, y } noktası olabilir. */
const rectOf = (anchor) => anchor instanceof Element
    ? anchor.getBoundingClientRect()
    : new DOMRect(anchor.x, anchor.y, anchor.width ?? 0, anchor.height ?? 0);

function place(el, rect) {
    const gap = 8;
    const { offsetWidth: width, offsetHeight: height } = el;
    const { clientWidth, clientHeight } = document.documentElement;

    // Önce sağına, sığmazsa soluna; ikisi de olmazsa altına hizalanır
    let left = rect.right + gap;
    if (left + width > clientWidth - gap) left = rect.left - gap - width;

    let top = rect.top;
    if (left < gap) {
        left = rect.left;
        top = rect.bottom + gap;
    }

    const clamp = (value, max) => Math.max(gap, Math.min(value, max));

    el.style.left = `${clamp(left, clientWidth - width - gap)}px`;
    el.style.top = `${clamp(top, clientHeight - height - gap)}px`;
}

document.addEventListener("pointerdown", (e) => {
    if (menu) {
        if (menu.el.contains(e.target)) return;
        dismissedBy = e;
        closeMenu();
        return;
    }

    if (popover && !popover.el.contains(e.target)) {
        dismissedBy = e;
        closePopover();
    }
}, true);

/** Bu basış açık bir balonu kapattıysa takvimde yeni etkinlik başlatmamalı. */
export const wasDismissedBy = (e) => dismissedBy === e;

// ---------- Menü ----------

/**
 * Menü öğeleri: { label, icon, onSelect, isDanger, isChecked },
 * { heading }, { colors: { value, onSelect } } veya "-" (ayraç).
 */
export function openMenu(anchor, items) {
    closeMenu();

    const el = h("div", { class: "menu context-menu", role: "menu" }, items.map((item) => {
        if (item === "-") return h("hr");
        if (item.heading) return h("div", { class: "menu-label" }, item.heading);

        if (item.colors) {
            return colorPicker("menu-color", {
                value: item.colors.value,
                defaultLabel: item.colors.defaultLabel,
                onChange: (color) => {
                    closeMenu();
                    item.colors.onSelect(color);
                }
            }).el;
        }

        return h("button", {
            type: "button",
            class: classes("menu-item", { "is-danger": item.isDanger }),
            role: item.isChecked == null ? "menuitem" : "menuitemradio",
            "aria-checked": item.isChecked == null ? null : String(item.isChecked),
            onClick: () => {
                closeMenu();
                item.onSelect();
            }
        },
            item.icon && icon(item.icon),
            item.label,
            item.isChecked && h("span", { class: "check" }, icon("check")));
    }));

    el.addEventListener("keydown", (e) => {
        const step = { ArrowDown: 1, ArrowUp: -1 }[e.key];
        if (!step || e.target.type === "radio") return;

        e.preventDefault();
        const buttons = [...el.querySelectorAll(".menu-item")];
        const index = buttons.indexOf(document.activeElement);
        buttons.at((index + step) % buttons.length).focus();
    });

    el.popover = "manual";
    document.body.append(el);
    el.showPopover();

    placeMenu(el, anchor);

    const button = anchor instanceof Element ? anchor : null;
    button?.setAttribute("aria-expanded", "true");
    menu = { el, button, returnFocus: document.activeElement };
    el.querySelector(".menu-item")?.focus({ preventScroll: true });
}

/** Düğmeden açılan menü düğmenin altına, sağ tık menüsü imlecin yanına gelir. */
function placeMenu(el, anchor) {
    const rect = rectOf(anchor);
    const { offsetWidth: width, offsetHeight: height } = el;
    const { clientWidth, clientHeight } = document.documentElement;

    let left = anchor instanceof Element ? rect.right - width : rect.left;
    let top = rect.bottom + 4;

    if (left < 8) left = rect.left;
    if (top + height > clientHeight - 8) top = rect.top - height - 4;

    el.style.left = `${Math.max(8, Math.min(left, clientWidth - width - 8))}px`;
    el.style.top = `${Math.max(8, Math.min(top, clientHeight - height - 8))}px`;
}

function closeMenu() {
    if (!menu) return;

    const { el, button, returnFocus } = menu;
    menu = null;

    button?.setAttribute("aria-expanded", "false");
    el.remove();
    if (returnFocus?.isConnected) returnFocus.focus({ preventScroll: true });
}

document.addEventListener("keydown", (e) => {
    if (e.key !== "Escape" || (!menu && !popover)) return;

    e.preventDefault();
    e.stopPropagation();

    if (menu) closeMenu();
    else closePopover();
}, true);

// ---------- Renk seçici ----------

/** Paletten, "varsayılan" seçeneğinden veya özel renkten seçim yaptırır. */
export function colorPicker(name, { value = null, defaultLabel, onChange } = {}) {
    const el = h("div", { class: "swatches", role: "radiogroup", "aria-label": "Renk" });
    let current;

    const swatch = (hex, label, extra = "") =>
        h("label", { class: `swatch ${extra}`, title: label, style: hex && { "--c": hex } },
            h("input", { type: "radio", name, value: hex ?? "", "aria-label": label }),
            h("span", null, icon("check")));

    const custom = h("label", { class: "swatch is-custom", title: "Özel renk" },
        h("input", { type: "color", "aria-label": "Özel renk seç" }),
        h("span", null, icon("check")));
    const customInput = custom.firstChild;

    if (defaultLabel) el.append(swatch(null, defaultLabel, "is-default"));
    el.append(...PALETTE.map(([hex, label]) => swatch(hex, label)), custom);

    function set(hex) {
        current = hex;

        const radio = [...el.querySelectorAll('input[type="radio"]')]
            .find((input) => input.value === (hex ?? ""));

        for (const input of el.querySelectorAll('input[type="radio"]')) {
            input.checked = input === radio;
        }

        const isCustom = Boolean(hex) && !radio;
        custom.classList.toggle("has-value", isCustom);

        if (isCustom) {
            custom.style.setProperty("--c", hex);
            customInput.value = hex.toLowerCase();
        }
    }

    el.addEventListener("change", (e) => {
        set(e.target.value.toUpperCase() || null);
        onChange?.(current);
    });

    set(value);

    return { el, set, get value() { return current; } };
}

// ---------- Pencereler ----------

/**
 * Modal pencereyi açar. "data-close" düğmeleri, Esc ve dışarı tıklama
 * kapatır; canClose false dönerse pencere açık kalır.
 */
export function openDialog(dialog, { canClose = () => true } = {}) {
    closePopover();
    dialog.canClose = canClose;

    if (!dialog.isReady) {
        dialog.isReady = true;

        const tryClose = async () => {
            if (await dialog.canClose()) dialog.close("cancel");
        };

        dialog.addEventListener("cancel", (e) => {
            if (e.target !== dialog) return; // tarih/renk seçicinin Esc'i
            e.preventDefault();
            tryClose();
        });

        // Metin seçerken fareyi dışarıda bırakmak pencereyi kapatmasın diye
        // basışın da pencere dışında başlaması beklenir.
        let startedOutside = false;
        dialog.addEventListener("pointerdown", (e) => { startedOutside = e.target === dialog; });
        dialog.addEventListener("click", (e) => {
            if (e.target.closest("[data-close]") || (e.target === dialog && startedOutside)) {
                tryClose();
            }
        });
    }

    dialog.returnValue = "";
    dialog.showModal();
}

/**
 * Onay ister; kullanıcı kabul ederse true döner. isDanger, veri kaybettiren
 * işlemlerde düğmeyi kırmızı yapar.
 */
export function confirm({ title, text, action, isDanger = true }) {
    const dialog = document.getElementById("confirmDialog");
    const button = dialog.querySelector('[value="ok"]');

    dialog.querySelector("h2").textContent = title;
    dialog.querySelector(".dialog-body p").textContent = text;
    button.textContent = action;
    button.classList.toggle("btn-danger", isDanger);
    button.classList.toggle("btn-primary", !isDanger);

    // Açık bir pencerenin üstünde de sorulabilir; o pencere kapanmaz
    dialog.returnValue = "";
    dialog.showModal();

    return new Promise((resolve) => {
        dialog.addEventListener("close",
            () => resolve(dialog.returnValue === "ok"), { once: true });
    });
}

// ---------- Form hataları ----------

/** Alan hatalarını ilgili alanın altında, kalanını formun sonunda gösterir. */
export function showErrors(form, message, fields = {}) {
    clearErrors(form);

    let isShown = false;

    for (const [name, text] of Object.entries(fields)) {
        const slot = form.querySelector(`[data-error="${name}"]`);
        if (!slot) continue;

        slot.textContent = text;
        slot.hidden = false;
        form.elements[name]?.setAttribute?.("aria-invalid", "true");
        isShown = true;
    }

    if (!isShown && message) {
        const slot = form.querySelector(".form-error");
        slot.textContent = message;
        slot.hidden = false;
        slot.scrollIntoView({ block: "nearest" });
    }
}

export function clearErrors(form) {
    for (const slot of form.querySelectorAll(".field-error, .form-error")) slot.hidden = true;
    for (const input of form.querySelectorAll("[aria-invalid]")) input.removeAttribute("aria-invalid");
}

/** İstek sürerken gönder düğmesini kapatır; hatayı forma yazar. */
export async function submitForm(form, work) {
    const button = form.querySelector('[type="submit"]');

    clearErrors(form);
    button.disabled = true;

    try {
        await work();
    } catch (error) {
        showErrors(form, error.message, error.fields);
    } finally {
        button.disabled = false;
    }
}

// ---------- Bildirim ----------

let currentToast = null;

/**
 * Ekranın altında kısa bir bildirim gösterir. Yeni bildirim öncekini kapatır.
 * onClose, eyleme basılmadan kapanırsa çağrılır.
 */
export function toast(message, { action, onAction, onClose, isError } = {}) {
    closeToast();

    const run = () => {
        dismiss();
        onAction();
    };

    const el = h("div", { class: classes("toast-msg", { "is-error": isError }) },
        h("span", null, message),
        action && h("button", { type: "button", onClick: run }, action));

    let timer;
    const start = () => { timer = setTimeout(closeToast, action ? 7000 : 4500); };
    const dismiss = () => {
        clearTimeout(timer);
        el.remove();
        currentToast = null;
    };

    // Üzerindeyken kaybolmasın
    el.addEventListener("pointerenter", () => clearTimeout(timer));
    el.addEventListener("pointerleave", start);

    document.getElementById("toasts").append(el);
    currentToast = { dismiss, onClose, run: action && run };
    start();
}

export function closeToast() {
    if (!currentToast) return;

    const { dismiss, onClose } = currentToast;
    dismiss();
    onClose?.();
}

/** Bildirimdeki eylemi klavyeden çalıştırır (Z: geri al). */
export const runToastAction = () => currentToast?.run?.();
