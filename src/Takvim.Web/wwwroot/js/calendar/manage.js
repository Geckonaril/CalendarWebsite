// Takvim ve kategori pencereleri, görünüm ayarları.

import { colorPicker, confirm, h, openDialog, showErrors, submitForm, toast } from "./ui.js";
import { api } from "./api.js";
import { DEFAULT_COLOR, PALETTE, prefs, setPrefs, state } from "./state.js";
import { loadLists, reloadAll } from "./data.js";
import { fillReminderSelect } from "./reminders.js";
import { canNotify, enableNotifications, permission, sendTestNotification } from "./notifier.js";

/** Listede en az kullanılan renk; yeni takvimler kendiliğinden ayrışır. */
const nextColor = (items) => {
    const uses = (hex) => items.filter((x) => x.colorHex === hex).length;
    return PALETTE.map(([hex]) => hex).sort((a, b) => uses(a) - uses(b))[0] ?? DEFAULT_COLOR;
};

/** Ad ve renkten oluşan küçük formların ortak kurulumu. */
function setupForm(dialogId, colorName) {
    const dialog = document.getElementById(dialogId);
    const form = dialog.querySelector("form");
    const colors = colorPicker(colorName);

    form.querySelector("[data-colors]").replaceWith(colors.el);

    return { dialog, form, colors };
}

function openForm({ dialog, form, colors }, title, values, onSave) {
    form.reset();
    for (const slot of form.querySelectorAll(".field-error, .form-error")) slot.hidden = true;

    dialog.querySelector("h2").textContent = title;
    form.elements.name.value = values.name ?? "";
    form.elements.name.removeAttribute("aria-invalid");
    colors.set(values.colorHex);

    form.onsubmit = (e) => {
        e.preventDefault();

        const name = form.elements.name.value.trim();
        if (!name) {
            showErrors(form, null, { name: "Bir ad yaz." });
            form.elements.name.focus();
            return;
        }

        submitForm(form, async () => {
            await onSave({ name, colorHex: colors.value });
            dialog.close();
            await loadLists();
        });
    };

    openDialog(dialog);
    form.elements.name.focus();
}

// ---------- Takvimler ----------

const calendarForm = setupForm("calendarDialog", "calendarColor");

export function editCalendar(calendar) {
    const { elements: f } = calendarForm.form;

    openForm(calendarForm, calendar ? "Takvimi düzenle" : "Yeni takvim",
        calendar ?? { colorHex: nextColor(state.calendars) },
        (values) => {
            const body = {
                ...values,
                description: f.description.value.trim() || null,
                isDefault: f.isDefault.checked,
                isVisible: calendar?.isVisible ?? true
            };

            return calendar
                ? api.calendars.update(calendar.id, body)
                : api.calendars.create(body);
        });

    f.description.value = calendar?.description ?? "";
    f.isDefault.checked = calendar?.isDefault ?? false;
    // Varsayılan işareti ancak başka bir takvime verilerek kaldırılabilir
    f.isDefault.disabled = calendar?.isDefault ?? false;
}

export async function makeDefault(calendar) {
    try {
        await api.calendars.update(calendar.id, { ...calendar, isDefault: true });
        await loadLists();
        toast(`Yeni etkinlikler artık "${calendar.name}" takvimine eklenecek`);
    } catch (error) {
        toast(error.message, { isError: true });
    }
}

const deleteDialog = document.getElementById("deleteCalendarDialog");
const deleteForm = deleteDialog.querySelector("form");

export async function removeCalendar(calendar) {
    // Sayı güncel olsun: başka sekmede etkinlik eklenmiş olabilir
    await loadLists().catch(() => { });
    const { eventCount } = state.calendars.find((c) => c.id === calendar.id) ?? calendar;

    if (eventCount === 0) {
        const isConfirmed = await confirm({
            title: "Takvimi sil",
            text: `"${calendar.name}" takvimi silinsin mi? Takvimde etkinlik yok.`,
            action: "Takvimi sil"
        });

        if (isConfirmed) await deleteCalendar(calendar).catch((e) => toast(e.message, { isError: true }));
        return;
    }

    const { mode, moveTo } = deleteForm.elements;

    deleteForm.reset();
    deleteForm.querySelector(".form-error").hidden = true;
    deleteForm.querySelector("[data-summary]").textContent =
        `"${calendar.name}" takviminde ${eventCount} etkinlik var. Bunlara ne olsun?`;
    moveTo.replaceChildren(...state.calendars
        .filter((c) => c.id !== calendar.id)
        .map((c) => h("option", { value: c.id }, c.name)));
    moveTo.onfocus = () => { mode.value = "move"; };

    deleteForm.onsubmit = (e) => {
        e.preventDefault();
        submitForm(deleteForm, async () => {
            await deleteCalendar(calendar, mode.value === "move" ? moveTo.value : null);
            deleteDialog.close();
        });
    };

    openDialog(deleteDialog);
}

async function deleteCalendar(calendar, moveTo) {
    await api.calendars.remove(calendar.id, moveTo);
    await reloadAll();
    toast(`"${calendar.name}" takvimi silindi`);
}

// ---------- Kategoriler ----------

const categoryForm = setupForm("categoryDialog", "categoryColor");

export const editCategory = (category) =>
    openForm(categoryForm, category ? "Kategoriyi düzenle" : "Yeni kategori",
        category ?? { colorHex: nextColor(state.categories) },
        (values) => category
            ? api.categories.update(category.id, values)
            : api.categories.create(values));

export async function removeCategory(category) {
    const isConfirmed = await confirm({
        title: "Kategoriyi sil",
        text: category.eventCount > 0
            ? `"${category.name}" silinecek. Bu kategorideki ${category.eventCount} etkinlik silinmez, kategorisiz kalır.`
            : `"${category.name}" kategorisi silinsin mi?`,
        action: "Kategoriyi sil"
    });

    if (!isConfirmed) return;

    try {
        await api.categories.remove(category.id);
        await reloadAll();
        toast(`"${category.name}" kategorisi silindi`);
    } catch (error) {
        toast(error.message, { isError: true });
    }
}

// ---------- Ayarlar ----------

const settingsDialog = document.getElementById("settingsDialog");
const settingsForm = settingsDialog.querySelector("form");
const testButton = settingsForm.querySelector("[data-test-notification]");
const notifyNote = settingsForm.querySelector("[data-notify-note]");

fillReminderSelect(settingsForm.elements.defaultReminder, false);
fillReminderSelect(settingsForm.elements.defaultAllDayReminder, true);

function updateNotifyFields() {
    const status = permission();

    settingsForm.elements.notify.checked = canNotify();
    settingsForm.elements.notify.disabled = status === "denied" || status === "unsupported";
    testButton.hidden = !canNotify();
    notifyNote.textContent = status === "denied" ? "Tarayıcı bu sitenin bildirimlerini engelliyor."
        : status === "unsupported" ? "Bu tarayıcı masaüstü bildirimi göstermiyor."
            : "Takvim+ bir sekmede açıkken çalışır.";
}

testButton.addEventListener("click", sendTestNotification);

export function openSettings() {
    for (const input of settingsForm.querySelectorAll("[name]")) {
        const value = prefs[input.name];

        if (input.type === "radio") input.checked = input.value === value;
        else if (input.type === "checkbox") input.checked = value;
        else input.value = value ?? "none";
    }

    updateNotifyFields();
    openDialog(settingsDialog);
}

// Ayarlar seçildiği anda uygulanır; arkadaki takvimde sonucu görünür
settingsForm.addEventListener("change", async ({ target }) => {
    // Bildirimi açmak tarayıcının iznini de gerektirir
    if (target.name === "notify" && target.checked) {
        await enableNotifications();
        return updateNotifyFields();
    }

    const value = target.type === "checkbox" ? target.checked
        : target.tagName !== "SELECT" ? target.value
            : target.value === "none" ? null : Number(target.value);

    setPrefs({ [target.name]: value });
    if (target.name === "notify") updateNotifyFields();
});

export const openShortcuts = () =>
    openDialog(document.getElementById("shortcutsDialog"));
