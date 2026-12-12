export function celebrate(canvas) {
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  const ctx = canvas.getContext('2d');
  if (!ctx) return;
  const width = window.innerWidth;
  const height = window.innerHeight;
  const scale = Math.min(window.devicePixelRatio || 1, 2);
  canvas.width = width * scale;
  canvas.height = height * scale;
  ctx.scale(scale, scale);
  canvas.hidden = false;
  const colors = ['#b97964', '#793f30', '#ebad94', '#b08257', '#cd8b98'];
  const pieces = Array.from({ length: 95 }, (_, i) => ({
    x: width / 2,
    y: height * .46,
    vx: (Math.random() - .5) * 760,
    vy: -150 - Math.random() * 460,
    turn: (Math.random() - .5) * 13,
    size: 4 + Math.random() * 6,
    color: colors[i % colors.length]
  }));
  const start = performance.now();
  function frame(now) {
    const t = (now - start) / 1000;
    ctx.clearRect(0, 0, width, height);
    if (t >= 2.5) {
      canvas.hidden = true;
      return;
    }
    ctx.globalAlpha = Math.min(1, (2.5 - t) * 1.6);
    for (const piece of pieces) {
      ctx.save();
      ctx.translate(piece.x + piece.vx * t, piece.y + piece.vy * t + 340 * t * t);
      ctx.rotate(piece.turn * t);
      ctx.fillStyle = piece.color;
      ctx.fillRect(0, 0, piece.size, piece.size * .55);
      ctx.restore();
    }
    requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);
}
