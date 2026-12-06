// Menggambar Project Issue ke canvas, lalu menyediakan tombol salin dan unduh PNG.
window.panoramicShare = (function () {
    const WIDTH = 420;
    // WhatsApp mengecilkan gambar yang terlalu tinggi, jadi isi yang panjang dipecah per halaman.
    const PAGE_HEIGHT = 900;
    const SCALE = 2.5;
    const MARGIN = 14;
    const PAD = 11;
    const FONT = '"Segoe UI", Roboto, Arial, sans-serif';
    const INK = '#1f2a44';
    const MUTED = '#6b7690';
    const LATE = '#c62828';
    const TONES = {
        open: ['#fdecec', '#b91c1c'],
        progress: ['#fff3cd', '#8a6100'],
        hold: ['#f0e8fd', '#6d28d9'],
        done: ['#e2f4e6', '#1f6b35']
    };
    const renderVersions = new WeakMap();

    const measure = document.createElement('canvas').getContext('2d');

    function font(size, weight) {
        return `${weight || 400} ${size}px ${FONT}`;
    }

    function wrap(text, width, textFont) {
        measure.font = textFont;
        const lines = [];
        for (const paragraph of String(text).split(/\r?\n/)) {
            let line = '';
            for (let word of paragraph.split(/\s+/).filter(Boolean)) {
                const joined = line ? `${line} ${word}` : word;
                if (measure.measureText(joined).width <= width) {
                    line = joined;
                    continue;
                }

                if (line) lines.push(line);
                // Kata yang lebih panjang dari lebar kolom dipotong per huruf.
                while (word.length > 1 && measure.measureText(word).width > width) {
                    let length = word.length - 1;
                    while (length > 1 && measure.measureText(word.slice(0, length)).width > width) length--;
                    lines.push(word.slice(0, length));
                    word = word.slice(length);
                }
                line = word;
            }
            if (line) lines.push(line);
        }
        return lines;
    }

    // Satu blok teks: tinggi dan cara menggambarnya.
    function textBlock(text, x, width, size, weight, color, background) {
        const textFont = font(size, weight);
        const inset = background ? 8 : 0;
        const lineHeight = Math.round(size * 1.4);
        const lines = wrap(text, width - inset * 2, textFont);
        const height = lines.length * lineHeight + (background ? 10 : 0);
        return {
            height,
            draw(ctx, y) {
                if (background) box(ctx, x, y, width, height, 6, background);
                ctx.font = textFont;
                ctx.fillStyle = color;
                lines.forEach((line, i) => ctx.fillText(line, x + inset, y + (background ? 5 : 0) + i * lineHeight));
            }
        };
    }

    function box(ctx, x, y, width, height, radius, fill, stroke) {
        ctx.beginPath();
        ctx.moveTo(x + radius, y);
        ctx.arcTo(x + width, y, x + width, y + height, radius);
        ctx.arcTo(x + width, y + height, x, y + height, radius);
        ctx.arcTo(x, y + height, x, y, radius);
        ctx.arcTo(x, y, x + width, y, radius);
        ctx.closePath();
        if (fill) {
            ctx.fillStyle = fill;
            ctx.fill();
        }
        if (stroke) {
            ctx.strokeStyle = stroke;
            ctx.lineWidth = 1;
            ctx.stroke();
        }
    }

    function stack(parts, gap) {
        return {
            height: parts.reduce((sum, part) => sum + part.height, 0) + gap * Math.max(0, parts.length - 1),
            draw(ctx, y) {
                for (const part of parts) {
                    part.draw(ctx, y);
                    y += part.height + gap;
                }
            }
        };
    }

    function planBlock(plan, showFeedback) {
        const x = MARGIN + PAD;
        const width = WIDTH - 2 * x;
        const tone = TONES[plan.kind] || ['#eef0f5', '#4b5670'];
        measure.font = font(10.5, 700);
        const tagWidth = Math.min(110, measure.measureText(plan.status).width + 16);
        const textWidth = width - tagWidth - 8;
        const parts = [
            textBlock(plan.text, x, textWidth, 12.5, 400, INK),
            textBlock(`PIC: ${plan.pics}`, x, textWidth, 11.5, 400, MUTED)
        ];
        if (showFeedback && plan.feedback && plan.feedback.trim()) {
            parts.push(textBlock(plan.feedback.trim(), x, width, 11.5, 400, '#3f4a63', '#f3f5fa'));
        }
        const content = stack(parts, 3);
        return {
            height: content.height + 16,
            draw(ctx, y) {
                ctx.beginPath();
                ctx.setLineDash([3, 3]);
                ctx.strokeStyle = '#dde2ec';
                ctx.moveTo(x, y + 0.5);
                ctx.lineTo(x + width, y + 0.5);
                ctx.stroke();
                ctx.setLineDash([]);
                content.draw(ctx, y + 8);
                box(ctx, x + width - tagWidth, y + 8, tagWidth, 18, 9, tone[0]);
                ctx.font = font(10.5, 700);
                ctx.fillStyle = tone[1];
                ctx.textAlign = 'center';
                ctx.fillText(plan.status, x + width - tagWidth / 2, y + 11, tagWidth - 8);
                ctx.textAlign = 'left';
            }
        };
    }

    function issueHead(issue, number, continued) {
        const x = MARGIN + PAD;
        const width = WIDTH - 2 * x;
        const title = `${number}. ${issue.title}${continued ? ' (lanjutan)' : ''}`;
        const parts = [textBlock(title, x, width, 13.5, 700, INK)];
        if (issue.project) parts.push(textBlock(issue.project, x, width, 11.5, 600, '#263c7f'));
        parts.push(textBlock(`Due ${issue.due} · ${issue.dueLabel} · ${issue.done} dari ${issue.total} selesai`,
            x, width, 11.5, issue.isLate ? 600 : 400, issue.isLate ? LATE : MUTED));
        const content = stack(parts, 2);
        return {
            height: content.height + 8,
            draw: (ctx, y) => content.draw(ctx, y)
        };
    }

    function card(head, plans) {
        const content = stack([head, ...plans], 0);
        const height = content.height + PAD * 2 - 4;
        return {
            height,
            draw(ctx, y) {
                box(ctx, MARGIN, y, WIDTH - 2 * MARGIN, height, 9, '#fff', '#e1e6f0');
                content.draw(ctx, y + PAD - 2);
            }
        };
    }

    // Issue yang tidak muat dalam satu halaman dipecah di antara Action Plan.
    function issueCards(issue, number, showFeedback, maxHeight) {
        return splitCards(continued => issueHead(issue, number, continued),
            issue.plans.map(plan => planBlock(plan, showFeedback)), maxHeight);
    }

    function splitCards(makeHead, plans, maxHeight) {
        const cards = [];
        let head = makeHead(false);
        let group = [];
        let height = head.height + PAD * 2;
        for (const plan of plans) {
            if (group.length > 0 && height + plan.height > maxHeight) {
                cards.push(card(head, group));
                head = makeHead(true);
                group = [];
                height = head.height + PAD * 2;
            }
            group.push(plan);
            height += plan.height;
        }
        cards.push(card(head, group));
        return cards;
    }

    const DOTS = { open: '#dc2626', progress: '#d99200', hold: '#7c3aed' };

    // Judul pada tampilan Ringkas dibatasi dua baris.
    function clampedText(text, x, width, size, weight, color, maxLines) {
        const textFont = font(size, weight);
        const lines = wrap(text, width, textFont);
        if (lines.length > maxLines) {
            lines.length = maxLines;
            let last = lines[maxLines - 1];
            measure.font = textFont;
            while (last && measure.measureText(`${last}…`).width > width) last = last.slice(0, -1);
            lines[maxLines - 1] = `${last}…`;
        }
        const lineHeight = Math.round(size * 1.4);
        return {
            height: lines.length * lineHeight,
            draw(ctx, y) {
                ctx.font = textFont;
                ctx.fillStyle = color;
                lines.forEach((line, i) => ctx.fillText(line, x, y + i * lineHeight));
            }
        };
    }

    function shortDue(days) {
        if (days === null || days === undefined) return 'Tanpa tenggat';
        if (days === 0) return 'Hari ini';
        return days < 0 ? `Telat ${-days} hr` : `${days} hr lagi`;
    }

    function compactHead(issue, number, continued) {
        const x = MARGIN + PAD;
        const rightEdge = WIDTH - MARGIN - PAD;
        const width = rightEdge - x - 92;
        const parts = [clampedText(`${number}. ${issue.title}${continued ? ' (lanjutan)' : ''}`,
            x, width, 12.5, 700, INK, 2)];
        if (issue.project) parts.push(clampedText(issue.project, x, width, 11, 600, '#263c7f', 1));
        const content = stack(parts, 1);
        const height = Math.max(content.height, 32) + 6;
        return {
            height,
            draw(ctx, y) {
                content.draw(ctx, y);
                ctx.textAlign = 'right';
                ctx.font = font(11.5, issue.isLate ? 700 : 600);
                ctx.fillStyle = issue.isLate ? LATE : INK;
                ctx.fillText(shortDue(issue.daysLeft), rightEdge, y);
                ctx.font = font(11, 400);
                ctx.fillStyle = MUTED;
                ctx.fillText(`${issue.done}/${issue.total} selesai`, rightEdge, y + 17);
                ctx.textAlign = 'left';
            }
        };
    }

    function compactPlan(plan) {
        const x = MARGIN + PAD + 15;
        const width = WIDTH - MARGIN - PAD - x;
        const content = stack([
            clampedText(plan.text, x, width, 12, 400, INK, 2),
            clampedText(`${plan.status} · ${plan.pics}`, x, width, 10.5, 400, MUTED, 1)
        ], 1);
        return {
            height: content.height + 11,
            draw(ctx, y) {
                ctx.fillStyle = '#eceff6';
                ctx.fillRect(MARGIN + PAD, y, WIDTH - 2 * (MARGIN + PAD), 1);
                ctx.beginPath();
                ctx.arc(MARGIN + PAD + 4, y + 14, 4, 0, Math.PI * 2);
                ctx.fillStyle = DOTS[plan.kind] || MUTED;
                ctx.fill();
                content.draw(ctx, y + 6);
            }
        };
    }

    // Tiap issue yang belum selesai beserta Action Plan-nya, tenggat paling mendesak di atas.
    function compactBlocks(data, maxHeight) {
        const unfinished = data.issues
            .filter(issue => issue.kind !== 'done')
            .sort((a, b) => (a.daysLeft ?? Infinity) - (b.daysLeft ?? Infinity));
        const width = WIDTH - 2 * MARGIN;
        const blocks = unfinished.flatMap((issue, i) => {
            const rows = issue.plans.filter(plan => plan.kind !== 'done').map(compactPlan);
            if (rows.length === 0) {
                rows.push(textBlock('Belum ada Action Plan', MARGIN + PAD, width - 2 * PAD, 11.5, 400, MUTED));
            }
            return splitCards(continued => compactHead(issue, i + 1, continued), rows, maxHeight);
        });
        if (blocks.length === 0) {
            blocks.push(textBlock('Semua issue sudah selesai.', MARGIN, width, 12.5, 400, MUTED));
        }
        const doneCount = data.issues.length - unfinished.length;
        if (doneCount > 0) {
            blocks.push(textBlock(`+ ${doneCount} issue sudah selesai`, MARGIN, width, 11.5, 600, '#1f6b35'));
        }
        return blocks;
    }

    function header(data, updatedAt, pageLabel) {
        const x = 16;
        const width = WIDTH - 2 * x;
        const content = stack([
            textBlock(`PROJECT ISSUE${pageLabel}`, x, width, 11, 700, '#f7c400'),
            textBlock(data.title, x, width, 17, 700, '#fff'),
            textBlock(`Update ${updatedAt}`, x, width, 11, 400, '#d5ddf0'),
            ...(data.filterInfo ? [textBlock(data.filterInfo, x, width, 11, 400, '#d5ddf0')] : [])
        ], 2);
        const height = content.height + 28;
        return {
            height,
            draw(ctx) {
                const gradient = ctx.createLinearGradient(0, 0, WIDTH, height);
                gradient.addColorStop(0, '#1a477e');
                gradient.addColorStop(1, '#102d59');
                ctx.fillStyle = gradient;
                ctx.fillRect(0, 0, WIDTH, height);
                ctx.fillStyle = '#f7c400';
                ctx.fillRect(0, height - 4, WIDTH, 4);
                content.draw(ctx, 12);
            }
        };
    }

    function statsBlock(data) {
        const items = [['Open', data.open], ['Progress', data.progress], ['Hold', data.hold], ['Terlambat', data.late]];
        const gap = 8;
        const width = (WIDTH - 2 * MARGIN - gap * (items.length - 1)) / items.length;
        return {
            height: 48,
            draw(ctx, y) {
                ctx.textAlign = 'center';
                items.forEach(([label, value], i) => {
                    const x = MARGIN + i * (width + gap);
                    box(ctx, x, y, width, 48, 8, '#fff', '#e1e6f0');
                    ctx.fillStyle = label === 'Terlambat' && value > 0 ? LATE : INK;
                    ctx.font = font(17, 700);
                    ctx.fillText(value, x + width / 2, y + 6);
                    ctx.fillStyle = MUTED;
                    ctx.font = font(11, 400);
                    ctx.fillText(label, x + width / 2, y + 29);
                });
                ctx.textAlign = 'left';
            }
        };
    }

    function buildPages(data, compact, showFeedback, updatedAt) {
        const gap = 10;
        const mode = compact ? ' · RINGKAS' : '';
        // Ruang isi dihitung dengan header terpanjang (berisi nomor halaman).
        const available = PAGE_HEIGHT - header(data, updatedAt, `${mode} · 99/99`).height - gap * 2;
        // 58 adalah tinggi kotak ringkasan beserta jaraknya di halaman pertama.
        const cards = compact
            ? compactBlocks(data, available - 58)
            : data.issues.flatMap((issue, i) => issueCards(issue, i + 1, showFeedback, available - 58));
        if (cards.length === 0) {
            cards.push(textBlock('Tidak ada Action Plan yang belum selesai.', MARGIN, WIDTH - 2 * MARGIN, 12.5, 400, MUTED));
        }

        const pages = [[statsBlock(data)]];
        let used = pages[0][0].height + gap;
        for (const item of cards) {
            if (pages[pages.length - 1].length > 0 && used + item.height > available) {
                pages.push([]);
                used = 0;
            }
            pages[pages.length - 1].push(item);
            used += item.height + gap;
        }

        return pages.map((blocks, i) => {
            const top = header(data, updatedAt, mode + (pages.length > 1 ? ` · ${i + 1}/${pages.length}` : ''));
            const body = stack(blocks, gap);
            const height = Math.ceil(top.height + body.height + gap * 2);
            const canvas = document.createElement('canvas');
            canvas.width = WIDTH * SCALE;
            canvas.height = height * SCALE;
            const ctx = canvas.getContext('2d');
            ctx.scale(SCALE, SCALE);
            ctx.textBaseline = 'top';
            ctx.fillStyle = '#f4f6fb';
            ctx.fillRect(0, 0, WIDTH, height);
            top.draw(ctx);
            body.draw(ctx, top.height + gap);
            return canvas;
        });
    }

    function element(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text) node.textContent = text;
        return node;
    }

    function pageElement(host, blob, fileName, canCopy) {
        const url = URL.createObjectURL(blob);
        const page = element('div', 'ps-page');
        const image = element('img');
        image.src = url;
        image.alt = 'Pratinjau gambar Project Issue';
        const actions = element('div', 'ps-actions');
        const download = element('button', canCopy ? '' : 'primary', 'Unduh gambar');
        const copy = element('button', 'primary', 'Salin gambar');
        const status = element('span', 'ps-status');
        status.setAttribute('role', 'status');
        download.type = copy.type = 'button';
        copy.disabled = !canCopy;

        const report = (message, failed) => {
            status.textContent = message;
            status.classList.toggle('error', Boolean(failed));
        };
        download.addEventListener('click', () => {
            const link = element('a');
            link.href = url;
            link.download = fileName;
            link.click();
            report('Gambar diunduh. Lampirkan file tersebut di chat WA.');
        });
        copy.addEventListener('click', async () => {
            try {
                await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]);
                report('Gambar disalin. Buka chat WA, lalu tekan Ctrl+V.');
            } catch {
                report('Gambar gagal disalin. Gunakan Unduh gambar.', true);
            }
        });

        actions.append(download, copy, status);
        page.append(image, actions);
        host.append(page);
    }

    async function render(host, data, compact, showFeedback) {
        const version = (renderVersions.get(host) || 0) + 1;
        renderVersions.set(host, version);

        const now = new Date();
        const updatedAt = `${now.toLocaleDateString('id-ID', { day: 'numeric', month: 'long', year: 'numeric' })}, ` +
            now.toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit' });
        const canvases = buildPages(data, compact, showFeedback, updatedAt);
        const blobs = await Promise.all(canvases.map(
            canvas => new Promise(resolve => canvas.toBlob(resolve, 'image/png'))));
        // Pilihan sudah berubah lagi selama gambar dibuat.
        if (renderVersions.get(host) !== version) return;

        host.querySelectorAll('img').forEach(image => URL.revokeObjectURL(image.src));
        host.replaceChildren();

        const canCopy = Boolean(window.isSecureContext && navigator.clipboard?.write && window.ClipboardItem);
        if (!canCopy) {
            host.append(element('p', 'ps-note',
                'Salin gambar hanya tersedia lewat HTTPS atau localhost. Gunakan Unduh gambar.'));
        }
        if (blobs.length > 1) {
            host.append(element('p', 'ps-note', `Isi dibagi menjadi ${blobs.length} gambar supaya tetap terbaca di WA.`));
        }

        const name = data.title.replace(/[^\p{L}\p{N}]+/gu, '-').replace(/^-|-$/g, '').slice(0, 60);
        const pad = value => String(value).padStart(2, '0');
        const date = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}`;
        blobs.forEach((blob, i) => {
            const part = blobs.length > 1 ? `-${i + 1}` : '';
            pageElement(host, blob, `project-issue-${name}-${compact ? 'ringkas' : 'detail'}-${date}${part}.png`, canCopy);
        });
    }

    return { render };
})();
