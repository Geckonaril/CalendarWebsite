// API istemcisi. İstekler Takvim.Web'deki ApiProxyController üzerinden
// Takvim.Api'ye gider; adresler Swagger'da görünenlerle aynıdır.

const FALLBACK_ERROR = "İşlem tamamlanamadı. Biraz sonra tekrar dene.";
const TIMEOUT = 20000; // sunucu kendi içinde 15 saniye bekler

class ApiError extends Error {
    constructor(message, { status = 0, fields = {} } = {}) {
        super(message);
        this.status = status; // 0: sunucuya hiç ulaşılamadı
        this.fields = fields; // { alanAdı: "mesaj" }
    }

    /** Geçici sorun: aynı istek biraz sonra başarılı olabilir. */
    get isConnection() {
        return [0, 502, 503, 504].includes(this.status);
    }
}

async function request(method, path, { query, body, keepalive } = {}) {
    const url = new URL(`/api/${path}`, location.origin);

    for (const [key, value] of Object.entries(query ?? {})) {
        // Diziler aynı adla birden çok kez yazılır: calendarId=1&calendarId=2
        for (const item of [value].flat()) {
            if (item == null) continue;
            url.searchParams.append(key, item instanceof Date ? item.toISOString() : item);
        }
    }

    const headers = { Accept: "application/json" };

    if (method !== "GET") {
        headers.RequestVerificationToken =
            document.querySelector('input[name="__RequestVerificationToken"]').value;
    }

    if (body) headers["Content-Type"] = "application/json";

    let response;

    try {
        response = await fetch(url, {
            method, headers, keepalive,
            body: body && JSON.stringify(body),
            signal: AbortSignal.timeout(TIMEOUT)
        });
    } catch (error) {
        if (error.name !== "TimeoutError") throw new ApiError("Sunucuya ulaşılamıyor.");

        throw new ApiError(method === "GET"
            ? "Sunucu zamanında yanıt vermedi."
            : "Sunucu zamanında yanıt vermedi. Değişiklik kaydedilmiş olabilir, takvimi kontrol et.",
            { status: 504 });
    }

    if (response.status === 401) {
        // Oturum bitti: nedeni gösterilir, girişten sonra aynı görünüme dönülür
        const problem = await response.json().catch(() => null);
        location.href = `/Account/Login?${new URLSearchParams({
            ReturnUrl: location.pathname + location.search,
            reason: problem?.reason ?? "expired"
        })}`;
        return new Promise(() => { });
    }

    if (response.status === 204) return null;

    const data = await response.json().catch(() => null);

    if (!response.ok) throw toError(response.status, data);

    // Bağlantı yanıtın ortasında koptuysa gövde okunamaz
    if (data === null) throw new ApiError("Sunucunun yanıtı yarıda kesildi.");

    return data;
}

function toError(status, data) {
    if (status >= 500 && status !== 503 && status !== 504) {
        return new ApiError(FALLBACK_ERROR, { status });
    }

    // ValidationProblemDetails: { errors: { "Title": ["..."] } }
    const fields = Object.fromEntries(
        Object.entries(data?.errors ?? {}).map(([name, messages]) =>
            [name.charAt(0).toLowerCase() + name.slice(1), messages[0]]));

    return new ApiError(
        Object.values(fields)[0] ?? data?.title ?? FALLBACK_ERROR, { status, fields });
}

// Tekrarlanan etkinliklerde değişikliğin kapsamı ve ilgili tekrar
const occurrenceQuery = (ev, scope) =>
    scope ? { scope, occurrence: ev.occurrenceStartUtc } : undefined;

export const api = {
    events: {
        list: (from, to) => request("GET", "events", { query: { from, to } }),
        search: (query) => request("GET", "events/search", { query }),
        create: (body) => request("POST", "events", { body }),
        update: (ev, body, scope) =>
            request("PUT", `events/${ev.id}`, { body, query: occurrenceQuery(ev, scope) }),
        remove: (ev, scope, keepalive) =>
            request("DELETE", `events/${ev.id}`, { query: occurrenceQuery(ev, scope), keepalive })
    },
    calendars: {
        list: () => request("GET", "calendars"),
        create: (body) => request("POST", "calendars", { body }),
        update: (id, body) => request("PUT", `calendars/${id}`, { body }),
        remove: (id, moveTo) => request("DELETE", `calendars/${id}`, { query: { moveTo } })
    },
    categories: {
        list: () => request("GET", "categories"),
        create: (body) => request("POST", "categories", { body }),
        update: (id, body) => request("PUT", `categories/${id}`, { body }),
        remove: (id) => request("DELETE", `categories/${id}`)
    },
    reminders: {
        list: (from, to) => request("GET", "reminders", { query: { from, to } }),
        update: (id, body) => request("PUT", `reminders/${id}`, { body })
    },
    announcements: {
        list: () => request("GET", "announcements")
    },
    holidays: {
        list: (from, to) => request("GET", "holidays", { query: { from, to } })
    }
};
