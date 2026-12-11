const byId = id => document.getElementById(id);

export function fillEntryChoices(prefix, categories, members, userId) {
    const categorySelect = byId(`${prefix}-category`);
    const ownerSelect = byId(`${prefix}-owner`);
    const kind = prefix === "income" || prefix === "realization" ? "Income" : "Expense";
    const choices = categories.filter(category => category.kind === kind);
    categorySelect.replaceChildren(new Option(choices.length
        ? "Selecione uma categoria"
        : "Cadastre uma categoria em Categorias", ""));
    for (const category of choices) {
        categorySelect.add(new Option(category.name, category.id));
    }

    ownerSelect.replaceChildren(new Option("Compartilhada · grupo", ""));
    for (const member of members) {
        const label = `${member.name}${member.userId === userId ? " (você)" : ""}`;
        ownerSelect.add(new Option(`Individual · ${label}`, member.userId));
    }
}

export function selectEntryChoices(prefix, item) {
    byId(`${prefix}-category`).value = item.categoryId || "";
    byId(`${prefix}-owner`).value = item.ownerUserId || "";
}

export function readEntryChoices(prefix) {
    const select = byId(`${prefix}-category`);
    const fields = {
        categoryId: select.value,
        ownerUserId: byId(`${prefix}-owner`).value || null
    };
    if (prefix === "recurring" || prefix === "expense") {
        fields.category = select.selectedOptions[0]?.textContent;
    }
    return fields;
}

export function badge(text, color) {
    const element = document.createElement("span");
    element.className = `badge text-bg-${color}`;
    element.textContent = text;
    return element;
}

export function entryOwnerLabel(item, members) {
    if (!item.ownerUserId) return "Compartilhada";
    const member = members.find(candidate => candidate.userId === item.ownerUserId);
    return `Individual · ${member?.name || "Membro indisponível"}`;
}

// Sum signed cents, not floating-point amounts: e.g. 0.10 + 0.20 must be exactly 0.30.
function cents(input) {
    const match = /^(-?)(\d*)(?:\.(\d{0,2}))?$/.exec(input.value);
    if (!match || !(match[2] || match[3])) {
        throw new Error("Informe os saldos em reais, com até duas casas decimais.");
    }
    return (match[1] ? -1n : 1n) * BigInt(`${match[2]}${(match[3] || "").padEnd(2, "0")}`);
}

function decimalAmount(value) {
    const abs = value < 0n ? -value : value;
    return `${value < 0n ? "-" : ""}${abs / 100n}.${String(abs % 100n).padStart(2, "0")}`;
}

function jsonAmount(value) {
    const exact = decimalAmount(value);
    const number = Number(exact);
    if (number.toFixed(2) !== exact || !Number.isSafeInteger(Number(value))) {
        throw new Error("O valor é muito alto para preservar os centavos no navegador.");
    }
    return number;
}

export function readOpeningBalances() {
    const shared = cents(byId("shared-opening-balance"));
    let total = shared;
    const memberBalances = Array.from(byId("member-balances").querySelectorAll("input"), input => {
        const amount = cents(input);
        total += amount;
        return { userId: input.dataset.userId, amount: jsonAmount(amount) };
    });
    return {
        initialBalance: jsonAmount(total),
        sharedOpeningBalance: jsonAmount(shared),
        memberBalances,
        initialBalanceDate: byId("initial-balance-date").value
    };
}

export function updateOpeningTotal() {
    try {
        byId("initial-balance").value = readOpeningBalances().initialBalance.toFixed(2);
    } catch {
        byId("initial-balance").value = "";
    }
}

export function showOpeningBalances(group, members) {
    const container = byId("member-balances");
    container.replaceChildren();
    for (const member of members) {
        const label = document.createElement("label");
        label.className = "form-label mb-0";
        label.textContent = member.name;
        const input = document.createElement("input");
        input.className = "form-control mt-1";
        input.type = "number";
        input.step = "0.01";
        input.required = true;
        input.dataset.userId = member.userId;
        input.value = member.openingBalance ?? 0;
        label.append(input);
        container.append(label);
    }
    byId("shared-opening-balance").value = group.sharedOpeningBalance;
    byId("initial-balance-date").value = group.initialBalanceDate;
    updateOpeningTotal();
}
