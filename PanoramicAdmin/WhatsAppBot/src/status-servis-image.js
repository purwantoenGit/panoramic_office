'use strict';

const TIME_ZONE = 'Asia/Jakarta';

const STATUS_LABELS = {
    selesai: ['Selesai', 'p-done'],
    bay: ['Di bay', 'p-bay'],
    washing: ['Washing', 'p-wash'],
    belum: ['Belum mulai', 'p-wait']
};

/** Merender tabel status servis menjadi PNG memakai browser WhatsApp Web (seperti Resume FT). */
async function renderStatusServisImage(browser, view, now = new Date()) {
    if (!browser) {
        throw new Error('WhatsApp browser is not ready.');
    }

    const page = await browser.newPage();
    try {
        await page.setViewport({ width: 1100, height: 800, deviceScaleFactor: 1.5 });
        await page.setContent(createStatusServisHtml(view, formatUpdatedClock(now)), { waitUntil: 'domcontentloaded' });
        const card = await page.$('#card');
        if (!card) {
            throw new Error('Status servis image content was not rendered.');
        }

        return await card.screenshot({ type: 'png' });
    } finally {
        await page.close();
    }
}

function formatUpdatedClock(date) {
    return new Intl.DateTimeFormat('en-GB', {
        timeZone: TIME_ZONE,
        hour: '2-digit',
        minute: '2-digit',
        hourCycle: 'h23'
    }).format(date);
}

function createStatusServisHtml(view, updatedClock) {
    const { counts } = view;
    const chips = [
        [counts.selesai, 'Selesai (RFU OUT)', '#166534'],
        [counts.bay, 'Di bay', '#92400e'],
        [counts.washing, 'Washing', '#1e40af'],
        [counts.belum, 'Belum mulai', '#6b7280'],
        [counts.notWashed, 'Belum dicuci', '#b91c1c']
    ].map(([value, label, color]) =>
        `<span class="chip" style="color:${color}"><b>${value}</b>${label}</span>`).join('');

    return `<!doctype html>
<html lang="id">
<head>
<meta charset="utf-8">
<style>
  * { box-sizing: border-box; }
  body { margin: 0; padding: 0; background: #fff; font-family: "Segoe UI", Arial, sans-serif; color: #1f2a44; }
  #card { width: 1060px; background: #fff; }
  .head { background: linear-gradient(135deg, #263c7f, #1a2d63); color: #fff; padding: 14px 20px; display: flex; justify-content: space-between; align-items: center; border-bottom: 4px solid #f7c400; }
  .head .t { font-size: 11px; letter-spacing: .08em; color: #f7c400; font-weight: 700; text-transform: uppercase; }
  .head .h { font-size: 20px; font-weight: 700; margin-top: 2px; }
  .head .d { text-align: right; font-size: 12px; color: #cdd6f2; line-height: 1.5; }
  .chips { display: flex; gap: 8px; padding: 10px 20px; background: #f4f6fb; border-bottom: 1px solid #e3e8f2; flex-wrap: wrap; }
  .chip { font-size: 11.5px; padding: 3px 10px; border-radius: 999px; font-weight: 600; background: #fff; border: 1px solid #d6dcec; }
  .chip b { font-size: 13px; margin-right: 3px; }
  table { width: 100%; border-collapse: collapse; font-size: 12.5px; }
  th { text-align: left; font-size: 10.5px; text-transform: uppercase; letter-spacing: .05em; color: #6b7280; padding: 8px 10px; background: #fafbfe; border-bottom: 1px solid #e3e8f2; }
  td { padding: 9px 10px; border-bottom: 1px solid #eef1f7; vertical-align: middle; }
  tr:last-child td { border-bottom: 0; }
  .unit { display: block; font-weight: 700; font-size: 13.5px; }
  .plan { color: #6b7280; font-size: 11px; }
  .t { font-variant-numeric: tabular-nums; font-weight: 600; }
  .sub { display: block; font-size: 10.5px; color: #6b7280; font-weight: 500; }
  .ok { color: #15803d; }
  .none { color: #b6bdcc; font-weight: 500; }
  .bad { color: #b91c1c; font-weight: 700; }
  .est { color: #263c7f; }
  .was { text-decoration: line-through; color: #9aa3b5; }
  tr.carry td { background: #fff4d6; color: #92400e; font-size: 11px; font-weight: 700; letter-spacing: .04em; text-transform: uppercase; padding: 7px 10px; border-top: 2px solid #f7c400; }
  .pill { display: inline-block; padding: 2px 9px; border-radius: 999px; font-size: 11px; font-weight: 700; white-space: nowrap; }
  .p-done { background: #dcfce7; color: #166534; }
  .p-bay { background: #fef3c7; color: #92400e; }
  .p-wash { background: #dbeafe; color: #1e40af; }
  .p-wait { background: #eceff5; color: #6b7280; }
  .foot { padding: 8px 20px; font-size: 10.5px; color: #8a93a6; background: #fafbfe; border-top: 1px solid #e3e8f2; display: flex; justify-content: space-between; }
</style>
</head>
<body>
<div id="card">
  <div class="head">
    <div>
      <div class="t">Status berdasarkan RFID</div>
      <div class="h">STATUS SERVIS · ${escapeHtml(view.district)}</div>
    </div>
    <div class="d">${escapeHtml(view.dateLabel)}<br>${view.todayCount} unit${view.carryoverCount ? ` + ${view.carryoverCount} sisa kemarin` : ''} · diperbarui ${escapeHtml(updatedClock)}</div>
  </div>
  <div class="chips">${chips}</div>
  <table>
    <thead>
      <tr><th>Unit</th><th>Washing</th><th>Tyre</th><th>WS IN</th><th>Start Servis</th><th>Est. RFU</th><th>RFU IN</th><th>Finish Servis</th><th>RFU OUT</th><th>RFID Last</th><th>Status</th></tr>
    </thead>
    <tbody>
${view.units.map((unit, index) => (unit.carryover && !view.units[index - 1]?.carryover ? renderCarryoverHeader() : '') + renderRow(unit)).join('\n')}
    </tbody>
  </table>
  <div class="foot"><span>Jam = pembacaan RFID pertama hari ini · RFID Last = pembacaan terbaru</span><span>Panoramic Review</span></div>
</div>
</body>
</html>`;
}

function renderCarryoverHeader() {
    return '      <tr class="carry"><td colspan="11">Unit plan servis kemarin · belum selesai (RFID terakhir masih di Bays)</td></tr>\n';
}

function renderRow(unit) {
    const washing = unit.notWashed
        ? '<td class="bad">Belum dicuci!</td>'
        : unit.washing
            ? `<td class="t ok">${escapeHtml(unit.washing)}</td>`
            : '<td class="none">–</td>';
    const tyre = unit.tyre
        ? `<td class="t ok">${escapeHtml(unit.tyre)}<span class="sub">Tyre</span></td>`
        : '<td class="none">–</td>';
    const wsIn = unit.wsIn
        ? `<td class="t ok">${escapeHtml(unit.wsIn)}${unit.wsBay ? `<span class="sub">${escapeHtml(formatBay(unit.wsBay))}</span>` : ''}</td>`
        : '<td class="none">–</td>';
    const estimate = unit.rfuEstimate
        ? `<td class="t est">${escapeHtml(unit.rfuEstimate)}${unit.rfuEstimateWas ? `<span class="sub was">semula ${escapeHtml(unit.rfuEstimateWas)}</span>` : ''}</td>`
        : '<td class="none">belum ada</td>';
    const last = unit.lastLocation
        ? `<td class="t">${escapeHtml(unit.lastSeen ?? '')}<span class="sub">${escapeHtml(formatBay(unit.lastLocation))}</span></td>`
        : '<td class="none">belum terbaca</td>';
    const [statusLabel, statusClass] = STATUS_LABELS[unit.status] ?? STATUS_LABELS.belum;

    return `      <tr>
        <td><span class="unit">${escapeHtml(unit.equipNo)}</span><span class="plan">Plan ${escapeHtml(unit.plan ?? '-')}</span></td>
        ${washing}
        ${tyre}
        ${wsIn}
        ${clockCell(unit.startServis)}
        ${estimate}
        ${clockCell(unit.rfuIn)}
        ${clockCell(unit.finishServis)}
        ${clockCell(unit.rfuOut)}
        ${last}
        <td><span class="pill ${statusClass}">${statusLabel}</span></td>
      </tr>`;
}

function clockCell(clock) {
    if (!clock) {
        return '<td class="none">–</td>';
    }

    // Jam yang diisi manual ("05:10(Manual)") dibuat merah agar menjadi perhatian.
    return `<td class="t ${String(clock).endsWith('(Manual)') ? 'bad' : 'ok'}">${escapeHtml(clock)}</td>`;
}

/** "BAYS 8 DALAM" -> "Bays 8 Dalam"; nama lain (Washing, RFU OUT) dibiarkan. */
function formatBay(value) {
    const text = String(value);
    return /^bays?\s/i.test(text)
        ? text.toLowerCase().replace(/\b\w/g, (letter) => letter.toUpperCase())
        : text;
}

function escapeHtml(value) {
    return String(value)
        .replaceAll('&', '&amp;')
        .replaceAll('<', '&lt;')
        .replaceAll('>', '&gt;')
        .replaceAll('"', '&quot;')
        .replaceAll("'", '&#39;');
}

module.exports = { createStatusServisHtml, renderStatusServisImage };
