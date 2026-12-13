'use strict';

const { normalizeWhatsAppId } = require('./config');

const TIME_ZONE = 'Asia/Jakarta';
const DAY_NAMES = ['Minggu', 'Senin', 'Selasa', 'Rabu', 'Kamis', 'Jumat', 'Sabtu'];
const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'Mei', 'Jun', 'Jul', 'Agu', 'Sep', 'Okt', 'Nov', 'Des'];
const DAY_OFFSETS = new Map([
    ['today', 0],
    ['hari ini', 0],
    ['hariini', 0],
    ['besok', 1],
    ['tomorrow', 1],
    ['kemarin', -1],
    ['yesterday', -1]
]);
const COMMAND_PATTERN = /^!status\s+servis\s+([a-z0-9_-]{2,10})(?:\s+(today|hari\s+ini|hariini|besok|tomorrow|kemarin|yesterday))?$/i;

function createStatusServisHandler({ config, client, n8nWebhook, activeRequests }) {
    return async function handleStatusServis(message) {
        const command = parseStatusServisCommand(message.body);
        if (!command) {
            return false;
        }

        if (!String(message.from || '').endsWith('@g.us')) {
            await message.reply('Kirim perintah !status servis dari dalam grup WhatsApp.');
            return true;
        }

        const chatId = normalizeWhatsAppId(message.from);
        if (!config.statusServisGroupIds?.has(chatId)) {
            await message.reply('Perintah status servis belum diaktifkan untuk grup ini. Hubungi admin bot.');
            return true;
        }

        const requestId = `status-servis:${chatId}`;
        if (activeRequests.has(requestId)) {
            await message.reply('Permintaan status servis sedang diproses.');
            return true;
        }

        activeRequests.add(requestId);
        try {
            const result = await n8nWebhook.runStatusServis({
                district: command.district,
                day: command.day,
                date: resolveTargetDate(command.day),
                text: message.body,
                chatId: message.from,
                senderId: message.author || message.from,
                receivedAt: new Date().toISOString()
            });
            const replies = formatStatusServisMessages({
                district: command.district,
                date: resolveTargetDate(command.day),
                ...result
            });
            for (const [index, reply] of replies.entries()) {
                if (index === 0) {
                    await message.reply(reply);
                } else {
                    await client.sendMessage(message.from, reply);
                }
            }
        } catch (error) {
            console.error('Unable to get status servis through n8n:', error);
            await message.reply(`Gagal memuat status servis. ${describeN8nFailure(error)}`);
        } finally {
            activeRequests.delete(requestId);
        }

        return true;
    };
}

/** Petunjuk singkat penyebab kegagalan n8n (tanpa membocorkan URL atau token). */
function describeN8nFailure(error) {
    const message = String(error?.message || '');
    if (message.includes('N8N_STATUS_SERVIS_WEBHOOK_URL')) {
        return 'URL webhook n8n belum diisi di .env bot.';
    }

    switch (error?.status) {
        case 401:
        case 403:
            return 'Ditolak n8n (HTTP 403): token webhook tidak cocok.';
        case 404:
            return 'Webhook n8n tidak ditemukan (HTTP 404): workflow belum aktif atau URL salah.';
        default:
            break;
    }

    if (error?.status >= 500) {
        return `Workflow n8n error (HTTP ${error.status}). Lihat tab Executions di n8n.`;
    }

    if (error instanceof SyntaxError) {
        return 'Balasan n8n bukan JSON yang valid. Periksa node Respond to Webhook.';
    }

    if (error?.name === 'TimeoutError' || error?.name === 'AbortError') {
        return 'n8n tidak menjawab tepat waktu.';
    }

    if (error instanceof TypeError) {
        return 'n8n tidak dapat dijangkau dari komputer bot. Periksa host, port, dan jaringan.';
    }

    return 'Periksa workflow n8n dan log bot.';
}

/** Mengurai "!status servis smms today"; mengembalikan null bila bukan perintah ini. */
function parseStatusServisCommand(body) {
    const match = COMMAND_PATTERN.exec(String(body || '').trim());
    if (!match) {
        return null;
    }

    const day = (match[2] || 'today').toLowerCase().replace(/\s+/g, ' ');
    return { district: match[1].toUpperCase(), day: day === 'hariini' ? 'hari ini' : day };
}

/** Tanggal target (YYYY-MM-DD) menurut kalender Asia/Jakarta. */
function resolveTargetDate(day, now = new Date()) {
    const offset = DAY_OFFSETS.get(day) ?? 0;
    const [year, month, date] = new Intl.DateTimeFormat('en-CA', {
        timeZone: TIME_ZONE,
        year: 'numeric',
        month: '2-digit',
        day: '2-digit'
    }).format(now).split('-').map(Number);

    return new Date(Date.UTC(year, month - 1, date + offset)).toISOString().slice(0, 10);
}

function formatLongDate(isoDate) {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(String(isoDate || ''));
    if (!match) {
        return String(isoDate || '-');
    }

    const weekday = new Date(Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]))).getUTCDay();
    return `${DAY_NAMES[weekday]}, ${Number(match[3])} ${MONTH_NAMES[Number(match[2]) - 1]} ${match[1]}`;
}

/**
 * Menampilkan nilai tanggal/jam dari SQL Server apa adanya (tanpa konversi zona waktu), karena
 * data sumber sudah memakai jam lokal: "2026-12-13T08:30:00.000Z" -> "13/12 08:30".
 */
function formatDbValue(value) {
    if (value === null || value === undefined || String(value).trim() === '') {
        return null;
    }

    const text = String(value).trim();
    const dateTime = /^(\d{4})-(\d{2})-(\d{2})[T ](\d{2}):(\d{2})/.exec(text);
    if (dateTime) {
        // Jam 00:00 pada kolom tanggal berarti tidak ada informasi jam.
        return dateTime[4] === '00' && dateTime[5] === '00'
            ? `${dateTime[3]}/${dateTime[2]}/${dateTime[1]}`
            : `${dateTime[3]}/${dateTime[2]} ${dateTime[4]}:${dateTime[5]}`;
    }

    const dateOnly = /^(\d{4})-(\d{2})-(\d{2})$/.exec(text);
    if (dateOnly) {
        return `${dateOnly[3]}/${dateOnly[2]}/${dateOnly[1]}`;
    }

    const timeOnly = /^(\d{2}):(\d{2})(?::\d{2}(?:\.\d+)?)?$/.exec(text);
    return timeOnly ? `${timeOnly[1]}:${timeOnly[2]}` : text;
}

function formatStatusServisMessages(result, maxLength = 3500) {
    const units = Array.isArray(result.units) ? result.units : [];
    const lines = [
        `🔧 *STATUS SERVIS · ${result.district || '-'}*`,
        `📅 ${formatLongDate(result.date)} · ${units.length} unit`,
        ''
    ];

    if (units.length === 0) {
        lines.push('Tidak ada jadwal servis pada tanggal ini.');
        return splitMessage(lines, maxLength);
    }

    units.forEach((unit, index) => {
        lines.push(`*${index + 1}. ${unit.equipNo || '-'}*`);

        const start = [formatDbValue(unit.planStartDate), formatDbValue(unit.planStartTime)]
            .filter(Boolean).join(' ');
        const leadTime = formatDbValue(unit.estimatedLeadTime);
        lines.push(`🕒 Mulai: ${start || '-'}${leadTime ? ` · Lead time: ${leadTime}` : ''}`);

        const rfu = pickLatestRfu(unit);
        if (rfu) {
            lines.push(`🎯 Estimasi RFU: ${rfu.value} (${rfu.label})`);
            if (rfu.initial && rfu.initial !== rfu.value) {
                lines.push(`   Semula: ${rfu.initial}`);
            }
        } else {
            lines.push('🎯 Estimasi RFU: belum ada');
        }

        const bay = String(unit.locationBays ?? '').trim();
        const seen = formatDbValue(unit.lastRfidTimestamp);
        lines.push(bay || seen
            ? `📍 ${bay || '-'}${seen ? ` · RFID terakhir ${seen}` : ''}`
            : '📍 Belum ada data RFID');
        lines.push('');
    });

    return splitMessage(lines, maxLength);
}

/** Estimasi RFU terbaru: update 3 > update 2 > update 1 > estimasi awal. */
function pickLatestRfu(unit) {
    const initial = formatDbValue(unit.estimadeRfu ?? unit.estimatedRfu);
    const candidates = [
        [formatDbValue(unit.updateEstimatedRfu3), 'Update 3'],
        [formatDbValue(unit.updateEstimatedRfu2), 'Update 2'],
        [formatDbValue(unit.updateEstimatedRfu1), 'Update 1'],
        [initial, 'Estimasi awal']
    ];
    const found = candidates.find(([value]) => value);
    return found ? { value: found[0], label: found[1], initial } : null;
}

function splitMessage(lines, maxLength) {
    const messages = [];
    let current = '';

    for (const line of lines) {
        const next = current ? `${current}\n${line}` : line;
        if (next.length > maxLength && current) {
            messages.push(current.trimEnd());
            current = line;
        } else {
            current = next;
        }
    }

    if (current.trim()) {
        messages.push(current.trimEnd());
    }

    return messages;
}

module.exports = {
    createStatusServisHandler,
    describeN8nFailure,
    formatDbValue,
    formatStatusServisMessages,
    parseStatusServisCommand,
    resolveTargetDate
};
