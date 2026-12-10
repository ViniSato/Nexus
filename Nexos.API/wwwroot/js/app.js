import { api, clearSession, restoreSession } from "./api.js";

const state = {
    user: null,
    groups: [],
    selectedGroupId: null,
    activePage: "dashboard",
    editingExpenseId: null,
    editingIncomeId: null,
    editingRecurringExpenseId: null,
    editingEventId: null,
    realizationIncome: null,
    charts: {}
};

const pageTitles = {
    dashboard: "Dashboard",
    expenses: "Despesas",
    incomes: "Receitas",
    "recurring-expenses": "Despesas recorrentes",
    projection: "Projeção financeira",
    events: "Agenda",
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
const activeGroupSelect = byId("active-group");
const realizationDialog = byId("realization-dialog");

byId("login-tab").addEventListener("click", () => selectAuthView("login"));
byId("register-tab").addEventListener("click", () => selectAuthView("register"));
byId("login-form").addEventListener("submit", handleLogin);
byId("register-form").addEventListener("submit", handleRegistration);
byId("logout-button").addEventListener("click", signOut);
byId("menu-button").addEventListener("click", toggleSidebar);
byId("realization-close").addEventListener("click", () => realizationDialog.close());
byId("realization-form").addEventListener("submit", handleIncomeRealization);
byId("expense-form").addEventListener("submit", handleExpenseSubmit);
byId("income-form").addEventListener("submit", handleIncomeSubmit);
byId("recurring-form").addEventListener("submit", handleRecurringExpenseSubmit);
byId("event-form").addEventListener("submit", handleEventSubmit);
byId("group-create-form").addEventListener("submit", handleGroupCreate);
byId("group-join-form").addEventListener("submit", handleGroupJoin);
byId("financial-settings-form").addEventListener("submit", handleFinancialSettings);
byId("projection-refresh").addEventListener("click", () => refreshActivePage());
byId("members-refresh").addEventListener("click", () => refreshActivePage());
byId("invite-button").addEventListener("click", handleInvitationCreate);
byId("expense-cancel").addEventListener("click", resetExpenseForm);
byId("income-cancel").addEventListener("click", resetIncomeForm);
byId("recurring-cancel").addEventListener("click", resetRecurringExpenseForm);
byId("event-cancel").addEventListener("click", resetEventForm);
activeGroupSelect.addEventListener("change", handleGroupSelection);
byId("projection-months").addEventListener("change", () => {
    if (state.activePage === "projection") {
        refreshActivePage();
    }
});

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
    state.user = null;
    state.groups = [];
    state.selectedGroupId = null;
    appShell.hidden = true;
    authShell.hidden = false;
    selectAuthView("login");
    setStatus(authStatus, "Sua sessão expirou. Entre novamente.", "warning");
});

resetExpenseForm();
resetIncomeForm();
resetRecurringExpenseForm();
resetEventForm();
initializeApplication();

async function initializeApplication() {
    if (!restoreSession()) {
        selectAuthView("login");
        return;
    }

    try {
        state.user = await api.auth.me();
        await enterApplication();
    } catch (error) {
        clearSession();
        selectAuthView("login");
        setStatus(authStatus, error.message, "danger");
    }
}

function selectAuthView(view) {
    const showRegister = view === "register";
    byId("login-view").hidden = showRegister;
    byId("register-view").hidden = !showRegister;
    byId("login-tab").setAttribute("aria-selected", String(!showRegister));
    byId("register-tab").setAttribute("aria-selected", String(showRegister));
    setStatus(authStatus, "");
}

async function handleLogin(event) {
    event.preventDefault();
    const form = event.currentTarget;
    setFormBusy(form, true);
    setStatus(authStatus, "Entrando...", "info");

    try {
        await api.auth.login({
            email: byId("login-email").value.trim(),
            password: byId("login-password").value
        });
        state.user = await api.auth.me();
        byId("login-password").value = "";
        await enterApplication();
    } catch (error) {
        setStatus(authStatus, error.message, "danger");
    } finally {
        setFormBusy(form, false);
    }
}

async function handleRegistration(event) {
    event.preventDefault();
    const form = event.currentTarget;
    setFormBusy(form, true);
    setStatus(authStatus, "Criando sua conta...", "info");

    const credentials = {
        name: byId("register-name").value.trim(),
        email: byId("register-email").value.trim(),
        password: byId("register-password").value
    };

    try {
        await api.auth.register(credentials);
        await api.auth.login({
            email: credentials.email,
            password: credentials.password
        });
        byId("register-password").value = "";
        state.user = await api.auth.me();
        await enterApplication();
    } catch (error) {
        setStatus(authStatus, error.message, "danger");
    } finally {
        setFormBusy(form, false);
    }
}

async function enterApplication() {
    authShell.hidden = true;
    appShell.hidden = false;
    byId("signed-in-user").textContent = state.user.name;
    await loadGroups();

    const firstPage = state.groups.length > 0 ? "dashboard" : "groups";
    await navigateTo(firstPage);
}

function signOut() {
    clearSession();
    state.user = null;
    state.groups = [];
    state.selectedGroupId = null;
    appShell.hidden = true;
    authShell.hidden = false;
    byId("login-form").reset();
    byId("register-form").reset();
    selectAuthView("login");
    destroyCharts();
}

function toggleSidebar() {
    const isOpen = appShell.classList.toggle("sidebar-open");
    byId("menu-button").setAttribute("aria-expanded", String(isOpen));
}

async function loadGroups(preferredGroupId = state.selectedGroupId) {
    state.groups = await api.groups.list();
    activeGroupSelect.replaceChildren();

    if (state.groups.length === 0) {
        const option = document.createElement("option");
        option.value = "";
        option.textContent = "Nenhum grupo";
        activeGroupSelect.append(option);
        activeGroupSelect.disabled = true;
        state.selectedGroupId = null;
        return;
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
}

async function handleGroupSelection() {
    state.selectedGroupId = activeGroupSelect.value || null;
    clearPageData();
    resetExpenseForm();
    resetIncomeForm();
    resetRecurringExpenseForm();
    resetEventForm();
    if (realizationDialog.open) {
        realizationDialog.close();
    }
    await refreshActivePage();
}

async function navigateTo(page) {
    if (!pageTitles[page]) {
        return;
    }

    state.activePage = page;
    byId("active-page-title").textContent = pageTitles[page];
    document.querySelectorAll("main section[data-page]").forEach(section => {
        section.hidden = section.dataset.page !== page;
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
    await refreshActivePage();
}

async function refreshActivePage() {
    if (state.activePage !== "groups" && !state.selectedGroupId) {
        setStatus(appStatus, "Crie um grupo ou entre com um código de convite para começar.", "info");
        return;
    }

    setStatus(appStatus, "Carregando...", "info");
    try {
        const loaders = {
            dashboard: loadDashboardPage,
            expenses: loadExpensesPage,
            incomes: loadIncomesPage,
            "recurring-expenses": loadRecurringExpensesPage,
            projection: loadProjectionPage,
            events: loadEventsPage,
            groups: loadGroupManagementPage,
            members: loadGroupMembersPage
        };
        await loaders[state.activePage]();
        setStatus(appStatus, "");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    }
}

async function loadDashboardPage() {
    const dashboard = await api.dashboard.get(state.selectedGroupId, 6);
    byId("dashboard-group-name").textContent = dashboard.groupName;
    byId("dashboard-members").textContent = String(dashboard.memberCount);
    byId("dashboard-expenses").textContent = currency.format(dashboard.totalExpensesThisMonth);
    byId("dashboard-income").textContent = currency.format(dashboard.forecastIncomeThisMonth);
    byId("dashboard-configured").textContent = currency.format(dashboard.configuredBalance);
    byId("dashboard-projected").textContent = currency.format(dashboard.projectedBalance);
    byId("dashboard-balance-date").textContent =
        `Referência: ${formatDate(dashboard.balanceReferenceDate)}`;

    renderUpcomingEvents(dashboard.upcomingEvents, byId("dashboard-upcoming"));
    renderCompactExpenses(dashboard.recentExpenses, byId("dashboard-recent-expenses"));
    renderCashflowChart("dashboard-cashflow", "dashboard-cashflow-chart",
        dashboard.financialEvolution);
    renderBalanceChart("dashboard-balance", "dashboard-balance-chart",
        dashboard.financialEvolution);
    renderCategoryChart(dashboard.expensesByCategory);
    byId("dashboard-disclaimer")?.remove();

    const note = document.createElement("p");
    note.id = "dashboard-disclaimer";
    note.className = "small text-body-secondary mt-3 mb-0";
    note.textContent = dashboard.disclaimer;
    document.querySelector('[data-page="dashboard"] .page-heading').append(note);
}

async function loadExpensesPage() {
    const [allExpenses, allRecurringExpenses] = await Promise.all([
        api.expenses.list(),
        api.recurringExpenses.list()
    ]);
    state.expenses = allExpenses.filter(expense => expense.groupId === state.selectedGroupId);
    state.recurringExpenses = allRecurringExpenses
        .filter(expense => expense.groupId === state.selectedGroupId);
    populateRecurringExpenseOptions();
    renderExpensesTable();
}

async function handleExpenseSubmit(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const existing = state.expenses.find(item => item.id === state.editingExpenseId);
    const body = {
        description: byId("expense-description").value.trim(),
        amount: Number(byId("expense-amount").value),
        category: byId("expense-category").value.trim(),
        date: byId("expense-date").value,
        responsibleUserId: existing?.responsibleUserId || state.user.id,
        paidDate: byId("expense-paid-date").value || existing?.paidDate || null,
        recurringExpenseId: byId("expense-recurring").value
            || existing?.recurringExpenseId
            || null
    };

    setFormBusy(form, true);
    try {
        if (existing) {
            await api.expenses.update(existing.id, body);
        } else {
            await api.expenses.create({ ...body, groupId: state.selectedGroupId });
        }

        resetExpenseForm();
        await loadExpensesPage();
        setStatus(appStatus, "Despesa salva.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    } finally {
        setFormBusy(form, false);
    }
}

function populateRecurringExpenseOptions() {
    const select = byId("expense-recurring");
    select.replaceChildren(createOption("", "Nenhuma"));
    for (const item of state.recurringExpenses) {
        select.append(createOption(item.id, item.description));
    }
}

function renderExpensesTable() {
    const body = byId("expenses-rows");
    body.replaceChildren();
    if (state.expenses.length === 0) {
        appendEmptyRow(body, 6, "Nenhuma despesa cadastrada para este grupo.");
        return;
    }

    const expenses = [...state.expenses].sort((a, b) =>
        b.date.localeCompare(a.date) || a.description.localeCompare(b.description));
    for (const expense of expenses) {
        const row = document.createElement("tr");
        appendCell(row, formatDate(expense.date));
        appendCell(row, expense.description);
        appendCell(row, expense.category);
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
    byId("expense-form-title").textContent = "Editar despesa";
    byId("expense-description").value = expense.description;
    byId("expense-amount").value = expense.amount;
    byId("expense-category").value = expense.category;
    byId("expense-date").value = expense.date;
    byId("expense-paid-date").value = expense.paidDate || "";
    byId("expense-recurring").value = expense.recurringExpenseId || "";
    byId("expense-submit").textContent = "Salvar alterações";
    byId("expense-cancel").hidden = false;
}

async function deleteExpense(expense) {
    if (!window.confirm(`Excluir a despesa "${expense.description}"?`)) {
        return;
    }

    try {
        await api.expenses.delete(expense.id);
        await loadExpensesPage();
        setStatus(appStatus, "Despesa excluída.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    }
}

function resetExpenseForm() {
    byId("expense-form").reset();
    state.editingExpenseId = null;
    byId("expense-date").value = todayUtc();
    byId("expense-form-title").textContent = "Nova despesa";
    byId("expense-submit").textContent = "Salvar despesa";
    byId("expense-cancel").hidden = true;
}

async function loadIncomesPage() {
    const incomes = await api.incomes.list();
    state.incomes = incomes.filter(income => income.groupId === state.selectedGroupId);
    renderIncomesTable();
}

async function handleIncomeSubmit(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const existing = state.incomes.find(item => item.id === state.editingIncomeId);
    const body = {
        description: byId("income-description").value.trim(),
        amount: Number(byId("income-amount").value),
        expectedDate: byId("income-date").value,
        recurrencePeriod: byId("income-period").value || null
    };

    setFormBusy(form, true);
    try {
        if (existing) {
            await api.incomes.update(existing.id, body);
        } else {
            await api.incomes.create({ ...body, groupId: state.selectedGroupId });
        }

        resetIncomeForm();
        await loadIncomesPage();
        setStatus(appStatus, "Receita salva.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    } finally {
        setFormBusy(form, false);
    }
}

function renderIncomesTable() {
    const body = byId("incomes-rows");
    body.replaceChildren();
    if (state.incomes.length === 0) {
        appendEmptyRow(body, 5, "Nenhuma receita cadastrada para este grupo.");
        return;
    }

    const incomes = [...state.incomes].sort((a, b) =>
        a.expectedDate.localeCompare(b.expectedDate));
    for (const income of incomes) {
        const row = document.createElement("tr");
        appendCell(row, formatDate(income.expectedDate));
        appendCell(row, income.description);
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
    byId("income-submit").textContent = "Salvar alterações";
    byId("income-cancel").hidden = false;
}

async function deleteIncome(income) {
    if (!window.confirm(`Excluir a receita "${income.description}"?`)) {
        return;
    }

    try {
        await api.incomes.delete(income.id);
        await loadIncomesPage();
        setStatus(appStatus, "Receita excluída.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    }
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
    state.realizationIncome = income;
    byId("realization-income-title").textContent = income.description;
    byId("realization-occurrence").value = income.expectedDate;
    byId("realization-date").value = todayUtc();
    byId("realization-date").max = todayUtc();
    byId("realization-amount").value = income.amount;
    setStatus(byId("realization-status"), "Carregando recebimentos...", "info");
    realizationDialog.showModal();

    try {
        const realizations = await api.incomes.realizations(income.id);
        renderRealizationHistory(realizations);
        setStatus(byId("realization-status"), "");
    } catch (error) {
        setStatus(byId("realization-status"), error.message, "danger");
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
        row.className = "list-group-item d-flex justify-content-between gap-3";
        const dates = document.createElement("span");
        dates.textContent =
            `Ocorrência ${formatDate(item.occurrenceDate)} · recebido ${formatDate(item.receivedDate)}`;
        const amount = document.createElement("strong");
        amount.textContent = currency.format(item.amount);
        row.append(dates, amount);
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
    setFormBusy(form, true);
    try {
        await api.incomes.registerRealization(state.realizationIncome.id, {
            occurrenceDate: byId("realization-occurrence").value,
            receivedDate: byId("realization-date").value,
            amount: Number(byId("realization-amount").value)
        });
        const realizations = await api.incomes.realizations(state.realizationIncome.id);
        renderRealizationHistory(realizations);
        setStatus(byId("realization-status"), "Recebimento registrado.", "success");
    } catch (error) {
        setStatus(byId("realization-status"), error.message, "danger");
    } finally {
        setFormBusy(form, false);
    }
}

async function loadRecurringExpensesPage() {
    const expenses = await api.recurringExpenses.list();
    state.recurringExpenses = expenses
        .filter(expense => expense.groupId === state.selectedGroupId);
    renderRecurringExpensesTable();
}

async function handleRecurringExpenseSubmit(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const existing = state.recurringExpenses
        .find(item => item.id === state.editingRecurringExpenseId);
    const body = {
        description: byId("recurring-description").value.trim(),
        amount: Number(byId("recurring-amount").value),
        category: byId("recurring-category").value.trim(),
        dueDay: Number(byId("recurring-due-day").value),
        startDate: byId("recurring-start-date").value,
        recurrencePeriod: byId("recurring-period").value,
        isActive: byId("recurring-active").checked
    };

    setFormBusy(form, true);
    try {
        if (existing) {
            await api.recurringExpenses.update(existing.id, body);
        } else {
            await api.recurringExpenses.create({
                ...body,
                groupId: state.selectedGroupId
            });
        }

        resetRecurringExpenseForm();
        await loadRecurringExpensesPage();
        setStatus(appStatus, "Despesa recorrente salva.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    } finally {
        setFormBusy(form, false);
    }
}

function renderRecurringExpensesTable() {
    const body = byId("recurring-rows");
    body.replaceChildren();
    if (state.recurringExpenses.length === 0) {
        appendEmptyRow(body, 7, "Nenhuma despesa recorrente cadastrada para este grupo.");
        return;
    }

    for (const expense of state.recurringExpenses) {
        const row = document.createElement("tr");
        appendCell(row, expense.description);
        appendCell(row, expense.category);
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
    state.editingRecurringExpenseId = expense.id;
    byId("recurring-form-title").textContent = "Editar recorrência";
    byId("recurring-description").value = expense.description;
    byId("recurring-amount").value = expense.amount;
    byId("recurring-category").value = expense.category;
    byId("recurring-due-day").value = expense.dueDay;
    byId("recurring-start-date").value = expense.startDate;
    byId("recurring-period").value = expense.recurrencePeriod;
    byId("recurring-active").checked = expense.isActive;
    byId("recurring-submit").textContent = "Salvar alterações";
    byId("recurring-cancel").hidden = false;
}

async function deleteRecurringExpense(expense) {
    if (!window.confirm(`Excluir a recorrência "${expense.description}"?`)) {
        return;
    }

    try {
        await api.recurringExpenses.delete(expense.id);
        await loadRecurringExpensesPage();
        setStatus(appStatus, "Despesa recorrente excluída.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    }
}

function resetRecurringExpenseForm() {
    byId("recurring-form").reset();
    state.editingRecurringExpenseId = null;
    byId("recurring-start-date").value = todayUtc();
    byId("recurring-form-title").textContent = "Nova recorrência";
    byId("recurring-submit").textContent = "Salvar recorrência";
    byId("recurring-cancel").hidden = true;
}

async function loadProjectionPage() {
    const months = Number(byId("projection-months").value);
    const projection = await api.financial.projection(state.selectedGroupId, months);
    byId("projection-disclaimer").textContent =
        `${projection.disclaimer} Saldo inicial de ${currency.format(projection.initialBalance)} ` +
        `com referência em ${formatDate(projection.initialBalanceDate)}.`;
    renderProjectionTable(projection.periods);
    renderBalanceChart("projection-balance", "projection-balance-chart", projection.periods);
    renderCashflowChart("projection-cashflow", "projection-cashflow-chart", projection.periods);
}

function renderProjectionTable(periods) {
    const body = byId("projection-rows");
    body.replaceChildren();
    if (periods.length === 0) {
        appendEmptyRow(body, 7, "A API não retornou períodos para esta projeção.");
        return;
    }

    for (const period of periods) {
        const row = document.createElement("tr");
        const values = [
            formatMonth(period.month),
            currency.format(period.startingBalance),
            currency.format(period.realizedIncome),
            currency.format(period.forecastIncome),
            currency.format(period.realizedExpenses),
            currency.format(period.forecastExpenses),
            currency.format(period.projectedBalance)
        ];
        for (const value of values) {
            appendCell(row, value, "text-nowrap");
        }
        body.append(row);
    }
}

async function loadEventsPage() {
    const events = await api.events.list();
    state.events = events
        .filter(calendarEvent => calendarEvent.groupId === state.selectedGroupId)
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

async function loadGroupManagementPage() {
    byId("invitation-result").hidden = true;
    byId("invite-button").hidden = true;
    if (!state.selectedGroupId) {
        byId("group-details").textContent =
            "Crie um grupo ou entre com um código de convite para começar.";
        byId("financial-settings-form").hidden = true;
        return;
    }

    byId("financial-settings-form").hidden = false;
    const [group, dashboard] = await Promise.all([
        api.groups.get(state.selectedGroupId),
        api.dashboard.get(state.selectedGroupId, 3)
    ]);
    byId("group-details").textContent =
        `${group.name} · ${dashboard.memberCount} membros · ` +
        `Seu papel: ${formatRole(group.memberRole)}.`;
    byId("initial-balance").value = dashboard.configuredBalance;
    byId("initial-balance-date").value = dashboard.balanceReferenceDate;
    byId("invite-button").hidden = group.memberRole !== "Administrator";
}

async function loadGroupMembersPage() {
    const [group, members] = await Promise.all([
        api.groups.get(state.selectedGroupId),
        api.groups.members(state.selectedGroupId)
    ]);
    byId("members-group-name").textContent = group.name;
    byId("members-summary").textContent =
        `${members.length} ${members.length === 1 ? "integrante" : "integrantes"} no grupo.`;

    const list = byId("group-members-list");
    list.replaceChildren();
    if (members.length === 0) {
        const emptyState = document.createElement("p");
        emptyState.className = "empty-state mb-0";
        emptyState.textContent = "Este grupo ainda não tem integrantes.";
        list.append(emptyState);
        return;
    }

    for (const member of members) {
        const item = document.createElement("article");
        item.className = "member-card";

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

        item.append(avatar, name, role);
        list.append(item);
    }
}

async function handleGroupCreate(event) {
    event.preventDefault();
    const form = event.currentTarget;
    setFormBusy(form, true);
    try {
        const group = await api.groups.create({
            name: byId("new-group-name").value.trim(),
            initialBalance: Number(byId("new-group-balance").value)
        });
        form.reset();
        byId("new-group-balance").value = "0";
        await loadGroups(group.id);
        await loadGroupManagementPage();
        setStatus(appStatus, "Grupo criado.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    } finally {
        setFormBusy(form, false);
    }
}

async function handleGroupJoin(event) {
    event.preventDefault();
    const form = event.currentTarget;
    setFormBusy(form, true);
    try {
        const group = await api.groups.join(byId("invite-code").value.trim());
        form.reset();
        await loadGroups(group.id);
        await navigateTo("dashboard");
        setStatus(appStatus, `Você entrou no grupo "${group.name}".`, "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    } finally {
        setFormBusy(form, false);
    }
}

async function handleFinancialSettings(event) {
    event.preventDefault();
    const form = event.currentTarget;
    setFormBusy(form, true);
    try {
        await api.groups.updateFinancialSettings(state.selectedGroupId, {
            initialBalance: Number(byId("initial-balance").value),
            initialBalanceDate: byId("initial-balance-date").value
        });
        await loadGroupManagementPage();
        setStatus(appStatus, "Saldo inicial atualizado.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    } finally {
        setFormBusy(form, false);
    }
}

async function handleInvitationCreate() {
    byId("invite-button").disabled = true;
    try {
        const invitation = await api.groups.createInvitation(state.selectedGroupId);
        renderInvitation(invitation);
        setStatus(appStatus, "Código de convite criado. Compartilhe-o com os novos membros.", "success");
    } catch (error) {
        setStatus(appStatus, error.message, "danger");
    } finally {
        byId("invite-button").disabled = false;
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
        try {
            await navigator.clipboard.writeText(invitation.code);
            setStatus(appStatus, "Código copiado.", "success");
        } catch (error) {
            setStatus(appStatus, `Não foi possível copiar o código: ${error.message}`, "danger");
        }
    });
    container.append(code, expiration, copy);
    container.hidden = false;
}

function renderUpcomingEvents(events, container) {
    container.replaceChildren();
    if (events.length === 0) {
        appendEmptyMessage(container, "Nenhum compromisso próximo.");
        return;
    }

    for (const item of events) {
        const card = document.createElement("article");
        card.className = "p-3 rounded-3 border";
        const title = document.createElement("h3");
        title.className = "h6 mb-1";
        title.textContent = item.title;
        const date = document.createElement("p");
        date.className = "small text-body-secondary mb-1";
        date.textContent = formatDateTime(item.startsAt);
        card.append(title, date);
        if (item.description) {
            const description = document.createElement("p");
            description.className = "mb-0 small";
            description.textContent = item.description;
            card.append(description);
        }
        container.append(card);
    }
}

function renderCompactExpenses(expenses, container) {
    container.replaceChildren();
    if (expenses.length === 0) {
        appendEmptyRow(container, 4, "Nenhuma despesa cadastrada.");
        return;
    }

    for (const expense of expenses) {
        const row = document.createElement("tr");
        appendCell(row, formatDate(expense.date));
        appendCell(row, expense.description);
        appendCell(row, expense.category);
        appendCell(row, currency.format(expense.amount), "text-end text-nowrap");
        container.append(row);
    }
}

function renderCashflowChart(key, canvasId, periods) {
    const labels = periods.map(period => formatMonth(period.month));
    const datasets = [
        {
            label: "Receitas realizadas",
            data: periods.map(period => period.realizedIncome),
            backgroundColor: "#257b61"
        },
        {
            label: "Receitas previstas",
            data: periods.map(period => period.forecastIncome),
            backgroundColor: "#9bcfb2"
        },
        {
            label: "Despesas realizadas",
            data: periods.map(period => period.realizedExpenses),
            backgroundColor: "#bd5c50"
        },
        {
            label: "Despesas previstas",
            data: periods.map(period => period.forecastExpenses),
            backgroundColor: "#edb5a5"
        }
    ];

    replaceChart(key, canvasId, {
        type: "bar",
        data: { labels, datasets },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            interaction: { mode: "index", intersect: false },
            scales: {
                y: {
                    ticks: {
                        callback: value => currency.format(value)
                    }
                }
            },
            plugins: { tooltip: { callbacks: { label: item =>
                `${item.dataset.label}: ${currency.format(item.raw)}` } } }
        }
    });
}

function renderBalanceChart(key, canvasId, periods) {
    replaceChart(key, canvasId, {
        type: "line",
        data: {
            labels: periods.map(period => formatMonth(period.month)),
            datasets: [{
                label: "Saldo projetado",
                data: periods.map(period => period.projectedBalance),
                borderColor: "#176b67",
                backgroundColor: "rgb(23 107 103 / 12%)",
                fill: true,
                tension: 0.28,
                pointRadius: 3
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            scales: {
                y: {
                    ticks: {
                        callback: value => currency.format(value)
                    }
                }
            },
            plugins: { tooltip: { callbacks: { label: item =>
                `${item.dataset.label}: ${currency.format(item.raw)}` } } }
        }
    });
}

function renderCategoryChart(categories) {
    const colors = ["#176b67", "#e7a54a", "#6d8ec7", "#bd5c50", "#5a9c7d", "#8b78b8"];
    replaceChart("dashboard-category", "dashboard-category-chart", {
        type: "doughnut",
        data: {
            labels: categories.map(item => item.category),
            datasets: [{
                data: categories.map(item => item.total),
                backgroundColor: categories.map((_, index) => colors[index % colors.length]),
                borderWidth: 0
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: { tooltip: { callbacks: { label: item =>
                `${item.label}: ${currency.format(item.raw)}` } } }
        }
    });
}

function replaceChart(key, canvasId, configuration) {
    const ChartConstructor = globalThis.Chart;
    if (!ChartConstructor) {
        throw new Error("Não foi possível carregar o Chart.js. Verifique a conexão e tente novamente.");
    }

    state.charts[key]?.destroy();
    state.charts[key] = new ChartConstructor(byId(canvasId), configuration);
}

function destroyCharts() {
    for (const chart of Object.values(state.charts)) {
        chart.destroy();
    }
    state.charts = {};
}

function clearPageData() {
    destroyCharts();
    byId("dashboard-group-name").textContent = "";
    byId("dashboard-members").textContent = "-";
    byId("dashboard-expenses").textContent = "-";
    byId("dashboard-income").textContent = "-";
    byId("dashboard-configured").textContent = "-";
    byId("dashboard-projected").textContent = "-";
    byId("dashboard-balance-date").textContent = "";
    byId("dashboard-upcoming").replaceChildren();
    byId("dashboard-recent-expenses").replaceChildren();
    byId("dashboard-disclaimer")?.remove();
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
    alert.className = `alert alert-${type} py-2 mb-0`;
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

function formatMonth(value) {
    return new Date(`${value}T00:00:00Z`).toLocaleDateString("pt-BR", {
        month: "short",
        year: "numeric",
        timeZone: "UTC"
    });
}

function formatRecurrence(value) {
    return value ? recurrenceLabels[value] || value : "Sem recorrência";
}

function formatRole(value) {
    return value === "Administrator" ? "administrador" : "membro";
}
