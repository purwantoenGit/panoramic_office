'use strict';

const assert = require('node:assert/strict');
const test = require('node:test');
const {
    findMatchingBotRule,
    formatMomMessages,
    getYesterdayJakartaDate,
    parseMomCommand
} = require('../src/wa-bot-mom');

test('parses the !mom Project/Status kemarin command case-insensitively', () => {
    assert.deepEqual(parseMomCommand('  !MOM P5M kemarin  '), { filter: 'P5M' });
    assert.deepEqual(parseMomCommand('!mom Project P5M KEMARIN'), { filter: 'Project P5M' });
    assert.equal(parseMomCommand('!mom p5m hari ini'), null);
});

test('matches @pano messages against active rules from Master Bot', () => {
    const rule = {
        botKey: 'mom',
        triggerWords: 'mom,p5m,kemarin',
        filterValue: 'P5M'
    };

    assert.equal(findMatchingBotRule('@pano apa MoM P5M kemarin?', [rule]), rule);
    assert.equal(findMatchingBotRule('@pano cari MoM untuk kemarin di P5M ya', [rule]), rule);
    assert.equal(findMatchingBotRule('tolong @pano mom p5m kemarin', [rule]), null);
    assert.equal(findMatchingBotRule('@pano panorama p5m kemarin', [rule]), null);
    assert.equal(findMatchingBotRule('@pano mom p5m kemarin', [
        { ...rule, active: false }
    ]), null);
    assert.equal(findMatchingBotRule('@pano mom p5m kemarin', [
        { ...rule, botKey: 'unknown' }
    ]), null);
});

test('supports configurable multiword trigger phrases', () => {
    const rule = {
        botKey: 'mom',
        triggerWords: 'meeting minutes, p5m, yesterday',
        filterValue: 'P5M'
    };

    assert.equal(
        findMatchingBotRule('@pano show Meeting Minutes for P5M yesterday',
            [rule]),
        rule
    );
});

test('resolves kemarin using the Jakarta calendar date', () => {
    assert.equal(getYesterdayJakartaDate(new Date('2026-12-01T17:30:00.000Z')), '2026-12-01');
    assert.equal(getYesterdayJakartaDate(new Date('2026-12-02T18:00:00.000Z')), '2026-12-02');
});

test('formats matching Project Issue MoM and handles an empty result', () => {
    const messages = formatMomMessages({
        issues: [{
            project: 'P5M',
            statusProject: 'Open',
            tanggal: '2026-12-01T00:00:00',
            strategicAction: 'Review progress',
            actionPlans: [{
                actionPlan: 'Follow up with owner',
                status: 'Progress',
                issuer: 'Issuer',
                pics: ['PIC One', 'PIC Two'],
                feedback: 'On track'
            }, {
                actionPlan: 'Confirm delivery',
                status: 'Closed',
                issuer: 'Issuer Two',
                pics: ['PIC Three'],
                feedback: 'Done'
            }]
        }]
    }, '2026-12-01');

    assert.equal(messages.length, 1);
    assert.ok(messages[0].includes('01/12/2026'));
    assert.ok(messages[0].includes('P5M · Open'));
    assert.ok(messages[0].includes('📋 *Action Plan 1: Follow up with owner*'));
    assert.ok(messages[0].includes('*Status: Progress* · Issuer: Issuer'));
    assert.ok(messages[0].includes('👤 PIC: PIC One, PIC Two'));
    assert.ok(messages[0].includes('Feedback: On track\n\n📋 *Action Plan 2: Confirm delivery*'));
    assert.ok(!messages[0].includes('MoM Project Issue'));
    assert.ok(!messages[0].includes('Project/Status'));
    assert.ok(!messages[0].includes('🔎'));
    assert.ok(!messages[0].includes('🎯'));
    assert.ok(!messages[0].includes('📝'));
    assert.ok(messages[0].includes('📅 Tanggal:'));
    assert.ok(messages[0].includes('📋 *Action Plan'));
    assert.ok(messages[0].includes(
        'Seluruh MoM Otomatis sent to WA & Email, please cek email for Follow up!'
    ));

    const emptyResult = formatMomMessages({ issues: [] }, '2026-12-01');
    assert.equal(
        emptyResult[0],
        'Tidak ada MoM pada 01/12/2026.\n\n' +
        'Seluruh MoM Otomatis sent to WA & Email, please cek email for Follow up!'
    );
});

test('splits long MoM fields without exceeding the WhatsApp message limit', () => {
    const messages = formatMomMessages({
        issues: [{
            project: 'P5M',
            statusProject: 'Open',
            strategicAction: 'Review progress',
            actionPlans: [{
                actionPlan: 'Follow up '.repeat(400),
                status: 'Progress',
                issuer: 'Issuer',
                pics: [],
                feedback: null
            }]
        }]
    }, '2026-12-01');

    assert.ok(messages.length > 1);
    assert.ok(messages.every(message => message.length <= 3500));
    assert.ok(messages.join('').includes('Follow up'));
});
