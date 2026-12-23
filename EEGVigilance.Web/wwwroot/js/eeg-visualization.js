export function create(canvas, data, dotnet, indexBase) {
    const ctx = canvas.getContext('2d');
    if (!ctx) throw new Error('Canvas 2D is not available.');
    const rows = data.rows;
    if (!rows.length || !rows[0].values.length || rows.some(r => r.values.length !== rows[0].values.length || r.values.some(v => !Number.isFinite(v)))) throw new Error('Invalid EEG heatmap data.');
    const columns = rows[0].values.length;
    let min = Infinity, max = -Infinity;
    for (const row of rows) for (const value of row.values) { min = Math.min(min, value); max = Math.max(max, value); }
    let mode = 'heatmap', yaw = -0.65, pitch = 0.8, zoom = 1, drag = null;
    const color = value => {
        const t = max === min ? 0.5 : Math.max(0, Math.min(1, (value - min) / (max - min)));
        const stops = [[15, 23, 42], [14, 116, 144], [34, 211, 238], [253, 224, 71]];
        const p = t * (stops.length - 1), i = Math.min(stops.length - 2, Math.floor(p)), f = p - i;
        return `rgb(${stops[i].map((c, j) => Math.round(c + (stops[i + 1][j] - c) * f)).join(',')})`;
    };
    function draw() {
        const width = Math.max(1, canvas.clientWidth);
        const height = mode === 'heatmap' ? Math.max(240, rows.length * 22 + 60) : 420;
        const scale = window.devicePixelRatio || 1;
        canvas.width = width * scale; canvas.height = height * scale;
        canvas.style.height = `${height}px`;
        ctx.setTransform(scale, 0, 0, scale, 0, 0);
        ctx.fillStyle = '#020617'; ctx.fillRect(0, 0, width, height);
        ctx.font = '12px sans-serif'; ctx.fillStyle = '#cbd5e1';
        if (mode === 'heatmap') {
            const left = 55, top = 15, w = width - 70, h = height - 55;
            const image = document.createElement('canvas'); image.width = columns; image.height = rows.length;
            const pixel = image.getContext('2d');
            for (let r = 0; r < rows.length; r++) for (let c = 0; c < columns; c++) { pixel.fillStyle = color(rows[r].values[c]); pixel.fillRect(c, r, 1, 1); }
            ctx.imageSmoothingEnabled = false; ctx.drawImage(image, left, top, w, h);
            ctx.fillStyle = '#cbd5e1'; ctx.textAlign = 'right';
            rows.forEach((row, i) => ctx.fillText(String(row.channelIndex), left - 8, top + (i + 0.68) * h / rows.length));
            ctx.textAlign = 'left'; ctx.fillText(String(indexBase), left, height - 20);
            ctx.textAlign = 'right'; ctx.fillText(String(indexBase + columns - 1), left + w, height - 20);
            ctx.textAlign = 'center'; ctx.fillText('Window index', left + w / 2, height - 3);
        } else {
            const step = Math.max(1, Math.ceil(columns / 100));
            const indices = []; for (let c = 0; c < columns; c += step) indices.push(c);
            if (indices[indices.length - 1] !== columns - 1) indices.push(columns - 1);
            const projectPosition = (x, z, heightValue) => {
                const xr = x * Math.cos(yaw) - z * Math.sin(yaw), zr = x * Math.sin(yaw) + z * Math.cos(yaw);
                return { x: width / 2 + xr * width * 0.29 * zoom, y: height * 0.62 + (zr * Math.sin(pitch) - heightValue * Math.cos(pitch)) * height * 0.34 * zoom, depth: zr * Math.cos(pitch) + heightValue * Math.sin(pitch) };
            };
            const project = (r, c) => {
                const value = rows[r].values[c];
                const position = projectPosition(c / Math.max(1, columns - 1) * 2 - 1, r / Math.max(1, rows.length - 1) * 2 - 1, max === min ? 0.5 : (value - min) / (max - min));
                return { ...position, value };
            };
            const cells = [];
            for (let r = 0; r < rows.length - 1; r++) for (let c = 0; c < indices.length - 1; c++) {
                const p = [project(r, indices[c]), project(r, indices[c + 1]), project(r + 1, indices[c + 1]), project(r + 1, indices[c])];
                cells.push({ p, depth: p.reduce((sum, a) => sum + a.depth, 0) / 4, value: p.reduce((sum, a) => sum + a.value, 0) / 4 });
            }
            cells.sort((a, b) => a.depth - b.depth);
            for (const cell of cells) { ctx.beginPath(); ctx.moveTo(cell.p[0].x, cell.p[0].y); for (const p of cell.p.slice(1)) ctx.lineTo(p.x, p.y); ctx.closePath(); ctx.fillStyle = color(cell.value); ctx.fill(); ctx.strokeStyle = 'rgba(2,6,23,0.3)'; ctx.stroke(); }
            const origin = projectPosition(-1, -1, 0);
            const axes = [
                [projectPosition(1, -1, 0), `Window ${indexBase + columns - 1}`, '#67e8f9'],
                [projectPosition(-1, 1, 0), `Channel ${rows[rows.length - 1].channelIndex}`, '#fbbf24'],
                [projectPosition(-1, -1, 1), `Value ${max.toPrecision(4)}`, '#e2e8f0']
            ];
            ctx.font = '11px sans-serif';
            for (const [end, label, axisColor] of axes) {
                ctx.beginPath(); ctx.moveTo(origin.x, origin.y); ctx.lineTo(end.x, end.y); ctx.strokeStyle = axisColor; ctx.lineWidth = 2; ctx.stroke();
                ctx.fillStyle = axisColor; ctx.textAlign = end.x > width / 2 ? 'right' : 'left';
                ctx.fillText(label, Math.max(8, Math.min(width - 8, end.x)), Math.max(40, Math.min(height - 35, end.y - 8)));
            }
            ctx.lineWidth = 1; ctx.fillStyle = '#cbd5e1'; ctx.textAlign = 'left';
            ctx.fillText(`Origin: window ${indexBase}, channel ${rows[0].channelIndex}, value ${min.toPrecision(4)}`, 12, height - 12);
        }
    }
    function move(event) {
        if (drag && mode === 'surface') { yaw += (event.clientX - drag.x) * 0.01; pitch = Math.max(0.15, Math.min(1.35, pitch + (event.clientY - drag.y) * 0.01)); drag = { x: event.clientX, y: event.clientY }; draw(); return; }
        if (mode !== 'heatmap') return;
        const rect = canvas.getBoundingClientRect(), x = event.clientX - rect.left, y = event.clientY - rect.top;
        const c = Math.floor((x - 55) / (rect.width - 70) * columns), r = Math.floor((y - 15) / (rect.height - 55) * rows.length);
        canvas.title = r >= 0 && r < rows.length && c >= 0 && c < columns ? `Channel ${rows[r].channelIndex}, window ${indexBase + c}: ${rows[r].values[c].toPrecision(6)}` : '';
    }
    function click(event) {
        if (mode !== 'heatmap') return;
        const rect = canvas.getBoundingClientRect(), y = event.clientY - rect.top, x = event.clientX - rect.left;
        const r = Math.floor((y - 15) / (rect.height - 55) * rows.length);
        if (x >= 55 && x <= rect.width - 15 && r >= 0 && r < rows.length) dotnet.invokeMethodAsync('SelectChannel', rows[r].channelIndex);
    }
    function down(event) { if (mode === 'surface') { drag = { x: event.clientX, y: event.clientY }; canvas.setPointerCapture(event.pointerId); } }
    function up() { drag = null; }
    canvas.addEventListener('pointermove', move); canvas.addEventListener('click', click); canvas.addEventListener('pointerdown', down); canvas.addEventListener('pointerup', up); canvas.addEventListener('pointercancel', up);
    const observer = new ResizeObserver(draw); observer.observe(canvas); draw();
    return {
        setMode(value) { mode = value; canvas.title = ''; draw(); },
        rotate(dx, dy) { yaw += dx; pitch = Math.max(0.15, Math.min(1.35, pitch + dy)); draw(); },
        setZoom(value) { zoom = Math.max(0.5, Math.min(1.5, value)); draw(); },
        dispose() { observer.disconnect(); canvas.removeEventListener('pointermove', move); canvas.removeEventListener('click', click); canvas.removeEventListener('pointerdown', down); canvas.removeEventListener('pointerup', up); canvas.removeEventListener('pointercancel', up); },
        min, max
    };
}
