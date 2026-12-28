import { useCanvas } from './canvas.js';

const any = (a, b) => a + Math.random() * (b - a);

/** Fireworks behind everybody. party: many at once for the first seconds, then fewer. Without it one rises now and then. */
export default function FireworksAnimation({ party }) {
  const canvas = useCanvas(({ size, colours }) => {
    const [rockets, sparks] = [[], []];
    let [since, wait] = [0, party ? 0.1 : 1.2];
    const place = () => [any(size.small ? 0.08 : 0.42, 0.95) * size.w, any(0.06, size.small ? 0.62 : 0.42) * size.h];
    const burst = (x, y, c) => {
      const n = size.small ? 26 : 46;
      const speed = any(0.75, 1.1) * (size.small ? 105 : 185);
      const other = Math.random() < 0.5 ? c[0] : c[Math.floor(any(0, c.length))];
      const main = c[Math.floor(any(0, c.length))];
      const star = Math.random() < 0.3;
      for (let i = 0; i < n; i++) {
        const a = (i / n) * Math.PI * 2;
        const v = speed * (star ? 0.55 + 0.45 * Math.abs(Math.cos(a * 2.5)) : i % 3 ? any(0.86, 1) : 0.5);
        sparks.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, age: 0, life: any(1.1, 1.8), colour: i % 3 ? main : other, r: size.small ? 1.5 : 2.1 });
      }
    };
    return {
      frame(ctx, dt) {
        since += dt;
        wait -= dt;
        // The old picture fades instead of going at once: that makes the tails.
        ctx.globalCompositeOperation = 'destination-out';
        ctx.fillStyle = `rgba(0,0,0,${1 - 0.0006 ** dt})`;
        ctx.fillRect(0, 0, size.w, size.h);
        ctx.globalCompositeOperation = 'lighter';
        if (wait <= 0 && size.w && rockets.length < 5) {
          const [x, y] = place();
          rockets.push({ x: x + any(-40, 40), y: size.h * 0.8, tx: x, ty: y, age: 0, from: size.h * 0.8, colours: colours() });
          wait = (party ? (since < 12 ? any(0.18, 0.5) : any(0.9, 1.9)) : any(2.6, 4.5)) * (size.small ? 1.4 : 1);
        }
        for (const r of rockets) {
          r.age += dt / 0.85;
          const k = 1 - (1 - Math.min(1, r.age)) ** 2;
          ctx.globalAlpha = 0.9;
          ctx.fillStyle = r.colours[0];
          ctx.beginPath(); ctx.arc(r.x + (r.tx - r.x) * k, r.from + (r.ty - r.from) * k, 1.8, 0, 7); ctx.fill();
          if (r.age >= 1) burst(r.tx, r.ty, r.colours);
        }
        for (const s of sparks) {
          s.age += dt;
          const slow = 0.22 ** dt;
          s.vx *= slow; s.vy = s.vy * slow + 46 * dt;
          s.x += s.vx * dt; s.y += s.vy * dt;
          const k = 1 - s.age / s.life;
          if (k <= 0) continue;
          ctx.globalAlpha = k < 0.35 && Math.random() < 0.35 ? k * 0.4 : Math.min(1, k * 1.5); // the last ones glitter
          ctx.fillStyle = s.colour;
          ctx.beginPath(); ctx.arc(s.x, s.y, s.r * (0.5 + 0.5 * k), 0, 7); ctx.fill();
        }
        for (let i = rockets.length - 1; i >= 0; i--) if (rockets[i].age >= 1) rockets.splice(i, 1);
        for (let i = sparks.length - 1; i >= 0; i--) if (sparks[i].age >= sparks[i].life) sparks.splice(i, 1);
        ctx.globalAlpha = 1;
        if (!rockets.length && !sparks.length) ctx.clearRect(0, 0, size.w, size.h); // the fading never quite reaches nothing
      },
      still(ctx) {
        const c = colours();
        ctx.lineCap = 'round';
        for (const [i, [x, y, r]] of [[0.56, 0.2, 0.1], [0.9, 0.16, 0.12], [0.42, 0.09, 0.08], [0.72, 0.1, 0.07]].entries()) {
          for (let k = 0; k < 22; k++) {
            const a = (k / 22) * Math.PI * 2;
            const far = r * Math.min(size.w, size.h) * (k % 2 ? 1 : 0.7);
            [ctx.strokeStyle, ctx.lineWidth, ctx.globalAlpha] = [c[(i + (k % 2)) % 5], 2.5, 0.85];
            ctx.beginPath(); ctx.moveTo(x * size.w + Math.cos(a) * far * 0.45, y * size.h + Math.sin(a) * far * 0.45); ctx.lineTo(x * size.w + Math.cos(a) * far, y * size.h + Math.sin(a) * far); ctx.stroke();
          }
        }
      },
    };
  }, [party]);
  return <canvas className="ny-fireworks" ref={canvas} aria-hidden="true" />;
}
