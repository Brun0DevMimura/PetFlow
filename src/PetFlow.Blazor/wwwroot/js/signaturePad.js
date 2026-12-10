// CTR-01 / P5 / TH2-20: Canvas de assinatura eletrônica touch/mouse com suporte a modo paisagem (rotação) e coleta de evidências jurídicas
window.signaturePad = (() => {
    const pads = {};

    function init(canvasId) {
        const canvas = document.getElementById(canvasId);
        if (!canvas) return;

        const ctx = canvas.getContext('2d');
        ctx.strokeStyle = '#0f172a';
        ctx.lineWidth = 2.6;
        ctx.lineCap = 'round';
        ctx.lineJoin = 'round';

        let drawing = false;
        let hasStrokes = false;

        function getPoint(e) {
            const rect = canvas.getBoundingClientRect();
            const clientX = e.touches ? e.touches[0].clientX : e.clientX;
            const clientY = e.touches ? e.touches[0].clientY : e.clientY;
            const scaleX = canvas.width / (rect.width || 1);
            const scaleY = canvas.height / (rect.height || 1);
            return {
                x: (clientX - rect.left) * scaleX,
                y: (clientY - rect.top) * scaleY
            };
        }

        function start(e) {
            e.preventDefault();
            drawing = true;
            hasStrokes = true;
            const p = getPoint(e);
            ctx.beginPath();
            ctx.moveTo(p.x, p.y);
        }

        function move(e) {
            if (!drawing) return;
            e.preventDefault();
            const p = getPoint(e);
            ctx.lineTo(p.x, p.y);
            ctx.stroke();
        }

        function end() {
            if (!drawing) return;
            drawing = false;
            ctx.closePath();
        }

        canvas.onmousedown = start;
        canvas.onmousemove = move;
        window.addEventListener('mouseup', end);

        canvas.ontouchstart = start;
        canvas.ontouchmove = move;
        canvas.ontouchend = end;

        pads[canvasId] = {
            canvas,
            ctx,
            isEmpty: () => !hasStrokes,
            clear: () => {
                ctx.clearRect(0, 0, canvas.width, canvas.height);
                hasStrokes = false;
            }
        };
    }

    function clear(canvasId) {
        if (pads[canvasId]) pads[canvasId].clear();
    }

    function getDataUrl(canvasId) {
        const pad = pads[canvasId];
        if (!pad || pad.isEmpty()) return '';
        return pad.canvas.toDataURL('image/png');
    }

    async function lockLandscape() {
        try {
            if (screen.orientation && screen.orientation.lock) {
                await screen.orientation.lock('landscape');
                return true;
            }
        } catch { }
        return false;
    }

    function unlockOrientation() {
        try {
            if (screen.orientation && screen.orientation.unlock) {
                screen.orientation.unlock();
            }
        } catch { }
    }

    function collectEvidence() {
        const deviceInfo = `${navigator.platform || 'Web'} • ${window.screen.width}x${window.screen.height} • ${Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC'}`;
        return new Promise((resolve) => {
            if (!navigator.geolocation) {
                resolve({ deviceInfo, latitude: null, longitude: null, locationConsentStatus: 'Unavailable' });
                return;
            }
            const timer = setTimeout(() => {
                resolve({ deviceInfo, latitude: null, longitude: null, locationConsentStatus: 'Unavailable' });
            }, 3500);

            navigator.geolocation.getCurrentPosition(
                (pos) => {
                    clearTimeout(timer);
                    resolve({
                        deviceInfo,
                        latitude: pos.coords.latitude,
                        longitude: pos.coords.longitude,
                        locationConsentStatus: 'Granted'
                    });
                },
                () => {
                    clearTimeout(timer);
                    resolve({ deviceInfo, latitude: null, longitude: null, locationConsentStatus: 'Denied' });
                },
                { enableHighAccuracy: false, timeout: 3000, maximumAge: 60000 }
            );
        });
    }

    return { init, clear, getDataUrl, lockLandscape, unlockOrientation, collectEvidence };
})();
