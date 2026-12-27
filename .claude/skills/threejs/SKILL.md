---
name: threejs
description: Build or fix 3D web pages with three.js (r188), such as a 3D shop hero, a turning book or gift, a product viewer, 3D animation or shaders. Use for any 3D, WebGL or WebGPU work on the owner's online shop, another website or Book Studio's own screens.
---

# 3D web pages with three.js

The files in `references/` describe three.js r188 (`three@0.188.0`). Much changed in recent releases, so read the
file for the topic before writing code, instead of working from memory.

| Topic | Read |
|---|---|
| Start here: page setup, camera, frame loop, cleanup | `references/fundamentals.md` |
| Shapes, 3D text, many copies of one object | `references/geometry.md` |
| Surfaces: paper, glass, metal, toon | `references/materials.md` |
| Images on surfaces, such as a book cover | `references/textures.md` |
| Lights and shadows | `references/lighting.md` |
| 3D model files (glTF) | `references/loaders.md` |
| Movement | `references/animation.md` |
| Tap, drag, orbit | `references/interaction.md` |
| Text labels over a scene | `references/labels.md` |
| Glow, blur and other screen effects | `references/postprocessing.md` |
| Custom shaders | `references/shaders.md` |
| Slow, hot or memory-hungry pages | `references/performance.md` |

A reference may point to `threejs-NAME`. That is `references/NAME.md` here. The React, physics, WebXR, audio, exporter
and asset-pipeline files were left out: Book Studio has no React, and the rest is rarely needed on a web page.

## Before adding 3D

- `CLAUDE.md`, the constitution and `docs/DESIGN-SYSTEM.md` win over the references.
- This skill does not approve a 3D feature. The app has no 3D today: a new screen or feature still needs the owner's
  approval and a vision check, and three.js is a new package to explain in its pull request.
- Use 3D where it shows something, such as how a cover looks on a real book. Never put it behind forms, tables or approval gates.
  If CSS transforms do the job, use them.

## For the online shop

The owner wants 3D mainly for a shop website (the owner, 2026-12-26). Its main products are children's books, story books and
return gifts, with other things added later. Its customers are children and adults. It is not built yet; its plan is
`specs/038-gift-shop`.

- **3D helps people choose; it never stands in the way of buying.** Good uses: turn a book to see its cover, spine and
  back, open it to sample pages, or see what is inside a return-gift set. Use plain pages for search, prices, cart, checkout and sign-in.
- **The photo comes first.** Show the normal product picture, name, price and Buy button at once, and load 3D after them or when
  the shopper taps "View in 3D". Search engines and slow phones then still get the whole page.
- **One 3D view on a page.** In product lists use pictures: browsers limit how many WebGL views can be open.
- **Show the real product**: true cover, proportions, colours and page count. Never make it look bigger or better finished
  than what is delivered.
- **Friendly for children, clear for adults**: big tap targets, simple gestures, gentle movement, no flashing and no sudden
  sound. Playful 3D must never push a child to buy.

## Rules for every 3D page

- **Phone first.** Cap the pixel ratio at 2, load 3D code only on the page that uses it, and draw
  only when something changes. Keep page scrolling working around the canvas.
- **Respect `prefers-reduced-motion`**: no movement that the person did not start.
- **Never only 3D.** Show the same thing as a normal image or text when WebGL fails. Give the canvas `role="img"` and an
  `aria-label`, and give real buttons for anything a drag does.
- **Host the files yourself.** The references use jsDelivr in examples: use the site's own pinned copy instead, with the MIT
  licence beside it. Include `three.core.js`, which `three.module.js` loads. Never load an unpinned version. In Book Studio the
  files go in `wwwroot/lib/three/0.188.0/`, and `App.razor` already has an `<ImportMap />`: add three.js to that one through
  its `ImportMapDefinition` parameter, not in a second map.
- **Safe content.** No known characters, brands or logos. Check the licence of every model, font and texture.
- **`WebGLRenderer` by default.** Choose WebGPU only when a feature needs it.

## In Blazor (Book Studio)

Put the scene in its own JavaScript module that exports a function returning `{ dispose }`. In the component:

- Import and start it in `OnAfterRenderAsync(firstRender)`. JavaScript is not available while prerendering.
- Give the canvas a wrapper element that Blazor renders empty, so Blazor and three.js never change the same elements.
- Implement `IAsyncDisposable`: call `dispose`, then release the module, and ignore `JSDisconnectedException`.
- Keep the frame loop in JavaScript. A call to the server for each frame would be far too slow.

```javascript
import * as THREE from "three";

// Shows a slowly turning book. Returns null when WebGL is unavailable: keep the normal image visible then.
export function start(host, label) {
  let renderer;
  try { renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true }); } catch { return null; }

  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(35, 1, 0.1, 50);
  camera.position.set(0, 0, 6);
  const geometry = new THREE.BoxGeometry(2, 2.6, 0.25);
  const material = new THREE.MeshStandardMaterial({ color: 0x4f3bd1, roughness: 0.6 });
  const book = new THREE.Mesh(geometry, material);
  book.rotation.y = -0.5;
  const light = new THREE.DirectionalLight(0xffffff, 2);
  light.position.set(3, 4, 5);
  scene.add(book, light, new THREE.HemisphereLight(0xffffff, 0x888899, 1.5));

  renderer.domElement.setAttribute("role", "img");
  renderer.domElement.setAttribute("aria-label", label);
  host.append(renderer.domElement);

  const draw = () => renderer.render(scene, camera);
  const resize = new ResizeObserver(() => {
    const { clientWidth: width, clientHeight: height } = host;
    if (!width || !height) return;
    camera.aspect = width / height;
    camera.updateProjectionMatrix();
    renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
    renderer.setSize(width, height);
    draw();
  });
  resize.observe(host); // host needs a height from CSS

  const timer = new THREE.Timer();
  timer.connect(document);
  const still = matchMedia("(prefers-reduced-motion: reduce)");
  const seen = new IntersectionObserver(([entry]) => {
    renderer.setAnimationLoop(entry.isIntersecting && !still.matches ? () => {
      timer.update();
      book.rotation.y += timer.getDelta() * 0.4;
      draw();
    } : null);
  });
  seen.observe(host);

  return {
    dispose() {
      seen.disconnect();
      resize.disconnect();
      renderer.setAnimationLoop(null);
      timer.dispose();
      geometry.dispose();
      material.dispose();
      renderer.dispose();
      renderer.forceContextLoss();
      renderer.domElement.remove();
    },
  };
}
```

## Before calling it done

Open the page in the preinstalled Chromium at 390 px and 1280 px wide and look at a screenshot of each. Check that the
console has no errors, that reduced motion holds still, that the fallback shows without WebGL, and that leaving and
reopening the page works. Headless Chromium draws in software, so its speed says nothing about a real phone: ask the owner to
try it on theirs.

## Source

`references/` holds 12 unchanged files from https://github.com/CloudAI-X/threejs-skills at commit
`9dd1234d3a3bbc23be6d0d46bce63c2962b940c6` (MIT, `references/LICENSE`), each renamed from `skills/threejs-NAME/SKILL.md`.
They are text only: no scripts and nothing to install. To update, read what changed upstream, copy the files again, then
change the commit and version here.
