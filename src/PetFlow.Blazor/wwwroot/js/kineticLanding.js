// UI-05: Motor de Malha Elástica Reformer 60fps (Lei de Hooke) para a Landing Page do PetFlow
window.kineticLanding = (() => {
    let animId = null;
    let resizeHandler = null;

    function initSpringMesh(canvasId) {
        dispose();
        const canvas = document.getElementById(canvasId);
        if (!canvas) return;

        const reducedMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
        const ctx = canvas.getContext("2d");
        let w = 0, h = 0;
        let mx = -999, my = -999;
        const stringsCount = 7;
        const cols = 20;
        let points = [];

        function buildGrid() {
            w = canvas.width = canvas.offsetWidth || 800;
            h = canvas.height = canvas.offsetHeight || 420;
            points = [];
            for (let s = 0; s < stringsCount; s++) {
                const yBase = (h / (stringsCount + 1)) * (s + 1);
                const row = [];
                for (let c = 0; c <= cols; c++) {
                    row.push({ x: (w / cols) * c, y: yBase, baseY: yBase, vy: 0 });
                }
                points.push(row);
            }
        }

        buildGrid();

        canvas.onpointermove = (e) => {
            const r = canvas.getBoundingClientRect();
            mx = e.clientX - r.left;
            my = e.clientY - r.top;
        };
        canvas.onpointerleave = () => {
            mx = -999;
            my = -999;
        };

        resizeHandler = () => buildGrid();
        window.addEventListener("resize", resizeHandler);

        function renderFrame() {
            ctx.clearRect(0, 0, w, h);
            const rgb = getComputedStyle(document.documentElement).getPropertyValue("--sf-primary-rgb").trim() || "255, 77, 28";

            points.forEach((row, sIdx) => {
                ctx.beginPath();
                row.forEach((p, i) => {
                    if (!reducedMotion && i > 0 && i < row.length - 1) {
                        const dist = Math.hypot(p.x - mx, p.y - my);
                        if (dist < 105) {
                            p.vy += (p.y - my) * 0.035;
                        }
                        p.vy = (p.vy + (p.baseY - p.y) * 0.082) * 0.86;
                        p.y += p.vy;
                    }
                    if (i === 0) ctx.moveTo(p.x, p.y);
                    else ctx.lineTo(p.x, p.y);
                });
                ctx.strokeStyle = sIdx === 3 ? `rgba(${rgb}, 0.46)` : `rgba(${rgb}, 0.13)`;
                ctx.lineWidth = sIdx === 3 ? 2.2 : 1;
                ctx.stroke();
            });

            if (!reducedMotion) {
                animId = requestAnimationFrame(renderFrame);
            }
        }

        renderFrame();
    }

    function dispose() {
        if (animId) {
            cancelAnimationFrame(animId);
            animId = null;
        }
        if (resizeHandler) {
            window.removeEventListener("resize", resizeHandler);
            resizeHandler = null;
        }
    }

    return {
        initSpringMesh,
        dispose
    };
})();
