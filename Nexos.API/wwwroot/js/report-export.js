const money = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });

export function formatCell(sheet, value, index) {
    return sheet.money.includes(index) ? money.format(value) : String(value);
}

export function reportTable(sheet, limit = sheet.rows.length) {
    const table = document.createElement("table");
    table.className = "table align-middle";
    const header = table.createTHead().insertRow();
    for (const title of sheet.columns) {
        const th = document.createElement("th");
        th.scope = "col";
        th.textContent = title;
        header.append(th);
    }
    const body = table.createTBody();
    for (const values of sheet.rows.slice(0, limit)) {
        const row = body.insertRow();
        values.forEach((value, i) => {
            const cell = row.insertCell();
            cell.textContent = formatCell(sheet, value, i);
            if (sheet.money.includes(i)) cell.className = value < 0 ? "text-danger text-nowrap" : "text-nowrap";
            if (value === "Receita") cell.className = "text-success";
            if (value === "Despesa" || value === "Negativo") cell.className = "text-danger";
        });
    }
    if (!sheet.rows.length) {
        const empty = body.insertRow().insertCell();
        empty.colSpan = sheet.columns.length;
        empty.textContent = "Nenhum lançamento para estes filtros.";
    }
    return table;
}

const scripts = new Map();
function loadScript(path, integrity) {
    if (!scripts.has(path)) scripts.set(path, new Promise((resolve, reject) => {
        const script = document.createElement("script");
        script.src = `https://cdn.jsdelivr.net/npm/${path}`;
        script.integrity = integrity;
        script.crossOrigin = "anonymous";
        script.referrerPolicy = "no-referrer";
        script.onload = resolve;
        script.onerror = () => {
            scripts.delete(path);
            script.remove();
            reject(new Error("Não foi possível carregar o exportador. Verifique a conexão e tente novamente."));
        };
        document.head.append(script);
    }));
    return scripts.get(path);
}

export async function downloadPdf(model, images) {
    await loadScript("pdfmake@0.3.16/build/pdfmake.min.js",
        "sha384-anj6SamiSsw6vdc+YIetN+6p4izvnuhC9LxwXb7C41yeIR2Rn3i3jJCeZ7yWNwCB");
    await loadScript("pdfmake@0.3.16/build/vfs_fonts.js",
        "sha384-9S7Ilxk6Bury0z1E97Cu5/6L5cbtrw+G107/510IFVp+yr3HL03mhYwvDqMVryit");
    const heading = text => ({ text, bold: true, fontSize: 13, margin: [0, 10, 0, 4], color: "#176b67" });
    const content = [heading(`Nexos · ${model.title}`), ...model.notes];
    for (const sheet of model.sheets) {
        content.push(heading(sheet.title));
        if (!sheet.rows.length) { content.push("Sem lançamentos para os filtros aplicados."); continue; }
        content.push({ layout: "lightHorizontalLines", table: { headerRows: 1, widths: sheet.columns.map(() => "*"),
            body: [sheet.columns.map(text => ({ text, bold: true })),
                ...sheet.rows.map(row => row.map((value, i) => formatCell(sheet, value, i)))] } });
    }
    for (const image of images) {
        content.push({ unbreakable: true, stack: [heading(image.title), { image: image.data, fit: [680, 215] }] });
    }
    const pdf = globalThis.pdfMake.createPdf({ pageSize: "A4", pageOrientation: "landscape",
        defaultStyle: { fontSize: 9 }, info: { title: model.title }, content });
    saveBlob(await pdf.getBlob(), `Nexos-${model.file}.pdf`);
}

export async function downloadWorkbook(model, images) {
    await loadScript("exceljs@4.4.0/dist/exceljs.min.js",
        "sha384-Pqp51FUN2/qzfxZxBCtF0stpc9ONI6MYZpVqmo8m20SoaQCzf+arZvACkLkirlPz");
    const book = new globalThis.ExcelJS.Workbook();
    const cover = book.addWorksheet("Relatório");
    cover.getColumn(1).width = 95;
    [model.title, ...model.notes].forEach(line => cover.addRow([line]));
    for (const sheet of model.sheets) {
        const ws = book.addWorksheet(sheet.title, { views: [{ state: "frozen", ySplit: 1 }] });
        ws.addRow(sheet.columns).font = { bold: true, color: { argb: "FF176B67" } };
        ws.addRows(sheet.rows);
        sheet.columns.forEach((_, i) => {
            const column = ws.getColumn(i + 1);
            column.width = i === 0 || sheet.title === "Histórico" ? 27 : 21;
            if (sheet.money.includes(i)) column.numFmt = '"R$" #,##0.00;[Red]-"R$" #,##0.00';
        });
    }
    if (images.length) {
        const ws = book.addWorksheet("Gráficos");
        images.forEach((image, i) => {
            const row = i * 18;
            ws.getCell(row + 1, 1).value = image.title;
            const id = book.addImage({ base64: image.data, extension: "png" });
            ws.addImage(id, { tl: { col: 0, row: row + 1 }, ext: { width: 650, height: 300 } });
        });
    }
    const blob = new Blob([await book.xlsx.writeBuffer()], {
        type: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
    });
    saveBlob(blob, `Nexos-${model.file}.xlsx`);
}

function saveBlob(blob, filename) {
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = filename;
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 30000);
}
