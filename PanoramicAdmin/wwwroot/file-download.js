// Unduhan berkas teks (mis. CSV) dari Blazor; BOM UTF-8 ditambahkan agar Excel membaca huruf dengan benar.
window.fileDownload = (function () {
    function saveText(fileName, content, mimeType) {
        const blob = new Blob(['﻿', content], { type: (mimeType || 'text/csv') + ';charset=utf-8' });
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = fileName;
        document.body.append(link);
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    }

    return { saveText };
})();
