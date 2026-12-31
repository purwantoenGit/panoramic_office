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
const COMMAND_PATTERN = /^!servis\s+([a-z0-9_-]{2,10})(?:\s+(today|hari\s+ini|hariini|besok|tomorrow|kemarin|yesterday))?(?:\s+(detail))?$/i;

function createStatusServisHandler({ config, client, n8nWebhook, activeRequests }) {
    /** Mengirim gambar + caption; false bila gagal sehingga pemanggil mengirim teks. */
    async function sendImage(data, command, message) {
        try {
            const { MessageMedia } = require('whatsapp-web.js');
            const { renderStatusServisImage } = require('./status-servis-image');
            const view = buildStatusServisView(data);
            console.log(`[status-servis] membuat gambar untuk ${view.units.length} unit...`);
            const image = await withTimeout(renderStatusServisImage(client.pupBrowser, view), 30000, 'membuat gambar');
            console.log(`[status-servis] gambar siap (${image.length} byte), mengirim ke WhatsApp...`);
            const media = new MessageMedia('image/png', image.toString('base64'), `status-servis-${view.district}.png`);
            await withTimeout(
                client.sendMessage(message.from, media, { caption: createStatusServisCaption(view, command) }),
                60000,
                'mengirim gambar');
            console.log('[status-servis] gambar terkirim.');
            return true;
        } catch (error) {
            console.error('Unable to render status servis image, falling back to text:', error);
            return false;
        }
    }

    return async function handleStatusServis(message) {
        const command = parseStatusServisCommand(message.body);
        if (!command) {
            return false;
        }

        if (!String(message.from || '').endsWith('@g.us')) {
            await message.reply('Kirim perintah !servis dari dalam grup WhatsApp.');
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
            console.log(`[status-servis] perintah diterima: ${command.district} ${command.day}${command.detail ? ' detail' : ''}; menghubungi n8n...`);
            const result = await n8nWebhook.runStatusServis({
                district: command.district,
                day: command.day,
                date: resolveTargetDate(command.day),
                text: message.body,
                chatId: message.from,
                senderId: message.author || message.from,
                receivedAt: new Date().toISOString()
            });
            console.log(`[status-servis] n8n menjawab: ${Array.isArray(result?.units) ? result.units.length : 0} unit.`);
            const data = {
                district: command.district,
                date: resolveTargetDate(command.day),
                ...result
            };

            // Bawaan: gambar tabel + caption pendek. "detail", data kosong, atau gagal render -> teks lengkap.
            if (!command.detail && Array.isArray(data.units) && data.units.length > 0 && await sendImage(data, command, message)) {
                return true;
            }

            const replies = formatStatusServisMessages(data);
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

/** Membatalkan penantian bila `promise` tidak selesai dalam `ms`, supaya bot tidak diam selamanya. */
function withTimeout(promise, ms, what) {
    let timer;
    const timeout = new Promise((_, reject) => {
        timer = setTimeout(() => reject(new Error(`Timeout ${ms / 1000} detik saat ${what}.`)), ms);
    });
    return Promise.race([promise, timeout]).finally(() => clearTimeout(timer));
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

/** Mengurai "!servis smms today"; mengembalikan null bila bukan perintah ini. */
function parseStatusServisCommand(body) {
    const match = COMMAND_PATTERN.exec(String(body || '').trim());
    if (!match) {
        return null;
    }

    const day = (match[2] || 'today').toLowerCase().replace(/\s+/g, ' ');
    return {
        district: match[1].toUpperCase(),
        day: day === 'hariini' ? 'hari ini' : day,
        detail: Boolean(match[3])
    };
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
    if (dateTime && dateTime[1] === '1970' && dateTime[2] === '01' && dateTime[3] === '01') {
        // Kolom jam (time) dari SQL Server tiba sebagai 1970-01-01Thh:mm; hanya jamnya yang bermakna.
        return `${dateTime[4]}:${dateTime[5]}`;
    }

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

const ENGLISH_MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/** Estimasi RFU, misalnya "2026-12-13T17:30:00" -> "13 Dec 17:30" (jam lokal apa adanya). */
function formatRfu(value) {
    const text = String(value ?? '').trim();
    const match = /^(\d{4})-(\d{2})-(\d{2})(?:[T ](\d{2}):(\d{2}))?/.exec(text);
    if (!match) {
        return formatDbValue(value);
    }

    const date = `${Number(match[3])} ${ENGLISH_MONTHS[Number(match[2]) - 1]}`;
    return match[4] && !(match[4] === '00' && match[5] === '00') ? `${date} ${match[4]}:${match[5]}` : date;
}

/** Hanya jam (HH:mm) dari nilai tanggal-jam; untuk tahapan yang selalu terjadi pada hari servis. */
function formatClock(value) {
    const match = /(?:^|[T ])(\d{2}):(\d{2})/.exec(String(value ?? '').trim());
    return match ? `${match[1]}:${match[2]}` : null;
}

/** Jam; bila tanggal pembacaan berbeda dari `day` (YYYY-MM-DD) tampil "14/12 02:15". */
function formatClockOn(value, day) {
    const match = /^(\d{4}-\d{2}-\d{2})/.exec(String(value ?? '').trim());
    return match && day && match[1] !== day ? formatDateClock(value) : formatClock(value);
}

/** Tanggal dan jam ("14/12 21:00") dari nilai tanggal-jam; null bila tidak ada jam. */
function formatDateClock(value) {
    const match = /^(\d{4})-(\d{2})-(\d{2})[T ](\d{2}):(\d{2})/.exec(String(value ?? '').trim());
    return match ? `${match[3]}/${match[2]} ${match[4]}:${match[5]}` : null;
}

/** True bila `value` terbaca pada atau setelah `reference`; tanpa salah satunya dianggap tidak memenuhi. */
function onOrAfter(value, reference) {
    const toStamp = (input) => /^\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}/.exec(String(input ?? '').trim())?.[0].replace(' ', 'T');
    const stamp = toStamp(value);
    const referenceStamp = toStamp(reference);
    return Boolean(stamp && referenceStamp && stamp >= referenceStamp);
}

/**
 * Menyusun data tampilan per unit (dipakai bersama oleh balasan teks dan gambar):
 * tahapan Washing > Tyre > WS IN > RFU IN > RFU OUT, estimasi RFU, posisi RFID terakhir, dan status.
 */
function buildStatusServisView(result) {
    const units = (Array.isArray(result.units) ? result.units : []).map((unit) => {
        // Unit plan servis kemarin: setiap jam tahapan disertai tanggal ("14/12 21:00").
        // Unit hari ini: tanggal hanya ditambahkan bila pembacaan lewat 00:00 (hari berikutnya).
        const carryover = unit.isCarryover === true;
        const stageTime = carryover ? formatDateClock : (value) => formatClockOn(value, result.date);
        // Jam tahapan berasal dari pembacaan RFID, maka diberi akhiran "(RFID)", mis. "07:00(RFID)".
        const rfidTime = (value) => {
            const clock = stageTime(value);
            return clock ? `${clock}(RFID)` : clock;
        };
        const washing = rfidTime(unit.washingAt);
        const tyre = rfidTime(unit.tyreAt);
        const wsIn = rfidTime(unit.wsInAt);
        // RFU IN / RFU OUT yang terbaca sebelum WS IN (atau tanpa WS IN) dikosongkan.
        const rfuIn = onOrAfter(unit.rfuInAt, unit.wsInAt) ? rfidTime(unit.rfuInAt) : null;
        const rfuOut = onOrAfter(unit.rfuOutAt, unit.wsInAt) ? rfidTime(unit.rfuOutAt) : null;
        // Start Servis = actual_start_date_modified_date; "(Manual)" bila is_loc_ijt_in bernilai true.
        const startClock = stageTime(unit.actualStartAt);
        const withManual = (clock, flag) => {
            const isManual = [true, 1, '1', 'true'].includes(typeof flag === 'string' ? flag.trim().toLowerCase() : flag);
            return clock ? `${clock}${isManual ? '(Manual)' : ''}` : null;
        };
        const startServis = withManual(startClock, unit.isLocIjtIn);
        // Finish Servis = in_rfu_report_time; "(Manual)" bila is_loc_ijt_out bernilai true.
        const finishServis = withManual(stageTime(unit.finishServisAt), unit.isLocIjtOut);
        const reachedLaterStage = Boolean(tyre || wsIn || rfuIn || rfuOut);
        const rfu = pickLatestRfu(unit);
        const lastLocation = String(unit.lastLocation ?? '').trim();

        let status = 'belum';
        if (rfuOut) {
            status = 'selesai';
        } else if (wsIn || rfuIn) {
            status = 'bay';
        } else if (washing || tyre) {
            status = 'washing';
        }

        const planClock = formatClock(unit.planStartTime);
        const planDate = /^(\d{4})-(\d{2})-(\d{2})/.exec(String(unit.planStartDate ?? ''));
        const plan = carryover && planDate && planClock ? `${planDate[3]}/${planDate[2]} ${planClock}` : planClock;

        return {
            equipNo: unit.equipNo || '-',
            carryover,
            plan,
            washing,
            // Terbaca di tahap berikutnya tanpa pernah terbaca di Washing berarti belum dicuci.
            notWashed: !washing && reachedLaterStage,
            tyre,
            wsIn,
            wsBay: String(unit.wsBay ?? '').trim() || null,
            startServis,
            finishServis,
            rfuEstimate: rfu ? rfu.value : null,
            rfuEstimateLabel: rfu ? rfu.label : null,
            rfuEstimateWas: rfu && rfu.initial && rfu.initial !== rfu.value ? rfu.initial : null,
            rfuIn,
            rfuOut,
            lastLocation: lastLocation || null,
            lastSeen: lastLocation ? stageTime(unit.lastSeen) : null,
            status
        };
    });

    // Unit hari ini lebih dulu, lalu sisa kemarin; ringkasan (counts) hanya untuk unit hari ini.
    const todayUnits = units.filter((unit) => !unit.carryover);
    const carryoverUnits = units.filter((unit) => unit.carryover);
    const count = (status) => todayUnits.filter((unit) => unit.status === status).length;
    return {
        district: result.district || '-',
        dateLabel: formatLongDate(result.date),
        units: [...todayUnits, ...carryoverUnits],
        todayCount: todayUnits.length,
        carryoverCount: carryoverUnits.length,
        counts: {
            selesai: count('selesai'),
            bay: count('bay'),
            washing: count('washing'),
            belum: count('belum'),
            notWashed: todayUnits.filter((unit) => unit.notWashed).length
        }
    };
}

function formatStatusServisMessages(result, maxLength = 3500) {
    const view = buildStatusServisView(result);
    const lines = [
        '📡 *Status berdasarkan RFID*',
        `🔧 *STATUS SERVIS · ${view.district}*`,
        `📅 ${view.dateLabel} · ${view.todayCount} unit${view.carryoverCount ? ` + ${view.carryoverCount} sisa kemarin` : ''}`,
        ''
    ];

    if (view.units.length === 0) {
        lines.push('Tidak ada jadwal servis pada tanggal ini.');
        return splitMessage(lines, maxLength);
    }

    view.units.forEach((unit, index) => {
        if (unit.carryover && !view.units[index - 1]?.carryover) {
            lines.push('🕘 *UNIT PLAN SERVIS KEMARIN (belum selesai)*', '');
        }

        lines.push(`*${index + 1}. ${unit.equipNo}* · Plan ${unit.plan ?? '-'}`);
        lines.push(unit.notWashed ? '⚠️ Washing: Belum Dicuci!' : textStage('Washing', unit.washing));
        // Tyre hanya ditampilkan bila unit memang terbaca masuk ke Tyre.
        if (unit.tyre) {
            lines.push(textStage('Tyre IN', unit.tyre));
        }

        lines.push(textStage('WS IN', unit.wsIn, unit.wsBay));
        lines.push(textStage('START SERVIS', unit.startServis));

        // Estimasi RFU (dari data plan) ditampilkan tepat sebelum RFU IN.
        if (unit.rfuEstimate) {
            lines.push(`🎯 Estimasi RFU: ${unit.rfuEstimate} (${unit.rfuEstimateLabel})`);
            if (unit.rfuEstimateWas) {
                lines.push(`   Semula: ${unit.rfuEstimateWas}`);
            }
        } else {
            lines.push('🎯 Estimasi RFU: belum ada');
        }

        lines.push(textStage('RFU IN', unit.rfuIn));
        lines.push(textStage('FINISH SERVIS', unit.finishServis));
        lines.push(textStage('RFU OUT', unit.rfuOut));
        lines.push(unit.lastLocation
            ? `📍 RFID Last: ${unit.lastLocation}${unit.lastSeen ? ` (${unit.lastSeen})` : ''}`
            : '📍 RFID Last: belum terbaca hari ini');
        lines.push('');
    });

    return splitMessage(lines, maxLength);
}

function textStage(label, clock, detail) {
    return clock ? `✅ ${label}: ${clock}${detail ? ` (${detail})` : ''}` : `⏳ ${label}: –`;
}

/** Caption pendek di bawah gambar: ringkasan jumlah dan unit yang belum dicuci. */
function createStatusServisCaption(view, command) {
    const { counts } = view;
    const lines = [
        `🔧 *STATUS SERVIS · ${view.district}* · ${view.dateLabel}`,
        `${view.todayCount} unit: ✅ ${counts.selesai} selesai · 🔧 ${counts.bay} di bay · ` +
            `🚿 ${counts.washing} washing · ⏳ ${counts.belum} belum mulai`
    ];

    if (view.carryoverCount > 0) {
        const names = view.units.filter((unit) => unit.carryover).map((unit) => unit.equipNo);
        const shown = names.length > 12 ? `${names.slice(0, 12).join(', ')}, +${names.length - 12} lagi` : names.join(', ');
        lines.push(`🕘 Sisa plan servis kemarin (belum selesai): *${shown}*`);
    }

    const notWashed = view.units.filter((unit) => !unit.carryover && unit.notWashed).map((unit) => unit.equipNo);
    if (notWashed.length > 0) {
        const names = notWashed.length > 12 ? `${notWashed.slice(0, 12).join(', ')}, +${notWashed.length - 12} lagi` : notWashed.join(', ');
        lines.push(`⚠️ Belum dicuci: *${names}*`);
    }

    const day = command.day && command.day !== 'today' ? ` ${command.day}` : '';
    lines.push(`Detail teks lengkap: *!servis ${String(command.district).toLowerCase()}${day} detail*`);
    return lines.join('\n');
}
/** Estimasi RFU terbaru: update 3 > update 2 > update 1 > estimasi awal. */
function pickLatestRfu(unit) {
    const initial = formatRfu(unit.estimadeRfu ?? unit.estimatedRfu);
    const candidates = [
        [formatRfu(unit.updateEstimatedRfu3), 'Update 3'],
        [formatRfu(unit.updateEstimatedRfu2), 'Update 2'],
        [formatRfu(unit.updateEstimatedRfu1), 'Update 1'],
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
    buildStatusServisView,
    createStatusServisCaption,
    createStatusServisHandler,
    describeN8nFailure,
    formatClock,
    formatDbValue,
    formatRfu,
    formatStatusServisMessages,
    parseStatusServisCommand,
    resolveTargetDate
};
