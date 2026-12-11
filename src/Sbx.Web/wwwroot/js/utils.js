window.sbx = {
    downloadFile: function (filename, contentType, base64) {
        const binary = atob(base64);
        const bytes = new Uint8Array(binary.length);
        for (let i = 0; i < binary.length; i++) {
            bytes[i] = binary.charCodeAt(i);
        }
        const file = new Blob([bytes], { type: contentType });
        const exportUrl = URL.createObjectURL(file);
        const a = document.createElement("a");
        document.body.appendChild(a);
        a.href = exportUrl;
        a.download = filename;
        a.target = "_self";
        a.click();
        document.body.removeChild(a);
        setTimeout(function () { URL.revokeObjectURL(exportUrl); }, 1000);
    },
    openPdf: function (content) {
        const file = new Blob([content], { type: 'application/pdf' });
        const fileURL = URL.createObjectURL(file);
        window.open(fileURL, '_blank');
    },
    copyText: async function (text) {
        if (!text) {
            return false;
        }

        try {
            await navigator.clipboard.writeText(text);
            return true;
        } catch {
            return false;
        }
    },
    clearProductSearchLoop: function () {
        const first = document.querySelector('#sales-product-search input');
        if (!first) {
            return;
        }

        let cancelled = false;
        setTimeout(function () {
            const input = document.querySelector('#sales-product-search input');
            if (input) {
                input.addEventListener('keydown', function () {
                    cancelled = true;
                }, { once: true });
            }
        }, 100);

        const deadline = Date.now() + 10000;
        const timer = setInterval(function () {
            const input = document.querySelector('#sales-product-search input');
            if (!input || cancelled || Date.now() > deadline) {
                clearInterval(timer);
                return;
            }

            if (!input.value) {
                return;
            }

            input.value = '';
        }, 250);
    }
};
