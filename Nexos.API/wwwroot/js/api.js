const ACCESS_TOKEN_KEY = "nexos.access-token";
const EXPIRATION_KEY = "nexos.access-token-expires-at";

let accessToken = null;
const ledgerUpdates = typeof BroadcastChannel === "function" ? new BroadcastChannel("nexos.financial-updates") : null;
const notifyLedgerChange = () => window.dispatchEvent(new Event("nexos:financial-change"));
const notifyEventsChange = () => window.dispatchEvent(new Event("nexos:events-change"));
if (ledgerUpdates) ledgerUpdates.onmessage = event => {
    if (event.data === "events") notifyEventsChange();
    else if (event.data === "changed") notifyLedgerChange();
};

export function restoreSession() {
    const storedToken = sessionStorage.getItem(ACCESS_TOKEN_KEY);
    const storedExpiration = sessionStorage.getItem(EXPIRATION_KEY);
    const expiresAt = storedExpiration ? Date.parse(storedExpiration) : Number.NaN;

    if (!storedToken || !Number.isFinite(expiresAt) || expiresAt <= Date.now()) {
        clearSession();
        return false;
    }

    accessToken = storedToken;
    return true;
}

export function clearSession() {
    accessToken = null;
    sessionStorage.removeItem(ACCESS_TOKEN_KEY);
    sessionStorage.removeItem(EXPIRATION_KEY);
}

function saveSession(login) {
    accessToken = login.accessToken;
    sessionStorage.setItem(ACCESS_TOKEN_KEY, login.accessToken);
    sessionStorage.setItem(EXPIRATION_KEY, login.expiresAt);
}

async function request(path, { method = "GET", body, anonymous = false } = {}) {
    const headers = new Headers({ Accept: "application/json" });
    const options = { method, headers };

    if (body !== undefined) {
        headers.set("Content-Type", "application/json");
        options.body = JSON.stringify(body);
    }

    if (!anonymous && accessToken) {
        headers.set("Authorization", `Bearer ${accessToken}`);
    }

    const requestToken = accessToken;
    const response = await fetch(path, options);
    if (response.status === 401 && !anonymous && requestToken && accessToken === requestToken) {
        clearSession();
        window.dispatchEvent(new Event("nexos:session-expired"));
    }
    const responseText = response.status === 204 ? "" : await response.text();
    let responseBody = null;

    if (responseText) {
        try {
            responseBody = JSON.parse(responseText);
        } catch {
            throw new Error("A API retornou uma resposta inválida.");
        }
    }

    if (!response.ok) {
        throw new Error(getErrorMessage(responseBody, response.status));
    }

    if (method !== "GET" && /^\/api\/(?:expenses|incomes|recurring-expenses|groups\/[^/]+\/(?:categories|financial-settings))(?:\/|$)/.test(path)) {
        notifyLedgerChange();
        ledgerUpdates?.postMessage("changed");
    } else if (method !== "GET" && /^\/api\/events(?:\/|$)/.test(path)) {
        notifyEventsChange();
        ledgerUpdates?.postMessage("events");
    }
    return responseBody;
}

function getErrorMessage(body, status) {
    if (body && typeof body === "object") {
        const validationMessages = body.errors
            ? Object.values(body.errors).flat().filter(Boolean)
            : [];
        const summary = body.detail || body.title;

        if (summary && validationMessages.length > 0) {
            return `${summary} ${validationMessages.join(" ")}`;
        }

        if (summary) {
            return summary;
        }

        if (validationMessages.length > 0) {
            return validationMessages.join(" ");
        }
    }

    if (typeof body === "string" && body.trim()) {
        return body;
    }

    return `A solicitação falhou (HTTP ${status}).`;
}

function segment(value) {
    return encodeURIComponent(value);
}

export const api = {
    auth: {
        async login(credentials) {
            const login = await request("/api/auth/login", {
                method: "POST",
                body: credentials,
                anonymous: true
            });
            saveSession(login);
            return login;
        },
        register(requestBody) {
            return request("/api/auth/register", {
                method: "POST",
                body: requestBody,
                anonymous: true
            });
        },
        me() {
            return request("/api/auth/me");
        }
    },
    groups: {
        list() {
            return request("/api/groups");
        },
        get(groupId) {
            return request(`/api/groups/${segment(groupId)}`);
        },
        members(groupId) {
            return request(`/api/groups/${segment(groupId)}/members`);
        },
        create(requestBody) {
            return request("/api/groups", { method: "POST", body: requestBody });
        },
        createInvitation(groupId) {
            return request(`/api/groups/${segment(groupId)}/invite`, { method: "POST" });
        },
        join(code) {
            return request("/api/groups/join", { method: "POST", body: { code } });
        },
        updateFinancialSettings(groupId, requestBody) {
            return request(`/api/groups/${segment(groupId)}/financial-settings`, {
                method: "PUT",
                body: requestBody
            });
        }
    },
    categories: {
        list(groupId) {
            return request(`/api/groups/${segment(groupId)}/categories`);
        },
        create(groupId, body) {
            return request(`/api/groups/${segment(groupId)}/categories`, { method: "POST", body });
        },
        update(groupId, categoryId, body) {
            return request(`/api/groups/${segment(groupId)}/categories/${segment(categoryId)}`, {
                method: "PUT", body
            });
        },
        delete(groupId, categoryId) {
            return request(`/api/groups/${segment(groupId)}/categories/${segment(categoryId)}`, {
                method: "DELETE"
            });
        }
    },
    dashboard: {
        get(groupId, months) {
            return request(
                `/api/dashboard/${segment(groupId)}?months=${segment(months)}`);
        }
    },
    expenses: {
        list() {
            return request("/api/expenses");
        },
        create(requestBody) {
            return request("/api/expenses", { method: "POST", body: requestBody });
        },
        update(expenseId, requestBody) {
            return request(`/api/expenses/${segment(expenseId)}`, {
                method: "PUT",
                body: requestBody
            });
        },
        delete(expenseId) {
            return request(`/api/expenses/${segment(expenseId)}`, { method: "DELETE" });
        }
    },
    incomes: {
        list() {
            return request("/api/incomes");
        },
        create(requestBody) {
            return request("/api/incomes", { method: "POST", body: requestBody });
        },
        update(incomeId, requestBody) {
            return request(`/api/incomes/${segment(incomeId)}`, {
                method: "PUT",
                body: requestBody
            });
        },
        delete(incomeId) {
            return request(`/api/incomes/${segment(incomeId)}`, { method: "DELETE" });
        },
        realizations(incomeId) {
            return request(`/api/incomes/${segment(incomeId)}/realizations`);
        },
        registerRealization(incomeId, requestBody) {
            return request(`/api/incomes/${segment(incomeId)}/realizations`, {
                method: "POST",
                body: requestBody
            });
        }
    },
    recurringExpenses: {
        list() {
            return request("/api/recurring-expenses");
        },
        create(requestBody) {
            return request("/api/recurring-expenses", {
                method: "POST",
                body: requestBody
            });
        },
        update(expenseId, requestBody) {
            return request(`/api/recurring-expenses/${segment(expenseId)}`, {
                method: "PUT",
                body: requestBody
            });
        },
        delete(expenseId) {
            return request(`/api/recurring-expenses/${segment(expenseId)}`, {
                method: "DELETE"
            });
        }
    },
    events: {
        list() {
            return request("/api/events");
        },
        upcoming(groupId) {
            return request(`/api/events/upcoming/${segment(groupId)}`);
        },
        create(requestBody) {
            return request("/api/events", { method: "POST", body: requestBody });
        },
        update(eventId, requestBody) {
            return request(`/api/events/${segment(eventId)}`, {
                method: "PUT",
                body: requestBody
            });
        },
        delete(eventId) {
            return request(`/api/events/${segment(eventId)}`, { method: "DELETE" });
        }
    },
    financial: {
        report(groupId, body) {
            return request(`/api/groups/${segment(groupId)}/financial-report`, { method: "POST", body });
        },
        projection(groupId, months) {
            return request(
                `/api/financial-projection/${segment(groupId)}?months=${segment(months)}`);
        }
    }
};
