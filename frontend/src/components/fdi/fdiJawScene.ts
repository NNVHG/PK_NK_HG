import {
  Box3, BufferGeometry, CatmullRomCurve3, DirectionalLight, DoubleSide, Group,
  HemisphereLight, Mesh, MeshStandardMaterial, PerspectiveCamera, Raycaster, Scene, SphereGeometry,
  Spherical, TorusGeometry, Vector2, Vector3, WebGLRenderer,
} from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { ALL_SURFACES, dominantToothConditionColor, isPrimaryTooth, type ToothConditionColor, type ToothSurface } from '@/types/fdi';

import { createFdiCrown, createFdiGingiva, createFdiPalate, paintFdiCrownSurfaces, type FdiCrownModel } from './fdiJawAnatomy';

export interface FdiJawArch {
  jaw: 'upper' | 'lower';
  teeth: readonly number[];
}

export interface FdiJawToothState {
  selected: boolean;
  missing: boolean;
  marks: Partial<Record<ToothSurface, ToothConditionColor>>;
}

export const FDI_JAW_COLORS: Record<ToothConditionColor, string> = {
  healthy: '#f6f4ed', caries: '#ef4444', restored: '#0d9488',
  missing: '#64748b', treatment: '#e5b95e', prosthetic: '#8b5cf6',
};

export function createFdiJawScene(
  canvas: HTMLCanvasElement,
  viewport: HTMLElement,
  onInspect: (tooth: number) => void,
  onProject: (position: { x: number; y: number } | null) => void,
) {
  const renderer = new WebGLRenderer({ canvas, alpha: true, antialias: true });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.75));
  const scene = new Scene();
  const camera = new PerspectiveCamera(36, 1, 0.1, 125);
  const controls = new OrbitControls(camera, canvas);
  controls.enablePan = false;
  controls.enableDamping = false;
  controls.minPolarAngle = 0.17;
  controls.maxPolarAngle = Math.PI - 0.17;

  scene.add(new HemisphereLight('#f6f9ff', '#e1ccd0', 1.55));
  const keyLight = new DirectionalLight('#fff3e8', 2.0);
  keyLight.position.set(-5, 9, 10);
  scene.add(keyLight);
  const rimLight = new DirectionalLight('#d7ebff', 0.65);
  rimLight.position.set(4, 2, -7);
  scene.add(rimLight);
  const fillLight = new DirectionalLight('#fbf7ee', 0.65);
  fillLight.position.set(2, -8, 6);
  scene.add(fillLight);
  const jaws = new Group();
  scene.add(jaws);

  const crowns = new Map<number, FdiCrownModel>();
  const markerShape = new SphereGeometry(0.135, 16, 10);
  const haloShape = new TorusGeometry(1, 0.095, 10, 32);
  const enamel = new MeshStandardMaterial({ vertexColors: true, roughness: 0.34 });
  const missingEnamel = new MeshStandardMaterial({
    color: '#a6b0be', roughness: 0.85, transparent: true, opacity: 0.24, depthWrite: false,
  });
  const haloSelectedMaterial = new MeshStandardMaterial({
    color: '#38bdf8', emissive: '#1857b6', emissiveIntensity: 0.45, roughness: 0.32,
  });
  const gums = new MeshStandardMaterial({ vertexColors: true, roughness: 0.69 });
  const palate = new MeshStandardMaterial({ vertexColors: true, roughness: 0.76, side: DoubleSide });
  const markerMaterials = new Map(Object.entries(FDI_JAW_COLORS).map(([condition, color]) =>
    [condition, new MeshStandardMaterial({ color, emissive: color, emissiveIntensity: 0.42, roughness: 0.32 })] as const));
  const teeth = new Map<number, {
    model: FdiCrownModel;
    crown: Mesh<BufferGeometry, MeshStandardMaterial>;
    halo: Mesh<TorusGeometry, MeshStandardMaterial>;
    markers: Record<ToothSurface, Mesh<SphereGeometry, MeshStandardMaterial>>;
  }>();
  const archGeometries: BufferGeometry[] = [];
  const box = new Box3();
  const size = new Vector3();
  const markerPoint = new Vector3();
  const orientation = new Vector3();
  const mouse = new Vector2();
  const raycaster = new Raycaster();
  let frame = 0;
  let activeTooth: number | null = null;
  let previousWidth = 0;
  let previousHeight = 0;
  let pointerStart: { id: number; x: number; y: number } | null = null;

  function draw() {
    frame = 0;
    renderer.render(scene, camera);
    const tooth = activeTooth === null ? undefined : teeth.get(activeTooth);
    if (!tooth) return onProject(null);
    tooth.crown.localToWorld(markerPoint.set(0, 0.32, 0)).project(camera);
    if (markerPoint.z < -1 || markerPoint.z > 1 || Math.abs(markerPoint.x) > 0.9 || Math.abs(markerPoint.y) > 0.86) {
      return onProject(null);
    }
    onProject({ x: (markerPoint.x + 1) * 50, y: (1 - markerPoint.y) * 50 });
  }

  function scheduleDraw() {
    if (frame === 0) frame = requestAnimationFrame(draw);
  }

  function resetView() {
    if (box.isEmpty()) return;
    box.getCenter(controls.target);
    box.getSize(size);
    const tangent = Math.tan(camera.fov * Math.PI / 360);
    const distance = Math.max(size.x / (camera.aspect * 2 * tangent), (size.y + size.z * Math.abs(orientation.y)) / (2 * tangent))
      * 1.18 + size.z * 0.42;
    controls.minDistance = distance * 0.42;
    controls.maxDistance = distance * 2.2;
    camera.position.copy(controls.target).addScaledVector(orientation, distance);
    controls.update();
    scheduleDraw();
  }

  function resize() {
    const { clientWidth: width, clientHeight: height } = viewport;
    if (!width || !height || (width === previousWidth && height === previousHeight)) return;
    const aspect = width / height;
    const ratioChanged = Math.abs(aspect - camera.aspect) > 0.08;
    previousWidth = width;
    previousHeight = height;
    renderer.setSize(width, height, false);
    camera.aspect = aspect;
    camera.updateProjectionMatrix();
    if (ratioChanged) resetView();
    scheduleDraw();
  }

  function clearArches() {
    jaws.clear();
    teeth.clear();
    for (const geometry of archGeometries) geometry.dispose();
    archGeometries.length = 0;
  }

  function setArches(arches: FdiJawArch[]) {
    clearArches();
    arches.forEach(({ jaw, teeth: numbers }, rowIndex) => {
      const primary = isPrimaryTooth(numbers[0]);
      const upper = jaw === 'upper';
      const row = new Group();
      if (upper) row.scale.y = -1;
      row.position.y = ((arches.length - 1) / 2 - rowIndex) * 2.62;
      jaws.add(row);
      const models = numbers.map(number => {
        const existing = crowns.get(number);
        if (existing) return existing;
        const model = createFdiCrown(number);
        crowns.set(number, model);
        return model;
      });
      const halfWidths = models.map(model => model.width);
      const totalWidth = halfWidths.reduce((sum, halfWidth) => sum + halfWidth * 2, 0);
      const angleLimit = 1.81;
      const archPoints = Array.from({ length: 49 }, (_, index) => {
        const angle = -angleLimit + 2 * angleLimit * index / 48;
        return new Vector3(Math.sin(angle), 0, Math.cos(angle) * (upper ? 1.01 : 1.04));
      });
      const referenceCurve = new CatmullRomCurve3(archPoints);
      const scale = totalWidth * (primary ? 0.98 : 1.01) / referenceCurve.getLength();
      const curve = new CatmullRomCurve3(archPoints.map(point => point.multiplyScalar(scale)));
      row.position.z = -curve.getPointAt(0.5).z + (upper ? 0.18 : 0);
      let cursor = 0;
      const contacts = halfWidths.map(halfWidth => {
        const position = (cursor + halfWidth) / totalWidth;
        cursor += halfWidth * 2;
        return position;
      });
      const gumGeometry = createFdiGingiva(curve, contacts, halfWidths, primary);
      archGeometries.push(gumGeometry);
      row.add(new Mesh(gumGeometry, gums));
      if (upper) {
        const palateGeometry = createFdiPalate(curve, primary);
        archGeometries.push(palateGeometry);
        row.add(new Mesh(palateGeometry, palate));
      }

      numbers.forEach((number, index) => {
        const model = models[index];
        const tangent = curve.getTangentAt(contacts[index]);
        const tooth = new Group();
        tooth.position.copy(curve.getPointAt(contacts[index]));
        tooth.rotation.y = Math.atan2(-tangent.z, tangent.x);
        row.add(tooth);

        const crown = new Mesh(model.geometry, enamel);
        crown.userData.tooth = number;
        tooth.add(crown);
        const halo = new Mesh(haloShape, haloSelectedMaterial);
        halo.rotation.x = Math.PI / 2;
        halo.position.y = 0.08 * model.height;
        halo.scale.set(model.width * 1.05, model.depth * 1.05, 0.85);
        halo.visible = false;
        tooth.add(halo);
        const markerPositions: Record<ToothSurface, [number, number, number]> = {
          buccal: [0, 0.58, 1.06], lingual: [0, 0.55, -1.04],
          mesial: [model.mesial * 0.86, 0.72, 0.32], distal: [-model.mesial * 0.86, 0.72, 0.32],
          occlusal: [0, model.topY + 0.11, model.tipZ],
        };
        const markers = {} as Record<ToothSurface, Mesh<SphereGeometry, MeshStandardMaterial>>;
        for (const surface of ALL_SURFACES) {
          const [x, y, z] = markerPositions[surface];
          const marker = new Mesh(markerShape, enamel);
          marker.position.set(x * model.width, y * model.height, z * model.depth);
          marker.visible = false;
          tooth.add(marker);
          markers[surface] = marker;
        }
        teeth.set(number, { model, crown, halo, markers });
      });
    });
    box.setFromObject(jaws);
    const singleJaw = arches.every(arch => arch.jaw === arches[0]?.jaw);
    const elevation = singleJaw ? (arches[0]?.jaw === 'upper' ? -1.05 : 1.05) : 0.25;
    orientation.set(singleJaw ? 0.08 : -0.22, elevation, 1).normalize();
    resetView();
  }

  function setAppearance(states: ReadonlyMap<number, FdiJawToothState>, inspected: number | null) {
    activeTooth = inspected;
    for (const [number, { model, crown, halo, markers }] of teeth) {
      const state = states.get(number);
      const dominant = state ? dominantToothConditionColor(state.marks) : undefined;
      if (state?.missing) {
        crown.material = missingEnamel;
      } else {
        crown.material = enamel;
        paintFdiCrownSurfaces(model, state?.marks ?? {}, Boolean(state?.selected), number === inspected);
      }

      const conditionHaloMaterial = dominant ? markerMaterials.get(dominant) : undefined;
      if (state?.selected || number === inspected) {
        halo.visible = true;
        halo.material = haloSelectedMaterial;
      } else if (conditionHaloMaterial && dominant !== 'healthy') {
        halo.visible = true;
        halo.material = conditionHaloMaterial;
      } else {
        halo.visible = false;
      }

      for (const surface of ALL_SURFACES) {
        const color = state?.marks[surface];
        const marker = markers[surface];
        const material = color ? markerMaterials.get(color) : undefined;
        marker.visible = !!material && color !== 'healthy' && !state?.missing;
        if (material) marker.material = material;
      }
    }
    scheduleDraw();
  }
  function zoom(factor: number) {
    const offset = camera.position.clone().sub(controls.target);
    const distance = Math.min(controls.maxDistance, Math.max(controls.minDistance, offset.length() * factor));
    camera.position.copy(controls.target).add(offset.setLength(distance));
    controls.update();
    scheduleDraw();
  }

  function rotate(horizontal: number, vertical: number) {
    const angles = new Spherical().setFromVector3(camera.position.clone().sub(controls.target));
    angles.theta += horizontal;
    angles.phi = Math.min(controls.maxPolarAngle, Math.max(controls.minPolarAngle, angles.phi + vertical));
    camera.position.setFromSpherical(angles).add(controls.target);
    controls.update();
    scheduleDraw();
  }

  function pointerDown(event: PointerEvent) {
    pointerStart = event.isPrimary && event.button === 0 ? { id: event.pointerId, x: event.clientX, y: event.clientY } : null;
  }
  function pointerMove(event: PointerEvent) {
    if (pointerStart && (event.pointerId !== pointerStart.id || Math.hypot(event.clientX - pointerStart.x, event.clientY - pointerStart.y) > 6)) pointerStart = null;
  }
  function pointerUp(event: PointerEvent) {
    const start = pointerStart;
    pointerStart = null;
    if (!start || event.pointerId !== start.id || Math.hypot(event.clientX - start.x, event.clientY - start.y) > 6) return;
    const rect = canvas.getBoundingClientRect();
    mouse.set(2 * (event.clientX - rect.left) / rect.width - 1, 1 - 2 * (event.clientY - rect.top) / rect.height);
    raycaster.setFromCamera(mouse, camera);
    const hit = raycaster.intersectObjects([...teeth.values()].map(tooth => tooth.crown), false)[0];
    if (hit) onInspect(hit.object.userData.tooth as number);
  }
  const cancelPointer = () => { pointerStart = null; };
  canvas.addEventListener('pointerdown', pointerDown);
  canvas.addEventListener('pointermove', pointerMove);
  canvas.addEventListener('pointerup', pointerUp);
  canvas.addEventListener('pointercancel', cancelPointer);
  controls.addEventListener('change', scheduleDraw);
  const observer = new ResizeObserver(resize);
  observer.observe(viewport);
  resize();

  return {
    setArches, setAppearance, zoom, rotate, resetView,
    dispose() {
      if (frame) cancelAnimationFrame(frame);
      observer.disconnect();
      canvas.removeEventListener('pointerdown', pointerDown);
      canvas.removeEventListener('pointermove', pointerMove);
      canvas.removeEventListener('pointerup', pointerUp);
      canvas.removeEventListener('pointercancel', cancelPointer);
      controls.dispose();
      clearArches();
      for (const { geometry } of crowns.values()) geometry.dispose();
      markerShape.dispose();
      haloShape.dispose();
      for (const material of [
        enamel, missingEnamel, gums, palate, haloSelectedMaterial,
        ...markerMaterials.values(),
      ]) material.dispose();
      renderer.dispose();
      renderer.forceContextLoss();
    },
  };
}
