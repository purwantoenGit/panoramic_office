'use strict';

const assert = require('node:assert/strict');
const test = require('node:test');
const {
    createMomWdiHandler,
    getCurrentWeekJakartaDates,
    isWdiWeeklyRequest
} = require('../src/wa-bot-mom-wdi');

test('resolves the current Jakarta week from Monday through Sunday', () => {
    assert.deepEqual(
        getCurrentWeekJakartaDates(new Date('2026-12-04T07:00:00.000Z')),
        [
            '2026-11-30',
            '2026-12-01',
            '2026-12-02',
            '2026-12-03',
            '2026-12-04',
            '2026-12-05',
            '2026-12-06'
        ]
    );
    assert.deepEqual(
        getCurrentWeekJakartaDates(new Date('2026-12-06T18:00:00.000Z')),
        [
            '2026-12-07',
            '2026-12-08',
            '2026-12-09',
            '2026-12-10',
            '2026-12-11',
            '2026-12-12',
            '2026-12-13'
        ]
    );
});

test('recognizes only @pano WDI weekly MoM requests', () => {
    assert.equal(isWdiWeeklyRequest('@pano mom wdi minggu ini apa?'), true);
    assert.equal(isWdiWeeklyRequest('@pano mom wdi minggu lalu'), false);
    assert.equal(isWdiWeeklyRequest('tolong @pano mom wdi minggu ini'), false);
});

test('queries every date in the week and sends the matching WDI issues', async () => {
    const calls = [];
    const messages = [];
    const handler = createMomWdiHandler({
        config: { allowedSenders: new Set(['123@g.us']) },
        client: { sendMessage: async (chatId, text) => messages.push({ chatId, text }) },
        panoramicApi: {
            getBotCommandRules: async () => [{
                botKey: 'mom',
                triggerWords: 'mom,wdi,minggu,ini',
                filterValue: 'WDI',
                active: true
            }],
            getMom: async (filter, date) => {
                calls.push({ filter, date });
                return {
                    issues: date === '2026-12-02'
                        ? [{ project: 'WDI', tanggal: date, strategicAction: 'Weekly review', actionPlans: [] }]
                        : []
                };
            }
        },
        activeRequests: new Set(),
        now: () => new Date('2026-12-04T07:00:00.000Z')
    });

    const handled = await handler({
        body: '@pano mom wdi minggu ini apa?',
        from: '123@g.us',
        reply: async text => messages.push({ chatId: '123@g.us', text })
    });

    assert.equal(handled, true);
    assert.equal(calls.length, 7);
    assert.ok(calls.every(call => call.filter === 'WDI'));
    assert.deepEqual(calls.map(call => call.date), getCurrentWeekJakartaDates(
        new Date('2026-12-04T07:00:00.000Z')
    ));
    assert.equal(messages.length, 1);
    assert.equal(messages[0].chatId, '123@g.us');
    assert.ok(messages[0].text.includes('WDI'));
    assert.ok(messages[0].text.includes('02/12/2026'));
});
