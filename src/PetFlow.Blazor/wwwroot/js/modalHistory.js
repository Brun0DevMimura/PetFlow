// UI-07: Controle de Histórico (History API) para fechar modais ao pressionar Voltar no Mobile
window.studioFlowModalHistory = (function () {
    const stack = [];
    let isPoppingProgrammatically = false;

    window.addEventListener('popstate', function () {
        if (isPoppingProgrammatically) {
            isPoppingProgrammatically = false;
            return;
        }
        if (stack.length > 0) {
            const top = stack.pop();
            try {
                top.dotNetRef.invokeMethodAsync('CloseFromHistory');
            } catch (e) {
                console.warn('[ModalHistory] Referência fechada:', e);
            }
        }
    });

    return {
        push: function (modalId, dotNetRef) {
            if (stack.some(x => x.id === modalId)) return;
            stack.push({ id: modalId, dotNetRef: dotNetRef });
            try {
                window.history.pushState({ studioFlowModal: modalId }, '');
            } catch (e) {
                console.warn('[ModalHistory] Falha no pushState:', e);
            }
        },
        pop: function (modalId) {
            const idx = stack.findIndex(x => x.id === modalId);
            if (idx === -1) return;
            stack.splice(idx, 1);
            if (window.history.state && window.history.state.studioFlowModal === modalId) {
                isPoppingProgrammatically = true;
                window.history.back();
            }
        }
    };
})();
