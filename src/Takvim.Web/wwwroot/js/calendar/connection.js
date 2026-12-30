// Yükleme hataları ve bağlantının geri gelmesi. Bağlantı koparsa takvim son
// yüklenen hâliyle kalır ve artan aralıklarla kendiliğinden yeniden denenir.

import { changed, state } from "./state.js";
import { toast } from "./ui.js";

const DELAYS = [2, 5, 10, 20, 30]; // saniye; sonuncusu yinelenir

const failures = new Map(); // yüklenemeyen bölüm → hata
let retry = () => { };
let attempt = 0;
let timer = 0;

/**
 * Bir bölümün ("lists", "view") yükleme sonucunu bildirir. Bölümler ayrı
 * tutulur: biri başarılı olunca diğerinin hatası ekrandan silinmemelidir.
 */
export function reportLoad(source, error = null) {
    const wasLost = isLost();

    if (error) failures.set(source, error);
    else failures.delete(source);

    if (isLost()) state.error = "Sunucuya ulaşılamıyor, yeniden bağlanılıyor…";
    else state.error = failures.values().next().value?.message ?? null;

    if (isLost()) schedule();
    else if (wasLost) {
        attempt = 0;
        clearTimeout(timer);
        toast("Bağlantı yeniden kuruldu");
    }

    changed();
}

const isLost = () => [...failures.values()].some((error) => error.isConnection);

function schedule() {
    clearTimeout(timer);
    timer = setTimeout(() => {
        attempt++;
        retry();
    }, DELAYS[Math.min(attempt, DELAYS.length - 1)] * 1000);
}

/** onRetry bütün verileri yeniden yükler. */
export function initConnection(onRetry) {
    retry = onRetry;

    // Cihazın interneti geldiyse sıradaki deneme beklenmez
    addEventListener("online", () => { if (isLost()) retry(); });
}
