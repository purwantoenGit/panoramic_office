'use strict';

const { normalizeWhatsAppId } = require('./config');
const MOM_COMMAND_PATTERN = /^!mom\s+(.+?)\s+kemarin$/i;
const PANO_PREFIX_PATTERN = /^@pano\b/i;
const MAX_MESSAGE_LENGTH = 3500;

function createMomHandler({ config, client, panoramicApi, activeRequests }) {
    return async function handleMom(message) {
        const body = String(message.body || '').trim();
        const isLegacyCommand = /^!mom(?:\s|$)/i.test(body);
        const isPanoMessage = PANO_PREFIX_PATTERN.test(body);
        if (!isLegacyCommand && !isPanoMessage) {
            return false;
        }

        const legacyCommand = isLegacyCommand ? parseMomCommand(body) : null;
        if (isLegacyCommand && !legacyCommand) {
            await message.reply('Format perintah: !mom <Project/Status> kemarin');
            return true;
        }

        const senderId = normalizeWhatsAppId(message.author || message.from);
        const chatId = normalizeWhatsAppId(message.from);
        if (!config.allowedSenders.has(senderId) && !config.allowedSenders.has(chatId)) {
            console.warn('Ignored MoM command from an unapproved sender.');
            return true;
        }

        const requestId = `mom:${chatId}`;
        if (activeRequests.has(requestId)) {
            await message.reply('Permintaan MoM untuk grup ini sedang diproses.');
            return true;
        }

        activeRequests.add(requestId);
        try {
            let command = legacyCommand;
            if (isPanoMessage) {
                const rules = await panoramicApi.getBotCommandRules();
                const matchingRule = findMatchingBotRule(body, rules);
                if (!matchingRule) {
                    await message.reply(
                        'Kata pemicu @pano tidak ditemukan pada Master Bot. Periksa kata pemicu dan status aktifnya.'
                    );
                    return true;
                }
                command = { filter: matchingRule.filterValue };
            }

            const date = getYesterdayJakartaDate();
            const result = await panoramicApi.getMom(command.filter, date);
            const replies = formatMomMessages(result, date);
            for (const reply of replies) {
                await client.sendMessage(message.from, reply);
            }
        } catch (error) {
            console.error('Unable to get Project Issue MoM:', error);
            await message.reply('Gagal memuat MoM Project Issue. Periksa koneksi aplikasi dan log bot.');
        } finally {
            activeRequests.delete(requestId);
        }

        return true;
    };
}

function parseMomCommand(body) {
    const text = String(body || '').trim();
    const match = text.match(MOM_COMMAND_PATTERN);
    const filter = match?.[1]?.trim();
    return filter ? { filter } : null;
}

function findMatchingBotRule(body, rules) {
    if (!PANO_PREFIX_PATTERN.test(String(body || '')) || !Array.isArray(rules)) {
        return null;
    }

    const request = String(body).replace(PANO_PREFIX_PATTERN, '');
    return rules.find(rule => {
        if (String(rule?.botKey || '').toLowerCase() !== 'mom' || rule.active === false) {
            return false;
        }

        const triggerWords = String(rule.triggerWords || '')
            .split(',')
            .map(word => word.trim())
            .filter(Boolean);
        return triggerWords.length > 0 &&
            triggerWords.every(word => containsWholePhrase(request, word));
    }) || null;
}

function containsWholePhrase(text, phrase) {
    const escapedPhrase = phrase.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    return new RegExp(
        `(^|[^\\p{L}\\p{N}_])${escapedPhrase}(?=$|[^\\p{L}\\p{N}_])`,
        'iu'
    ).test(text);
}

function getYesterdayJakartaDate(now = new Date()) {
    const parts = new Intl.DateTimeFormat('en-CA', {
        timeZone: 'Asia/Jakarta',
        year: 'numeric',
        month: '2-digit',
        day: '2-digit'
    }).formatToParts(now);
    const values = Object.fromEntries(parts.map(part => [part.type, part.value]));
    return new Date(Date.UTC(
        Number(values.year),
        Number(values.month) - 1,
        Number(values.day) - 1
    )).toISOString().slice(0, 10);
}

function formatMomMessages(result, date, maxLength = MAX_MESSAGE_LENGTH) {
    const issues = Array.isArray(result.issues) ? result.issues : [];
    const lines = [];

    if (issues.length === 0) {
        lines.push(
            `Tidak ada MoM pada ${formatDate(date)}.`,
            '',
            'Seluruh MoM Otomatis sent to WA & Email, please cek email for Follow up!'
        );
        return splitMessages(lines, maxLength);
    }

    for (const [index, issue] of issues.entries()) {
        lines.push(
            ...(index > 0 ? [''] : []),
            `*${index + 1}. ${issue.project || '(Project tidak tersedia)'} · ${issue.statusProject || '-'}*`,
            `Strategic Action: ${issue.strategicAction || '-'}`,
            `📅 Tanggal: ${formatDate(issue.tanggal || date)}`
        );
        if (issue.dueDate) {
            lines.push(`⏰ Due Date: ${formatDate(issue.dueDate)}`);
        }

        const actionPlans = Array.isArray(issue.actionPlans) ? issue.actionPlans : [];
        if (actionPlans.length === 0) {
            lines.push('📋 *Action Plan: belum ada.*');
        }
        for (const [planIndex, plan] of actionPlans.entries()) {
            lines.push(
                ...(planIndex > 0 ? [''] : []),
                `📋 *Action Plan ${planIndex + 1}: ${plan.actionPlan || '-'}*`,
                `  *Status: ${plan.status || '-'}* · Issuer: ${plan.issuer || '-'}`,
                `  👤 PIC: ${Array.isArray(plan.pics) && plan.pics.length ? plan.pics.join(', ') : '-'}`,
                `  Feedback: ${plan.feedback || 'Belum ada feedback.'}`
            );
        }
    }
    lines.push(
        '',
        'Seluruh MoM Otomatis sent to WA & Email, please cek email for Follow up!'
    );

    return splitMessages(lines, maxLength);
}

function formatDate(value) {
    const match = String(value || '').match(/^(\d{4})-(\d{2})-(\d{2})/);
    return match ? `${match[3]}/${match[2]}/${match[1]}` : '-';
}

function splitMessages(lines, maxLength) {
    const messages = [];
    let current = '';

    for (const line of lines) {
        if (line.length > maxLength) {
            if (current) {
                messages.push(current);
                current = '';
            }

            let remaining = line;
            while (remaining.length > maxLength) {
                let splitAt = maxLength;
                const lastCodeUnit = remaining.charCodeAt(splitAt - 1);
                if (lastCodeUnit >= 0xD800 && lastCodeUnit <= 0xDBFF) {
                    splitAt--;
                }
                messages.push(remaining.slice(0, splitAt));
                remaining = remaining.slice(splitAt);
            }
            current = remaining;
            continue;
        }

        const next = current ? `${current}\n${line}` : line;
        if (next.length > maxLength && current) {
            messages.push(current);
            current = line;
        } else {
            current = next;
        }
    }

    if (current) {
        messages.push(current);
    }
    return messages;
}

module.exports = {
    createMomHandler,
    findMatchingBotRule,
    formatMomMessages,
    getYesterdayJakartaDate,
    parseMomCommand
};
