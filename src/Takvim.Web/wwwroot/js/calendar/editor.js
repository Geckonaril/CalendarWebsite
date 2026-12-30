// Etkinlik ekleme ve düzenleme: hızlı ekleme balonu, ayrıntılı pencere,
// form doğrulaması ve tekrarlanan etkinliklerde kapsamı soran pencere.

import {
    closePopover, colorPicker, confirm, openDialog, openPopover,
    repositionPopover, showErrors, submitForm, toast, clearErrors
} from "./ui.js";
import { RepeatFields, WhenFields, fillCalendars, fillCategories, previewColor } from "./fields.js";
import { ReminderFields, defaultReminders } from "./reminders.js";
import { createEvent, deleteEvent, findConflicts, updateEvent } from "./data.js";
import { state, changed } from "./state.js";
import { startOfDay } from "./dates.js";

const quick = document.getElementById("quickCreate");
const quickForm = quick.querySelector("form");
const dialog = document.getElementById("eventDialog");
const form = dialog.querySelector("form");

// ---------- Hızlı ekleme ----------

const quickWhen = new WhenFields(quickForm, (when) => {
    if (when && state.draft) setDraft(when);
    showNote(quickForm, when);
    repositionPopover();
});
const quickFields = {
    form: quickForm,
    when: quickWhen,
    reminders: new ReminderFields(quickForm, repositionPopover)
};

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
    resetErrors(quickFields);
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
    quickFields.reminders.set(defaultReminders(when.allDay), when.allDay);
    repositionPopover();
    quickForm.elements.title.focus({ preventScroll: true });
}

quickForm.addEventListener("input", (e) => {
    const when = quickWhen.read();
    if (when && !e.target.matches('[type="date"], [type="time"]')) setDraft(when);
});

quickForm.addEventListener("click", (e) => {
    if (e.target.closest("[data-close]")) closePopover();

    if (e.target.closest("[data-more]")) {
        const values = readBasics(quickFields);
        const when = quickWhen.read() ?? quickWhen.last;
        closePopover();
        openEditor({ ...values, ...when });
    }
});

quickForm.addEventListener("submit", (e) => {
    e.preventDefault();

    if (!validate(quickFields)) return;

    const values = readBasics(quickFields);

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
    showNote(form, value);
});
const fields = { form, when, repeat, reminders: new ReminderFields(form) };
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
    resetErrors(fields);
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
    fields.reminders.set(event.reminders ?? defaultReminders(event.allDay), event.allDay);
    updateDefaultColor();

    original = snapshot();
    openDialog(dialog, { canClose: confirmDiscard });

    // Telefonda düzenlerken klavye kendiliğinden açılıp formu kapatmasın
    if (!editing || matchMedia("(hover: hover)").matches) f.title.focus();
}

const snapshot = () =>
    JSON.stringify([...new FormData(form), colors.value, fields.reminders.read()]);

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

    if (!validate(fields)) return;

    const values = { ...readBasics(fields), ...readDetails(), ...when.read() };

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

const readBasics = ({ form: { elements: f }, reminders }) => ({
    title: f.title.value.trim(),
    calendarId: Number(f.calendarId.value),
    categoryId: Number(f.categoryId.value) || null,
    reminders: reminders.read()
});

const readDetails = () => ({
    location: form.elements.location.value.trim(),
    description: form.elements.description.value.trim(),
    colorHex: colors.value,
    recurrenceRule: repeat.read()
});

// ---------- Doğrulama ----------

/** Alan adına göre hata mesajları; aynı kurallar API'de de denetlenir. */
function findErrors({ form: target, when: whenFields, repeat: repeatFields, reminders }) {
    const errors = {
        title: target.elements.title.value.trim() ? null : "Etkinliğe bir başlık ver.",
        when: whenFields.validate(),
        reminders: reminders.validate()
    };

    errors.repeat = repeatFields?.validate(errors.when ? null : whenFields.read());

    return Object.fromEntries(Object.entries(errors).filter(([, message]) => message));
}

function validate(target) {
    const errors = findErrors(target);

    target.isChecked = true;
    if (Object.keys(errors).length === 0) return true;

    showErrors(target.form, null, errors);
    if (errors.title) target.form.elements.title.focus();
    repositionPopover();

    return false;
}

function resetErrors(target) {
    target.isChecked = false;
    clearErrors(target.form);
}

// İlk denemeden sonra hatalar alan düzeltildikçe kendiliğinden kalkar
for (const target of [quickFields, fields]) {
    const refresh = () => target.isChecked && showErrors(target.form, null, findErrors(target));

    for (const type of ["input", "change"]) target.form.addEventListener(type, refresh);
}

// ---------- Uyarılar ----------

let noteTimer;

/** Kaydetmeyi engellemeyen bilgi: geçmiş tarih veya aynı saatteki etkinlikler. */
function showNote(target, value) {
    const note = target.querySelector("[data-note]");
    const write = (text) => {
        note.textContent = text ?? "";
        note.hidden = !text;
        if (target === quickForm) repositionPopover();
    };

    clearTimeout(noteTimer);
    if (!value || value.end < value.start) return write(null);

    const past = value.end < new Date() && !(target === form && editing) ? "Bu tarih geçmişte kaldı." : null;
    if (value.allDay || +value.end === +value.start) return write(past);

    noteTimer = setTimeout(async () => {
        const conflicts = await findConflicts(value, target === form ? editing : null).catch(() => []);
        const [first] = conflicts;

        write([
            past,
            conflicts.length === 1 && `Bu saatte “${first.title}” de var.`,
            conflicts.length > 1 && `Bu saatte “${first.title}” ve ${conflicts.length - 1} etkinlik daha var.`
        ].filter(Boolean).join(" "));
    }, 200);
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

    openDialog(scopeDialog);

    return new Promise((resolve) => {
        scopeDialog.addEventListener("close", () => {
            resolve(scopeDialog.returnValue === "ok"
                ? options.find((option) => option.checked).value
                : null);
        }, { once: true });
    });
}
