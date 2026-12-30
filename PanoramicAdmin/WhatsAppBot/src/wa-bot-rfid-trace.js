'use strict';

const { normalizeWhatsAppId } = require('./config');
const { resolveTargetDate } = require('./wa-bot-status-servis');

const DAY_NAMES = ['Minggu', 'Senin', 'Selasa', 'Rabu', 'Kamis', 'Jumat', 'Sabtu'];
const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'Mei', 'Jun', 'Jul', 'Agu', 'Sep', 'Okt', 'Nov', 'Des'];
// "!smms dt5076": district dan nomor unit (huruf lalu angka, mis. DT5076). Trace selalu mencakup
// kemarin dan hari ini. Nomor unit wajib berisi angka sehingga tidak bentrok dengan "!KPCS Auto CN FT".
const COMMAND_PATTERN = /^!([a-z0-9_-]{2,10})\s+([a-z]{1,4}\d{1,6})$/i;

function createRfidTraceHandler({ config, client, n8nWebhook, activeRequests }) {
    return async function handleRfidTrace(message) {
        const command = parseRfidTraceCommand(message.body);
        if (!command) {
            return false;
        }

        if (!String(message.from || '').endsWith('@g.us')) {
            await message.reply('Kirim perintah ini dari dalam grup WhatsApp.');
            return true;
        }

        const chatId = normalizeWhatsAppId(message.from);
        if (!config.rfidTraceGroupIds?.has(chatId)) {
            await message.reply('Perintah trace RFID belum diaktifkan untuk grup ini. Hubungi admin bot.');
            return true;
        }

        const requestId = `rfid-trace:${chatId}`;
        if (activeRequests.has(requestId)) {
            await message.reply('Permintaan trace RFID sedang diproses.');
            return true;
        }

        activeRequests.add(requestId);
        try {
            const date = resolveTargetDate('today');
            const fromDate = resolveTargetDate('kemarin');
            console.log(`[rfid-trace] ${command.district} ${command.unit} ${fromDate}..${date}; menghubungi n8n...`);
            const result = await n8nWebhook.runRfidTrace({
                district: command.district,
                unit: command.unit,
                fromDate,
                date,
                text: message.body,
                chatId: message.from,
                senderId: message.author || message.from,
                receivedAt: new Date().toISOString()
            });
            await message.reply(formatRfidTraceMessage({
                district: command.district,
                unit: command.unit,
                fromDate,
                date,
                ...result
            }));
        } catch (error) {
            console.error('Unable to get RFID trace through n8n:', error);
            await message.reply('Gagal memuat trace RFID. Periksa workflow n8n dan log bot.');
        } finally {
            activeRequests.delete(requestId);
        }

        return true;
    };
}

/** Mengurai "!smms dt5076"; null bila bukan perintah ini. */
function parseRfidTraceCommand(body) {
    const match = COMMAND_PATTERN.exec(String(body || '').trim());
    if (!match) {
        return null;
    }

    return {
        district: match[1].toUpperCase(),
        unit: match[2].toUpperCase()
    };
}

/**
 * Hanya pembacaan PERTAMA di setiap kunjungan lokasi. Pembacaan berurutan di lokasi yang sama
 * dilipat jadi satu; bila unit pindah lalu kembali ke lokasi itu, kunjungan baru tercatat lagi.
 * `reads` = [{ location, at }] dan diurutkan menurut waktu di sini.
 */
function collapseVisits(reads) {
    const sorted = (Array.isArray(reads) ? reads : [])
        .map((read) => ({ location: String(read?.location ?? '').trim(), at: read?.at }))
        .filter((read) => read.location && stamp(read.at))
        .sort((a, b) => stamp(a.at).localeCompare(stamp(b.at)));

    const visits = [];
    for (const read of sorted) {
        const previous = visits[visits.length - 1];
        if (!previous || previous.location.toUpperCase() !== read.location.toUpperCase()) {
            visits.push(read);
        }
    }

    return visits;
}

function stamp(value) {
    const match = /^(\d{4}-\d{2}-\d{2})[T ](\d{2}:\d{2}(?::\d{2})?)/.exec(String(value ?? '').trim());
    return match ? `${match[1]}T${match[2].length === 5 ? `${match[2]}:00` : match[2]}` : null;
}

/** Jam saja bila di hari yang diminta; bila hari lain, "dd/MM HH:mm"; "–" bila kosong. */
function formatActualStart(value, targetDate) {
    const text = stamp(value);
    if (!text) {
        return '–';
    }

    const clock = text.slice(11, 16);
    return text.slice(0, 10) === targetDate ? clock : `${text.slice(8, 10)}/${text.slice(5, 7)} ${clock}`;
}

function formatLongDate(isoDate) {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(String(isoDate || ''));
    if (!match) {
        return String(isoDate || '-');
    }

    const weekday = new Date(Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]))).getUTCDay();
    return `${DAY_NAMES[weekday]}, ${Number(match[3])} ${MONTH_NAMES[Number(match[2]) - 1]} ${match[1]}`;
}

function formatRfidTraceMessage(result, maxLength = 3500) {
    const visits = collapseVisits(result.reads);
    const header = [
        `📡 *TRACE RFID · ${result.unit} · ${result.district}*`,
        result.fromDate && result.fromDate !== result.date
            ? `📅 ${formatLongDate(result.fromDate)} – ${formatLongDate(result.date)}`
            : `📅 ${formatLongDate(result.date)}`,
        `🛠️ Update Est. RFU Actual Start: ${formatActualStart(result.actualStart, result.date)}`
    ];

    if (visits.length === 0) {
        return [...header, '', 'Tidak ada pembacaan RFID pada tanggal ini.'].join('\n');
    }

    // Jam saja untuk hari ini; hari sebelumnya diberi tanggal "dd/MM HH:mm".
    const lines = visits.map((visit) => `${formatActualStart(visit.at, result.date)} · *${visit.location}*`);
    const footer = [];

    let body = lines.join('\n');
    if (header.join('\n').length + body.length + footer.join('\n').length > maxLength) {
        // Potong di batas baris; tampilkan jumlah yang tidak muat.
        const kept = [];
        let size = header.join('\n').length + footer.join('\n').length + 80;
        for (const line of lines) {
            size += line.length + 1;
            if (size > maxLength) {
                break;
            }
            kept.push(line);
        }
        body = `${kept.join('\n')}\n… +${lines.length - kept.length} lagi`;
    }

    return [...header, '', body].join('\n');
}

module.exports = {
    collapseVisits,
    createRfidTraceHandler,
    formatRfidTraceMessage,
    parseRfidTraceCommand
};
