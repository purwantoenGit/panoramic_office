'use strict';

const { normalizeWhatsAppId } = require('./config');
const { findMatchingBotRule, formatMomMessages } = require('./wa-bot-mom');

const PANO_PREFIX_PATTERN = /^@pano\b/i;
const MAX_MESSAGE_LENGTH = 3500;
const FOOTER = 'Seluruh MoM Otomatis sent to WA & Email, please cek email for Follow up!';

function createMomWdiHandler({ config, client, panoramicApi, activeRequests, now = () => new Date() }) {
    return async function handleMomWdi(message) {
        const body = String(message.body || '').trim();
        if (!isWdiWeeklyRequest(body)) {
            return false;
        }

        const senderId = normalizeWhatsAppId(message.author || message.from);
        const chatId = normalizeWhatsAppId(message.from);
        if (!config.allowedSenders.has(senderId) && !config.allowedSenders.has(chatId)) {
            console.warn('Ignored WDI weekly MoM command from an unapproved sender.');
            return true;
        }

        const requestId = `mom:${chatId}`;
        if (activeRequests.has(requestId)) {
            await message.reply('Permintaan MoM untuk grup ini sedang diproses.');
            return true;
        }

        activeRequests.add(requestId);
        try {
            const rules = await panoramicApi.getBotCommandRules();
            const wdiRules = Array.isArray(rules)
                ? rules.filter(rule => String(rule?.filterValue || '').trim().toUpperCase() === 'WDI')
                : [];
            const matchingRule = findMatchingBotRule(body, wdiRules);
            if (!matchingRule) {
                await message.reply(
                    'Aturan MoM WDI minggu ini tidak ditemukan di Master Bot. ' +
                    'Pastikan kata pemicu mom,wdi,minggu,ini dan filter WDI aktif.'
                );
                return true;
            }

            const dates = getCurrentWeekJakartaDates(now());
            const results = await Promise.all(
                dates.map(date => panoramicApi.getMom(matchingRule.filterValue, date))
            );
            const issues = results.flatMap((result, index) =>
                (Array.isArray(result?.issues) ? result.issues : [])
                    .map(issue => ({
                        ...issue,
                        tanggal: issue.tanggal || dates[index]
                    }))
            ).sort((left, right) =>
                String(left.tanggal).localeCompare(String(right.tanggal))
            );

            const replies = issues.length > 0
                ? formatMomMessages({ issues }, dates[0], MAX_MESSAGE_LENGTH)
                : [
                    `Tidak ada MoM WDI pada minggu ini (${formatDate(dates[0])}–${formatDate(dates[6])}).\n\n${FOOTER}`
                ];
            for (const reply of replies) {
                await client.sendMessage(message.from, reply);
            }
        } catch (error) {
            console.error('Unable to get WDI weekly Project Issue MoM:', error);
            await message.reply('Gagal memuat MoM WDI minggu ini. Periksa koneksi aplikasi dan log bot.');
        } finally {
            activeRequests.delete(requestId);
        }

        return true;
    };
}

function isWdiWeeklyRequest(body) {
    if (!PANO_PREFIX_PATTERN.test(body)) {
        return false;
    }

    const request = body.replace(PANO_PREFIX_PATTERN, '');
    return ['mom', 'wdi', 'minggu', 'ini'].every(word => containsWholePhrase(request, word));
}

function getCurrentWeekJakartaDates(now = new Date()) {
    const parts = new Intl.DateTimeFormat('en-CA', {
        timeZone: 'Asia/Jakarta',
        year: 'numeric',
        month: '2-digit',
        day: '2-digit'
    }).formatToParts(now);
    const values = Object.fromEntries(parts.map(part => [part.type, part.value]));
    const monday = new Date(Date.UTC(
        Number(values.year),
        Number(values.month) - 1,
        Number(values.day)
    ));
    const daysSinceMonday = (monday.getUTCDay() + 6) % 7;
    monday.setUTCDate(monday.getUTCDate() - daysSinceMonday);

    return Array.from({ length: 7 }, (_, index) => {
        const date = new Date(monday);
        date.setUTCDate(monday.getUTCDate() + index);
        return date.toISOString().slice(0, 10);
    });
}

function containsWholePhrase(text, phrase) {
    const escapedPhrase = phrase.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    return new RegExp(
        `(^|[^\\p{L}\\p{N}_])${escapedPhrase}(?=$|[^\\p{L}\\p{N}_])`,
        'iu'
    ).test(text);
}

function formatDate(value) {
    const match = String(value || '').match(/^(\d{4})-(\d{2})-(\d{2})/);
    return match ? `${match[3]}/${match[2]}/${match[1]}` : '-';
}

module.exports = {
    createMomWdiHandler,
    getCurrentWeekJakartaDates,
    isWdiWeeklyRequest
};
