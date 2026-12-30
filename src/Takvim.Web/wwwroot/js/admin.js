// Yönetici paneli. Sayfalar sunucuda hazırlanır; burada yalnızca onay
// pencereleri, kendiliğinden gönderilen filtreler, kopyalama düğmesi ve
// renk seçici vardır.

import { colorPicker, confirm } from "./calendar/ui.js";

// Telefonda bölümler yana kayar; açık olan görünür olsun
document.querySelector('.admin-nav [aria-current="page"]')
    ?.scrollIntoView({ block: "nearest", inline: "center" });

// ---------- Onay isteyen formlar ----------

for (const form of document.querySelectorAll("form[data-confirm]")) {
    form.addEventListener("submit", async (e) => {
        if (form.dataset.isConfirmed) return;

        e.preventDefault();

        const isConfirmed = await confirm({
            title: form.dataset.confirm,
            text: form.dataset.confirmText,
            action: form.dataset.confirmAction,
            isDanger: form.dataset.confirmSafe === undefined
        });

        if (!isConfirmed) return;

        form.dataset.isConfirmed = "1";
        form.requestSubmit();
    });
}

// ---------- Filtreler ----------

for (const select of document.querySelectorAll("[data-auto-submit]")) {
    select.addEventListener("change", () => select.form.requestSubmit());
}

// ---------- Kopyalama ----------

for (const button of document.querySelectorAll("[data-copy]")) {
    const input = document.getElementById(button.dataset.copy);

    button.addEventListener("click", async () => {
        input.select();

        try {
            await navigator.clipboard.writeText(input.value);
            button.querySelector("span").textContent = "Kopyalandı";
        } catch {
            // Pano yalnızca HTTPS'te ve localhost'ta açıktır; metin seçili kalır
            button.querySelector("span").textContent = "Ctrl + C ile kopyala";
        }
    });
}

// ---------- Renk seçici ----------

for (const container of document.querySelectorAll("[data-color-picker]")) {
    const input = document.getElementById(container.dataset.colorPicker);
    const picker = colorPicker("swatch", {
        value: input.value.toUpperCase(),
        onChange: (color) => { input.value = color; }
    });

    container.replaceWith(picker.el);
}
