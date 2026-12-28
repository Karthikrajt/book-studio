import { useCanvas } from './canvas.js';

const any = (a, b) => a + Math.random() * (b - a);

/** Paper that falls in front of everybody: a lot at first, then a few pieces. */
export default function ConfettiAnimation() {
  const canvas = useCanvas(({ size, colours }) => {
    const pieces = [];
    let [since, due, c] = [0, 0, []];
    const piece = y => ({ x: any(-0.02, 1.02) * size.w, y, vy: any(55, 125), sway: any(12, 40), turn: any(0, 7), speed: any(2, 5), tilt: any(0, 7), w: any(6, 11) * (size.small ? 0.8 : 1), h: any(8, 14) * (size.small ? 0.8 : 1), round: Math.random() < 0.25, colour: c[Math.floor(any(0, 5))] });
    const draw = (ctx, p) => {
      ctx.save();
      ctx.translate(p.x + Math.sin(p.turn) * p.sway, p.y);
      ctx.rotate(p.tilt + p.turn * 0.4);
      ctx.scale(1, Math.cos(p.turn * 1.7));
      ctx.fillStyle = p.colour;
      if (p.round) { ctx.beginPath(); ctx.arc(0, 0, p.w / 2, 0, 7); ctx.fill(); } else ctx.fillRect(-p.w / 2, -p.h / 2, p.w, p.h);
      ctx.restore();
    };
    return {
      frame(ctx, dt) {
        since += dt;
        due += dt * (since < 9 ? 26 : 3) * (size.small ? 0.5 : 1);
        if (due >= 1) c = colours();
        for (; due >= 1; due--) if (size.w) pieces.push(piece(-20));
        ctx.clearRect(0, 0, size.w, size.h);
        for (const p of pieces) { p.y += p.vy * dt; p.turn += p.speed * dt; draw(ctx, p); }
        for (let i = pieces.length - 1; i >= 0; i--) if (pieces[i].y > size.h + 20) pieces.splice(i, 1);
      },
      still(ctx) { c = colours(); for (let i = 0; i < 26; i++) draw(ctx, piece(any(0, 0.95) * size.h)); },
    };
  }, []);
  return <canvas className="ny-confetti" ref={canvas} aria-hidden="true" />;
}
