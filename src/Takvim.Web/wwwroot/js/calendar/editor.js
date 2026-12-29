// Etkinlik ekleme ve düzenleme: hızlı ekleme balonu, ayrıntılı pencere ve
// tekrarlanan etkinliklerde değişikliğin kapsamını soran pencere.

import {
    closePopover, colorPicker, confirm, openDialog, openPopover,
    repositionPopover, showErrors, submitForm, toast, clearErrors
} from "./ui.js";
import { RepeatFields, WhenFields, fillCalendars, fillCategories, previewColor } from "./fields.js";
import { createEvent, deleteEvent, updateEvent } from "./data.js";
import { state, changed } from "./state.js";
import { startOfDay } from "./dates.js";

const quick = document.getElementById("quickCreate");
const quickForm = quick.querySelector("form");
const dialog = document.getElementById("eventDialog");
const form = dialog.querySelector("form");

// ---------- Hızlı ekleme ----------

const quickWhen = new WhenFields(quickForm, (when) => {
    if (when && state.draft) setDraft(when);
    repositionPopover();
});

/** Takvimde, kaydedilmemiş etkinliğin yerini gösteren taslağı günceller. */
function setDraft(when) {
    state.draft = {
        ...when,
        firstDay: startOfDay(when.start),
        lastDay: startOfDay(when.end > when.start ? new Date(when.end - 1) : when.start),
        title: quickForm.elements.title.value.trim() || "(Başlıksız)",
        color: previewColor(quickForm, "categoryId")
    };
    changed();
}

/** when: { start, end, allDay }; anchor: balonun yanında açılacağı yer. */
export function openQuickCreate(when, anchor) {
    quickForm.reset();
    clearErrors(quickForm);
    fillCalendars(quickForm.elements.calendarId);
    fillCategories(quickForm.querySelector("[data-categories]"), "categoryId", null);

    openPopover(quick, anchor, {
        onClose: () => {
            state.draft = null;
            changed();
        }
    });

    setDraft(when);
    quickWhen.set(when);
    quickForm.elements.title.focus({ preventScroll: true });
}

quickForm.addEventListener("input", (e) => {
    const when = quickWhen.read();
    if (when && !e.target.matches('[type="date"], [type="time"]')) setDraft(when);
});

quickForm.addEventListener("click", (e) => {
    if (e.target.closest("[data-close]")) closePopover();

    if (e.target.closest("[data-more]")) {
        const values = readBasics(quickForm);
        const when = quickWhen.read() ?? quickWhen.last;
        closePopover();
        openEditor({ ...values, ...when });
    }
});

quickForm.addEventListener("submit", (e) => {
    e.preventDefault();

    const values = readBasics(quickForm);
    if (!validate(quickForm, values, quickWhen)) return;

    submitForm(quickForm, async () => {
        const created = await createEvent({ ...values, ...quickWhen.read() });
        closePopover();
        onSaved(created);
    });
});

// ---------- Ayrıntılı pencere ----------

const repeat = new RepeatFields(form);
const when = new WhenFields(form, (value) => {
    if (value && repeat.start) repeat.setStart(value.start);
});
const colors = colorPicker("eventColor", {
    defaultLabel: "Varsayılan (kategori veya takvim rengi)",
    onChange: updateDefaultColor
});
form.querySelector("[data-colors]").append(colors.el);

let editing = null; // düzenlenen etkinlik; yeni etkinlikte null
let original = "";

/** event.id varsa düzenleme, yoksa verilen değerlerle yeni etkinlik açar. */
export function openEditor(event) {
    editing = event.id ? event : null;

    form.reset();
    clearErrors(form);
    dialog.querySelector("h2").textContent = editing ? "Etkinliği düzenle" : "Yeni etkinlik";
    form.querySelector("[data-delete]").hidden = !editing;

    const f = form.elements;
    f.title.value = event.title ?? "";
    f.location.value = event.location ?? "";
    f.description.value = event.description ?? "";
    fillCalendars(f.calendarId, event.calendarId);
    fillCategories(form.querySelector("[data-categories]"), "categoryId", event.categoryId);
    colors.set(event.colorHex ?? null);

    repeat.set(event.recurrenceRule, event.start);
    when.set(event);
    updateDefaultColor();

    original = snapshot();
    openDialog(dialog, { canClose: confirmDiscard });

    // Telefonda düzenlerken klavye kendiliğinden açılıp formu kapatmasın
    if (!editing || matchMedia("(hover: hover)").matches) f.title.focus();
}

const snapshot = () => JSON.stringify([...new FormData(form)]) + colors.value;

async function confirmDiscard() {
    return snapshot() === original || confirm({
        title: "Değişiklikler kaydedilmedi",
        text: "Bu pencereyi kapatırsan yaptığın değişiklikler kaybolacak.",
        action: "Değişiklikleri sil"
    });
}

function updateDefaultColor() {
    const swatch = colors.el.querySelector(".is-default span");
    swatch.style.background = previewColor(form, "categoryId");
    swatch.style.color = "#FFFFFF";
}

form.addEventListener("change", updateDefaultColor);

form.querySelector("[data-delete]").addEventListener("click", async () => {
    const scope = await askScope(editing, "delete");
    if (scope === null) return;

    dialog.close();
    deleteEvent(editing, scope);
});

form.addEventListener("submit", async (e) => {
    e.preventDefault();

    const values = { ...readBasics(form), ...readDetails() };
    if (!validate(form, values, when, repeat)) return;

    Object.assign(values, when.read());

    let scope;

    if (editing) {
        // Tek bir tekrarın ayrı kuralı olamaz; kural değiştiyse o seçenek sunulmaz
        const isRuleChanged = values.recurrenceRule !== editing.recurrenceRule;
        scope = await askScope(editing, "edit", { allowThis: !isRuleChanged });
        if (scope === null) return;
    }

    submitForm(form, async () => {
        const saved = editing
            ? await updateEvent(editing, values, scope)
            : await createEvent(values);

        dialog.close();
        if (editing) toast("Değişiklikler kaydedildi");
        onSaved(saved);
    });
});

const readBasics = ({ elements: f }) => ({
    title: f.title.value.trim(),
    calendarId: Number(f.calendarId.value),
    categoryId: Number(f.categoryId.value) || null
});

const readDetails = () => ({
    location: form.elements.location.value.trim(),
    description: form.elements.description.value.trim(),
    colorHex: colors.value,
    recurrenceRule: repeat.read()
});

function validate(target, values, whenFields, repeatFields) {
    const errors = {};

    if (!values.title) errors.title = "Etkinliğe bir başlık ver.";

    const whenError = whenFields.validate();
    if (whenError) errors.when = whenError;

    const repeatError = repeatFields?.validate();
    if (repeatError) errors.repeat = repeatError;

    if (Object.keys(errors).length === 0) return true;

    showErrors(target, null, errors);
    if (errors.title) target.elements.title.focus();
    repositionPopover();

    return false;
}

// Kaydedilen etkinlik ekrandaki tarihlerin dışındaysa haber vermek için
let onSaved = () => { };
export const setOnSaved = (callback) => { onSaved = callback; };

// ---------- Tekrarlanan etkinliklerde kapsam ----------

const scopeDialog = document.getElementById("scopeDialog");

/**
 * Seriye bağlı etkinlikte değişikliğin kapsamını sorar.
 * Tekil etkinlikte undefined, vazgeçilirse null döner.
 */
export function askScope(ev, action, { allowThis = true } = {}) {
    if (!ev.seriesId) return Promise.resolve(undefined);

    scopeDialog.querySelector("h2").textContent = action === "delete"
        ? "Tekrarlanan etkinliği sil"
        : "Tekrarlanan etkinliği düzenle";

    const options = [...scopeDialog.querySelectorAll('[name="scope"]')];
    options[0].closest("label").hidden = !allowThis;
    options[allowThis ? 0 : 1].checked = true;

    closePopover();
    scopeDialog.returnValue = "";
    scopeDialog.showModal();

    return new Promise((resolve) => {
        scopeDialog.addEventListener("close", () => {
            resolve(scopeDialog.returnValue === "ok"
                ? options.find((option) => option.checked).value
                : null);
        }, { once: true });
    });
}
