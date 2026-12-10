const ACCESS_TOKEN_KEY = "nexos.access-token";
const EXPIRATION_KEY = "nexos.access-token-expires-at";

let accessToken = null;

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

    const response = await fetch(path, options);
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
        if (response.status === 401 && !anonymous) {
            clearSession();
            window.dispatchEvent(new Event("nexos:session-expired"));
        }

        throw new Error(getErrorMessage(responseBody, response.status));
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
        projection(groupId, months) {
            return request(
                `/api/financial-projection/${segment(groupId)}?months=${segment(months)}`);
        }
    }
};
