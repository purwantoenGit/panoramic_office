// Menyimpan tabel Plan to Site sebagai JPG utuh memakai html-to-image (render browser, mendukung color-mix).
window.planExport = (function () {
    async function saveJpg(selector, fileName) {
        const target = document.querySelector(selector);
        if (!target || !window.htmlToImage) {
            return false;
        }

        const width = Math.ceil(target.scrollWidth);
        const height = Math.ceil(target.scrollHeight);
        const pixelRatio = Math.min(2, 16000 / Math.max(width, height));

        const dataUrl = await window.htmlToImage.toJpeg(target, {
            quality: 0.92,
            pixelRatio,
            width,
            height,
            backgroundColor: '#ffffff',
            cacheBust: true,
            style: { animation: 'none', transition: 'none' },
            filter: node => !(node.dataset && node.dataset.nocap !== undefined)
        });

        const link = document.createElement('a');
        link.href = dataUrl;
        link.download = fileName;
        document.body.append(link);
        link.click();
        link.remove();
        return true;
    }

    return { saveJpg };
})();
