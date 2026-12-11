import { api } from "./api.js";
import { downloadPdf, downloadWorkbook, formatCell, reportTable } from "./report-export.js";
import { showLoadError, stopRegionLoad, whileUpdating } from "./region-loading.js";
import { loadScript } from "./script-loader.js";

const kindName = kind => kind === "Income" ? "Receita" : "Despesa";
const green = "#22745b", red = "#b54b43", blue = "#365a9e", teal = "#176b67";
const date = value => value.split("-").reverse().join("/");
const month = value => `${value.slice(5, 7)}/${value.slice(0, 4)}`;
const today = () => new Date().toISOString().slice(0, 10);
const sheets = (title, columns, rows, money) => ({ title, columns, rows, money });
let group, revision = 0;
const charts = new Map();
const displayed = new WeakMap();

function node(tag, text, className) {
    const el = document.createElement(tag);
    if (text !== null && text !== undefined) el.textContent = text;
    if (className) el.className = className;
    return el;
}

function destroy(root) {
    charts.get(root)?.forEach(c => c.chart.destroy());
    charts.delete(root);
    displayed.delete(root);
    root.querySelector(".report-output")?.replaceChildren();
}

export function clearReports() {
    revision++;
    group = null;
    for (const id of ["cash-report", "projection-report"]) {
        const root = document.getElementById(id);
        destroy(root);
        root.replaceChildren();
    }
}

function mount(root, projection, reload) {
    root.append(document.getElementById("report-layout").content.cloneNode(true));
    const form = root.querySelector("form");
    for (const label of form.querySelectorAll(projection ? "[data-cash-field]" : "[data-projection-field]")) {
        label.hidden = true;
        label.querySelector("input,select").disabled = true;
    }
    const f = form.elements;
    f.from.defaultValue = `${today().slice(0, 7)}-01`;
    f.to.defaultValue = today();
    f.to.max = today();
    form.addEventListener("reset", () => queueMicrotask(reload));
    form.addEventListener("submit", e => { e.preventDefault(); reload(); });
    form.addEventListener("change", reload);
    return form;
}

function syncOptions(form, report) {
    const select = form.elements.category;
    const signature = JSON.stringify([report.members.map(x => [x.userId, x.name]), report.categories]);
    if (form.dataset.options === signature) return;
    const previous = select.value;
    const ids = new Set([...form.querySelectorAll("[name=member]:checked")].map(x => x.value));
    select.replaceChildren(new Option("Todas as categorias", ""));
    report.categories.forEach(c => select.add(new Option(`${kindName(c.kind)} · ${c.name}`, c.id)));
    select.value = previous;
    const picker = form.querySelector("fieldset");
    picker.replaceChildren(node("legend", "Membros selecionados", "fs-6"));
    for (const member of report.members) {
        const label = node("label", null, "report-check");
        const check = node("input");
        check.type = "checkbox"; check.name = "member"; check.value = member.userId;
        check.defaultChecked = true;
        check.checked = !form.dataset.options || ids.has(member.userId);
        label.append(check, document.createTextNode(member.name));
        picker.append(label);
    }
    form.dataset.options = signature;
}

function readFilter(form, projection) {
    const f = form.elements;
    form.querySelector("fieldset").hidden = f.scope.value !== "Selected";
    const memberIds = f.scope.value === "Selected"
        ? [...form.querySelectorAll("[name=member]:checked")].map(x => x.value) : [];
    if (f.scope.value === "Selected" && !memberIds.length)
        throw new Error("Marque ao menos um membro ou escolha “Somente compartilhadas”.");
    if (!projection) f.from.max = f.to.value;
    if (!form.checkValidity()) throw new Error("Confira os valores dos filtros.");
    return { scope: f.scope.value, memberIds, categoryId: f.category.value || null, projection,
        ...(projection ? { months: Number(f.months.value), incomeChangePercent: Number(f.incomeChange.value),
            expenseChangePercent: Number(f.expenseChange.value) } : { from: f.from.value || null, to: f.to.value }) };
}

function reportModel(r, filter) {
    const members = new Map(r.members.map(x => [x.userId, x.name]));
    const categories = new Map(r.categories.map(x => [x.id, x]));
    const scope = filter.scope === "All" ? "Grupo inteiro" : filter.scope === "Shared" ? "Somente compartilhadas"
        : `${filter.memberIds.map(id => members.get(id)).join(", ")} + compartilhadas`;
    const category = categories.get(filter.categoryId);
    const notes = [`Grupo: ${r.groupName} · ${r.members.length} integrante(s)`, `Seleção: ${scope} · ${category
        ? `${kindName(category.kind)}: ${category.name}` : "Todas as categorias"}`,
        "O valor compartilhado entra inteiro uma única vez. No comparativo ele tem linha própria."];
    if (category) notes.push("Com categoria selecionada, o saldo representa apenas os lançamentos dessa categoria, sem saldo inicial cadastrado.");
    if (r.cash) {
        const c = r.cash;
        notes.push(`Período: ${date(c.from)} a ${date(c.to)}. Os totais consideram apenas pagamentos e recebimentos efetivos.`);
        const summary = sheets("Indicadores", ["Saldo no início", "Recebido", "Pago", "Resultado",
            c.to === today() ? "Saldo atual" : `Saldo em ${date(c.to)}`],
            [[c.startingBalance, c.income, c.expense, c.income - c.expense, c.balance]], [0, 1, 2, 3, 4]);
        const evolution = sheets("Evolução", ["Mês", "Receitas", "Despesas", "Saldo"],
            c.evolution.map(p => [month(p.month), p.income, p.expense, p.balance]), [1, 2, 3]);
        const comparison = sheets("Comparativo", ["Responsável", "Receitas", "Despesas", "Resultado", "Saldo"],
            c.comparison.map(p => [p.name, p.income, p.expense, p.income - p.expense, p.balance]), [1, 2, 3, 4]);
        const distribution = sheets("Categorias", ["Tipo", "Categoria", "Total"],
            c.distribution.map(x => { const cat = categories.get(x.id); return [kindName(cat.kind), cat.name, x.total]; }), [2]);
        const history = sheets("Histórico", ["Data", "Tipo", "Descrição", "Categoria", "Responsável", "Situação", "Valor"],
            c.movements.map(x => [date(x.date), kindName(x.kind), x.description, categories.get(x.categoryId).name,
                x.ownerUserId ? members.get(x.ownerUserId) : "Compartilhado", x.realized ?
                    (x.kind === "Income" ? "Recebida" : "Paga") : "Em aberto", x.amount]), [6]);
        const graphs = [graph("Evolução do saldo", "line", evolution.rows.map(x => x[0]), [
            series("Saldo", evolution.rows.map(x => x[3]), teal)])];
        for (const [kind, color] of [["Receita", green], ["Despesa", red]]) {
            const rows = distribution.rows.filter(row => row[0] === kind);
            graphs.push(graph(`${kind}s por categoria`, "bar", rows.map(x => x[1]), [series("Total", rows.map(x => x[2]), color)]));
        }
        return { title: "Relatório de caixa", file: "caixa", notes, sheets: [summary, comparison, history, evolution, distribution], graphs };
    }
    const p = r.projection, periods = p.periods;
    notes.push(`Período: ${month(periods[0].month)} a ${month(periods.at(-1).month)} · ${p.months} meses.`,
        `Cenário aplicado apenas a valores previstos: receitas ${filter.incomeChangePercent}%; despesas ${filter.expenseChangePercent}%.`,
        p.disclaimer);
    const table = sheets("Projeção", ["Mês", "Saldo inicial", "Recebido", "A receber", "Pago", "A pagar",
        "Saldo base", "Saldo do cenário", "Situação"], periods.map((x, i) => [month(x.month), x.startingBalance, x.realizedIncome,
        x.forecastIncome, x.realizedExpenses, x.forecastExpenses, r.baseline[i], x.projectedBalance,
        x.projectedBalance < 0 ? "Negativo" : "Não negativo"]), [1, 2, 3, 4, 5, 6, 7]);
    const labels = table.rows.map(x => x[0]);
    return { title: "Projeção financeira", file: "projecao", notes, sheets: [table], graphs: [
        graph("Saldo projetado", "line", labels, [series("Base", r.baseline, blue), series("Cenário", periods.map(x => x.projectedBalance), teal)]),
        graph("Realizado e previsto", "bar", labels, [series("Recebido", periods.map(x => x.realizedIncome), green),
            series("A receber", periods.map(x => x.forecastIncome), "#86be98"), series("Pago", periods.map(x => x.realizedExpenses), red),
            series("A pagar", periods.map(x => x.forecastExpenses), "#d79986")])
    ] };
}

const series = (label, data, color) => ({ label, data, backgroundColor: color, borderColor: color });
const graph = (title, type, labels, datasets) => ({ title, type, data: { labels, datasets } });

function draw(root, model, projection) {
    const output = root.querySelector(".report-output");
    const intro = node("section", null, "surface mb-3");
    model.notes.forEach(note => intro.append(node("p", note, "small mb-1")));
    output.append(intro);
    const toolbar = node("div", null, "d-flex flex-wrap gap-2 mt-3");
    const error = node("p", "", "text-danger mb-0");
    error.setAttribute("role", "alert");
    for (const [label, action] of [["Baixar PDF", downloadPdf], ["Baixar Excel (.xlsx)", downloadWorkbook]]) {
        const button = node("button", label, "btn btn-sm btn-outline-primary");
        button.type = "button";
        button.onclick = async () => {
            button.disabled = true;
            error.textContent = "";
            try {
                const rendered = charts.get(root) || [];
                if (rendered.length < model.graphs.filter(g => g.data.labels.length).length)
                    throw new Error("Aguarde o carregamento dos gráficos antes de exportar. Se algum falhou, tente novamente nesse gráfico.");
                const images = rendered.map(x => ({ title: x.title, data: x.chart.toBase64Image() }));
                await action(model, images);
            } catch (e) { error.textContent = e.message; }
            finally { button.disabled = false; }
        };
        toolbar.append(button);
    }
    if (projection) intro.append(toolbar, error);
    const summary = model.sheets.find(s => s.title === "Indicadores");
    if (summary) {
        const cards = node("div", null, "report-metrics mb-3");
        for (const index of [4, 1, 2, 3]) {
            const card = node("article", null, "metric-card");
            const color = ["", "text-success", "text-danger", "", ""][index];
            card.append(node("p", summary.columns[index], "metric-label"),
                node("p", formatCell(summary, summary.rows[0][index], index),
                    `metric-value ${summary.rows[0][index] < 0 ? "text-danger" : color}`));
            cards.append(card);
        }
        output.append(cards);
    }
    const gallery = node("div", null, "report-graphs");
    output.append(gallery);
    const rendered = [];
    charts.set(root, rendered);
    for (const config of model.graphs) {
        const panel = node("article", null, "surface");
        gallery.append(panel);
        panel.append(node("h2", config.title, "h6"));
        if (!config.data.labels.length) { panel.append(node("p", "Sem dados neste período.", "text-body-secondary")); continue; }
        const frame = node("div", null, "report-chart");
        panel.append(frame);
        const drawChart = async () => {
            try {
                if (!globalThis.Chart) {
                    await whileUpdating(frame, "Carregando gráfico…", loadScript("chart.js@4.4.7/dist/chart.umd.min.js",
                        "sha384-vsrfeLOOY6KuIYKDlmVH5UiBmgIdB1oEf7p01YgWHuqmOHfZr374+odEv96n9tNC"));
                }
                if (charts.get(root) !== rendered) return;
                const canvas = node("canvas");
                canvas.setAttribute("aria-label", config.title);
                canvas.setAttribute("role", "img");
                frame.replaceChildren(canvas);
                const chart = new globalThis.Chart(canvas, { type: config.type, data: config.data, options: {
                    responsive: true, maintainAspectRatio: false, animation: false,
                    scales: { y: { ticks: { callback: n => n.toLocaleString("pt-BR", { style: "currency", currency: "BRL" }) } } }
                } });
                rendered.push({ title: config.title, chart });
            } catch (error) {
                if (charts.get(root) === rendered)
                    showLoadError(frame, "Gráfico indisponível. Os valores estão na tabela.", error, drawChart);
            }
        };
        drawChart();
    }
    for (const sheet of model.sheets.filter(s => s !== summary)) {
        const secondary = ["Categorias", "Evolução"].includes(sheet.title);
        const section = node(secondary ? "details" : "section", null, "surface mt-3");
        section.append(node(secondary ? "summary" : "h2",
            sheet.title === "Histórico" ? "Histórico de movimentações" : sheet.title, "h5"));
        const wrap = node("div", null, "table-responsive");
        const limit = sheet.title === "Histórico" ? 8 : sheet.rows.length;
        wrap.append(reportTable(sheet, limit));
        section.append(wrap);
        if (sheet.rows.length > limit) {
            const more = node("button", `Ver todas as ${sheet.rows.length} movimentações`, "btn btn-sm btn-outline-primary mt-2");
            more.type = "button";
            more.onclick = () => { wrap.replaceChildren(reportTable(sheet)); more.remove(); };
            section.append(more);
        }
        output.append(section);
    }
    if (!projection) {
        const documents = node("section", null, "surface mt-3");
        documents.append(node("h2", "Documentos", "h5"),
            node("p", "Exporte o relatório com os filtros atuais.", "small text-body-secondary mb-0"),
            toolbar, error);
        output.append(documents);
    }
}

export async function loadReport(groupId, projection, reload, current, background = false) {
    if (group !== groupId) { clearReports(); group = groupId; }
    const root = document.getElementById(projection ? "projection-report" : "cash-report");
    const form = root.querySelector("form") || mount(root, projection, reload);
    const output = root.querySelector(".report-output");
    if (background && output.getAttribute("aria-busy") === "true") return;
    const version = ++revision;
    try {
        const filter = readFilter(form, projection);
        const selection = JSON.stringify(filter);
        if (displayed.get(root)?.selection !== selection) destroy(root);
        const report = await whileUpdating(output, projection ? "Atualizando projeção…" : "Atualizando indicadores financeiros…",
            api.financial.report(groupId, filter));
        if (version !== revision || !current()) return;
        const result = JSON.stringify(report);
        if (displayed.get(root)?.result === result) return;
        destroy(root);
        syncOptions(form, report);
        draw(root, reportModel(report, filter), projection);
        displayed.set(root, { selection, result });
    } catch (error) {
        if (version === revision && current()) {
            stopRegionLoad(output);
            destroy(root);
            showLoadError(output, "Não foi possível atualizar o relatório.", error, reload);
        }
    }
}
