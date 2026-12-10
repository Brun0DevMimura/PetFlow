// PWA-01: Utilitário de Instalação PWA Nativo
window.pwaHelper = (() => {
    let deferredPrompt = null;
    let isAppInstalled = false;

    window.addEventListener("beforeinstallprompt", (e) => {
        // Previne o banner padrão do navegador
        e.preventDefault();
        deferredPrompt = e;
        console.log("[PWA] beforeinstallprompt capturado com sucesso.");
    });

    window.addEventListener("appinstalled", () => {
        deferredPrompt = null;
        isAppInstalled = true;
        console.log("[PWA] Aplicativo instalado pelo usuário!");
    });

    return {
        canInstall: () => {
            return !!deferredPrompt;
        },
        isStandalone: () => {
            return isAppInstalled ||
                window.matchMedia("(display-mode: standalone)").matches ||
                window.navigator.standalone === true;
        },
        isIos: () => {
            const userAgent = window.navigator.userAgent.toLowerCase();
            return /iphone|ipad|ipod/.test(userAgent);
        },
        promptInstall: async () => {
            if (!deferredPrompt) {
                return { success: false, outcome: "no_prompt" };
            }
            try {
                deferredPrompt.prompt();
                const choiceResult = await deferredPrompt.userChoice;
                deferredPrompt = null;
                return { success: choiceResult.outcome === "accepted", outcome: choiceResult.outcome };
            } catch (err) {
                console.error("[PWA] Erro ao disparar prompt:", err);
                return { success: false, outcome: "error" };
            }
        }
    };
})();
