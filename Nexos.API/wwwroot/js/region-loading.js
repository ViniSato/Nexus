const pending = new Map();

export function stopRegionLoad(region) {
    pending.get(region)?.();
}

export async function whileUpdating(region, label, request) {
    const visible = region.classList.contains("region-updating");
    stopRegionLoad(region);
    const indicator = document.createElement("span");
    indicator.className = "region-progress";
    indicator.setAttribute("role", "status");
    indicator.textContent = label;
    region.setAttribute("aria-busy", "true");
    const show = () => {
        region.classList.add("region-updating");
        region.prepend(indicator);
    };
    const timer = visible ? null : setTimeout(show, 120);
    if (visible) show();
    const finish = () => {
        if (pending.get(region) !== finish) return;
        clearTimeout(timer);
        indicator.remove();
        region.classList.remove("region-updating");
        region.removeAttribute("aria-busy");
        pending.delete(region);
    };
    pending.set(region, finish);
    try {
        return await request;
    } finally {
        finish();
    }
}

export function clearRegionLoads() {
    for (const finish of pending.values()) finish();
}

export function showLoadError(region, message, error, retry) {
    const notice = document.createElement("div");
    notice.className = "alert alert-danger mb-0";
    const text = document.createElement("p");
    text.className = "mb-2";
    text.setAttribute("role", "alert");
    text.textContent = `${message} ${error.message}`;
    const button = document.createElement("button");
    button.type = "button";
    button.className = "btn btn-sm btn-outline-danger";
    button.textContent = "Tentar novamente";
    button.addEventListener("click", () => {
        notice.remove();
        retry();
    }, { once: true });
    notice.append(text, button);
    region.replaceChildren(notice);
}
