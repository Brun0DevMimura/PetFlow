// AI-01 / AI-02 / AI-03 / TH2-02: Utilitários Multimodais da SecretarIA (Voz Híbrida R$0 + MediaRecorder, Compressão <canvas> sem persistência e Atalho Ctrl+K)
window.copilotMedia = (() => {
    let mediaRecorder = null;
    let audioChunks = [];
    let audioStream = null;
    let keydownHandler = null;
    let activeDotNetRef = null;

    // Reconhecimento de voz nativo do navegador (Web Speech API - R$ 0)
    let speechRecognition = null;
    let speechFinalTranscript = "";
    let speechInterimTranscript = "";

    function isSpeechSupported() {
        return !!(window.SpeechRecognition || window.webkitSpeechRecognition);
    }

    function startSpeechDictation() {
        const SpeechRec = window.SpeechRecognition || window.webkitSpeechRecognition;
        if (!SpeechRec) return false;

        try {
            stopSpeechDictation();
            speechFinalTranscript = "";
            speechInterimTranscript = "";

            speechRecognition = new SpeechRec();
            speechRecognition.lang = "pt-BR";
            speechRecognition.continuous = true;
            speechRecognition.interimResults = true;

            speechRecognition.onresult = (event) => {
                let interim = "";
                for (let i = event.resultIndex; i < event.results.length; i++) {
                    const transcript = event.results[i][0].transcript;
                    if (event.results[i].isFinal) {
                        speechFinalTranscript += (speechFinalTranscript ? " " : "") + transcript.trim();
                    } else {
                        interim += transcript;
                    }
                }
                speechInterimTranscript = interim;
            };

            speechRecognition.onerror = (e) => {
                console.warn("[SecretarIA Speech] Aviso:", e.error);
            };

            speechRecognition.start();
            return true;
        } catch (err) {
            console.warn("[SecretarIA Speech] Fallback para gravação:", err);
            speechRecognition = null;
            return false;
        }
    }

    function stopSpeechDictation() {
        const result = (speechFinalTranscript + " " + speechInterimTranscript).trim();
        if (speechRecognition) {
            try { speechRecognition.stop(); } catch { }
            speechRecognition = null;
        }
        speechFinalTranscript = "";
        speechInterimTranscript = "";
        return result;
    }

    function cancelSpeechDictation() {
        if (speechRecognition) {
            try { speechRecognition.abort(); } catch { }
            speechRecognition = null;
        }
        speechFinalTranscript = "";
        speechInterimTranscript = "";
    }

    async function startRecording() {
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            throw new Error("Seu navegador não suporta gravação de áudio ou não está em HTTPS.");
        }
        if (typeof MediaRecorder === "undefined") {
            throw new Error("Gravador de áudio não disponível neste navegador.");
        }

        audioStream = await navigator.mediaDevices.getUserMedia({ audio: true });
        audioChunks = [];

        const mimeType = MediaRecorder.isTypeSupported("audio/webm;codecs=opus")
            ? "audio/webm;codecs=opus"
            : (MediaRecorder.isTypeSupported("audio/webm")
                ? "audio/webm"
                : (MediaRecorder.isTypeSupported("audio/mp4") ? "audio/mp4" : ""));

        mediaRecorder = mimeType ? new MediaRecorder(audioStream, { mimeType }) : new MediaRecorder(audioStream);
        mediaRecorder.ondataavailable = (e) => {
            if (e.data && e.data.size > 0) audioChunks.push(e.data);
        };
        mediaRecorder.start(250);
        return mimeType || "audio/webm";
    }

    function stopRecording() {
        return new Promise((resolve, reject) => {
            if (!mediaRecorder) {
                resolve(null);
                return;
            }

            mediaRecorder.onstop = async () => {
                try {
                    const mimeType = mediaRecorder.mimeType || "audio/webm";
                    const blob = new Blob(audioChunks, { type: mimeType });
                    const reader = new FileReader();
                    reader.onloadend = () => {
                        const base64 = (reader.result || "").toString().split(",")[1] || "";
                        cleanupStream();
                        resolve({ base64, contentType: mimeType.split(";")[0], sizeBytes: blob.size });
                    };
                    reader.onerror = () => {
                        cleanupStream();
                        reject("Erro ao converter áudio.");
                    };
                    reader.readAsDataURL(blob);
                } catch (err) {
                    cleanupStream();
                    reject(err);
                }
            };

            if (mediaRecorder.state !== "inactive") {
                mediaRecorder.stop();
            } else {
                cleanupStream();
                resolve(null);
            }
        });
    }

    function cancelRecording() {
        if (mediaRecorder && mediaRecorder.state !== "inactive") {
            mediaRecorder.onstop = null;
            mediaRecorder.stop();
        }
        cleanupStream();
    }

    function cleanupStream() {
        if (audioStream) {
            audioStream.getTracks().forEach(t => t.stop());
            audioStream = null;
        }
        mediaRecorder = null;
        audioChunks = [];
    }

    // AI-03 / TH2-01: Compressão client-side em memória (<canvas>, máx. 1200px JPEG 0.75) — zero persistência de imagem
    const ALLOWED_IMAGE_MIMES = new Set(["image/jpeg", "image/jpg", "image/png", "image/webp"]);
    const ALLOWED_IMAGE_EXTS = /\.(jpe?g|png|webp)$/i;

    function compressImageFromInput(inputElement, maxDim = 1200, quality = 0.75) {
        return new Promise((resolve, reject) => {
            if (!inputElement || !inputElement.files || inputElement.files.length === 0) {
                resolve(null);
                return;
            }
            const file = inputElement.files[0];
            const mime = (file.type || "").toLowerCase();
            const name = file.name || "";

            if (!ALLOWED_IMAGE_MIMES.has(mime) || (name && !ALLOWED_IMAGE_EXTS.test(name))) {
                inputElement.value = "";
                reject("Arquivo bloqueado por segurança. Envie apenas imagens JPG, PNG ou WEBP (vídeos, .zip, .txt e outros arquivos não são permitidos).");
                return;
            }

            if (file.size > 10 * 1024 * 1024) {
                inputElement.value = "";
                reject("A imagem excede o limite de 10 MB.");
                return;
            }

            const reader = new FileReader();
            reader.onload = (e) => {
                const img = new Image();
                img.onload = () => {
                    let { width, height } = img;
                    if (width > maxDim || height > maxDim) {
                        if (width >= height) {
                            height = Math.round((height * maxDim) / width);
                            width = maxDim;
                        } else {
                            width = Math.round((width * maxDim) / height);
                            height = maxDim;
                        }
                    }

                    const canvas = document.createElement("canvas");
                    canvas.width = width;
                    canvas.height = height;
                    const ctx = canvas.getContext("2d");
                    ctx.drawImage(img, 0, 0, width, height);

                    // Re-codificação limpa em JPEG remove EXIF e payloads embutidos
                    const dataUrl = canvas.toDataURL("image/jpeg", quality);
                    const base64 = dataUrl.split(",")[1] || "";
                    // Limpa input e libera canvas imediatamente (zero retenção local)
                    inputElement.value = "";
                    canvas.width = 0;
                    canvas.height = 0;
                    resolve({ base64, contentType: "image/jpeg", fileName: "imagem.jpg" });
                };
                img.onerror = () => {
                    inputElement.value = "";
                    reject("Arquivo inválido ou corrompido. Envie uma imagem JPG, PNG ou WEBP legítima.");
                };
                img.src = e.target.result;
            };
            reader.onerror = () => {
                inputElement.value = "";
                reject("Não foi possível ler o arquivo.");
            };
            reader.readAsDataURL(file);
        });
    }

    // Redimensionamento arrastando a borda esquerda do drawer Desktop
    let drawerResizeCleanup = null;
    function initDrawerResize(drawerEl, handleEl, minWidth = 360, maxWidth = 860) {
        if (drawerResizeCleanup) {
            drawerResizeCleanup();
            drawerResizeCleanup = null;
        }
        if (!drawerEl || !handleEl) return;

        const saved = parseInt(localStorage.getItem("sf_secretaria_width") || "", 10);
        if (!isNaN(saved) && saved >= minWidth && saved <= maxWidth && window.innerWidth >= 768) {
            drawerEl.style.width = saved + "px";
        }

        let isDragging = false;
        const onPointerDown = (e) => {
            if (window.innerWidth < 768) return;
            isDragging = true;
            e.preventDefault();
            document.body.style.userSelect = "none";
            document.body.style.cursor = "col-resize";
            handleEl.setPointerCapture?.(e.pointerId);
        };
        const onPointerMove = (e) => {
            if (!isDragging) return;
            const maxAllowed = Math.min(maxWidth, Math.floor(window.innerWidth * 0.9));
            const nextWidth = Math.max(minWidth, Math.min(maxAllowed, window.innerWidth - e.clientX));
            drawerEl.style.width = nextWidth + "px";
        };
        const onPointerUp = (e) => {
            if (!isDragging) return;
            isDragging = false;
            document.body.style.userSelect = "";
            document.body.style.cursor = "";
            handleEl.releasePointerCapture?.(e.pointerId);
            const current = parseInt(drawerEl.style.width || "", 10);
            if (!isNaN(current)) {
                localStorage.setItem("sf_secretaria_width", String(current));
            }
        };

        handleEl.addEventListener("pointerdown", onPointerDown);
        window.addEventListener("pointermove", onPointerMove);
        window.addEventListener("pointerup", onPointerUp);

        drawerResizeCleanup = () => {
            handleEl.removeEventListener("pointerdown", onPointerDown);
            window.removeEventListener("pointermove", onPointerMove);
            window.removeEventListener("pointerup", onPointerUp);
        };
    }

    async function copyText(text) {
        if (!text) return false;
        try {
            if (navigator.clipboard && navigator.clipboard.writeText) {
                await navigator.clipboard.writeText(text);
                return true;
            }
        } catch { }
        try {
            const ta = document.createElement("textarea");
            ta.value = text;
            ta.style.position = "fixed";
            ta.style.opacity = "0";
            document.body.appendChild(ta);
            ta.select();
            document.execCommand("copy");
            document.body.removeChild(ta);
            return true;
        } catch {
            return false;
        }
    }

    function registerShortcut(dotNetRef) {
        unregisterShortcut();
        activeDotNetRef = dotNetRef;
        keydownHandler = (e) => {
            if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
                e.preventDefault();
                dotNetRef.invokeMethodAsync("ToggleFromShortcut");
            }
        };
        window.addEventListener("keydown", keydownHandler);
    }

    function triggerToggle() {
        if (activeDotNetRef) {
            activeDotNetRef.invokeMethodAsync("ToggleFromShortcut");
        }
    }

    function unregisterShortcut() {
        activeDotNetRef = null;
        if (keydownHandler) {
            window.removeEventListener("keydown", keydownHandler);
            keydownHandler = null;
        }
    }

    function scrollToBottom(el, smooth = true) {
        if (!el) return;
        requestAnimationFrame(() => {
            try {
                el.scrollTo({ top: el.scrollHeight, behavior: smooth ? "smooth" : "auto" });
            } catch {
                el.scrollTop = el.scrollHeight;
            }
        });
    }

    function downloadTextFile(filename, content) {
        const blob = new Blob([content || ""], { type: "text/plain;charset=utf-8" });
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = filename || "arquivo.txt";
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    }

    return {
        isSpeechSupported,
        startSpeechDictation,
        stopSpeechDictation,
        cancelSpeechDictation,
        startRecording,
        stopRecording,
        cancelRecording,
        compressImageFromInput,
        initDrawerResize,
        copyText,
        scrollToBottom,
        downloadTextFile,
        registerShortcut,
        triggerToggle,
        unregisterShortcut
    };
})();
