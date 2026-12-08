// Small progressive enhancements. Every page also works without JavaScript.

// Confirm before destructive or decisive actions: <form data-confirm="...">.
document.addEventListener("submit", (event) => {
    const form = event.target;
    if (form.dataset.confirm && !window.confirm(form.dataset.confirm)) {
        event.preventDefault();
        return;
    }
    // Show progress on the clicked button and stop double submits.
    const button = event.submitter;
    if (button?.dataset.busy) {
        setTimeout(() => {
            button.disabled = true;
            button.textContent = button.dataset.busy;
        });
    }
});

// Filter forms apply as you type (after a pause) and when a select changes.
for (const form of document.querySelectorAll("form[data-filter]")) {
    let timer;
    const submit = () => {
        sessionStorage.setItem("refocus-search", "1");
        form.requestSubmit();
    };
    form.addEventListener("input", (event) => {
        if (event.target.type !== "search") return;
        clearTimeout(timer);
        timer = setTimeout(submit, 400);
    });
    form.addEventListener("change", (event) => {
        if (event.target.tagName === "SELECT") form.requestSubmit();
    });
    // Drop empty values so the URL stays readable.
    form.addEventListener("formdata", (event) => {
        for (const [key, value] of [...event.formData.entries()]) if (value === "") event.formData.delete(key);
    });
}
if (sessionStorage.getItem("refocus-search")) {
    sessionStorage.removeItem("refocus-search");
    const search = document.querySelector("form[data-filter] input[type=search]");
    if (search) {
        search.focus();
        search.setSelectionRange(search.value.length, search.value.length);
    }
}

// Dialogs: Escape or a click on the backdrop closes them.
const overlay = document.querySelector(".overlay[data-close-url]");
if (overlay) {
    const close = () => (location.href = overlay.dataset.closeUrl);
    document.addEventListener("keydown", (event) => event.key === "Escape" && close());
    overlay.addEventListener("mousedown", (event) => event.target === overlay && close());
}

// Live updates: the server forwards the API's order events. Pages marked data-live reload their content in place.
const status = document.querySelector("[data-live-status]");
if (status) {
    const text = status.querySelector("[data-live-text]");
    const show = (state) => {
        status.classList.toggle("is-on", state === "connected");
        text.textContent = state === "connected" ? "Live connected" : state === "connecting" ? "Live connecting" : "Live offline";
    };
    const events = new EventSource("/live");
    events.addEventListener("status", (event) => show(event.data));
    events.addEventListener("error", () => show(events.readyState === EventSource.CLOSED ? "offline" : "connecting"));

    let pending;
    events.addEventListener("order", () => {
        clearTimeout(pending);
        pending = setTimeout(refresh, 300);
    });

    async function refresh() {
        const main = document.querySelector("main[data-live]");
        const typing = document.activeElement?.matches("input, textarea, select");
        if (!main || document.querySelector(".overlay") || typing) return;
        const response = await fetch(location.href, { headers: { Accept: "text/html" } });
        if (!response.ok || response.redirected) return;
        const next = new DOMParser().parseFromString(await response.text(), "text/html");
        const content = next.querySelector("main[data-live]");
        if (content) main.innerHTML = content.innerHTML;
        // The cart badge in the sidebar may have changed too.
        const nav = next.querySelector(".sidebar");
        if (nav) document.querySelector(".sidebar").innerHTML = nav.innerHTML;
    }
}
