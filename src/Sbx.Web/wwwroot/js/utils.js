window.sbx = {
    prefersDarkMode: function () {
        return !!(window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches);
    },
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
    selectProductSearch: function () {
        const input = document.querySelector('#sales-product-search input');
        if (!input) {
            return;
        }

        let cancelled = false;
        const cancel = function () {
            cancelled = true;
        };

        input.addEventListener('keydown', cancel, { once: true });
        input.addEventListener('pointerdown', cancel, { once: true });

        const deadline = Date.now() + 1500;
        let lastValue = null;
        let stableTicks = 0;

        const tick = function () {
            if (cancelled || Date.now() > deadline) {
                return;
            }

            if (input.value !== lastValue) {
                lastValue = input.value;
                stableTicks = 0;
            } else {
                stableTicks++;
            }

            if (stableTicks >= 3 && document.activeElement === input) {
                input.setSelectionRange(0, input.value.length);
                return;
            }

            window.setTimeout(tick, 50);
        };

        window.setTimeout(tick, 50);
    }
};

document.addEventListener('submit', function (event) {
    const form = event.target;
    if (!(form instanceof HTMLFormElement)) {
        return;
    }

    const button = form.querySelector('button.sbx-auth-button[type="submit"]');
    if (!button) {
        return;
    }

    button.disabled = true;
    button.classList.add('is-loading');
    button.setAttribute('aria-busy', 'true');
    button.setAttribute('aria-label', 'Ingresando...');
    button.title = 'Ingresando...';
}, true);
