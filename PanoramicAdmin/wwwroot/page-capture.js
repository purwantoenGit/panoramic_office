// Menyimpan bagian halaman sebagai gambar JPG utuh (tidak terpotong oleh area gulir), memakai html2canvas.
window.panoramicCapture = (function () {
    const MAX_SIDE = 16000; // batas aman ukuran kanvas di browser
    const BACKGROUND = '#f4f6fb';
    const PAD = 12;

    // selector: elemen yang difoto; scrollSelector: area gulir di dalamnya yang harus dibuka penuh;
    // hideSelector: bagian di dalamnya yang tidak ikut difoto (opsional).
    async function save(selector, fileName, scrollSelector, hideSelector, fixedWidth) {
        const target = document.querySelector(selector);
        if (!target || typeof html2canvas !== 'function') {
            return false;
        }

        // Lebar penuh isi yang bisa digulir; tanpa ini kolom di sisi kanan ikut terpotong.
        // fixedWidth (opsional) memaksa lebar tetap supaya gambar berbentuk potret (mis. untuk WhatsApp).
        const scroller = scrollSelector ? target.querySelector(scrollSelector) : null;
        const contentWidth = fixedWidth
            ? Math.ceil(fixedWidth)
            : Math.ceil(Math.max(target.scrollWidth, scroller ? scroller.scrollWidth : 0));
        const minHeight = fixedWidth ? Math.ceil((contentWidth + PAD * 2) * 1.25) : 0;

        let canvas = await render(target, contentWidth, scrollSelector, hideSelector, 2, minHeight);
        const longest = Math.max(canvas.width, canvas.height);
        if (longest > MAX_SIDE) {
            // Terlalu besar untuk kanvas browser: ulangi dengan skala lebih kecil.
            canvas = await render(target, contentWidth, scrollSelector, hideSelector, Math.max(0.5, 2 * MAX_SIDE / longest), minHeight);
        }

        const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.92));
        if (!blob) {
            return false;
        }

        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = fileName;
        document.body.append(link);
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(url), 10000);
        return true;
    }

    function render(target, contentWidth, scrollSelector, hideSelector, scale, minHeight) {
        const totalWidth = contentWidth + PAD * 2;
        return html2canvas(target, {
            scale,
            logging: false,
            backgroundColor: BACKGROUND,
            windowWidth: totalWidth,
            width: totalWidth,
            onclone: (doc, cloned) => {
                // Buang kontrol (pencarian, tombol, popup) dan matikan animasi di salinan.
                doc.querySelectorAll('[data-nocap]').forEach(node => node.remove());
                if (hideSelector) {
                    cloned.querySelectorAll(hideSelector).forEach(node => node.remove());
                }
                const style = doc.createElement('style');
                style.textContent = '*{animation:none!important;transition:none!important}';
                doc.head.append(style);

                cloned.style.boxSizing = 'border-box';
                cloned.style.width = totalWidth + 'px';
                cloned.style.maxWidth = 'none';
                if (minHeight) {
                    cloned.style.minHeight = minHeight + 'px';
                }
                cloned.style.padding = PAD + 'px';
                cloned.style.background = BACKGROUND;
                if (scrollSelector) {
                    cloned.querySelectorAll(scrollSelector).forEach(node => {
                        node.style.overflow = 'visible';
                        node.style.maxHeight = 'none';
                        node.style.width = contentWidth + 'px';
                        node.style.maxWidth = 'none';
                    });
                }
            }
        });
    }

    return { save };
})();
