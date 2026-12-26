import { useEffect, useMemo, useRef } from 'react';
import { Canvas, useFrame, useThree } from '@react-three/fiber';
import * as THREE from 'three';

const W = 1.93;
const H = 2.75;
const T = 0.2;

function backCover(logo) {
  const c = document.createElement('canvas');
  c.width = 772;
  c.height = 1100;
  const g = c.getContext('2d');
  g.fillStyle = '#a3123f';
  g.fillRect(0, 0, 772, 1100);
  g.strokeStyle = '#ffcb2e';
  g.lineWidth = 5;
  g.strokeRect(44, 44, 684, 1012);
  g.fillStyle = '#fff';
  g.beginPath();
  g.roundRect(236, 300, 300, 328, 24);
  g.fill();
  g.drawImage(logo, 252, 314, 268, 293);
  g.textAlign = 'center';
  g.font = '700 46px "Catamaran Variable", sans-serif';
  g.fillText('Print it at home,', 386, 740);
  g.fillText('as often as you like.', 386, 798);
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  t.anisotropy = 8;
  return t;
}

function Book({ target, front, logo }) {
  const group = useRef(null);
  const invalidate = useThree(s => s.invalidate);
  const [cover, back] = useMemo(() => {
    const t = new THREE.Texture(front);
    t.colorSpace = THREE.SRGBColorSpace;
    t.anisotropy = 8;
    t.needsUpdate = true;
    return [t, backCover(logo)];
  }, [front, logo]);
  useEffect(() => () => { cover.dispose(); back.dispose(); }, [cover, back]);
  useEffect(() => {
    target.current.wake = invalidate;
    invalidate();
  }, [target, invalidate]);

  useFrame((_, dt) => {
    const to = target.current;
    const g = group.current;
    const k = 1 - Math.exp(-9 * Math.min(dt, 0.05));
    g.rotation.y += (to.y - g.rotation.y) * k;
    g.rotation.x += (to.x - g.rotation.x) * k;
    if (Math.abs(to.y - g.rotation.y) + Math.abs(to.x - g.rotation.x) > 0.0008) invalidate();
  });

  return (
    <group ref={group} rotation={[0.1, -0.55, 0]}>
      <mesh position={[0.02, 0, 0]}>
        <boxGeometry args={[W - 0.06, H - 0.08, T - 0.04]} />
        <meshStandardMaterial color="#f3ead6" roughness={0.9} />
      </mesh>
      {[[T / 2, cover, 0], [-T / 2, back, Math.PI]].map(([z, map, turn]) => (
        <group key={turn} position={[0, 0, z]} rotation={[0, turn, 0]}>
          <mesh><boxGeometry args={[W, H, 0.024]} /><meshStandardMaterial color="#a3123f" roughness={0.6} /></mesh>
          <mesh position={[0, 0, 0.0135]}>
            <planeGeometry args={[W - 0.01, H - 0.01]} />
            <meshPhysicalMaterial map={map} roughness={0.42} clearcoat={0.35} clearcoatRoughness={0.3} />
          </mesh>
        </group>
      ))}
      <mesh position={[-W / 2, 0, 0]}>
        <boxGeometry args={[0.03, H, T + 0.024]} />
        <meshStandardMaterial color="#a3123f" roughness={0.6} />
      </mesh>
    </group>
  );
}

export default function Book3D({ target, front, logo, onLost }) {
  return (
    <Canvas
      frameloop="demand"
      dpr={[1, 2]}
      camera={{ position: [0, 0, 5.4], fov: 36 }}
      gl={{ antialias: true, alpha: true }}
      onCreated={({ gl }) => gl.domElement.addEventListener('webglcontextlost', onLost)}
      aria-hidden="true"
    >
      <ambientLight intensity={1.1} />
      <directionalLight position={[2.5, 3, 5]} intensity={2.4} color="#fff1dc" />
      <directionalLight position={[-4, 1, 2]} intensity={0.8} color="#cfd8ff" />
      <Book target={target} front={front} logo={logo} />
    </Canvas>
  );
}
