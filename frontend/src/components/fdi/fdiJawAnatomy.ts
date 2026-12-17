import { BufferGeometry, Color, Float32BufferAttribute, Vector3, type Curve } from 'three';
import { getFdiCrownKind, isPatientRight, isPrimaryTooth, isUpperArch, type ToothConditionColor, type ToothSurface } from '@/types/fdi';

type CrownKind = ReturnType<typeof getFdiCrownKind>;
type Cusp = readonly [x: number, z: number, rise: number];
type Dimensions = readonly [width: number, height: number, depth: number];

// Relative crown proportions, from the central incisor towards the back of each arch.
const adultUpper: Dimensions[] = [
  [0.47, 1.12, 0.31], [0.35, 0.91, 0.27], [0.41, 1.13, 0.39], [0.38, 0.88, 0.48],
  [0.39, 0.82, 0.49], [0.58, 0.78, 0.57], [0.54, 0.73, 0.55], [0.48, 0.66, 0.48],
];
const adultLower: Dimensions[] = [
  [0.30, 0.96, 0.26], [0.34, 0.98, 0.28], [0.39, 1.07, 0.35], [0.37, 0.86, 0.42],
  [0.40, 0.81, 0.45], [0.59, 0.76, 0.53], [0.55, 0.70, 0.51], [0.50, 0.66, 0.49],
];
const primaryUpper: Dimensions[] = [
  [0.34, 0.71, 0.24], [0.28, 0.64, 0.23], [0.35, 0.80, 0.30], [0.40, 0.65, 0.39], [0.49, 0.65, 0.48],
];
const primaryLower: Dimensions[] = [
  [0.24, 0.62, 0.21], [0.27, 0.65, 0.23], [0.32, 0.75, 0.30], [0.43, 0.62, 0.39], [0.49, 0.63, 0.43],
];

const collars = new Color('#ddb897');
const enamel = new Color('#fff9e8');
const fissure = new Color('#ad8560');
const gumBase = new Color('#a54a59');
const gumEdge = new Color('#de8f91');
const tint = new Color();

function profile(number: number) {
  const position = number % 10;
  const upper = isUpperArch(number);
  const primary = isPrimaryTooth(number);
  const kind = getFdiCrownKind(number);
  const dimensions = primary ? (upper ? primaryUpper : primaryLower) : (upper ? adultUpper : adultLower);
  const [width, height, depth] = dimensions[position - 1];
  // x is mesial-positive here. Mirror the anatomy separately from the arch rotation.
  let cusps: Cusp[] = [];
  if (kind === 'premolar') {
    cusps = !upper && position === 5
      ? [[0, 0.54, 0.30], [0.40, -0.47, 0.26], [-0.37, -0.43, 0.19]]
      : [[0.08, 0.54, 0.31], [-0.05, -0.52, upper ? 0.25 : 0.14]];
  } else if (kind === 'molar') {
    cusps = [[0.50, 0.47, 0.29], [-0.48, 0.45, 0.25], [0.47, -0.48, 0.31], [-0.40, -0.46, 0.24]];
    if (!upper && position === (primary ? 5 : 6)) cusps.push([-0.76, 0.02, 0.22]);
    if (upper && position === 8) cusps[3] = [-0.35, -0.38, 0.12];
  }
  return { width, height, depth, kind, cusps, mesial: isPatientRight(number) ? 1 : -1 } as const;
}

function occlusalHeight(kind: CrownKind, cusps: Cusp[], x: number, z: number) {
  if (kind === 'incisor') return 0.99 - 0.10 * x ** 4 - 0.16 * (z - 0.23) ** 2;
  if (kind === 'canine') return 0.76 + 0.30 * Math.exp(-3.3 * (x - 0.13) ** 2 - 2.9 * (z - 0.24) ** 2);
  let rise = 0;
  for (const [cuspX, cuspZ, height] of cusps) {
    rise += height * Math.exp(-((x - cuspX) ** 2 + (z - cuspZ) ** 2) * 12);
  }
  return 0.75 + rise;
}

function connectRings(indices: number[], start: number, slices: number) {
  for (let slice = 0; slice < slices; slice++) {
    const a = start + slice;
    const b = start + (slice + 1) % slices;
    indices.push(a, a + slices, b, b, a + slices, b + slices);
  }
}

const SURFACE_KEYS: readonly ToothSurface[] = ['buccal', 'lingual', 'mesial', 'distal', 'occlusal'];
const SURFACE_PAINT_HEX: Partial<Record<ToothConditionColor, string>> = {
  caries: '#ef4444',
  restored: '#0d9488',
  treatment: '#f59e0b',
  prosthetic: '#8b5cf6',
};

function classifySurface(cos: number, sin: number, mesial: number, isOcclusal: boolean): number {
  if (isOcclusal) return 4;
  if (Math.abs(cos) >= Math.abs(sin)) return cos * mesial >= 0 ? 2 : 3;
  return sin >= 0 ? 0 : 1;
}

export function createFdiCrown(number: number) {
  const { width, height, depth, kind, cusps, mesial } = profile(number);
  const posterior = cusps.length > 0;
  const positions: number[] = [];
  const colors: number[] = [];
  const surfaceList: number[] = [];
  const blendList: number[] = [];
  const indices: number[] = [];
  const slices = 56;
  const edgeY = posterior ? 0.74 : 0.68;
  const side = [[-0.16, 0.55], [0, 0.71], [0.16, 0.85], [0.35, 0.95], [0.55, 1], [edgeY, 0.96]];
  const topSteps = 13;
  const exponent = kind === 'incisor' ? 0.58 : kind === 'molar' ? 0.70 : 0.84;

  for (let ring = 0; ring < side.length + topSteps; ring++) {
    if (ring > 0) connectRings(indices, (ring - 1) * slices, slices);
    for (let slice = 0; slice < slices; slice++) {
      const angle = 2 * Math.PI * slice / slices;
      const cos = Math.cos(angle);
      const sin = Math.sin(angle);
      const x = Math.sign(cos) * Math.abs(cos) ** exponent;
      const z = Math.sign(sin) * Math.abs(sin) ** exponent;
      const facial = Math.max(z, 0);
      const lobe = 1 + facial * (kind === 'incisor' ? 0.026 * Math.cos(x * Math.PI * 3) : 0.028 * (1 - x * x));
      let radius: number;
      let y: number;
      let shade = 0;
      if (ring < side.length) {
        [y, radius] = side[ring];
        y += 0.055 * (1 - x * x) * Math.max(0, 1 - ring / 3) * facial;
      } else {
        const capAngle = ((ring - side.length + 1) / (topSteps + 1)) * Math.PI / 2;
        radius = 0.96 * Math.cos(capAngle);
        const capZ = kind === 'incisor' ? z * radius * 0.74 + 0.15 : z * radius;
        const capX = x * radius * mesial;
        const top = occlusalHeight(kind, cusps, capX, capZ);
        const blend = posterior ? Math.sin(capAngle * 2.7) : Math.sin(capAngle) ** 0.68;
        y = edgeY + (top - edgeY) * (posterior ? Math.min(1, blend + Math.sin(capAngle) * 0.61) : blend);
        if (posterior) {
          shade = Math.max(0, 0.12 - (top - 0.75)) * Math.max(0, 1 - Math.hypot(capX, capZ) ** 2) * 1.55;
        }
      }
      const centerZ = kind === 'incisor' ? 0.15 * Math.max(0, (y - edgeY) / (1 - edgeY)) : 0;
      const taper = kind === 'incisor' ? 1 - Math.max(0, y - 0.44) * 0.83 : 1;
      positions.push(x * radius * width * (1 + 0.05 * mesial * x), y * height, (z * radius * lobe * taper + centerZ) * depth);
      tint.copy(collars).lerp(enamel, Math.min(1, Math.max(0, (y + 0.1) * 2.6))).lerp(fissure, shade);
      colors.push(tint.r, tint.g, tint.b);
      surfaceList.push(classifySurface(cos, sin, mesial, ring >= side.length && radius <= 0.64));
      blendList.push(Math.min(1, Math.max(0, (y + 0.02) / 0.24)));
    }
  }
  const center = positions.length / 3;
  const tipZ = kind === 'incisor' ? 0.15 : 0;
  const topY = occlusalHeight(kind, cusps, 0, tipZ);
  positions.push(0, topY * height, tipZ * depth);
  tint.copy(enamel).lerp(fissure, posterior ? Math.max(0, 0.87 - topY) * 1.55 : 0);
  colors.push(tint.r, tint.g, tint.b);
  surfaceList.push(4);
  blendList.push(1);
  for (let slice = 0; slice < slices; slice++) {
    indices.push(center, center - slices + (slice + 1) % slices, center - slices + slice);
  }
  return {
    geometry: coloredGeometry(positions, colors, indices),
    baseColors: new Float32Array(colors),
    surfaceByVertex: new Uint8Array(surfaceList),
    collarBlend: new Float32Array(blendList),
    width, height, depth, mesial, topY, tipZ,
  };
}

export type FdiCrownModel = ReturnType<typeof createFdiCrown>;

export function paintFdiCrownSurfaces(
  crown: FdiCrownModel,
  marks: Partial<Record<ToothSurface, ToothConditionColor | undefined>>,
  selected: boolean,
  inspected: boolean,
) {
  const colorAttr = crown.geometry.getAttribute('color') as Float32BufferAttribute | undefined;
  if (!colorAttr) return;
  const array = colorAttr.array as Float32Array;
  const { baseColors, surfaceByVertex, collarBlend } = crown;
  const highlightHex = selected ? '#7dd3fc' : inspected ? '#bae6fd' : null;
  const highlightWeight = selected ? 0.42 : 0.26;
  const scratch = new Color();

  for (let i = 0; i < surfaceByVertex.length; i++) {
    const offset = i * 3;
    const cond = marks[SURFACE_KEYS[surfaceByVertex[i]]];
    const condHex = cond ? SURFACE_PAINT_HEX[cond] : undefined;
    const blend = collarBlend[i];
    if (condHex && blend > 0) {
      scratch.set(condHex);
      const w = 0.82 * blend;
      array[offset] = baseColors[offset] * (1 - w) + scratch.r * w;
      array[offset + 1] = baseColors[offset + 1] * (1 - w) + scratch.g * w;
      array[offset + 2] = baseColors[offset + 2] * (1 - w) + scratch.b * w;
    } else if (highlightHex && blend > 0) {
      scratch.set(highlightHex);
      const w = highlightWeight * blend;
      array[offset] = baseColors[offset] * (1 - w) + scratch.r * w;
      array[offset + 1] = baseColors[offset + 1] * (1 - w) + scratch.g * w;
      array[offset + 2] = baseColors[offset + 2] * (1 - w) + scratch.b * w;
    } else {
      array[offset] = baseColors[offset];
      array[offset + 1] = baseColors[offset + 1];
      array[offset + 2] = baseColors[offset + 2];
    }
  }
  colorAttr.needsUpdate = true;
}

function coloredGeometry(positions: number[], colors: number[], indices: number[]) {
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', new Float32BufferAttribute(positions, 3));
  geometry.setAttribute('color', new Float32BufferAttribute(colors, 3));
  geometry.setIndex(indices);
  geometry.computeVertexNormals();
  return geometry;
}

export function createFdiGingiva(curve: Curve<Vector3>, contacts: number[], widths: number[], primary: boolean) {
  const positions: number[] = [];
  const colors: number[] = [];
  const indices: number[] = [];
  const sections = 152;
  const slices = 28;
  const length = curve.getLength();
  for (let ring = 0; ring <= sections; ring++) {
    const distance = ring / sections;
    const center = curve.getPointAt(distance);
    const tangent = curve.getTangentAt(distance);
    const normalX = -tangent.z;
    const normalZ = tangent.x;
    const end = Math.min(1, 0.035 + distance * 58, 0.035 + (1 - distance) * 58);
    const depth = primary ? 0.39 : 0.51;
    const rear = 0.72 + 0.38 * Math.abs(2 * distance - 1);
    let scallop = 0;
    for (const [index, contact] of contacts.entries()) {
      const fromCenter = Math.abs(distance - contact) * length / widths[index];
      scallop = Math.max(scallop, Math.exp(-2.8 * fromCenter ** 2));
    }
    if (ring > 0) connectRings(indices, (ring - 1) * slices, slices);
    for (let slice = 0; slice < slices; slice++) {
      const theta = -2 * Math.PI * slice / slices;
      const sin = Math.sin(theta);
      const cos = Math.cos(theta);
      const mouth = Math.max(0, -sin);
      // The gingival margin dips at each crown and peaks between adjacent teeth.
      const y = (-0.33 - sin * 0.49 - mouth * 0.13 * scallop) * end;
      const offset = (cos * depth * rear * (0.92 + Math.max(0, sin) * 0.24) - 0.06) * end;
      positions.push(center.x + normalX * offset, y, center.z + normalZ * offset);
      tint.copy(gumBase).lerp(gumEdge, 0.35 + mouth * 0.52 - mouth * scallop * 0.16);
      colors.push(tint.r, tint.g, tint.b);
    }
  }
  return coloredGeometry(positions, colors, indices);
}

export function createFdiPalate(curve: Curve<Vector3>, primary: boolean) {
  const positions: number[] = [];
  const colors: number[] = [];
  const indices: number[] = [];
  const segments = 72;
  const rings = 18;
  const posterior = curve.getPointAt(0).z + 0.22;
  const border = Array.from({ length: segments + 1 }, (_, index) => {
    const distance = index / segments;
    const point = curve.getPointAt(distance);
    const tangent = curve.getTangentAt(distance);
    const inset = primary ? 0.23 : 0.32;
    return point.addScaledVector(new Vector3(-tangent.z, 0, tangent.x), -inset);
  });
  for (let ring = 0; ring <= rings; ring++) {
    const fraction = Math.max(0.005, ring / rings);
    for (const [index, edge] of border.entries()) {
      const x = edge.x * fraction;
      const z = posterior + (edge.z - posterior) * fraction;
      const midline = Math.exp(-x * x * 42);
      const y = -0.54 + 0.44 * fraction ** 3 + 0.035 * midline * (1 - fraction);
      positions.push(x, y, z);
      tint.copy(gumBase).lerp(gumEdge, 0.30 + 0.46 * fraction + 0.06 * midline);
      colors.push(tint.r, tint.g, tint.b);
      if (ring > 0 && index < segments) {
        const a = (ring - 1) * (segments + 1) + index;
        const b = a + segments + 1;
        indices.push(a, b, a + 1, a + 1, b, b + 1);
      }
    }
  }
  return coloredGeometry(positions, colors, indices);
}
