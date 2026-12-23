// Opening night in the hall: each model on its own turntable, one lit bar on the rim for every car of that model in stock. The polished floor mirrors all of it.
// data: { cars: [{ type, color, stock }] } (up to six, first one stands in front)
import {
  AdditiveBlending, BoxGeometry, BufferAttribute, BufferGeometry, Color, CylinderGeometry, DoubleSide, Group, InstancedMesh, LatheGeometry, Mesh, MeshBasicMaterial, MeshPhysicalMaterial, MeshStandardMaterial,
  Object3D, PlaneGeometry, Points, PointsMaterial, SpotLight, TorusGeometry, Vector2, Vector3,
} from 'three';
import { clamp, noise, normalsOf, paint, pixels, rnd } from './stage.js';
import { car, forgetCars } from './car.js';

const TURN = Math.PI * 2; const BARS = 28;
const SEAT = [[0.2, 2.9, 3.0], [-6.1, -1.6, 2.7], [6.6, -1.4, 2.7], [-2.9, -7.2, 2.6], [-9.8, -8.2, 2.6], [3.9, -7.4, 2.6]]; // x, z, radius
const SHIFT = 2.3; // the headline takes the left side, so the hall sits to the right of the middle

export function build({ scene, camera, gl, key, lamp, redraw }) {
  forgetCars(); gl.toneMappingExposure = 0.98; scene.environmentIntensity = 0.34; const hall = new Group(); scene.add(hall);
  scene.children.forEach((o) => { if (o.isHemisphereLight) o.intensity = 0.22; });
  key.color.set('#ffe9d6'); key.intensity = 1.5; key.position.set(5, 15, 9); Object.assign(key.shadow.camera, { left: -15, right: 15, top: 12, bottom: -14 });
  const S = 512; const soft = noise(S, 8, 5); const fine = noise(S, 90, 2); const o = new Object3D(); const mirrors = new Group(); mirrors.scale.y = -1; hall.add(mirrors);
  const put = (geo, mat, parent) => { const m = new Mesh(geo, mat); m.castShadow = m.receiveShadow = true; parent.add(m); return m; };

  /* floor: large dark slabs, nearly a mirror */
  const slab = (i, x, y) => (x % 128 < 2 || y % 128 < 2);
  const map = pixels(S, (i, x, y) => { if (slab(i, x, y)) return [18, 8, 11]; const k = 0.75 + soft[i] * 0.5 + (((x >> 7) * 5 + (y >> 7) * 3) % 4) * 0.05; const vein = Math.abs(soft[i] - 0.5) < 0.012 ? 26 : 0; return [44 * k + vein, 22 * k + vein * 0.6, 28 * k + vein * 0.7]; }, { repeat: [7, 7] });
  const veil = paint(256, 256, (g) => { const c = g.createRadialGradient(128, 118, 20, 128, 128, 128); c.addColorStop(0, '#dcdcdc'); c.addColorStop(0.6, '#e6e6e6'); c.addColorStop(0.8, '#888'); c.addColorStop(1, '#000'); g.fillStyle = c; g.fillRect(0, 0, 256, 256); }, { color: false });
  const floor = new Mesh(new PlaneGeometry(52, 40).rotateX(-Math.PI / 2).translate(0, -0.005, -2), new MeshPhysicalMaterial({ map, alphaMap: veil, transparent: true, opacity: 0.8, roughness: 0.32, metalness: 0.2, clearcoat: 1, clearcoatRoughness: 0.08, envMapIntensity: 0.12, normalMap: normalsOf(fine, S, 0.25, { repeat: [7, 7] }) })); floor.receiveShadow = true; hall.add(floor);

  /* back wall: walnut fins on a curve, washed with wine light from the floor */
  const wash = paint(64, 256, (g, w, h) => { const c = g.createLinearGradient(0, h, 0, 0); c.addColorStop(0, '#ff9a86'); c.addColorStop(0.16, '#d2465c'); c.addColorStop(0.5, '#6d1c2d'); c.addColorStop(1, '#1b070c'); g.fillStyle = c; g.fillRect(0, 0, w, h); for (let i = 0; i < 90; i++) { g.fillStyle = `rgba(20,4,8,${rnd() * 0.2})`; g.fillRect(rnd() * w, 0, 1 + rnd() * 2, h); } });
  const FINS = 104; const fins = new InstancedMesh(new BoxGeometry(0.2, 8.4, 0.62).translate(0, 4.2, 0), new MeshStandardMaterial({ map: wash, emissiveMap: wash, emissive: '#ffffff', emissiveIntensity: 0.36, roughness: 0.7 }), FINS);
  const finAt = Array.from({ length: FINS }, (_, i) => { const a = (i / (FINS - 1) - 0.5) * 2.5; return [Math.sin(a) * 21, -Math.cos(a) * 21 + 7.5, a]; }); hall.add(fins);
  const finsBelow = fins.clone(); mirrors.add(finsBelow);

  /* ceiling: three rings of light on cables, and the truss that carries the moving heads */
  const white = new MeshBasicMaterial({ color: '#fff2e2' }); const steel = new MeshStandardMaterial({ color: '#50474a', metalness: 0.9, roughness: 0.35 });
  const rings = [[0.4, 6.3, -1.6, 4.2], [-5.6, 5.9, -7, 2.6], [6.6, 6.0, -6.8, 2.9]].map(([x, y, z, r], i) => { const g = new Group(); g.position.set(x, y, z); hall.add(g); put(new TorusGeometry(r, 0.05, 10, 110).rotateX(Math.PI / 2), white, g); put(new TorusGeometry(r, 0.1, 10, 110).rotateX(Math.PI / 2).translate(0, 0.09, 0), steel, g); const m = g.clone(); mirrors.add(m); g.children.forEach((c) => { c.castShadow = false; }); return { g, m, tilt: 0.05 + i * 0.03 }; });

  /* plinths */
  const brushed = paint(512, 512, (g, w) => { g.fillStyle = '#8b8084'; g.fillRect(0, 0, w, w); g.translate(w / 2, w / 2); for (let r = 2; r < 256; r += 1.2) { g.strokeStyle = `rgba(${rnd() > 0.5 ? '255,240,235' : '20,8,12'},${rnd() * 0.17})`; g.lineWidth = 1.2; g.beginPath(); g.arc(0, 0, r, rnd() * 7, rnd() * 7 + 4); g.stroke(); } g.strokeStyle = 'rgba(30,8,14,.6)'; g.lineWidth = 3; for (const r of [120, 236]) { g.beginPath(); g.arc(0, 0, r, 0, 7); g.stroke(); } });
  const top = new MeshStandardMaterial({ map: brushed, metalness: 0.75, roughness: 0.36 }); const skirt = new MeshPhysicalMaterial({ color: '#2a1218', roughness: 0.3, clearcoat: 1, clearcoatRoughness: 0.1 });
  const lit = new Color('#ffcf9a').multiplyScalar(1.7); const hotc = new Color('#fff3df').multiplyScalar(2.4); const dark = new Color('#3a1c22'); const beamMap = paint(8, 256, (g, w, h) => { const c = g.createLinearGradient(0, 0, 0, h); c.addColorStop(0, 'rgba(255,255,255,.75)'); c.addColorStop(0.35, 'rgba(255,255,255,.24)'); c.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = c; g.fillRect(0, 0, w, h); });
  const cone = new CylinderGeometry(0.1, 1.5, 1, 40, 1, true).translate(0, -0.5, 0); const down = new Vector3(0, -1, 0);
  const seats = SEAT.map(([x, z, r], i) => {
    const g = new Group(); g.position.set(x, 0, z); g.userData.i = i; hall.add(g); const spin = new Group(); g.add(spin); const under = new Group(); under.position.set(x, 0, z); mirrors.add(under);
    const disc = put(new CylinderGeometry(r, r, 0.08, 96).translate(0, 0.4, 0), [skirt, top, skirt], spin); put(new LatheGeometry([[r * 0.98, 0.36], [r * 1.05, 0.33], [r * 1.05, 0.16], [r * 0.95, 0.12], [r * 0.95, 0]].map((p) => new Vector2(...p)), 96), skirt, g);
    const bars = new InstancedMesh(new BoxGeometry(0.03, 0.085, (TURN * r * 1.05) / BARS * 0.72), new MeshBasicMaterial({ color: '#fff' }), BARS); for (let k = 0; k < BARS; k++) { const a = Math.PI / 2 + ((k % 2 ? -1 : 1) * Math.ceil(k / 2) / BARS) * TURN; o.position.set(Math.cos(a) * r * 1.056, 0.245, Math.sin(a) * r * 1.056); o.rotation.set(0, -a, 0); o.scale.setScalar(1); o.updateMatrix(); bars.setMatrixAt(k, o.matrix); bars.setColorAt(k, dark); } g.add(bars);
    const glow = lamp(0, 0.24, r * 1.1, r * 1.9, '#ff7a5c', g); glow.material.opacity = 0;
    const head = new Group(); head.position.set(x * 0.72 + (i % 2 ? -1.2 : 1.2), 9.6, z + 1.2); hall.add(head); put(new CylinderGeometry(0.14, 0.2, 0.5, 20).translate(0, 0.1, 0), steel, head).castShadow = false; const beam = new Mesh(cone, new MeshBasicMaterial({ map: beamMap, color: '#ffd9bd', transparent: true, opacity: 0.12, blending: AdditiveBlending, depthWrite: false, side: DoubleSide })); head.add(beam);
    const reach = new Mesh(new CylinderGeometry(r, r, 1.7, 20).translate(0, 0.9, 0), new MeshBasicMaterial({ transparent: true, opacity: 0, depthWrite: false })); g.add(reach);
    return { g, under, spin, bars, disc, glow, head, beam, r, up: 0, turn: [-0.62, 0.5, Math.PI - 0.5, 0.35, 0.7, Math.PI - 0.7][i], shown: '', stock: 0, count: 0, aim: new Vector3(x, 0.8, z) };
  });
  const spots = [0, 1].map(() => { const s = new SpotLight('#ffe3cc', 260, 26, 0.33, 0.6, 1.8); hall.add(s, s.target); return s; });

  /* dust that lights up in the beams */
  const N = 300; const at = new Float32Array(N * 3); for (let i = 0; i < N; i++) at.set([(rnd() - 0.5) * 24, rnd() * 8, 6 - rnd() * 16], i * 3); const dg = new BufferGeometry(); dg.setAttribute('position', new BufferAttribute(at, 3));
  const dot = paint(32, 32, (g) => { const c = g.createRadialGradient(16, 16, 0, 16, 16, 16); c.addColorStop(0, '#fff'); c.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = c; g.fillRect(0, 0, 32, 32); }); const dust = new Points(dg, new PointsMaterial({ map: dot, color: '#ffd2b4', size: 0.055, transparent: true, opacity: 0.55, blending: AdditiveBlending, depthWrite: false })); dust.frustumCulled = false; hall.add(dust);
  const c = new Color(); const v = new Vector3(); const narrow = () => camera.aspect < 1.4;

  return {
    eye: [0, 5.7, 19.3], look: [0, 1.75, 0], fov: 29, get aspect() { return narrow() ? 1.35 : 1.95; }, sway: 2.0, hot: seats.map((s) => s.g),
    setData(d) {
      const cars = d?.cars || []; seats.forEach((s, i) => {
        const one = cars[i]; s.g.visible = s.under.visible = s.head.visible = Boolean(one) || !cars.length; s.stock = one ? Math.min(BARS, one.stock) : 0; const id = one ? `${one.type}${one.color}` : ''; if (id === s.shown) return; s.shown = id;
        for (const old of s.spin.children.filter((k) => k !== s.disc)) s.spin.remove(old); s.under.clear();
        if (one) { const body = car(one.type, one.color, i ? 0.6 : 1); body.scale.setScalar(s.r / 2.95); body.position.y = 0.44; s.spin.add(body); s.copy = s.spin.clone(); s.copy.traverse((k) => { k.castShadow = false; }); const rim = s.bars.clone(); rim.instanceColor = s.bars.instanceColor; s.under.add(s.copy, rim); }
      });
    },
    update(t, dt, { open, mouse, ground, live }) {
      const e = (r) => 1 - Math.pow(1 - r, dt); hall.position.x = narrow() ? 0 : SHIFT;
      if (!fins.userData.done) { fins.userData.done = 1; finAt.forEach(([x, z, a], i) => { o.position.set(x, 0, z); o.rotation.set(0, -a + 0.35, 0); o.scale.set(1, 1 + Math.sin(i * 0.45) * 0.05, 1); o.updateMatrix(); fins.setMatrixAt(i, o.matrix); finsBelow.setMatrixAt(i, o.matrix); }); finsBelow.instanceMatrix.needsUpdate = fins.instanceMatrix.needsUpdate = true; }
      finAt.forEach((_, i) => { const w = 0.72 + 0.28 * Math.sin(i * 0.21 - t * 0.7) + (live ? Math.max(0, 0.7 - Math.abs(i / FINS - 0.5 - mouse.x * 0.36) * 7) : 0); fins.setColorAt(i, c.setScalar(w)); }); fins.instanceColor.needsUpdate = true; finsBelow.instanceColor = fins.instanceColor;
      seats.forEach((s, i) => {
        s.up += ((open === i ? 1 : 0) - s.up) * e(0.1); s.turn += (i % 2 ? -1 : 1) * (0.0016 + s.up * 0.011) * dt; s.spin.rotation.y = s.turn; s.spin.position.y = s.up * 0.22; if (s.copy) { s.copy.rotation.y = s.turn; s.copy.position.y = s.spin.position.y; }
        const want = clamp((t - 0.5 - i * 0.22) * 14, 0, s.stock); for (let k = 0; k < BARS; k++) { const on = k < want ? 1 : 0; c.copy(on ? lit : dark); if (on) c.lerp(hotc, s.up * (0.6 + 0.4 * Math.sin(t * 6 - k * 0.6))); s.bars.setColorAt(k, c); } s.bars.instanceColor.needsUpdate = true; s.glow.material.opacity = (s.stock ? 0.16 : 0.03) + s.up * 0.4;
        const [x, z] = SEAT[i]; const far = (1 - s.up) * 1.5; v.set(x + Math.sin(t * 0.5 + i * 1.7) * far, 0.9, z + Math.cos(t * 0.41 + i) * far * 0.6); if (live && open < 0 && i < 3) v.lerp(o.position.set(clamp(ground.x - hall.position.x, -9, 9), 0.6, clamp(ground.z, -9, 5)), 0.3); s.aim.lerp(v, e(0.06));
        v.copy(s.aim).sub(s.head.position); const len = v.length(); s.head.quaternion.setFromUnitVectors(down, v.normalize()); s.beam.scale.set(1.25, len, 1.25); s.beam.material.opacity = 0.07 + 0.02 * Math.sin(t * 1.3 + i) + s.up * 0.17;
      });
      const chief = seats[open >= 0 ? open : 0]; const other = seats[1 + (Math.floor(t / 6) % 2)]; [chief, other].forEach((s, k) => { spots[k].position.lerp(s.head.position, e(0.08)); spots[k].target.position.lerp(s.aim, e(0.1)); });
      rings.forEach((r, i) => { r.g.rotation.z = r.m.rotation.z = Math.sin(t * 0.4 + i * 2) * r.tilt; r.g.rotation.x = r.m.rotation.x = Math.cos(t * 0.33 + i) * r.tilt; });
      const p = dg.attributes.position; for (let i = 0; i < N; i++) { p.array[i * 3] += Math.sin(t * 0.3 + i) * 0.0016 * dt; p.array[i * 3 + 1] += (0.0012 + (i % 7) * 0.0004) * dt; if (p.array[i * 3 + 1] > 8) p.array[i * 3 + 1] = 0; } p.needsUpdate = true; if ((t * 15 | 0) % 2) redraw();
    },
  };
}
