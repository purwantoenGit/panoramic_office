'use strict';

const assert = require('node:assert/strict');
const test = require('node:test');
const {
    buildStatusServisView,
    createStatusServisCaption,
    describeN8nFailure,
    formatDbValue,
    formatRfu,
    formatStatusServisMessages,
    parseStatusServisCommand,
    resolveTargetDate
} = require('../src/wa-bot-status-servis');

test('parses the command with and without a day, ignoring case and spacing', () => {
    assert.deepEqual(parseStatusServisCommand('  !servis smms TODAY '), { district: 'SMMS', day: 'today', detail: false });
    assert.deepEqual(parseStatusServisCommand('!servis smms'), { district: 'SMMS', day: 'today', detail: false });
    assert.deepEqual(parseStatusServisCommand('!servis kpcs hari   ini'), { district: 'KPCS', day: 'hari ini', detail: false });
    assert.deepEqual(parseStatusServisCommand('!servis brcb besok'), { district: 'BRCB', day: 'besok', detail: false });
});

test('accepts the detail keyword for the full text reply', () => {
    assert.deepEqual(parseStatusServisCommand('!servis smms detail'), { district: 'SMMS', day: 'today', detail: true });
    assert.deepEqual(parseStatusServisCommand('!servis smms besok DETAIL'), { district: 'SMMS', day: 'besok', detail: true });
    assert.equal(parseStatusServisCommand('!servis smms detail besok'), null);
});

test('rejects text that is not exactly the command, including SQL-like district values', () => {
    assert.equal(parseStatusServisCommand('status servis smms'), null);
    assert.equal(parseStatusServisCommand('!servis'), null);
    assert.equal(parseStatusServisCommand('!servis smms minggu depan'), null);
    assert.equal(parseStatusServisCommand("!servis smms'; DROP TABLE x;--"), null);
    assert.equal(parseStatusServisCommand('!servis sm ms'), null);
});

test('resolves the target date on the Asia/Jakarta calendar', () => {
    // 2026-12-12 20:00 UTC sudah 13 Desember 03:00 di Jakarta.
    const now = new Date('2026-12-12T20:00:00Z');
    assert.equal(resolveTargetDate('today', now), '2026-12-13');
    assert.equal(resolveTargetDate('besok', now), '2026-12-14');
    assert.equal(resolveTargetDate('kemarin', now), '2026-12-12');
    assert.equal(resolveTargetDate('hari ini', new Date('2026-12-31T18:00:00Z')), '2027-01-01');
});

test('shows database values without shifting the time zone', () => {
    assert.equal(formatDbValue('2026-12-13T08:30:00.000Z'), '13/12 08:30');
    assert.equal(formatDbValue('2026-12-13T00:00:00.000Z'), '13/12/2026');
    assert.equal(formatDbValue('1970-01-01T08:00:00.000Z'), '08:00');
    assert.equal(formatDbValue('08:15:00'), '08:15');
    assert.equal(formatDbValue(''), null);
    assert.equal(formatDbValue(null), null);
    assert.equal(formatDbValue(4), '4');
});

test('formats the plan time and the Washing > WS IN > RFU IN > RFU OUT stages per unit', () => {
    const [message] = formatStatusServisMessages({
        district: 'SMMS',
        date: '2026-12-13',
        units: [{
            equipNo: 'DT5331',
            planStartDate: '2026-12-13T00:00:00.000Z',
            planStartTime: '1970-01-01T04:30:00.000Z',
            estimatedLeadTime: 11,
            estimadeRfu: '2026-12-13T15:30:00.000Z',
            updateEstimatedRfu1: '2026-12-13T16:00:00.000Z',
            washingAt: '2026-12-13T02:40:00.000Z',
            wsInAt: '2026-12-13T03:30:00.000Z',
            wsBay: 'BAYS 8 DALAM',
            rfuInAt: '2026-12-13T14:50:00.000Z',
            rfuOutAt: null,
            lastLocation: 'RFU IN',
            lastSeen: '2026-12-13T14:50:00.000Z'
        }, {
            equipNo: 'DT4733',
            planStartDate: '2026-12-13T00:00:00.000Z',
            planStartTime: '16:00:00',
            estimatedLeadTime: null,
            washingAt: '2026-12-13T09:10:00.000Z',
            lastLocation: 'Washing',
            lastSeen: '2026-12-13T09:10:00.000Z'
        }, {
            equipNo: 'DT6045',
            planStartDate: '2026-12-13T00:00:00.000Z',
            planStartTime: null
        }]
    });

    assert.ok(message.includes('STATUS SERVIS · SMMS'));
    assert.ok(message.includes('Minggu, 13 Des 2026 · 3 unit'));
    assert.ok(message.includes('*1. DT5331* · Plan 04:30\n✅ Washing: 02:40(RFID)'));
    // Judul "Status berdasarkan RFID" hanya sekali, di atas STATUS SERVIS.
    assert.equal(message.split('Status berdasarkan RFID').length - 1, 1);
    assert.ok(message.startsWith('📡 *Status berdasarkan RFID*\n🔧 *STATUS SERVIS · SMMS*'));
    assert.ok(message.includes('✅ Washing: 02:40(RFID)'));
    assert.ok(message.includes('✅ WS IN: 03:30(RFID) (BAYS 8 DALAM)'));
    assert.ok(message.includes('✅ RFU IN: 14:50(RFID)'));
    assert.ok(message.includes('⏳ RFU OUT: –'));
    assert.ok(message.includes('Estimasi RFU: 13 Dec 16:00 (Update 1)'));
    assert.ok(message.includes('Semula: 13 Dec 15:30'));

    assert.ok(message.includes('*2. DT4733* · Plan 16:00'));
    assert.ok(message.includes('✅ Washing: 09:10(RFID)'));
    assert.ok(message.includes('⏳ WS IN: –'));

    assert.ok(message.includes('*3. DT6045* · Plan -'));
    assert.ok(message.includes('⏳ Washing: –'));
    assert.ok(message.includes('Estimasi RFU: belum ada'));

    // Posisi RFID terakhir selalu tampil; tanpa data berarti belum terbaca hari ini.
    assert.ok(message.includes('📍 RFID Last: RFU IN (14:50)'));
    assert.ok(message.includes('📍 RFID Last: Washing (09:10)'));
    assert.ok(message.includes('📍 RFID Last: belum terbaca hari ini'));
    assert.equal(message.split('RFID Last').length - 1, 3);

    // Urutan: WS IN, Estimasi RFU, RFU IN, RFU OUT, RFID Last.
    const first = message.split('*2. DT4733*')[0];
    const order = ['WS IN', 'Estimasi RFU', 'RFU IN', 'RFU OUT', 'RFID Last'].map(label => first.indexOf(label));
    assert.ok(order.every((position, index) => position >= 0 && (index === 0 || position > order[index - 1])));

    // Tidak menampilkan lead time.
    assert.ok(!message.includes('Lead time'));
    assert.ok(!message.includes('01/01'));
});

test('marks a unit already in a bay without a Washing reading as not washed', () => {
    const [message] = formatStatusServisMessages({
        district: 'SMMS',
        date: '2026-12-13',
        units: [{
            equipNo: 'DT4946',
            planStartTime: '04:30:00',
            washingAt: null,
            wsInAt: '2026-12-13T05:15:00.000Z',
            wsBay: 'BAYS 1 LUAR'
        }, {
            equipNo: 'DT5515',
            planStartTime: '07:30:00',
            washingAt: null,
            wsInAt: null,
            tyreAt: '2026-12-13T06:00:00.000Z'
        }]
    });

    assert.ok(message.includes('⚠️ Washing: Belum Dicuci!'));
    assert.equal(message.split('Belum Dicuci!').length - 1, 2);
    assert.ok(message.includes('✅ WS IN: 05:15(RFID) (BAYS 1 LUAR)'));
});

test('shows the date for readings that pass midnight into the next day', () => {
    const view = buildStatusServisView({
        district: 'SMMS',
        date: '2026-12-13',
        units: [{
            equipNo: 'DT7001',
            planStartTime: '20:00:00',
            washingAt: '2026-12-13T21:00:00.000Z',
            wsInAt: '2026-12-13T22:30:00.000Z',
            rfuInAt: '2026-12-14T01:10:00.000Z',
            rfuOutAt: '2026-12-14T02:20:00.000Z'
        }]
    });

    const [unit] = view.units;
    assert.equal(unit.washing, '21:00(RFID)');
    assert.equal(unit.rfuIn, '14/12 01:10(RFID)');
    assert.equal(unit.rfuOut, '14/12 02:20(RFID)');
    assert.equal(unit.status, 'selesai');
});

test('shows Start Servis after WS IN and marks it (Manual) only when is_loc_ijt_in is true', () => {
    const view = buildStatusServisView({
        district: 'SMMS',
        date: '2026-12-13',
        units: [
            { equipNo: 'DT1', planStartTime: '04:30:00', wsInAt: '2026-12-13T05:00:00.000Z',
              actualStartAt: '2026-12-13T05:10:00.000Z', isLocIjtIn: true },
            { equipNo: 'DT2', planStartTime: '04:30:00', actualStartAt: '2026-12-13T06:20:00.000Z', isLocIjtIn: false },
            { equipNo: 'DT3', planStartTime: '04:30:00', actualStartAt: '2026-12-13T07:30:00.000Z', isLocIjtIn: 'true' },
            { equipNo: 'DT4', planStartTime: '04:30:00' }
        ]
    });

    assert.deepEqual(view.units.map((unit) => unit.startServis),
        ['05:10(Manual)', '06:20', '07:30(Manual)', null]);

    const message = formatStatusServisMessages({
        district: 'SMMS', date: '2026-12-13', units: [{ equipNo: 'DT1', actualStartAt: '2026-12-13T05:10:00.000Z', isLocIjtIn: true }]
    }).join('\n');
    assert.ok(message.includes('WS IN: –\n✅ START SERVIS: 05:10(Manual)'));
});

test('shows Finish Servis after RFU IN and marks it (Manual) only when is_loc_ijt_out is true', () => {
    const view = buildStatusServisView({
        district: 'SMMS',
        date: '2026-12-13',
        units: [
            { equipNo: 'DT1', finishServisAt: '2026-12-13T15:00:00.000Z', isLocIjtOut: true },
            { equipNo: 'DT2', finishServisAt: '2026-12-13T16:10:00.000Z', isLocIjtOut: false },
            { equipNo: 'DT3' }
        ]
    });

    assert.deepEqual(view.units.map((unit) => unit.finishServis), ['15:00(Manual)', '16:10', null]);

    const message = formatStatusServisMessages({
        district: 'SMMS', date: '2026-12-13', units: [{ equipNo: 'DT1', finishServisAt: '2026-12-13T15:00:00.000Z' }]
    }).join('\n');
    assert.ok(message.includes('RFU IN: –\n✅ FINISH SERVIS: 15:00\n⏳ RFU OUT: –'));
});

test('empties RFU IN and RFU OUT read before WS IN, or without any WS IN', () => {
    const [message] = formatStatusServisMessages({
        district: 'SMMS',
        date: '2026-12-13',
        units: [{
            equipNo: 'DT4668',
            planStartTime: '04:30:00',
            washingAt: '2026-12-13T02:00:00.000Z',
            wsInAt: '2026-12-13T07:30:00.000Z',
            wsBay: 'BAYS 8 DALAM',
            rfuInAt: '2026-12-13T01:45:00.000Z',
            rfuOutAt: '2026-12-13T03:24:00.000Z'
        }, {
            equipNo: 'DT4946',
            planStartTime: '04:30:00',
            washingAt: '2026-12-13T02:00:00.000Z',
            rfuInAt: '2026-12-13T06:00:00.000Z'
        }, {
            equipNo: 'DT5331',
            planStartTime: '04:30:00',
            washingAt: '2026-12-13T02:00:00.000Z',
            wsInAt: '2026-12-13T03:30:00.000Z',
            wsBay: 'BAYS 1 LUAR',
            rfuInAt: '2026-12-13T03:30:00.000Z',
            rfuOutAt: '2026-12-13T09:15:00.000Z'
        }]
    });

    const [first, second, third] = message.split(/\*\d\. /).slice(1);
    assert.ok(first.includes('⏳ RFU IN: –') && first.includes('⏳ RFU OUT: –'));
    assert.ok(second.includes('⏳ RFU IN: –'));
    // Sama persis dengan jam WS IN masih dihitung.
    assert.ok(third.includes('✅ RFU IN: 03:30(RFID)') && third.includes('✅ RFU OUT: 09:15(RFID)'));
});

test('shows Tyre IN only for units that were read at Tyre, between Washing and WS IN', () => {
    const [message] = formatStatusServisMessages({
        district: 'SMMS',
        date: '2026-12-13',
        units: [{
            equipNo: 'DT1111',
            planStartTime: '04:30:00',
            washingAt: '2026-12-13T02:00:00.000Z',
            tyreAt: '2026-12-13T02:40:00.000Z',
            wsInAt: '2026-12-13T03:30:00.000Z',
            wsBay: 'BAYS 2 LUAR'
        }, {
            equipNo: 'DT2222',
            planStartTime: '04:30:00',
            washingAt: '2026-12-13T02:00:00.000Z',
            wsInAt: '2026-12-13T03:30:00.000Z',
            wsBay: 'BAYS 2 LUAR'
        }, {
            equipNo: 'DT3333',
            planStartTime: '05:00:00',
            tyreAt: '2026-12-13T03:00:00.000Z'
        }]
    });

    assert.ok(message.includes('✅ Washing: 02:00(RFID)\n✅ Tyre IN: 02:40(RFID)\n✅ WS IN: 03:30(RFID) (BAYS 2 LUAR)'));
    assert.equal(message.split('Tyre IN').length - 1, 2);
    assert.ok(message.includes('✅ Washing: 02:00(RFID)\n✅ WS IN: 03:30(RFID) (BAYS 2 LUAR)'));
    // Terbaca di Tyre tanpa Washing berarti belum dicuci.
    assert.ok(message.includes('⚠️ Washing: Belum Dicuci!\n✅ Tyre IN: 03:00(RFID)'));
});

test('writes the RFU estimate date as day and English month', () => {
    assert.equal(formatRfu('2026-12-13T17:30:00.000Z'), '13 Dec 17:30');
    assert.equal(formatRfu('2026-01-05T00:00:00.000Z'), '5 Jan');
    assert.equal(formatRfu(null), null);
});

test('explains the likely cause of an n8n failure without exposing the URL or token', () => {
    const http = (status) => Object.assign(new Error(`n8n returned HTTP ${status}.`), { status });

    assert.match(describeN8nFailure(http(403)), /token/);
    assert.match(describeN8nFailure(http(404)), /belum aktif/);
    assert.match(describeN8nFailure(http(500)), /Executions/);
    assert.match(describeN8nFailure(new TypeError('fetch failed')), /tidak dapat dijangkau/);
    assert.match(describeN8nFailure(new SyntaxError('Unexpected token')), /bukan JSON/);
    assert.match(describeN8nFailure(new Error('N8N_STATUS_SERVIS_WEBHOOK_URL is not configured.')), /\.env/);
    assert.equal(describeN8nFailure(new Error('other')), 'Periksa workflow n8n dan log bot.');
});

test('says so when nothing is scheduled and splits long output within the WhatsApp limit', () => {
    const empty = formatStatusServisMessages({ district: 'SMMS', date: '2026-12-13', units: [] });
    assert.equal(empty.length, 1);
    assert.ok(empty[0].includes('Tidak ada jadwal servis'));

    const units = Array.from({ length: 80 }, (_, index) => ({
        equipNo: `DT${String(index).padStart(3, '0')}`,
        planStartDate: '2026-12-13',
        planStartTime: '08:00:00',
        locationBays: `BAY ${index} ${'x'.repeat(40)}`
    }));
    const messages = formatStatusServisMessages({ district: 'SMMS', date: '2026-12-13', units });
    assert.ok(messages.length > 1);
    assert.ok(messages.every(message => message.length <= 3500));
});

const sampleResult = {
    district: 'SMMS',
    date: '2026-12-13',
    units: [
        { equipNo: 'DT4668', planStartTime: '04:30:00', wsInAt: '2026-12-13T07:30:00.000Z', wsBay: 'BAYS 1 DALAM',
          estimadeRfu: '2026-12-13T17:30:00.000Z', lastLocation: 'BAYS 1 DALAM', lastSeen: '2026-12-13T16:44:00.000Z' },
        { equipNo: 'DT5331', planStartTime: '04:30:00', washingAt: '2026-12-13T02:37:00.000Z',
          wsInAt: '2026-12-13T07:33:00.000Z', wsBay: 'BAYS 8 DALAM', rfuOutAt: '2026-12-13T16:25:00.000Z',
          estimadeRfu: '2026-12-13T15:30:00.000Z', updateEstimatedRfu1: '2026-12-13T16:40:00.000Z',
          lastLocation: 'RFU OUT', lastSeen: '2026-12-13T16:25:00.000Z' },
        { equipNo: 'DT4733', planStartTime: '16:00:00', washingAt: '2026-12-13T09:10:00.000Z' },
        { equipNo: 'DT6045', planStartTime: '19:00:00' }
    ]
};

test('builds a status per unit and a summary count shared by text and image', () => {
    const view = buildStatusServisView(sampleResult);

    assert.deepEqual(view.units.map(unit => unit.status), ['bay', 'selesai', 'washing', 'belum']);
    assert.deepEqual(view.counts, { selesai: 1, bay: 1, washing: 1, belum: 1, notWashed: 1 });
    assert.equal(view.units[0].notWashed, true);
    assert.equal(view.units[1].rfuEstimate, '13 Dec 16:40');
    assert.equal(view.units[1].rfuEstimateWas, '13 Dec 15:30');
});

test('lists unfinished units planned yesterday separately after today\'s units', () => {
    const result = {
        ...sampleResult,
        units: [
            { equipNo: 'DT1111', isCarryover: true, planStartDate: '2026-12-12T00:00:00.000Z', planStartTime: '20:00:00',
              washingAt: '2026-12-12T21:00:00.000Z', wsInAt: '2026-12-12T22:00:00.000Z',
              lastLocation: 'BAYS 2 LUAR', lastSeen: '2026-12-13T01:20:00.000Z' },
            ...sampleResult.units
        ]
    };
    const view = buildStatusServisView(result);

    assert.equal(view.todayCount, 4);
    assert.equal(view.carryoverCount, 1);
    assert.deepEqual(view.counts, { selesai: 1, bay: 1, washing: 1, belum: 1, notWashed: 1 });
    assert.equal(view.units.at(-1).equipNo, 'DT1111');
    assert.equal(view.units.at(-1).plan, '12/12 20:00');
    assert.equal(view.units.at(-1).lastSeen, '13/12 01:20');
    assert.equal(view.units.at(-1).washing, '12/12 21:00(RFID)');
    assert.equal(view.units.at(-1).wsIn, '12/12 22:00(RFID)');
    assert.equal(view.units[0].wsIn, '07:30(RFID)');

    const text = formatStatusServisMessages(result).join('\n');
    assert.ok(text.includes('UNIT PLAN SERVIS KEMARIN'));
    assert.ok(text.indexOf('DT6045') < text.indexOf('UNIT PLAN SERVIS KEMARIN'));
    assert.ok(createStatusServisCaption(view, { district: 'SMMS', day: 'today' }).includes('Sisa plan servis kemarin (belum selesai): *DT1111*'));
});

test('writes a short caption with the summary, unsorted names and the detail command', () => {
    const view = buildStatusServisView(sampleResult);
    const caption = createStatusServisCaption(view, { district: 'SMMS', day: 'today' });

    assert.ok(caption.includes('STATUS SERVIS · SMMS'));
    assert.ok(caption.includes('4 unit: ✅ 1 selesai · 🔧 1 di bay · 🚿 1 washing · ⏳ 1 belum mulai'));
    assert.ok(caption.includes('⚠️ Belum dicuci: *DT4668*'));
    assert.ok(caption.includes('*!servis smms detail*'));
    assert.ok(createStatusServisCaption(view, { district: 'SMMS', day: 'besok' }).includes('*!servis smms besok detail*'));

    const clean = buildStatusServisView({ ...sampleResult, units: [sampleResult.units[3]] });
    assert.ok(!createStatusServisCaption(clean, { district: 'SMMS', day: 'today' }).includes('Belum dicuci'));
});

test('renders the image HTML with escaped values and status pills', () => {
    const { createStatusServisHtml } = require('../src/status-servis-image');
    const html = createStatusServisHtml(buildStatusServisView({
        ...sampleResult,
        units: [{ ...sampleResult.units[0], equipNo: '<b>DT</b>' }, sampleResult.units[1]]
    }), '17:05');

    assert.ok(html.includes('STATUS SERVIS · SMMS'));
    assert.ok(html.includes('&lt;b&gt;DT&lt;/b&gt;'));
    assert.ok(!html.includes('<b>DT</b>'));
    assert.ok(html.includes('Belum dicuci!'));
    assert.ok(html.includes('Bays 1 Dalam'));
    assert.ok(html.includes('semula 13 Dec 15:30'));
    assert.ok(html.includes('p-done') && html.includes('p-bay'));
    assert.ok(html.includes('diperbarui 17:05'));
});