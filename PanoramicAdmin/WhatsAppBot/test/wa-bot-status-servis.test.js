'use strict';

const assert = require('node:assert/strict');
const test = require('node:test');
const {
    describeN8nFailure,
    formatDbValue,
    formatStatusServisMessages,
    parseStatusServisCommand,
    resolveTargetDate
} = require('../src/wa-bot-status-servis');

test('parses the command with and without a day, ignoring case and spacing', () => {
    assert.deepEqual(parseStatusServisCommand('  !Status Servis smms TODAY '), { district: 'SMMS', day: 'today' });
    assert.deepEqual(parseStatusServisCommand('!status servis smms'), { district: 'SMMS', day: 'today' });
    assert.deepEqual(parseStatusServisCommand('!status servis kpcs hari   ini'), { district: 'KPCS', day: 'hari ini' });
    assert.deepEqual(parseStatusServisCommand('!status servis brcb besok'), { district: 'BRCB', day: 'besok' });
});

test('rejects text that is not exactly the command, including SQL-like district values', () => {
    assert.equal(parseStatusServisCommand('status servis smms'), null);
    assert.equal(parseStatusServisCommand('!status servis'), null);
    assert.equal(parseStatusServisCommand('!status servis smms minggu depan'), null);
    assert.equal(parseStatusServisCommand("!status servis smms'; DROP TABLE x;--"), null);
    assert.equal(parseStatusServisCommand('!status servis sm ms'), null);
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
    assert.equal(formatDbValue('1970-01-01T08:00:00.000Z'), '01/01 08:00');
    assert.equal(formatDbValue('08:15:00'), '08:15');
    assert.equal(formatDbValue(''), null);
    assert.equal(formatDbValue(null), null);
    assert.equal(formatDbValue(4), '4');
});

test('formats units with the latest RFU update and the last RFID position', () => {
    const [message] = formatStatusServisMessages({
        district: 'SMMS',
        date: '2026-12-13',
        units: [{
            equipNo: 'DT001',
            planStartDate: '2026-12-13T00:00:00.000Z',
            planStartTime: '08:00:00',
            estimatedLeadTime: 4,
            estimadeRfu: '2026-12-13T12:00:00.000Z',
            updateEstimatedRfu1: '2026-12-13T13:00:00.000Z',
            updateEstimatedRfu2: null,
            updateEstimatedRfu3: null,
            lastRfidTimestamp: '2026-12-13T07:45:00.000Z',
            locationBays: 'BAY 3'
        }, {
            equipNo: 'DT002',
            planStartDate: '2026-12-13T00:00:00.000Z',
            planStartTime: null,
            estimatedLeadTime: null
        }]
    });

    assert.ok(message.includes('STATUS SERVIS · SMMS'));
    assert.ok(message.includes('Minggu, 13 Des 2026 · 2 unit'));
    assert.ok(message.includes('*1. DT001*'));
    assert.ok(message.includes('Mulai: 13/12/2026 08:00 · Lead time: 4'));
    assert.ok(message.includes('Estimasi RFU: 13/12 13:00 (Update 1)'));
    assert.ok(message.includes('Semula: 13/12 12:00'));
    assert.ok(message.includes('📍 BAY 3 · RFID terakhir 13/12 07:45'));
    assert.ok(message.includes('Estimasi RFU: belum ada'));
    assert.ok(message.includes('Belum ada data RFID'));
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
