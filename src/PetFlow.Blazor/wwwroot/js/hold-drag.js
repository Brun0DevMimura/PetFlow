/**
 * PetFlow - Unified Touch & Desktop Drag & Drop Engine (APT-01 / APT-02)
 * 1. Desktop (Mouse): Hold 250ms -> HTML5 Drag & Drop nativo
 * 2. Mobile / Touch: Hold 250ms -> Touch Drag com avatar flutuante, drop visual e Blazor Interop
 * 3. Long-Press Copy (>1200ms parado): Copia a consulta
 * 4. Toque Rápido (<250ms): Abre Detalhes da Consulta
 */
(function () {
    'use strict';

    let blazorDotNetHelper = null;

    window.PetFlowTouchDrag = {
        init: function (dotNetHelper) {
            blazorDotNetHelper = dotNetHelper;
            console.log("PetFlow Touch Drag Engine conectado ao Blazor.");
        }
    };

    const DRAG_HOLD_DELAY_MS = 250;
    const COPY_LONG_PRESS_MS = 1200;
    const MOVE_TOLERANCE_PX = 8;

    let dragHoldTimeout = null;
    let copyHoldTimeout = null;
    let activeElement = null;
    let startPos = { x: 0, y: 0 };
    let currentPointerId = null;
    let isTouchDragReady = false;
    let isTouchDragging = false;
    let ghostElement = null;
    let currentHoveredSlot = null;
    let suppressNextClick = false;

    function isDraggableTarget(target) {
        if (!target) return null;
        return target.closest('.appointment-badge, .appointment-card, .appointment-item');
    }

    function clearAllTimeouts() {
        if (dragHoldTimeout) {
            clearTimeout(dragHoldTimeout);
            dragHoldTimeout = null;
        }
        if (copyHoldTimeout) {
            clearTimeout(copyHoldTimeout);
            copyHoldTimeout = null;
        }
    }

    function resetElementState(el) {
        document.body.classList.remove('is-touch-dragging-active');
        if (el) {
            el.removeAttribute('draggable');
            el.classList.remove('is-holding-ready', 'is-dragging', 'touch-drag-ready', 'scale-[1.04]', 'ring-2', 'ring-blue-500', 'shadow-2xl', 'opacity-50');
            try {
                if (currentPointerId !== null && el.releasePointerCapture) {
                    el.releasePointerCapture(currentPointerId);
                }
            } catch (_) {}
        }
        if (ghostElement && ghostElement.parentNode) {
            ghostElement.parentNode.removeChild(ghostElement);
            ghostElement = null;
        }
        if (currentHoveredSlot) {
            currentHoveredSlot.classList.remove('drag-over', 'bg-blue-100');
            currentHoveredSlot = null;
        }
        currentPointerId = null;
    }

    function createGhostAvatar(sourceEl, x, y) {
        if (ghostElement && ghostElement.parentNode) {
            ghostElement.parentNode.removeChild(ghostElement);
        }
        ghostElement = sourceEl.cloneNode(true);
        ghostElement.id = 'touch-drag-ghost-avatar';
        ghostElement.style.position = 'fixed';
        ghostElement.style.left = x + 'px';
        ghostElement.style.top = y + 'px';
        ghostElement.style.transform = 'translate(-50%, -50%) scale(1.08)';
        ghostElement.style.zIndex = '99999';
        ghostElement.style.pointerEvents = 'none';
        ghostElement.style.opacity = '0.95';
        ghostElement.style.boxShadow = '0 14px 30px rgba(0, 0, 0, 0.4)';
        ghostElement.style.borderRadius = '8px';
        ghostElement.style.width = Math.min(sourceEl.offsetWidth, 200) + 'px';
        ghostElement.style.transition = 'none';
        document.body.appendChild(ghostElement);
    }

    function updateGhostAvatar(x, y) {
        if (ghostElement) {
            ghostElement.style.left = x + 'px';
            ghostElement.style.top = y + 'px';
        }
    }

    function triggerCopy(el) {
        if (!el) return;
        
        suppressNextClick = true;
        setTimeout(() => { suppressNextClick = false; }, 600);

        el.classList.add('copy-success-pulse');
        setTimeout(() => el.classList.remove('copy-success-pulse'), 800);

        if (navigator.vibrate) {
            try { navigator.vibrate([50, 70, 90]); } catch (_) {}
        }

        const copyTrigger = el.querySelector('.appointment-copy-trigger');
        if (copyTrigger) {
            copyTrigger.click();
        }

        resetElementState(el);
        isTouchDragReady = false;
        isTouchDragging = false;
    }

    // Intercepta e bloqueia clique após drag ou long-press
    window.addEventListener('click', function (e) {
        if (suppressNextClick) {
            e.preventDefault();
            e.stopPropagation();
            e.stopImmediatePropagation();
            suppressNextClick = false;
            return false;
        }
    }, true);

    // Evita scroll da página durante o Touch Drag
    window.addEventListener('touchmove', function (e) {
        if (isTouchDragReady || isTouchDragging) {
            if (e.cancelable) {
                e.preventDefault();
            }
        }
    }, { passive: false });

    document.addEventListener('pointerdown', function (e) {
        if (e.button !== 0 && e.pointerType === 'mouse') return;

        const el = isDraggableTarget(e.target);
        if (!el) return;

        if (activeElement && activeElement !== el) {
            resetElementState(activeElement);
        }

        activeElement = el;
        currentPointerId = e.pointerId;
        isTouchDragReady = false;
        isTouchDragging = false;
        startPos = { x: e.clientX, y: e.clientY };

        el.removeAttribute('draggable');
        clearAllTimeouts();

        const isTouch = e.pointerType === 'touch' || e.pointerType === 'pen';

        // 1. Desktop Mouse Drag (250ms)
        if (!isTouch) {
            dragHoldTimeout = setTimeout(function () {
                if (activeElement === el) {
                    el.setAttribute('draggable', 'true');
                    el.classList.add('is-holding-ready');
                }
            }, DRAG_HOLD_DELAY_MS);
        } else {
            // 2. Mobile Touch Drag (250ms)
            dragHoldTimeout = setTimeout(function () {
                if (activeElement === el) {
                    isTouchDragReady = true;
                    document.body.classList.add('is-touch-dragging-active');
                    el.classList.add('touch-drag-ready', 'scale-[1.04]', 'ring-2', 'ring-blue-500');
                    
                    if (navigator.vibrate) {
                        try { navigator.vibrate(40); } catch (_) {}
                    }

                    try {
                        if (el.setPointerCapture) {
                            el.setPointerCapture(e.pointerId);
                        }
                    } catch (_) {}
                }
            }, DRAG_HOLD_DELAY_MS);
        }

        // 3. Long-Press Copy (1.2s sem mover)
        copyHoldTimeout = setTimeout(function () {
            if (activeElement === el && !isTouchDragging) {
                triggerCopy(el);
            }
        }, COPY_LONG_PRESS_MS);

    }, { passive: true });

    document.addEventListener('pointermove', function (e) {
        if (!activeElement) return;

        const dx = Math.abs(e.clientX - startPos.x);
        const dy = Math.abs(e.clientY - startPos.y);

        if (dx > MOVE_TOLERANCE_PX || dy > MOVE_TOLERANCE_PX) {
            if (copyHoldTimeout) {
                clearTimeout(copyHoldTimeout);
                copyHoldTimeout = null;
            }

            // Se o hold de 250ms já disparou: Ativa o Arraste Touch
            if (isTouchDragReady) {
                isTouchDragging = true;
                suppressNextClick = true;

                if (!ghostElement) {
                    createGhostAvatar(activeElement, e.clientX, e.clientY);
                    activeElement.classList.add('opacity-50');
                } else {
                    updateGhostAvatar(e.clientX, e.clientY);
                }

                // Encontrar slot sob a posição atual do dedo
                const elUnderTouch = document.elementFromPoint(e.clientX, e.clientY);
                const slot = elUnderTouch ? elUnderTouch.closest('[data-slot-time]') : null;

                if (slot && slot.getAttribute('data-is-blocked') !== 'true') {
                    if (currentHoveredSlot !== slot) {
                        if (currentHoveredSlot) {
                            currentHoveredSlot.classList.remove('drag-over', 'bg-blue-100');
                        }
                        currentHoveredSlot = slot;
                        currentHoveredSlot.classList.add('drag-over', 'bg-blue-100');
                    }
                } else {
                    if (currentHoveredSlot) {
                        currentHoveredSlot.classList.remove('drag-over', 'bg-blue-100');
                        currentHoveredSlot = null;
                    }
                }
            } else {
                // Se moveu antes dos 250ms, cancela drag (é scroll normal de tela)
                clearAllTimeouts();
                if (activeElement) {
                    activeElement.removeAttribute('draggable');
                    activeElement.classList.remove('is-holding-ready', 'touch-drag-ready');
                }
            }
        }
    }, { passive: false });

    document.addEventListener('pointerup', function (e) {
        clearAllTimeouts();

        if (isTouchDragging && activeElement) {
            suppressNextClick = true;
            setTimeout(() => { suppressNextClick = false; }, 400);

            const elUnderRelease = document.elementFromPoint(e.clientX, e.clientY);
            const targetSlot = elUnderRelease ? elUnderRelease.closest('[data-slot-time]') : null;

            if (targetSlot && targetSlot.getAttribute('data-is-blocked') !== 'true') {
                const appointmentId = activeElement.getAttribute('data-appointment-id');
                const targetSlotTime = targetSlot.getAttribute('data-slot-time');

                if (appointmentId && targetSlotTime && blazorDotNetHelper) {
                    blazorDotNetHelper.invokeMethodAsync('MoveAppointmentFromTouchAsync', appointmentId, targetSlotTime);
                    if (navigator.vibrate) {
                        try { navigator.vibrate([30, 40, 30]); } catch (_) {}
                    }
                }
            }
        }

        resetElementState(activeElement);
        activeElement = null;
        isTouchDragReady = false;
        isTouchDragging = false;
    }, { passive: true });

    document.addEventListener('pointercancel', function () {
        clearAllTimeouts();
        if (activeElement) {
            resetElementState(activeElement);
            activeElement = null;
            isTouchDragReady = false;
            isTouchDragging = false;
        }
    }, { passive: true });

    // Desktop Native Drag
    document.addEventListener('dragstart', function (e) {
        const el = isDraggableTarget(e.target);
        if (el) {
            clearAllTimeouts();
            el.classList.add('is-dragging');
            if (e.dataTransfer) {
                e.dataTransfer.effectAllowed = 'move';
                try {
                    e.dataTransfer.setData('text/plain', el.id || 'appointment');
                } catch (_) {}
            }
        }
    });

    document.addEventListener('dragend', function (e) {
        const el = isDraggableTarget(e.target) || activeElement;
        if (el) {
            resetElementState(el);
        }
        activeElement = null;
        clearAllTimeouts();
    });

})();
