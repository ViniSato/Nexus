import { api, clearSession, restoreSession } from "./api.js";
import { clearReports, loadReport } from "./financial-reports.js";
import { clearRegionLoads, showLoadError, whileUpdating } from "./region-loading.js";
import {
    badge, entryOwnerLabel, fillEntryChoices, readEntryChoices, readOpeningBalances,
    selectEntryChoices, showOpeningBalances, updateOpeningTotal
} from "./financial-fields.js";

const state = {
    user: null,
    groups: [],
    expenses: [],
    incomes: [],
    recurringExpenses: [],
    entryMembers: [],
    categories: [],
    selectedGroupId: null,
    activePage: "dashboard",
    editingExpenseId: null,
    editingIncomeId: null,
    editingRecurringExpenseId: null,
    editingEventId: null,
    realizationIncome: null
};

const pageTitles = {
    dashboard: "Dashboard",
    expenses: "Despesas",
    incomes: "Receitas",
    projection: "Projeção financeira",
    events: "Agenda",
    categories: "Categorias",
    groups: "Gerenciar grupo",
    members: "Membros"
};

const recurrenceLabels = {
    Monthly: "Mensal",
    Quarterly: "Trimestral",
    Yearly: "Anual"
};

const currency = new Intl.NumberFormat("pt-BR", {
    style: "currency",
    currency: "BRL"
});

const byId = id => document.getElementById(id);
const authShell = byId("auth-shell");
const appShell = byId("app-shell");
const authStatus = byId("auth-status");
const appStatus = byId("app-status");
const viewProgress = byId("view-progress");
const activeGroupSelect = byId("active-group");
const realizationDialog = byId("realization-dialog");
let viewVersion = 0;
let dataLoadVersion = 0;
let receiptVersion = 0;
let upcomingVersion = 0;
let loadingSection = null;
let progressTimer;

const entryTypes = {
    expense: { list: "expenses", body: "expenses-rows", columns: 8, render: renderExpensesTable, reset: resetExpenseForm },
    income: { list: "incomes", body: "incomes-rows", columns: 7, render: renderIncomesTable, reset: resetIncomeForm }
};

byId("login-tab").addEventListener("click", () => selectAuthView("login"));
byId("register-tab").addEventListener("click", () => selectAuthView("register"));
byId("login-form").addEventListener("submit", handleLogin);
byId("register-form").addEventListener("submit", handleRegistration);
byId("register-password").addEventListener("invalid", event => {
    const field = event.currentTarget;
    if (field.validity.patternMismatch || field.validity.tooShort) {
        field.setCustomValidity(byId("register-password-help").textContent);
    }
});
byId("register-password").addEventListener("input", event => event.currentTarget.setCustomValidity(""));
byId("session-retry").addEventListener("click", () => openSession());
byId("session-logout").addEventListener("click", signOut);
byId("logout-button").addEventListener("click", signOut);
byId("menu-button").addEventListener("click", toggleSidebar);
byId("realization-close").addEventListener("click", () => realizationDialog.close());
byId("realization-form").addEventListener("submit", handleIncomeRealization);
byId("expense-form").addEventListener("submit", handleExpenseSubmit);
byId("expense-frequency").addEventListener("change", syncExpenseRecurrenceFields);
byId("expense-date").addEventListener("input", updateExpenseDueDay);
byId("expense-due-day").addEventListener("input", event => {
    event.currentTarget.dataset.userSet = "true";
});
byId("income-form").addEventListener("submit", handleIncomeSubmit);
byId("event-form").addEventListener("submit", handleEventSubmit);
byId("group-create-form").addEventListener("submit", handleGroupCreate);
byId("group-join-form").addEventListener("submit", handleGroupJoin);
byId("financial-settings-form").addEventListener("submit", handleFinancialSettings);
byId("financial-settings-form").addEventListener("input", updateOpeningTotal);
byId("category-form").addEventListener("submit", handleCategorySubmit);
byId("category-cancel").addEventListener("click", resetCategoryForm);
byId("members-refresh").addEventListener("click", () => refreshActivePage());
byId("invite-button").addEventListener("click", handleInvitationCreate);
byId("expense-cancel").addEventListener("click", resetExpenseForm);
byId("income-cancel").addEventListener("click", resetIncomeForm);
byId("event-cancel").addEventListener("click", resetEventForm);
activeGroupSelect.addEventListener("change", handleGroupSelection);

document.querySelectorAll(".sidebar-nav [data-page]").forEach(button => {
    button.addEventListener("click", () => navigateTo(button.dataset.page));
});

document.querySelectorAll("[data-open-page]").forEach(button => {
    button.addEventListener("click", () => navigateTo(button.dataset.openPage));
});

document.addEventListener("click", event => {
    if (event.target === realizationDialog) {
        realizationDialog.close();
    }
});

window.addEventListener("nexos:session-expired", () => {
    signOut();
    setStatus(authStatus, "Sua sessão expirou. Entre novamente.", "warning");
});

clearEntryData();
resetEventForm();
initializeApplication();

async function initializeApplication() {
    if (!restoreSession()) {
        selectAuthView("login");
        return;
    }

    await openSession();
}

function selectAuthView(view) {
    const showRegister = view === "register";
    byId("auth-tabs").hidden = view === "session";
    byId("session-view").hidden = view !== "session";
    byId("login-view").hidden = view !== "login";
    byId("register-view").hidden = !showRegister;
    byId("login-tab").setAttribute("aria-selected", String(!showRegister));
    byId("register-tab").setAttribute("aria-selected", String(showRegister));
    setStatus(authStatus, "");
}

async function handleLogin(event) {
    event.preventDefault();
    const form = event.currentTarget;
    setFormBusy(form, true);
    byId("auth-tabs").inert = true;
    setStatus(authStatus, "Entrando...", "loading");

    try {
        await api.auth.login({
            email: byId("login-email").value.trim(),
            password: byId("login-password").value
        });
        byId("login-password").value = "";
    } catch (error) {
        setStatus(authStatus, error.message, "danger");
        return;
    } finally {
        setFormBusy(form, false);
        byId("auth-tabs").inert = false;
    }
    await openSession();
}

async function handleRegistration(event) {
    event.preventDefault();
    const form = event.currentTarget;
    setFormBusy(form, true);
    byId("auth-tabs").inert = true;
    setStatus(authStatus, "Criando sua conta...", "loading");

    const credentials = {
        name: byId("register-name").value.trim(),
        email: byId("register-email").value.trim(),
        password: byId("register-password").value
    };

    let created = false;
    try {
        await api.auth.register(credentials);
        created = true;
        byId("register-password").value = "";
        await api.auth.login({
            email: credentials.email,
            password: credentials.password
        });
    } catch (error) {
        if (created) {
            selectAuthView("login");
            byId("login-email").value = credentials.email;
            setStatus(authStatus, `Sua conta foi criada. A entrada automática falhou: ${error.message} Entre com seu e-mail e senha.`, "warning");
        } else {
            setStatus(authStatus, error.message, "danger");
        }
        return;
    } finally {
        setFormBusy(form, false);
        byId("auth-tabs").inert = false;
    }
    await openSession(true);
}

async function openSession(created = false) {
    const version = viewVersion;
    selectAuthView("session");
    byId("session-retry").hidden = true;
    const prefix = created ? "Conta criada. " : "";
    let step = "seu perfil";
    setStatus(authStatus, `${prefix}Carregando sua conta...`, "loading");
    try {
        const user = await api.auth.me();
        if (version !== viewVersion) return;
        state.user = user;
        step = "seus grupos";
        if (!await loadGroups()) return;
    } catch (error) {
        // A 401 or an explicit logout already reset the session and selected the login form.
        if (version !== viewVersion) return;
        setStatus(authStatus, `${prefix}Não foi possível carregar ${step}. ${error.message} Você pode tentar novamente sem refazer o login.`, "danger");
        byId("session-retry").hidden = false;
        return;
    }
    authShell.hidden = true;
    appShell.hidden = false;
    byId("signed-in-user").textContent = state.user.name;

    const firstPage = state.groups.length > 0 ? "dashboard" : "groups";
    await navigateTo(firstPage);
}

function signOut() {
    clearSession();
    state.user = null;
    state.groups = [];
    state.selectedGroupId = null;
    clearPageData();
    activeGroupSelect.replaceChildren();
    byId("signed-in-user").textContent = "";
    byId("group-join-form").reset();
    byId("group-create-form").reset();
    appShell.hidden = true;
    authShell.hidden = false;
    byId("login-form").reset();
    byId("register-form").reset();
    selectAuthView("login");
}

function toggleSidebar() {
    const isOpen = appShell.classList.toggle("sidebar-open");
    byId("menu-button").setAttribute("aria-expanded", String(isOpen));
}

async function loadGroups(preferredGroupId = state.selectedGroupId) {
    const current = currentView();
    const groups = await api.groups.list();
    if (!current()) return false;
    const oldGroupId = state.selectedGroupId;
    state.groups = groups;
    activeGroupSelect.replaceChildren();

    if (state.groups.length === 0) {
        const option = document.createElement("option");
        option.value = "";
        option.textContent = "Nenhum grupo";
        activeGroupSelect.append(option);
        activeGroupSelect.disabled = true;
        state.selectedGroupId = null;
        if (oldGroupId) clearPageData();
        return true;
    }

    activeGroupSelect.disabled = false;
    for (const group of state.groups) {
        const option = document.createElement("option");
        option.value = group.id;
        option.textContent = group.name;
        activeGroupSelect.append(option);
    }

    const selectedGroup = state.groups.find(group => group.id === preferredGroupId)
        || state.groups[0];
    state.selectedGroupId = selectedGroup.id;
    activeGroupSelect.value = selectedGroup.id;
    if (selectedGroup.id !== oldGroupId) clearPageData();
    return true;
}

async function handleGroupSelection() {
    state.selectedGroupId = activeGroupSelect.value || null;
    clearPageData();
    await refreshActivePage({ entering: true });
}

function currentView() {
    const version = viewVersion;
    const user = state.user;
    return () => user && user === state.user && version === viewVersion;
}

function currentLoad() {
    const current = currentView();
    const version = ++dataLoadVersion;
    return () => current() && version === dataLoadVersion;
}

async function navigateTo(page) {
    if (!pageTitles[page]) {
        return;
    }

    viewVersion++;
    clearRegionLoads();
    state.activePage = page;
    byId("active-page-title").textContent = pageTitles[page];
    document.querySelectorAll("main section[data-page]").forEach(section => {
        section.hidden = section.dataset.page !== page;
        section.inert = false;
    });
    document.querySelectorAll(".sidebar-nav [data-page]").forEach(button => {
        if (button.dataset.page === page) {
            button.setAttribute("aria-current", "page");
        } else {
            button.removeAttribute("aria-current");
        }
    });
    appShell.classList.remove("sidebar-open");
    byId("menu-button").setAttribute("aria-expanded", "false");
    setStatus(appStatus, "");
    await refreshActivePage({ entering: true });
}

function stopViewLoading() {
    clearTimeout(progressTimer);
    loadingSection?.removeAttribute("aria-busy");
    loadingSection = null;
    viewProgress.replaceChildren();
}

function startViewLoading(page) {
    const alreadyVisible = viewProgress.hasChildNodes();
    stopViewLoading();
    loadingSection = document.querySelector(`main section[data-page="${page}"]`);
    loadingSection.setAttribute("aria-busy", "true");
    const show = () => setStatus(viewProgress, `Carregando: ${pageTitles[page]}…`, "loading");
    if (alreadyVisible) show();
    else progressTimer = setTimeout(show, 120);
}

let refreshVersion = 0;
let reportTimer;
function revalidateReport(event) {
    clearTimeout(reportTimer);
    reportTimer = setTimeout(() => {
        if (document.hidden || !state.user || !state.selectedGroupId || !["dashboard", "projection"].includes(state.activePage)) return;
        if (event?.type === "nexos:financial-change") refreshReport(true);
        else refreshActivePage({ background: true });
    }, 150);
}
window.addEventListener("nexos:financial-change", revalidateReport);
window.addEventListener("nexos:events-change", () => {
    if (!document.hidden && state.user && state.selectedGroupId && state.activePage === "dashboard")
        loadUpcomingEvents();
});
document.addEventListener("visibilitychange", revalidateReport);
window.setInterval(revalidateReport, 60000);

async function refreshActivePage({ entering = false, background = false } = {}) {
    if (background && loadingSection) return;
    const version = ++refreshVersion;
    const groupId = state.selectedGroupId;
    const page = state.activePage;
    const current = () => version === refreshVersion && groupId === state.selectedGroupId && page === state.activePage;
    if (state.activePage !== "groups" && !state.selectedGroupId) {
        stopViewLoading();
        setStatus(appStatus, "Crie um grupo ou entre com um código de convite para começar.", "info");
        return;
    }

    if (!background) {
        setStatus(appStatus, "");
        if (entering && page !== "dashboard" && page !== "projection") startViewLoading(page);
        else stopViewLoading();
    }
    try {
        const loaders = {
            dashboard: () => Promise.all([refreshReport(background), loadUpcomingEvents(background)]),
            expenses: loadExpensesPage,
            incomes: loadIncomesPage,
            projection: () => refreshReport(background),
            events: loadEventsPage,
            categories: loadCategoriesPage,
            groups: loadGroupManagementPage,
            members: loadGroupMembersPage
        };
        await loaders[state.activePage]();
        if (current()) setStatus(appStatus, "");
    } catch (error) {
        if (current()) setStatus(appStatus, error.message, "danger");
    } finally {
        if (!background && current()) stopViewLoading();
    }
}

function refreshReport(background = false) {
    return loadReport(state.selectedGroupId, state.activePage === "projection",
        () => refreshReport(), currentView(), background);
}

async function loadUpcomingEvents(background = false) {
    const list = byId("dashboard-upcoming");
    if (background && list.getAttribute("aria-busy") === "true") return;
    const view = currentView();
    const version = ++upcomingVersion;
    const current = () => view() && version === upcomingVersion;
    try {
        const events = await whileUpdating(list, "Atualizando próximos compromissos…",
            api.events.upcoming(state.selectedGroupId));
        if (current()) renderUpcomingEvents(events, list);
    } catch (error) {
        if (current()) showLoadError(list, "Não foi possível carregar os próximos compromissos.", error,
            () => loadUpcomingEvents());
    }
}

function setTableMessage(id, columns, message) {
    const body = byId(id);
    body.replaceChildren();
    appendEmptyRow(body, columns, message);
}

function setControlsDisabled(form, disabled) {
    for (const element of form.elements) element.disabled = disabled;
}

async function loadEntryPage(prefix) {
    const groupId = state.selectedGroupId;
    const current = currentLoad();
    const entry = entryTypes[prefix];
    const form = byId(`${prefix}-form`);
    entry.reset();
    setControlsDisabled(form, true);
    setTableMessage(entry.body, entry.columns, "Carregando lançamentos...");
    try {
        const [items, categories, members, recurring] = await whileUpdating(
            byId(entry.body).closest(".table-responsive"), "Atualizando lançamentos…", Promise.all([
            api[entry.list].list(), api.categories.list(groupId), api.groups.members(groupId),
            prefix === "expense" ? api.recurringExpenses.list() : []
        ]));
        if (!current()) return;
        state[entry.list] = items.filter(item => item.groupId === groupId);
        state.entryMembers = members;
        state.categories = categories;
        fillEntryChoices(prefix, categories, members, state.user.id);
        if (prefix === "expense") {
            state.recurringExpenses = recurring.filter(item => item.groupId === groupId);
            populateRecurringExpenseOptions();
        }
        entry.render();
        if (prefix === "expense") renderRecurringExpensesTable();
        setControlsDisabled(form, false);
        if (byId(`${prefix}-category`).options.length === 1) {
            byId(`${prefix}-submit`).disabled = true;
        }
    } catch (error) {
        if (!current()) return;
        setTableMessage(entry.body, entry.columns, "Não foi possível carregar os lançamentos. Abra esta página novamente para tentar de novo.");
        throw error;
    }
}

function loadExpensesPage() {
    return loadEntryPage("expense");
}

async function updatePageData(operation, reload, message, errorHint = "") {
    const current = currentView();
    const page = document.querySelector(`main section[data-page="${state.activePage}"]`);
    if (!state.selectedGroupId || page.inert) return;
    page.inert = true;
    setStatus(appStatus, "Enviando alteração...", "loading");
    let saved = false;
    try {
        await operation();
        if (!current()) return;
        saved = true;
        await reload();
        if (current()) setStatus(appStatus, message, "success");
    } catch (error) {
        if (current()) {
            const detail = saved ? `${message} Não foi possível atualizar a página: ` : "";
            setStatus(appStatus, `${detail}${error.message}${saved ? "" : errorHint}`, "danger");
        }
    } finally {
        if (current()) page.inert = false;
    }
}

async function handleExpenseSubmit(event) {
    event.preventDefault();
    const id = state.editingExpenseId;
    const choices = readEntryChoices("expense");
    const frequency = byId("expense-frequency").value;
    const isRecurring = Boolean(state.editingRecurringExpenseId || frequency);

    if (isRecurring) {
        const recurringBody = {
            description: byId("expense-description").value.trim(),
            amount: Number(byId("expense-amount").value),
            ...choices,
            dueDay: Number(byId("expense-due-day").value),
            startDate: byId("expense-date").value,
            recurrencePeriod: frequency || state.recurringExpenses.find(
                item => item.id === state.editingRecurringExpenseId)?.recurrencePeriod,
            isActive: state.editingRecurringExpenseId
                ? byId("expense-recurring-active").checked
                : true
        };

        await updatePageData(() => state.editingRecurringExpenseId
            ? api.recurringExpenses.update(state.editingRecurringExpenseId, recurringBody)
            : api.recurringExpenses.create({
                ...recurringBody,
                groupId: state.selectedGroupId
            }),
        loadExpensesPage, "Despesa recorrente salva.");
        return;
    }

    const body = {
        description: byId("expense-description").value.trim(),
        amount: Number(byId("expense-amount").value),
        ...choices,
        date: byId("expense-date").value,
        responsibleUserId: choices.ownerUserId || state.user.id,
        paidDate: byId("expense-paid-date").value || null,
        recurringExpenseId: byId("expense-recurring").value || null
    };

    await updatePageData(() => id ? api.expenses.update(id, body)
        : api.expenses.create({ ...body, groupId: state.selectedGroupId }),
    loadExpensesPage, "Despesa salva.");
}

function populateRecurringExpenseOptions() {
    const select = byId("expense-recurring");
    select.replaceChildren(createOption("", "Nenhuma"));
    for (const item of state.recurringExpenses) {
        select.append(createOption(item.id, `${item.description} · ${entryOwnerLabel(item, state.entryMembers)}`));
    }
}

function appendClassifiedCells(row, item, kind, color) {
    const description = appendCell(row, item.description);
    const type = document.createElement("div");
    type.append(badge(kind, color));
    description.append(type);
    appendCell(row, state.categories.find(category => category.id === item.categoryId)?.name
        || item.category || "Sem categoria");
    appendCell(row, "").append(badge(entryOwnerLabel(item, state.entryMembers),
        item.ownerUserId ? "primary" : "secondary"));
}

function renderExpensesTable() {
    const body = byId("expenses-rows");
    body.replaceChildren();
    if (state.expenses.length === 0) {
        appendEmptyRow(body, 8, "Nenhuma despesa cadastrada para este grupo.");
        return;
    }

    const expenses = [...state.expenses].sort((a, b) =>
        b.date.localeCompare(a.date) || a.description.localeCompare(b.description));
    for (const expense of expenses) {
        const row = document.createElement("tr");
        appendCell(row, formatDate(expense.date));
        appendClassifiedCells(row, expense, "Despesa", "danger");
        const recurringExpense = state.recurringExpenses.find(
            item => item.id === expense.recurringExpenseId);
        appendCell(row, recurringExpense
            ? formatRecurrence(recurringExpense.recurrencePeriod)
            : expense.recurringExpenseId ? "Vinculada" : "Única");
        appendCell(row, currency.format(expense.amount), "text-nowrap");
        appendCell(row, expense.paidDate
            ? `Paga em ${formatDate(expense.paidDate)}`
            : "Em aberto");
        const actions = document.createElement("td");
        actions.className = "text-nowrap";
        actions.append(
            createActionButton("Editar", "btn-outline-primary", () => editExpense(expense)),
            createActionButton("Excluir", "btn-outline-danger", () => deleteExpense(expense))
        );
        row.append(actions);
        body.append(row);
    }
}

function editExpense(expense) {
    state.editingExpenseId = expense.id;
    state.editingRecurringExpenseId = null;
    byId("expense-form-title").textContent = "Editar despesa";
    byId("expense-description").value = expense.description;
    byId("expense-amount").value = expense.amount;
    selectEntryChoices("expense", expense);
    byId("expense-date").value = expense.date;
    byId("expense-paid-date").value = expense.paidDate || "";
    byId("expense-recurring").value = expense.recurringExpenseId || "";
    byId("expense-frequency").value = "";
    syncExpenseRecurrenceFields();
    byId("expense-frequency").disabled = true;
    byId("expense-cancel").hidden = false;
}

async function deleteExpense(expense) {
    if (!window.confirm(`Excluir a despesa "${expense.description}"?`)) {
        return;
    }

    await updatePageData(() => api.expenses.delete(expense.id), loadExpensesPage, "Despesa excluída.");
}

function resetExpenseForm() {
    state.editingExpenseId = null;
    state.editingRecurringExpenseId = null;
    byId("expense-frequency").disabled = false;
    byId("expense-frequency").options[0].disabled = false;
    byId("expense-form").reset();
    byId("expense-frequency").value = "";
    byId("expense-date").value = todayUtc();
    byId("expense-paid-date").max = todayUtc();
    delete byId("expense-due-day").dataset.userSet;
    byId("expense-due-day").value = byId("expense-date").value.slice(-2);
    byId("expense-recurring-active").checked = true;
    byId("expense-cancel").hidden = true;
    syncExpenseRecurrenceFields();
}

function updateExpenseDueDay() {
    const dueDay = byId("expense-due-day");
    const date = byId("expense-date").value;
    if (!dueDay.dataset.userSet && date) {
        dueDay.value = date.slice(-2);
    }
    syncExpenseRecurrenceFields();
}

function syncExpenseRecurrenceFields() {
    const editingExpense = Boolean(state.editingExpenseId);
    const editingRecurring = Boolean(state.editingRecurringExpenseId);
    const isRecurring = editingRecurring || Boolean(byId("expense-frequency").value);
    const paidDateField = byId("expense-paid-date");
    const recurringLink = byId("expense-recurring");

    byId("expense-frequency").disabled = editingExpense;
    byId("expense-frequency").options[0].disabled = editingRecurring;
    byId("expense-date-label").textContent = isRecurring ? "Data de início" : "Data da despesa";
    byId("expense-due-day-field").hidden = !isRecurring;
    byId("expense-due-day").required = isRecurring;
    byId("expense-recurring-active-field").hidden = !editingRecurring;
    byId("expense-paid-date-field").hidden = isRecurring;
    paidDateField.disabled = isRecurring;
    byId("expense-recurring-link-field").hidden = isRecurring;
    recurringLink.disabled = isRecurring;
    byId("expense-frequency-help").textContent = editingExpense
        ? "A periodicidade de uma despesa já registrada não pode ser alterada."
        : editingRecurring
            ? "Esta regra é uma previsão. Registre cada despesa efetiva quando ocorrer e vincule-a a esta previsão."
            : isRecurring
                ? "Será criada somente uma previsão recorrente. Registre cada despesa efetiva quando ocorrer e vincule-a a esta previsão."
            : "Uma despesa única é registrada no histórico. Ao escolher uma frequência, será criada apenas uma previsão recorrente.";
    byId("expense-form-title").textContent = editingRecurring
        ? "Editar despesa recorrente"
        : editingExpense
            ? "Editar despesa"
            : isRecurring ? "Nova despesa recorrente" : "Nova despesa";
    byId("expense-submit").textContent = editingRecurring
        ? "Salvar recorrência"
        : editingExpense
            ? "Salvar alterações"
            : isRecurring ? "Salvar previsão recorrente" : "Salvar despesa";
}

function loadIncomesPage() {
    return loadEntryPage("income");
}

async function handleIncomeSubmit(event) {
    event.preventDefault();
    const id = state.editingIncomeId;
    const body = {
        ...readEntryChoices("income"),
        description: byId("income-description").value.trim(),
        amount: Number(byId("income-amount").value),
        expectedDate: byId("income-date").value,
        recurrencePeriod: byId("income-period").value || null
    };

    await updatePageData(() => id ? api.incomes.update(id, body)
        : api.incomes.create({ ...body, groupId: state.selectedGroupId }),
    loadIncomesPage, "Receita salva.");
}

function renderIncomesTable() {
    const body = byId("incomes-rows");
    body.replaceChildren();
    if (state.incomes.length === 0) {
        appendEmptyRow(body, 7, "Nenhuma receita cadastrada para este grupo.");
        return;
    }

    const incomes = [...state.incomes].sort((a, b) =>
        a.expectedDate.localeCompare(b.expectedDate));
    for (const income of incomes) {
        const row = document.createElement("tr");
        appendCell(row, formatDate(income.expectedDate));
        appendClassifiedCells(row, income, "Receita", "success");
        appendCell(row, formatRecurrence(income.recurrencePeriod));
        appendCell(row, currency.format(income.amount), "text-nowrap");
        const actions = document.createElement("td");
        actions.className = "text-nowrap";
        actions.append(
            createActionButton("Editar", "btn-outline-primary", () => editIncome(income)),
            createActionButton("Recebimentos", "btn-outline-success", () =>
                openRealizations(income)),
            createActionButton("Excluir", "btn-outline-danger", () => deleteIncome(income))
        );
        row.append(actions);
        body.append(row);
    }
}

function editIncome(income) {
    state.editingIncomeId = income.id;
    byId("income-form-title").textContent = "Editar receita";
    byId("income-description").value = income.description;
    byId("income-amount").value = income.amount;
    byId("income-date").value = income.expectedDate;
    byId("income-period").value = income.recurrencePeriod || "";
    selectEntryChoices("income", income);
    byId("income-submit").textContent = "Salvar alterações";
    byId("income-cancel").hidden = false;
}

async function deleteIncome(income) {
    if (!window.confirm(`Excluir a receita "${income.description}"?`)) {
        return;
    }

    await updatePageData(() => api.incomes.delete(income.id), loadIncomesPage, "Receita excluída.");
}

function resetIncomeForm() {
    byId("income-form").reset();
    state.editingIncomeId = null;
    byId("income-date").value = todayUtc();
    byId("income-form-title").textContent = "Nova receita";
    byId("income-submit").textContent = "Salvar receita";
    byId("income-cancel").hidden = true;
}

async function openRealizations(income) {
    const current = currentView();
    const version = ++receiptVersion;
    state.realizationIncome = income;
    byId("realization-income-title").textContent =
        `${income.description} · ${entryOwnerLabel(income, state.entryMembers)}`;
    byId("realization-history").replaceChildren();
    const form = byId("realization-form");
    setControlsDisabled(form, true);
    fillEntryChoices("realization", state.categories, state.entryMembers, state.user.id);
    selectEntryChoices("realization", income);
    byId("realization-occurrence").value = income.expectedDate;
    byId("realization-date").value = todayUtc();
    byId("realization-date").max = todayUtc();
    byId("realization-amount").value = income.amount;
    setStatus(byId("realization-status"), "");
    realizationDialog.showModal();

    try {
        const realizations = await whileUpdating(byId("realization-history"), "Carregando recebimentos…",
            api.incomes.realizations(income.id));
        if (!current() || version !== receiptVersion || !realizationDialog.open) return;
        renderRealizationHistory(realizations);
        const received = !income.recurrencePeriod && realizations.length > 0;
        setControlsDisabled(form, received);
        setStatus(byId("realization-status"), received ? "Esta receita sem recorrência já foi recebida." : "");
    } catch (error) {
        if (current() && version === receiptVersion && realizationDialog.open) {
            setStatus(byId("realization-status"), error.message, "danger");
        }
    }
}

function renderRealizationHistory(realizations) {
    const history = byId("realization-history");
    history.replaceChildren();
    const heading = document.createElement("h3");
    heading.className = "h6";
    heading.textContent = "Histórico de recebimentos";
    history.append(heading);

    if (realizations.length === 0) {
        const empty = document.createElement("p");
        empty.className = "text-body-secondary mb-0";
        empty.textContent = "Nenhum recebimento registrado.";
        history.append(empty);
        return;
    }

    const list = document.createElement("ul");
    list.className = "list-group";
    for (const item of realizations) {
        const row = document.createElement("li");
        row.className = "list-group-item d-flex justify-content-between flex-wrap gap-2";
        const dates = document.createElement("span");
        dates.textContent = `${item.description ? `${item.description} · ` : ""}` +
            `Ocorrência ${formatDate(item.occurrenceDate)} · recebido ${formatDate(item.receivedDate)}`;
        const amount = document.createElement("strong");
        amount.textContent = currency.format(item.amount);
        const details = document.createElement("div");
        details.className = "w-100 d-flex gap-2 flex-wrap align-items-center";
        details.append(badge("Recebimento", "success"),
            badge(entryOwnerLabel(item, state.entryMembers), item.ownerUserId ? "primary" : "secondary"),
            state.categories.find(category => category.id === item.categoryId)?.name || item.category || "Sem categoria");
        row.append(dates, amount, details);
        list.append(row);
    }
    history.append(list);
}

async function handleIncomeRealization(event) {
    event.preventDefault();
    if (!state.realizationIncome) {
        return;
    }

    const form = event.currentTarget;
    const income = state.realizationIncome;
    const view = currentView();
    const version = ++receiptVersion;
    const current = () => view() && version === receiptVersion && realizationDialog.open;
    setControlsDisabled(form, true);
    let registered = false;
    try {
        await api.incomes.registerRealization(income.id, {
            ...readEntryChoices("realization"),
            occurrenceDate: byId("realization-occurrence").value,
            receivedDate: byId("realization-date").value,
            amount: Number(byId("realization-amount").value)
        });
        if (!current()) return;
        registered = true;
        const realizations = await whileUpdating(byId("realization-history"), "Atualizando recebimentos…",
            api.incomes.realizations(income.id));
        if (!current()) return;
        renderRealizationHistory(realizations);
        setStatus(byId("realization-status"), "Recebimento registrado.", "success");
        setControlsDisabled(form, !income.recurrencePeriod);
    } catch (error) {
        if (!current()) return;
        if (registered) byId("realization-history").replaceChildren();
        const prefix = registered ? "Recebimento salvo. Reabra o histórico para atualizar. " : "";
        setStatus(byId("realization-status"), `${prefix}${error.message}`, "danger");
        setControlsDisabled(form, registered);
    }
}

function renderRecurringExpensesTable() {
    const body = byId("recurring-rows");
    body.replaceChildren();
    if (state.recurringExpenses.length === 0) {
        appendEmptyRow(body, 8, "Nenhuma despesa recorrente cadastrada para este grupo.");
        return;
    }

    for (const expense of state.recurringExpenses) {
        const row = document.createElement("tr");
        appendClassifiedCells(row, expense, "Despesa recorrente", "warning");
        appendCell(row, `Dia ${expense.dueDay} · ${formatDate(expense.startDate)}`);
        appendCell(row, formatRecurrence(expense.recurrencePeriod));
        appendCell(row, currency.format(expense.amount), "text-nowrap");
        appendCell(row, expense.isActive ? "Ativa" : "Inativa");
        const actions = document.createElement("td");
        actions.className = "text-nowrap";
        actions.append(
            createActionButton("Editar", "btn-outline-primary", () =>
                editRecurringExpense(expense)),
            createActionButton("Excluir", "btn-outline-danger", () =>
                deleteRecurringExpense(expense))
        );
        row.append(actions);
        body.append(row);
    }
}

function editRecurringExpense(expense) {
    state.editingExpenseId = null;
    state.editingRecurringExpenseId = expense.id;
    byId("expense-description").value = expense.description;
    byId("expense-amount").value = expense.amount;
    selectEntryChoices("expense", expense);
    byId("expense-date").value = expense.startDate;
    byId("expense-frequency").value = expense.recurrencePeriod;
    byId("expense-due-day").value = expense.dueDay;
    byId("expense-due-day").dataset.userSet = "true";
    byId("expense-recurring-active").checked = expense.isActive;
    syncExpenseRecurrenceFields();
    byId("expense-cancel").hidden = false;
    byId("expense-form").scrollIntoView({ behavior: "smooth", block: "start" });
}

async function deleteRecurringExpense(expense) {
    if (!window.confirm(`Excluir a recorrência "${expense.description}"?`)) {
        return;
    }

    await updatePageData(() => api.recurringExpenses.delete(expense.id), loadExpensesPage, "Despesa recorrente excluída.");
}

async function loadEventsPage() {
    const current = currentLoad();
    const groupId = state.selectedGroupId;
    const events = await whileUpdating(byId("events-rows").closest(".table-responsive"),
        "Atualizando agenda…", api.events.list());
    if (!current()) return;
    state.events = events
        .filter(calendarEvent => calendarEvent.groupId === groupId)
        .sort((a, b) => a.startsAt.localeCompare(b.startsAt));
    renderEventsTable();
}

async function handleEventSubmit(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const existing = state.events.find(item => item.id === state.editingEventId);
    const startsAt = byId("event-start").value;
    const endsAt = byId("event-end").value;

    if (endsAt && new Date(endsAt) < new Date(startsAt)) {
        setStatus(appStatus, "O término precisa ser igual ou posterior ao início.", "danger");
        return;
    }

    const body = {
        title: byId("event-title").value.trim(),
        description: byId("event-description").value.trim() || null,
        startsAt: new Date(startsAt).toISOString(),
        endsAt: endsAt ? new Date(endsAt).toISOString() : null
    };

    setFormBusy(form, true);
    try {
        if (existing) {
            await api.events.update(existing.id, body);
        } else {
            await api.events.create({ ...body, groupId: state.selectedGroupId });
        }

        resetEventForm();
        await loadEventsPage();
        setStatus(appStatus, "Compromisso salvo.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    } finally {
        setFormBusy(form, false);
    }
}

function renderEventsTable() {
    const body = byId("events-rows");
    body.replaceChildren();
    if (state.events.length === 0) {
        appendEmptyRow(body, 4, "Nenhum compromisso cadastrado para este grupo.");
        return;
    }

    for (const item of state.events) {
        const row = document.createElement("tr");
        appendCell(row, formatDateTime(item.startsAt));
        appendCell(row, item.title);
        appendCell(row, item.description || "-");
        const actions = document.createElement("td");
        actions.className = "text-nowrap";
        actions.append(
            createActionButton("Editar", "btn-outline-primary", () => editEvent(item)),
            createActionButton("Excluir", "btn-outline-danger", () => deleteEvent(item))
        );
        row.append(actions);
        body.append(row);
    }
}

function editEvent(item) {
    state.editingEventId = item.id;
    byId("event-form-title").textContent = "Editar compromisso";
    byId("event-title").value = item.title;
    byId("event-description").value = item.description || "";
    byId("event-start").value = toLocalDateTimeInput(item.startsAt);
    byId("event-end").value = item.endsAt ? toLocalDateTimeInput(item.endsAt) : "";
    byId("event-submit").textContent = "Salvar alterações";
    byId("event-cancel").hidden = false;
}

async function deleteEvent(item) {
    if (!window.confirm(`Excluir o compromisso "${item.title}"?`)) {
        return;
    }

    try {
        await api.events.delete(item.id);
        await loadEventsPage();
        setStatus(appStatus, "Compromisso excluído.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    }
}

function resetEventForm() {
    byId("event-form").reset();
    state.editingEventId = null;
    byId("event-form-title").textContent = "Novo compromisso";
    byId("event-submit").textContent = "Salvar compromisso";
    byId("event-cancel").hidden = true;
}

function resetCategoryForm() {
    state.editingCategoryId = null;
    byId("category-form").reset();
    byId("category-form-title").textContent = "Nova categoria";
    byId("category-submit").textContent = "Criar categoria";
    byId("category-kind").disabled = false;
    byId("category-cancel").hidden = true;
}

async function loadCategoriesPage() {
    const current = currentLoad();
    const form = byId("category-form");
    resetCategoryForm();
    setControlsDisabled(form, true);
    setTableMessage("category-rows", 4, "Carregando categorias...");
    try {
        const categories = await whileUpdating(byId("category-rows").closest(".table-responsive"),
            "Atualizando categorias…", api.categories.list(state.selectedGroupId));
        if (!current()) return;
        state.categories = categories;
        const body = byId("category-rows");
        body.replaceChildren();
        if (!categories.length) appendEmptyRow(body, 4, "Nenhuma categoria cadastrada neste grupo.");
        for (const category of categories) {
            const row = document.createElement("tr");
            appendCell(row, category.name);
            const income = category.kind === "Income";
            appendCell(row, "").append(badge(income ? "Receita" : "Despesa", income ? "success" : "danger"));
            appendCell(row, category.isPredefined ? "Predefinida" : "Personalizada");
            const actions = appendCell(row, category.isPredefined ? "Somente leitura" : "");
            if (!category.isPredefined) {
                actions.append(createActionButton("Editar", "btn-outline-primary", () => {
                    state.editingCategoryId = category.id;
                    byId("category-form-title").textContent = "Renomear categoria";
                    byId("category-name").value = category.name;
                    byId("category-kind").value = category.kind;
                    byId("category-kind").disabled = true;
                    byId("category-submit").textContent = "Salvar alterações";
                    byId("category-cancel").hidden = false;
                    byId("category-name").focus();
                }), createActionButton("Excluir", "btn-outline-danger", () => deleteCategory(category)));
            }
            body.append(row);
        }
        setControlsDisabled(form, false);
    } catch (error) {
        if (!current()) return;
        setTableMessage("category-rows", 4, "Não foi possível carregar as categorias. Abra esta página novamente para tentar de novo.");
        throw error;
    }
}

async function handleCategorySubmit(event) {
    event.preventDefault();
    const id = state.editingCategoryId;
    const groupId = state.selectedGroupId;
    const name = byId("category-name").value.trim();
    if (!name) {
        setStatus(appStatus, "Informe o nome da categoria.", "danger");
        byId("category-name").focus();
        return;
    }
    await updatePageData(() => id ? api.categories.update(groupId, id, { name })
        : api.categories.create(groupId, { name, kind: byId("category-kind").value }),
    loadCategoriesPage, "Categoria salva.");
}

async function deleteCategory(category) {
    if (category.isPredefined || !window.confirm(`Excluir a categoria "${category.name}"?`)) return;
    await updatePageData(() => api.categories.delete(state.selectedGroupId, category.id),
        loadCategoriesPage, "Categoria excluída.",
        " Se estiver em uso, atribua outra categoria aos lançamentos e recorrências. Categorias usadas no histórico de recebimentos não podem ser excluídas.");
}

async function loadGroupManagementPage() {
    const current = currentLoad();
    const groupId = state.selectedGroupId;
    byId("invitation-result").hidden = true;
    byId("invite-button").hidden = true;
    byId("invite-button").disabled = false;
    byId("financial-settings-form").hidden = true;
    if (!groupId) {
        byId("group-details").textContent =
            "Crie um grupo ou entre com um código de convite para começar.";
        return;
    }

    byId("group-details").replaceChildren();
    try {
        const [group, members] = await whileUpdating(byId("group-details"), "Carregando grupo…",
            Promise.all([api.groups.get(groupId), api.groups.members(groupId)]));
        if (!current()) return;
        byId("group-details").textContent =
            `${group.name} · ${members.length} ${members.length === 1 ? "integrante" : "integrantes"} · Seu papel: ${formatRole(group.memberRole)}.`;
        showOpeningBalances(group, members);
        byId("initial-balance-date").max = todayUtc();
        byId("financial-settings-form").hidden = false;
        byId("invite-button").hidden = group.memberRole !== "Administrator";
    } catch (error) {
        if (!current()) return;
        byId("group-details").textContent = "Não foi possível carregar o grupo. Abra esta página novamente para tentar de novo.";
        throw error;
    }
}

async function loadGroupMembersPage() {
    const current = currentLoad();
    const groupId = state.selectedGroupId;
    const list = byId("group-members-list");
    list.replaceChildren();
    byId("members-summary").textContent = "";
    let members;
    try {
        members = await whileUpdating(list, "Carregando integrantes…", api.groups.members(groupId));
        if (!current()) return;
    } catch (error) {
        if (!current()) return;
        byId("members-summary").textContent = "Não foi possível carregar os integrantes.";
        throw error;
    }
    byId("members-group-name").textContent = state.groups.find(group => group.id === groupId)?.name || "";
    byId("members-summary").textContent =
        `${members.length} ${members.length === 1 ? "integrante" : "integrantes"} no grupo.`;
    if (members.length === 0) {
        const emptyState = document.createElement("p");
        emptyState.className = "empty-state mb-0";
        emptyState.textContent = "Este grupo ainda não tem integrantes.";
        list.append(emptyState);
        return;
    }

    for (const member of members) {
        const item = document.createElement("article");
        item.className = "member-card flex-wrap";

        const avatar = document.createElement("span");
        avatar.className = "member-avatar";
        avatar.setAttribute("aria-hidden", "true");
        avatar.textContent = member.name.trim().slice(0, 1).toLocaleUpperCase("pt-BR") || "?";

        const name = document.createElement("span");
        name.className = "member-name";
        name.textContent = member.name;

        const role = document.createElement("span");
        role.className = member.role === "Administrator"
            ? "badge text-bg-primary"
            : "badge text-bg-secondary";
        role.textContent = formatRole(member.role);

        const balance = document.createElement("span");
        balance.className = "small";
        balance.textContent = `Saldo inicial individual: ${currency.format(member.openingBalance ?? 0)}`;
        item.append(avatar, name, balance, role);
        list.append(item);
    }
}

function handleGroupCreate(event) {
    return changeMembership(event, () => api.groups.create({
        name: byId("new-group-name").value.trim(),
        initialBalance: Number(byId("new-group-balance").value)
    }), "groups");
}

function handleGroupJoin(event) {
    return changeMembership(event, () => api.groups.join(byId("invite-code").value.trim()), "dashboard");
}

async function changeMembership(event, operation, nextPage) {
    event.preventDefault();
    const form = event.currentTarget;
    const page = form.closest("section[data-page]");
    if (page.inert) return;
    page.inert = true;
    setStatus(appStatus, "Atualizando seus grupos...", "loading");
    const user = state.user;
    let current = currentView();
    try {
        const group = await operation();
        if (!current()) {
            if (user === state.user) await loadGroups();
            return;
        }
        form.reset();
        if (!await loadGroups(group.id)) return;
        const navigation = navigateTo(nextPage);
        current = currentView();
        await navigation;
        if (current() && !appStatus.textContent.trim()) {
            setStatus(appStatus, nextPage === "groups" ? "Grupo criado."
                : `Você entrou no grupo "${group.name}".`, "success");
        }
    } catch (error) {
        if (current()) setStatus(appStatus, error.message, "danger");
    } finally {
        if (current()) page.inert = false;
    }
}

async function handleFinancialSettings(event) {
    event.preventDefault();
    await updatePageData(() => api.groups.updateFinancialSettings(state.selectedGroupId, readOpeningBalances()),
        loadGroupManagementPage, "Saldo inicial atualizado.");
}

async function handleInvitationCreate() {
    const current = currentView();
    byId("invite-button").disabled = true;
    try {
        const invitation = await api.groups.createInvitation(state.selectedGroupId);
        if (!current()) return;
        renderInvitation(invitation);
        setStatus(appStatus, "Código de convite criado. Compartilhe-o com os novos membros.", "success");
    } catch (error) {
        if (current()) setStatus(appStatus, error.message, "danger");
    } finally {
        if (current()) byId("invite-button").disabled = false;
    }
}

function renderInvitation(invitation) {
    const container = byId("invitation-result");
    container.replaceChildren();
    const code = document.createElement("code");
    code.className = "d-block text-break p-3 rounded bg-light";
    code.textContent = invitation.code;
    const expiration = document.createElement("p");
    expiration.className = "small text-body-secondary mt-2 mb-2";
    expiration.textContent = `Expira em ${formatDateTime(invitation.expiresAt)}. O código é de uso único.`;
    const copy = document.createElement("button");
    copy.className = "btn btn-sm btn-outline-secondary";
    copy.type = "button";
    copy.textContent = "Copiar código";
    copy.addEventListener("click", async () => {
        const current = currentView();
        try {
            await navigator.clipboard.writeText(invitation.code);
            if (current()) setStatus(appStatus, "Código copiado.", "success");
        } catch (error) {
            if (current()) setStatus(appStatus, `Não foi possível copiar o código: ${error.message}`, "danger");
        }
    });
    container.append(code, expiration, copy);
    container.hidden = false;
}

function renderUpcomingEvents(events, container) {
    const now = new Date();
    const today = now.toDateString();
    const todayEvents = [];
    const laterEvents = [];
    for (const item of events) {
        if (new Date(item.startsAt).toDateString() === today) {
            todayEvents.push(item);
        } else if (laterEvents.length < 5) {
            laterEvents.push(item);
        }
    }

    const todayLabel = now.toLocaleDateString("pt-BR", { dateStyle: "short" });
    const followingDays = upcomingEventSection("Compromissos dos próximos dias", laterEvents,
        "Nenhum compromisso nos próximos dias.", false);
    followingDays.className = "border-top pt-3";
    container.replaceChildren(upcomingEventSection(`Compromissos de hoje — ${todayLabel}`, todayEvents,
        "Nenhum compromisso restante hoje.", true), followingDays);
}

function upcomingEventSection(label, events, emptyMessage, isToday) {
    const section = document.createElement("section");
    const heading = document.createElement("h3");
    heading.className = "h6 d-flex flex-wrap align-items-center gap-2 mb-2";
    heading.textContent = label;
    if (isToday) {
        heading.append(badge(`${events.length} ${events.length === 1 ? "compromisso" : "compromissos"}`, "primary"));
    }
    section.append(heading);

    if (events.length === 0) {
        const empty = document.createElement("p");
        empty.className = "small text-body-secondary mb-0";
        empty.textContent = emptyMessage;
        section.append(empty);
        return section;
    }

    const list = document.createElement("ul");
    list.className = "list-unstyled vstack gap-2 mb-0";
    list.setAttribute("role", "list");
    for (const item of events) {
        const card = document.createElement("li");
        card.className = `p-3 rounded-3 border text-break${isToday ? " bg-primary-subtle" : ""}`;
        const title = document.createElement("p");
        title.className = "fw-semibold mb-1";
        title.textContent = item.title;
        const start = document.createElement("time");
        start.className = isToday ? "badge text-bg-primary" : "d-block small text-body-secondary";
        start.dateTime = item.startsAt;
        start.textContent = isToday
            ? `Hoje às ${new Date(item.startsAt).toLocaleTimeString("pt-BR", {
                hour: "2-digit", minute: "2-digit", hourCycle: "h23"
            })}`
            : formatDateTime(item.startsAt);
        card.append(title, start);
        if (item.description) {
            const description = document.createElement("p");
            description.className = "mt-1 mb-0 small";
            description.textContent = item.description;
            card.append(description);
        }
        list.append(card);
    }
    section.append(list);
    return section;
}

function clearEntryData() {
    state.entryMembers = [];
    state.categories = [];
    for (const [prefix, entry] of Object.entries(entryTypes)) {
        state[entry.list] = [];
        entry.reset();
        byId(`${prefix}-owner`).replaceChildren();
        byId(`${prefix}-category`).replaceChildren();
        setControlsDisabled(byId(`${prefix}-form`), true);
        byId(entry.body).replaceChildren();
    }
    byId("expense-recurring").replaceChildren(createOption("", "Nenhuma"));
    state.recurringExpenses = [];
    byId("recurring-rows").replaceChildren();
    resetCategoryForm();
    setControlsDisabled(byId("category-form"), true);
    byId("category-rows").replaceChildren();
    state.realizationIncome = null;
    receiptVersion++;
    if (realizationDialog.open) realizationDialog.close();
    byId("realization-form").reset();
    byId("realization-owner").replaceChildren();
    byId("realization-category").replaceChildren();
    byId("realization-history").replaceChildren();
    byId("realization-income-title").textContent = "";
    setStatus(byId("realization-status"), "");
    byId("financial-settings-form").hidden = true;
    byId("financial-settings-form").reset();
    byId("member-balances").replaceChildren();
    byId("invitation-result").replaceChildren();
    byId("invite-button").hidden = true;
}

function clearPageData() {
    viewVersion++;
    clearRegionLoads();
    stopViewLoading();
    clearEntryData();
    resetEventForm();
    state.events = [];
    setStatus(appStatus, "");
    document.querySelectorAll("main section[data-page]").forEach(section => { section.inert = false; });
    clearReports();
    byId("dashboard-upcoming").replaceChildren();
    byId("group-details").textContent = "Carregando grupo...";
    byId("invitation-result").hidden = true;
    byId("members-group-name").textContent = "Veja quem compartilha este grupo.";
    byId("members-summary").textContent = "";
    byId("group-members-list").replaceChildren();
    document.querySelectorAll("[data-page]").forEach(section => {
        section.querySelectorAll("tbody").forEach(body => body.replaceChildren());
    });
}

function createOption(value, text) {
    const option = document.createElement("option");
    option.value = value;
    option.textContent = text;
    return option;
}

function appendCell(row, value, className = "") {
    const cell = document.createElement("td");
    cell.textContent = value;
    if (className) {
        cell.className = className;
    }
    row.append(cell);
    return cell;
}

function appendEmptyRow(body, columnCount, message) {
    const row = document.createElement("tr");
    const cell = document.createElement("td");
    cell.colSpan = columnCount;
    cell.className = "empty-state";
    cell.textContent = message;
    row.append(cell);
    body.append(row);
}

function appendEmptyMessage(container, message) {
    const empty = document.createElement("p");
    empty.className = "empty-state surface mb-0";
    empty.textContent = message;
    container.append(empty);
}

function createActionButton(label, style, handler) {
    const button = document.createElement("button");
    button.type = "button";
    button.className = `btn btn-sm ${style} me-1 mb-1`;
    button.textContent = label;
    button.addEventListener("click", handler);
    return button;
}

function setFormBusy(form, busy) {
    const submit = form.querySelector('button[type="submit"]');
    if (submit) {
        submit.disabled = busy;
    }
}

function setStatus(element, message, type = "info") {
    element.replaceChildren();
    if (!message) {
        return;
    }

    const alert = document.createElement("div");
    alert.className = type === "loading" ? "loading-notice" : `alert alert-${type} py-2 mb-0`;
    alert.textContent = message;
    element.append(alert);
}

function todayUtc() {
    return new Date().toISOString().slice(0, 10);
}

function formatDate(value) {
    return new Date(`${value}T00:00:00Z`)
        .toLocaleDateString("pt-BR", { timeZone: "UTC" });
}

function formatDateTime(value) {
    return new Date(value).toLocaleString("pt-BR", {
        dateStyle: "short",
        timeStyle: "short"
    });
}

function toLocalDateTimeInput(value) {
    const date = new Date(value);
    date.setMinutes(date.getMinutes() - date.getTimezoneOffset());
    return date.toISOString().slice(0, 16);
}

function formatRecurrence(value) {
    return value ? recurrenceLabels[value] || value : "Sem recorrência";
}

function formatRole(value) {
    return value === "Administrator" ? "administrador" : "membro";
}
