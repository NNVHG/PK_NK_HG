<template>
  <Teleport to="body">
    <div v-if="isOpen" class="scanner-backdrop" @click.self="handleClose" role="dialog" aria-modal="true" aria-labelledby="scanner-modal-title">
      <div class="scanner-modal">
        <header class="scanner-header">
          <div class="scanner-title-group">
            <span class="scanner-icon" aria-hidden="true">📷</span>
            <div>
              <h3 id="scanner-modal-title" class="scanner-title">{{ parseCode ? 'Quét QR đơn thuốc' : 'Quét Căn Cước Công Dân (CCCD)' }}</h3>
              <p class="scanner-subtitle">Hỗ trợ nhận diện tự động qua Camera hoặc Máy quét mã vạch USB</p>
            </div>
          </div>
          <button type="button" class="scanner-close-btn" @click="handleClose" aria-label="Đóng cửa sổ quét">✕</button>
        </header>

      <!-- Mode Switch Tabs: Camera vs Máy quét USB -->
      <div class="scan-mode-tabs" role="tablist">
        <button
          type="button"
          class="scan-mode-tab"
          :class="{ active: activeMode === 'camera' }"
          role="tab"
          :aria-selected="activeMode === 'camera'"
          @click="switchMode('camera')"
        >
          📷 Quét bằng Camera
        </button>
        <button
          type="button"
          class="scan-mode-tab"
          :class="{ active: activeMode === 'usb' }"
          role="tab"
          :aria-selected="activeMode === 'usb'"
          @click="switchMode('usb')"
        >
          ⚡ Máy quét mã vạch USB / Dán mã
        </button>
      </div>

      <div class="scanner-body">
        <!-- TAB 1: CAMERA SCANNER -->
        <template v-if="activeMode === 'camera'">
          <div
            ref="viewportRef"
            class="scanner-viewport"
            :class="{ 'scanner-viewport--interactive': isStreaming && !scanSuccess && !cameraError && !isLoading }"
            @click="handleViewportFocus"
          >
            <video
              :key="videoInstanceKey"
              ref="videoRef"
              class="scanner-video"
              :class="{ 'scanner-video--hidden': !isStreaming || isLoading }"
              :style="zoomMode === 'digital' && zoomLevel > 1 ? { transform: `scale(${zoomLevel})`, transformOrigin: '50% 50%' } : undefined"
              playsinline
              muted
              autoplay
            ></video>

            <!-- Hidden offscreen canvas for frame analysis -->
            <canvas ref="canvasRef" class="scanner-canvas-hidden" aria-hidden="true"></canvas>

            <!-- Target Viewfinder & Laser Beam -->
            <div
              class="scanner-reticle"
              :class="{
                'scanner-reticle--success': scanSuccess,
                'scanner-reticle--focusing': refocusing && !focusIndicator
              }"
            >
              <div class="reticle-corner reticle-tl"></div>
              <div class="reticle-corner reticle-tr"></div>
              <div class="reticle-corner reticle-bl"></div>
              <div class="reticle-corner reticle-br"></div>

              <div v-if="!scanSuccess && isStreaming" class="scanner-laser"></div>

              <div v-if="scanSuccess" class="success-indicator">
                <span class="success-icon">✓</span>
                <span class="success-text">{{ parseCode ? "Đã nhận diện QR!" : "Đã nhận diện CCCD!" }}</span>
              </div>
            </div>

            <!-- Tap-to-focus ring & priority ROI indicator -->
            <div
              v-if="focusIndicator && isStreaming && !scanSuccess"
              :key="focusIndicator.id"
              class="focus-ring"
              :class="{ 'focus-ring--active': focusIndicator.active }"
              :style="{ left: `${focusIndicator.x}%`, top: `${focusIndicator.y}%` }"
              aria-hidden="true"
            >
              <span class="focus-dot"></span>
            </div>

            <!-- Persistent subtle target pin when software ROI focus is pinned off-center -->
            <div
              v-if="scanTarget && !focusIndicator && isStreaming && !scanSuccess"
              class="roi-pin"
              :style="{ left: `${scanTargetViewport.x}%`, top: `${scanTargetViewport.y}%` }"
              aria-hidden="true"
            ></div>

            <!-- Detected QR bounding-box lock-on highlight -->
            <div
              v-if="detectedBox && scanSuccess"
              class="qr-lock-box"
              :style="{
                left: `${detectedBox.left}%`,
                top: `${detectedBox.top}%`,
                width: `${detectedBox.width}%`,
                height: `${detectedBox.height}%`
              }"
              aria-hidden="true"
            ></div>

            <!-- Transient focus feedback pill -->
            <div v-if="focusStatus && isStreaming && !scanSuccess" class="focus-status-pill" role="status" aria-live="polite">
              {{ focusStatus }}
            </div>

            <!-- Loading overlay when camera is initializing -->
            <div v-if="isLoading" class="scanner-loading-overlay">
              <span class="spin-icon">⏳</span>
              <span>{{ cameraWaitingFreshFrame ? 'Đang làm mới hình ảnh camera…' : 'Đang khởi động camera…' }}</span>
            </div>

            <!-- Fallback or Error message inside viewport -->
            <div v-if="cameraError" class="scanner-error-overlay" @click.stop>
              <span class="error-icon">⚠️</span>
              <p class="error-text">{{ cameraError }}</p>
              <button type="button" class="app-btn app-btn--secondary app-btn--sm" @click="startScanner()">
                Thử lại camera
              </button>
            </div>
          </div>

          <div v-if="duplicateSuppressed && !scanSuccess" class="duplicate-guard-bar" role="status" aria-live="polite">
            <span class="duplicate-guard-text">
              Mã QR trùng với lần quét trước — đưa mã mới vào khung hoặc bấm quét lại nếu dùng đúng thẻ cũ.
            </span>
            <button type="button" class="app-btn app-btn--secondary app-btn--sm" @click="allowRescanSameQr">
              Quét lại mã này
            </button>
          </div>

          <!-- Controls Toolbar for Camera -->
          <div class="scanner-toolbar">
            <!-- Device Selector if multiple cameras found -->
            <div v-if="videoDevices.length > 1" class="toolbar-item">
              <label for="camera-select" class="toolbar-label">Chọn Camera:</label>
              <select
                id="camera-select"
                v-model="selectedDeviceId"
                class="camera-select"
                :disabled="isLoading"
                @change="switchCamera($event)"
              >
                <option v-for="(dev, idx) in videoDevices" :key="dev.deviceId" :value="dev.deviceId">
                  {{ dev.label || `Camera ${idx + 1}` }}
                </option>
              </select>
            </div>

            <button
              v-if="canRefocus"
              type="button"
              class="app-btn app-btn--secondary app-btn--sm"
              :disabled="refocusing"
              @click="refocusCamera"
            >
              {{ refocusing ? 'Đang lấy nét…' : 'Lấy nét lại' }}
            </button>

            <button
              v-if="scanTarget"
              type="button"
              class="app-btn app-btn--secondary app-btn--sm"
              @click="resetScanTarget"
            >
              Về giữa khung
            </button>

            <!-- Hardware or digital zoom control (universal across browsers & cameras) -->
            <div
              v-if="hasZoom"
              class="toolbar-item zoom-control"
              role="group"
              :aria-label="zoomMode === 'digital' ? 'Thu phóng kỹ thuật số' : 'Thu phóng camera'"
              :title="zoomMode === 'digital' ? 'Thu phóng kỹ thuật số (hỗ trợ cả webcam/trình duyệt không có zoom quang học)' : 'Thu phóng phần cứng camera'"
            >
              <button
                type="button"
                class="zoom-step-btn"
                aria-label="Thu nhỏ camera"
                :disabled="zoomLevel <= zoomMin"
                @click="adjustZoom(-zoomStep)"
              >−</button>
              <input
                v-model.number="zoomLevel"
                type="range"
                class="zoom-slider"
                :min="zoomMin"
                :max="zoomMax"
                :step="zoomStep"
                :aria-label="zoomMode === 'digital' ? 'Mức thu phóng kỹ thuật số' : 'Mức thu phóng camera'"
                @input="setZoom(zoomLevel)"
              />
              <button
                type="button"
                class="zoom-step-btn"
                aria-label="Phóng to camera"
                :disabled="zoomLevel >= zoomMax"
                @click="adjustZoom(zoomStep)"
              >+</button>
              <span class="zoom-badge">{{ zoomLevel.toFixed(1) }}×</span>
            </div>

            <!-- Torch toggle if supported -->
            <button
              v-if="hasTorch"
              type="button"
              class="app-btn app-btn--secondary app-btn--sm"
              @click="toggleTorch"
            >
              {{ torchOn ? '🔦 Tắt đèn' : '💡 Bật đèn' }}
            </button>

            <!-- File upload fallback for scanned images -->
            <label class="app-btn app-btn--secondary app-btn--sm file-upload-btn">
              <span>📁 Chọn ảnh mã QR</span>
              <input
                type="file"
                accept="image/*"
                class="file-input-hidden"
                @change="handleFileUpload"
              />
            </label>
          </div>

          <!-- Quick USB trigger bar (usable right away while in camera mode) -->
          <form class="quick-usb-bar" @submit.prevent="submitUsbCode">
            <span class="quick-usb-icon" aria-hidden="true">⚡</span>
            <input
              ref="quickUsbInput"
              v-model="usbCode"
              type="password"
              maxlength="1024"
              class="quick-usb-input"
              placeholder="Hoặc đặt con trỏ vào đây để bắn tia máy quét USB..."
              autocomplete="off"
            />
            <button type="submit" class="app-btn app-btn--secondary app-btn--sm" :disabled="!usbCode.trim()">
              Giải mã
            </button>
          </form>
        </template>

        <!-- TAB 2: USB SCANNER & MANUAL INTAKE -->
        <template v-else>
          <div class="usb-mode-panel">
            <div class="usb-icon-box" aria-hidden="true">📟</div>
            <h4 class="usb-heading">Đầu Đọc Mã Vạch USB Gắn Quầy</h4>
            <p class="usb-instructions">
              Đặt con trỏ vào ô bên dưới rồi quét mã QR bằng đầu đọc USB.
            </p>

            <form class="usb-form" @submit.prevent="submitUsbCode">
              <div class="form-group">
                <label for="usb-barcode-input" class="usb-input-label">Mã QR từ đầu đọc USB</label>
                <input
                  id="usb-barcode-input"
                  ref="usbModeInput"
                  v-model="usbCode"
                  type="password"
                  maxlength="1024"
                  class="usb-large-input"
                  placeholder="Quét hoặc dán mã QR"
                  autocomplete="off"
                />
              </div>

              <div class="usb-actions-row">
                <button type="submit" class="app-btn app-btn--primary app-btn--lg" :disabled="!usbCode.trim()">
                  Đọc mã QR
                </button>
                <label class="app-btn app-btn--secondary file-upload-btn">
                  <span>📁 Chọn ảnh mã QR</span>
                  <input
                    type="file"
                    accept="image/*"
                    class="file-input-hidden"
                    @change="handleFileUpload"
                  />
                </label>
              </div>
            </form>
          </div>
        </template>

        <!-- Real-time scan result or error alert -->
        <div v-if="parseError" class="scanner-alert scanner-alert--warning" role="alert">
          {{ parseError }}
        </div>
      </div>

      <footer class="scanner-footer">
        <span class="scanner-hint">
          Đặt mã QR trong khung — hệ thống tự động lấy nét và thu phóng khi mã nhỏ, hoặc chạm trực tiếp vào mã để ưu tiên quét.
        </span>
        <button type="button" class="app-btn app-btn--secondary" @click="handleClose">
          Đóng
        </button>
      </footer>
    </div>
  </div>
  </Teleport>
</template>

<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, watch } from 'vue';
import jsQR from 'jsqr';
import { decodeCitizenQr, type ScannedIdentity } from '@/services/qrPatientIntake';

const props = defineProps<{
  isOpen: boolean;
  parseCode?: (raw: string) => string | null;
}>();

const emit = defineEmits<{
  (e: 'close'): void;
  (e: 'decoded-code', code: string): void;
  (e: 'success', data: { raw: string; identity: ScannedIdentity }): void;
}>();

const viewportRef = ref<HTMLElement | null>(null);
const videoRef = ref<HTMLVideoElement | null>(null);
const canvasRef = ref<HTMLCanvasElement | null>(null);
const quickUsbInput = ref<HTMLInputElement | null>(null);
const usbModeInput = ref<HTMLInputElement | null>(null);

const activeMode = ref<'camera' | 'usb'>('camera');
const usbCode = ref('');

const isLoading = ref(false);
const isStreaming = ref(false);
const cameraWaitingFreshFrame = ref(false);
const duplicateSuppressed = ref(false);
const videoInstanceKey = ref(0);
const cameraError = ref('');
const parseError = ref('');
const scanSuccess = ref(false);

const videoDevices = ref<MediaDeviceInfo[]>([]);
const selectedDeviceId = ref<string>('');
const hasTorch = ref(false);
const torchOn = ref(false);
const canRefocus = ref(false);
const refocusing = ref(false);
const AUTO_ZOOM_MAX = 2.5;
const AUTO_ZOOM_TRIGGER_RATIO = 0.24;
const AUTO_ZOOM_TARGET_RATIO = 0.38;
const AUTO_ZOOM_COOLDOWN_MS = 1000;
const AUTO_ZOOM_RESET_MS = 4500;
const AUTO_FOCUS_BOX_COOLDOWN_MS = 2000;
const AUTO_FOCUS_BLUR_COOLDOWN_MS = 3500;
const FRESH_FRAME_COUNT = 2;
const FRESH_FRAME_TIMEOUT_MS = 450;
const STALE_FRAME_WAIT_MAX_MS = 1400;
const CAMERA_RELEASE_COOLDOWN_MS = 320;
const LUMA_GRID_W = 8;
const LUMA_GRID_H = 6;
const FRAME_CHANGE_MAE_THRESHOLD = 1.8;

const hasZoom = ref(false);
const zoomMode = ref<'none' | 'hardware' | 'digital'>('none');
const zoomMin = ref(1);
const zoomMax = ref(1);
const zoomStep = ref(0.1);
const zoomLevel = ref(1);
const autoZoomEnabled = ref(true);
const autoZoomActive = ref(false);
const scanTarget = ref<{ x: number; y: number } | null>(null);
const scanTargetViewport = ref<{ x: number; y: number }>({ x: 50, y: 50 });
const focusIndicator = ref<{ id: number; x: number; y: number; active: boolean } | null>(null);
const focusStatus = ref('');
const detectedBox = ref<{ left: number; top: number; width: number; height: number } | null>(null);

let mediaStream: MediaStream | null = null;
let scanTimer: ReturnType<typeof setTimeout> | null = null;
let closeTimer: ReturnType<typeof setTimeout> | null = null;
let focusTimer: ReturnType<typeof setTimeout> | null = null;
let focusUiTimer: ReturnType<typeof setTimeout> | null = null;
let scanTargetTimer: ReturnType<typeof setTimeout> | null = null;
let supportsSingleShot = false;
let supportsContinuous = false;
let supportsPointFocus = false;
let hasManualTarget = false;
let baseZoomLevel = 1;
let scannerStartedAt = 0;
let lastQrSeenAt = 0;
let lastAutoZoomAt = 0;
let lastAutoFocusAt = 0;
let lastCameraScanDigest = '';
let lastDuplicateHintAt = 0;
let lastStreamStoppedAt = 0;
let lastStoppedFrameGrid: Uint8Array | null = null;
let reopenDuplicateDigest = '';
let focusAttemptId = 0;
let focusSeq = 0;
let currentTicket = 0;

/**
 * Switch mode between camera and USB intake
 */
function switchMode(mode: 'camera' | 'usb') {
  activeMode.value = mode;
  parseError.value = '';
  if (mode === 'camera') {
    startScanner();
  } else {
    stopScanner();
    nextTick(() => {
      usbModeInput.value?.focus();
    });
  }
}

/**
 * Handle submit from USB barcode reader input
 */
async function submitUsbCode() {
  const code = usbCode.value.trim();
  if (!code) return;
  await handleDetectedCode(code);
}

type WindowWithWebkitAudio = Window & { webkitAudioContext?: typeof AudioContext };
interface FocusPoint { x: number; y: number }
interface FrameRect { x: number; y: number; width: number; height: number }
type ZoomCapability = { min?: number; max?: number; step?: number };
type CameraCapabilities = MediaTrackCapabilities & {
  torch?: boolean;
  focusMode?: string[];
  pointsOfInterest?: boolean | unknown[];
  zoom?: ZoomCapability;
};
type CameraSettings = MediaTrackSettings & { zoom?: number };
type CameraControls = MediaTrackConstraintSet & {
  torch?: boolean;
  focusMode?: string;
  pointsOfInterest?: FocusPoint[];
  zoom?: number;
};
interface DetectedBarcodeLike {
  rawValue?: string;
  boundingBox?: { x: number; y: number; width: number; height: number };
}
interface BarcodeDetectorLike {
  detect(source: CanvasImageSource): Promise<DetectedBarcodeLike[]>;
}
type BarcodeDetectorConstructor = new (options?: { formats?: string[] }) => BarcodeDetectorLike;

function clampUnit(value: number): number {
  return Math.max(0, Math.min(1, value));
}

function viewportPointToFrameNormalized(
  px: number,
  py: number,
  cw: number,
  ch: number,
  vw: number,
  vh: number,
  digitalZoom = 1
): FocusPoint {
  if (cw <= 0 || ch <= 0 || vw <= 0 || vh <= 0) {
    return { x: clampUnit(px / (cw || 1)), y: clampUnit(py / (ch || 1)) };
  }
  const z = digitalZoom > 1 ? digitalZoom : 1;
  const unscaledX = cw / 2 + (px - cw / 2) / z;
  const unscaledY = ch / 2 + (py - ch / 2) / z;
  const scale = Math.max(cw / vw, ch / vh);
  const renderedW = vw * scale;
  const renderedH = vh * scale;
  const offsetX = (renderedW - cw) / 2;
  const offsetY = (renderedH - ch) / 2;
  return {
    x: clampUnit((unscaledX + offsetX) / renderedW),
    y: clampUnit((unscaledY + offsetY) / renderedH)
  };
}

function frameRectToViewportPercent(
  rect: FrameRect,
  cw: number,
  ch: number,
  vw: number,
  vh: number,
  digitalZoom = 1
): { left: number; top: number; width: number; height: number } | null {
  if (cw <= 0 || ch <= 0 || vw <= 0 || vh <= 0 || rect.width <= 0 || rect.height <= 0) return null;
  const z = digitalZoom > 1 ? digitalZoom : 1;
  const scale = Math.max(cw / vw, ch / vh);
  const offsetX = (vw * scale - cw) / 2;
  const offsetY = (vh * scale - ch) / 2;
  const toScreenX = (fx: number) => cw / 2 + ((fx * scale - offsetX) - cw / 2) * z;
  const toScreenY = (fy: number) => ch / 2 + ((fy * scale - offsetY) - ch / 2) * z;
  const leftPx = toScreenX(rect.x);
  const topPx = toScreenY(rect.y);
  const rightPx = toScreenX(rect.x + rect.width);
  const bottomPx = toScreenY(rect.y + rect.height);
  const clampedLeft = Math.max(0, Math.min(cw, leftPx));
  const clampedTop = Math.max(0, Math.min(ch, topPx));
  const clampedRight = Math.max(clampedLeft, Math.min(cw, rightPx));
  const clampedBottom = Math.max(clampedTop, Math.min(ch, bottomPx));
  if (clampedRight - clampedLeft < 4 || clampedBottom - clampedTop < 4) return null;
  return {
    left: (clampedLeft / cw) * 100,
    top: (clampedTop / ch) * 100,
    width: ((clampedRight - clampedLeft) / cw) * 100,
    height: ((clampedBottom - clampedTop) / ch) * 100
  };
}

function framePointToViewportPercent(
  point: FocusPoint,
  cw: number,
  ch: number,
  vw: number,
  vh: number,
  digitalZoom = 1
): FocusPoint {
  if (cw <= 0 || ch <= 0 || vw <= 0 || vh <= 0) {
    return { x: clampUnit(point.x) * 100, y: clampUnit(point.y) * 100 };
  }
  const z = digitalZoom > 1 ? digitalZoom : 1;
  const scale = Math.max(cw / vw, ch / vh);
  const offsetX = (vw * scale - cw) / 2;
  const offsetY = (vh * scale - ch) / 2;
  const sx = cw / 2 + ((point.x * vw * scale - offsetX) - cw / 2) * z;
  const sy = ch / 2 + ((point.y * vh * scale - offsetY) - ch / 2) * z;
  return { x: clampUnit(sx / cw) * 100, y: clampUnit(sy / ch) * 100 };
}

function computeRoiCrop(
  width: number,
  height: number,
  sideRatio: number,
  target: FocusPoint | null
): FrameRect {
  const side = Math.max(1, Math.round(Math.min(width, height) * sideRatio));
  const cropW = Math.min(width, side);
  const cropH = Math.min(height, side);
  const cx = target ? target.x * width : width / 2;
  const cy = target ? target.y * height : height / 2;
  return {
    x: Math.max(0, Math.min(width - cropW, Math.round(cx - cropW / 2))),
    y: Math.max(0, Math.min(height - cropH, Math.round(cy - cropH / 2))),
    width: cropW,
    height: cropH
  };
}

/**
 * Percentile contrast stretch + light unsharp sharpening for dim, washed-out, or fixed-focus cameras.
 */
function enhanceImageData(
  source: Uint8ClampedArray,
  width: number,
  height: number
): Uint8ClampedArray | null {
  const pixelCount = width * height;
  if (width < 12 || height < 12 || source.length < pixelCount * 4) return null;
  const lum = new Uint8Array(pixelCount);
  const hist = new Uint32Array(256);
  for (let i = 0; i < pixelCount; i++) {
    const o = i * 4;
    const g = (source[o] * 77 + source[o + 1] * 150 + source[o + 2] * 29) >> 8;
    lum[i] = g;
    hist[g]++;
  }
  const lowTarget = Math.floor(pixelCount * 0.02);
  const highTarget = Math.ceil(pixelCount * 0.98);
  let acc = 0;
  let pLow = 0;
  let pHigh = 255;
  for (let v = 0; v < 256; v++) {
    acc += hist[v];
    if (acc >= lowTarget) { pLow = v; break; }
  }
  acc = 0;
  for (let v = 0; v < 256; v++) {
    acc += hist[v];
    if (acc >= highTarget) { pHigh = v; break; }
  }
  const range = Math.max(24, pHigh - pLow);
  const gain = Math.min(3, 255 / range);
  const stretched = new Uint8Array(pixelCount);
  for (let i = 0; i < pixelCount; i++) {
    const s = Math.round((lum[i] - pLow) * gain);
    stretched[i] = s < 0 ? 0 : s > 255 ? 255 : s;
  }
  const out = new Uint8ClampedArray(pixelCount * 4);
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const idx = y * width + x;
      let val = stretched[idx];
      if (x > 0 && x < width - 1 && y > 0 && y < height - 1) {
        const sharp = val * 5 - stretched[idx - 1] - stretched[idx + 1] - stretched[idx - width] - stretched[idx + width];
        val = Math.round(val * 0.65 + sharp * 0.35);
        if (val < 0) val = 0;
        else if (val > 255) val = 255;
      }
      const o = idx * 4;
      out[o] = val;
      out[o + 1] = val;
      out[o + 2] = val;
      out[o + 3] = 255;
    }
  }
  return out;
}

/**
 * Integral-image local adaptive binarization for laminated CCCD glare and uneven lighting.
 */
function adaptiveThresholdImageData(
  source: Uint8ClampedArray,
  width: number,
  height: number
): Uint8ClampedArray | null {
  const pixelCount = width * height;
  if (width < 16 || height < 16 || source.length < pixelCount * 4) return null;
  const lum = new Uint8Array(pixelCount);
  const stride = width + 1;
  const integral = new Uint32Array(stride * (height + 1));
  for (let y = 0; y < height; y++) {
    let rowSum = 0;
    const rowOff = y * width;
    const intOff = (y + 1) * stride;
    const prevOff = y * stride;
    for (let x = 0; x < width; x++) {
      const o = (rowOff + x) * 4;
      const g = (source[o] * 77 + source[o + 1] * 150 + source[o + 2] * 29) >> 8;
      lum[rowOff + x] = g;
      rowSum += g;
      integral[intOff + x + 1] = integral[prevOff + x + 1] + rowSum;
    }
  }
  const radius = Math.max(6, Math.min(18, Math.round(Math.min(width, height) / 36)));
  const out = new Uint8ClampedArray(pixelCount * 4);
  for (let y = 0; y < height; y++) {
    const y0 = Math.max(0, y - radius);
    const y1 = Math.min(height - 1, y + radius);
    const r0 = y0 * stride;
    const r1 = (y1 + 1) * stride;
    const rowOff = y * width;
    for (let x = 0; x < width; x++) {
      const x0 = Math.max(0, x - radius);
      const x1 = Math.min(width - 1, x + radius);
      const area = (x1 - x0 + 1) * (y1 - y0 + 1);
      const sum = integral[r1 + x1 + 1] - integral[r0 + x1 + 1] - integral[r1 + x0] + integral[r0 + x0];
      const val = lum[rowOff + x] * area < sum - area * 6 ? 0 : 255;
      const o = (rowOff + x) * 4;
      out[o] = val;
      out[o + 1] = val;
      out[o + 2] = val;
      out[o + 3] = 255;
    }
  }
  return out;
}

function jsqrLocationToFrameRect(
  location: {
    topLeftCorner: FocusPoint;
    topRightCorner: FocusPoint;
    bottomRightCorner: FocusPoint;
    bottomLeftCorner: FocusPoint;
  } | undefined,
  cropX: number,
  cropY: number,
  scale: number
): FrameRect | null {
  if (!location || scale <= 0) return null;
  const corners = [location.topLeftCorner, location.topRightCorner, location.bottomRightCorner, location.bottomLeftCorner];
  const xs = corners.map(c => cropX + c.x / scale);
  const ys = corners.map(c => cropY + c.y / scale);
  const minX = Math.min(...xs);
  const minY = Math.min(...ys);
  return { x: minX, y: minY, width: Math.max(...xs) - minX, height: Math.max(...ys) - minY };
}

/**
 * Web Audio API audio confirmation beep (880Hz -> 1320Hz chirp, 90ms)
 */
function playSuccessBeep() {
  try {
    const AudioContextClass = window.AudioContext || (window as WindowWithWebkitAudio).webkitAudioContext;
    if (!AudioContextClass) return;
    const ctx = new AudioContextClass();
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();

    osc.type = 'sine';
    osc.frequency.setValueAtTime(880, ctx.currentTime);
    osc.frequency.exponentialRampToValueAtTime(1320, ctx.currentTime + 0.08);

    gain.gain.setValueAtTime(0.3, ctx.currentTime);
    gain.gain.exponentialRampToValueAtTime(0.01, ctx.currentTime + 0.09);

    osc.connect(gain);
    gain.connect(ctx.destination);

    osc.start();
    osc.stop(ctx.currentTime + 0.09);
  } catch {
    // Audio feedback optional, silently ignore if blocked by browser policy
  }
}

/**
 * Enumerate available video inputs for switching between front/back/USB counter cameras
 */
async function enumerateCameras(ticket: number, deviceId?: string, fallbackDeviceId?: string) {
  try {
    if (!navigator.mediaDevices?.enumerateDevices) return;
    const devices = await navigator.mediaDevices.enumerateDevices();
    if (ticket !== currentTicket) return;
    const cams = devices.filter(d => d.kind === 'videoinput' && d.deviceId);
    videoDevices.value = cams;
    const candidate = deviceId || fallbackDeviceId || '';
    if (candidate && cams.some(d => d.deviceId === candidate)) {
      selectedDeviceId.value = candidate;
    } else if (cams.length > 0 && !selectedDeviceId.value) {
      selectedDeviceId.value = cams[0].deviceId;
    } else if (candidate) {
      selectedDeviceId.value = candidate;
    }
  } catch {
    // Ignore enumeration failure
  }
}

function extractErrorName(err: unknown): string {
  if (err instanceof Error && err.name) return err.name;
  if (typeof err === 'object' && err !== null && 'name' in err) {
    return String((err as { name?: unknown }).name ?? '');
  }
  return '';
}

function isFatalCameraPermissionError(errorName: string): boolean {
  return errorName === 'NotAllowedError'
    || errorName === 'PermissionDeniedError'
    || errorName === 'SecurityError';
}

function formatCameraOpenError(errorName: string, insecureContext: boolean): string {
  if (insecureContext || errorName === 'SecurityError') {
    return 'Trình duyệt chặn Camera vì trang không chạy trên HTTPS hoặc localhost. Hãy mở bằng https:// / http://localhost hoặc dùng tab "Máy quét mã vạch USB".';
  }
  if (errorName === 'NotAllowedError' || errorName === 'PermissionDeniedError') {
    return 'Quyền Camera bị từ chối. Hãy cấp quyền Camera trong trình duyệt rồi nhấn "Thử lại camera", hoặc chuyển sang tab "Máy quét mã vạch USB".';
  }
  if (errorName === 'NotFoundError' || errorName === 'DevicesNotFoundError') {
    return 'Không tìm thấy thiết bị Camera. Vui lòng kiểm tra kết nối camera hoặc chuyển sang tab "Máy quét mã vạch USB".';
  }
  if (errorName === 'NotReadableError' || errorName === 'TrackStartError') {
    return 'Camera đang được ứng dụng hoặc tab khác sử dụng (hoặc trình điều khiển bận). Hãy đóng ứng dụng đang giữ camera rồi nhấn "Thử lại camera".';
  }
  if (errorName === 'OverconstrainedError' || errorName === 'ConstraintNotSatisfiedError') {
    return 'Camera không hỗ trợ cấu hình hình ảnh yêu cầu. Vui lòng chọn camera khác hoặc chuyển sang tab "Máy quét mã vạch USB".';
  }
  if (errorName === 'AbortError') {
    return 'Quá trình mở Camera bị gián đoạn. Vui lòng nhấn "Thử lại camera".';
  }
  return errorName
    ? `Không thể mở Camera (${errorName}). Vui lòng kiểm tra thiết bị hoặc chuyển sang tab "Máy quét mã vạch USB".`
    : 'Không thể mở Camera. Vui lòng kiểm tra thiết bị hoặc chuyển sang tab "Máy quét mã vạch USB".';
}

async function acquireCameraStream(preferredDevice: string, explicitSelection = false): Promise<MediaStream> {
  const videoPreferences = { width: { ideal: 1280 }, height: { ideal: 720 } };
  const attempts: MediaStreamConstraints[] = [];
  if (preferredDevice) {
    attempts.push({ video: { ...videoPreferences, deviceId: { exact: preferredDevice } }, audio: false });
    if (explicitSelection) {
      // Retry the explicitly chosen camera without resolution constraints, and never silently switch back to another lens.
      attempts.push({ video: { deviceId: { exact: preferredDevice } }, audio: false });
      attempts.push({ video: { deviceId: { ideal: preferredDevice } }, audio: false });
    }
  }
  if (!explicitSelection) {
    attempts.push({ video: { ...videoPreferences, facingMode: { ideal: 'environment' } }, audio: false });
    attempts.push({ video: { facingMode: { ideal: 'environment' } }, audio: false });
    attempts.push({ video: true, audio: false });
  }

  let lastError: unknown = null;
  for (let i = 0; i < attempts.length; i++) {
    try {
      const stream = await navigator.mediaDevices.getUserMedia(attempts[i]);
      if (!explicitSelection && i > 0 && preferredDevice) {
        selectedDeviceId.value = '';
      }
      return stream;
    } catch (err) {
      lastError = err;
      const errorName = extractErrorName(err);
      if (isFatalCameraPermissionError(errorName)) {
        throw err;
      }
    }
  }
  throw lastError;
}

function fingerprintQr(value: string): string {
  // Fast non-reversible dual-hash fingerprint for in-memory stale-frame suppression (never stores raw CCCD).
  let h1 = 0x811c9dc5;
  let h2 = 0x9e3779b9;
  for (let i = 0; i < value.length; i++) {
    const ch = value.charCodeAt(i);
    h1 ^= ch;
    h1 = Math.imul(h1, 0x01000193);
    h2 ^= ch + ((i + 1) << 1);
    h2 = Math.imul(h2, 0x85ebca6b);
  }
  return `${value.length}:${(h1 >>> 0).toString(16)}:${(h2 >>> 0).toString(16)}`;
}

type VideoWithFrameCallback = HTMLVideoElement & {
  requestVideoFrameCallback?: (cb: () => void) => number;
  cancelVideoFrameCallback?: (handle: number) => void;
};

function computeLumaGrid(video: HTMLVideoElement): Uint8Array | null {
  if (typeof document === 'undefined' || !video || video.readyState < 2 || !video.videoWidth || !video.videoHeight) {
    return null;
  }
  try {
    const sampleCanvas = document.createElement('canvas');
    sampleCanvas.width = LUMA_GRID_W;
    sampleCanvas.height = LUMA_GRID_H;
    const ctx = sampleCanvas.getContext?.('2d', { willReadFrequently: true });
    if (!ctx || typeof ctx.drawImage !== 'function' || typeof ctx.getImageData !== 'function') return null;
    ctx.drawImage(video, 0, 0, LUMA_GRID_W, LUMA_GRID_H);
    const data = ctx.getImageData(0, 0, LUMA_GRID_W, LUMA_GRID_H).data;
    const grid = new Uint8Array(LUMA_GRID_W * LUMA_GRID_H);
    for (let i = 0; i < grid.length; i++) {
      const o = i * 4;
      grid[i] = (data[o] * 77 + data[o + 1] * 150 + data[o + 2] * 29) >> 8;
    }
    return grid;
  } catch {
    return null;
  }
}

function lumaGridDifference(a: Uint8Array, b: Uint8Array): number {
  if (a.length !== b.length || a.length === 0) return Infinity;
  let total = 0;
  for (let i = 0; i < a.length; i++) {
    total += Math.abs(a[i] - b[i]);
  }
  return total / a.length;
}

function allowRescanSameQr() {
  lastCameraScanDigest = '';
  reopenDuplicateDigest = '';
  duplicateSuppressed.value = false;
  if (focusStatus.value.startsWith('Đã quét mã này')) {
    focusStatus.value = '';
  }
}

/**
 * Wait briefly for fresh live frames (and pixel change when reopening after a previous session)
 * so virtual/USB cameras flush cached frames from the previous session.
 */
function waitForFreshFrames(
  video: HTMLVideoElement,
  ticket: number,
  previousGrid: Uint8Array | null = null,
  minFrames = FRESH_FRAME_COUNT,
  timeoutMs = FRESH_FRAME_TIMEOUT_MS
): Promise<void> {
  const frameVideo = video as VideoWithFrameCallback;
  const hasRvfc = typeof frameVideo.requestVideoFrameCallback === 'function';
  const hasEvents = typeof video.addEventListener === 'function' && typeof video.currentTime === 'number';
  if (!hasRvfc && !hasEvents && !previousGrid) return Promise.resolve();

  const maxWaitMs = previousGrid ? Math.max(timeoutMs, STALE_FRAME_WAIT_MAX_MS) : timeoutMs;

  return new Promise(resolve => {
    let settled = false;
    let rvfcId: number | null = null;
    let pollTimer: ReturnType<typeof setTimeout> | null = null;
    let timer: ReturnType<typeof setTimeout> | null = null;
    const initialTime = hasEvents ? video.currentTime : 0;

    const finish = () => {
      if (settled) return;
      settled = true;
      if (timer) {
        clearTimeout(timer);
        timer = null;
      }
      if (pollTimer) {
        clearTimeout(pollTimer);
        pollTimer = null;
      }
      if (rvfcId !== null && typeof frameVideo.cancelVideoFrameCallback === 'function') {
        try { frameVideo.cancelVideoFrameCallback(rvfcId); } catch {}
      }
      if (hasEvents && typeof video.removeEventListener === 'function') {
        video.removeEventListener('playing', onVideoEvent);
        video.removeEventListener('loadeddata', onVideoEvent);
      }
      resolve();
    };

    const hasFrameChanged = (): boolean => {
      if (!previousGrid) return true;
      const current = computeLumaGrid(video);
      if (!current) return true;
      return lumaGridDifference(previousGrid, current) >= FRAME_CHANGE_MAE_THRESHOLD;
    };

    const onVideoEvent = () => {
      if (ticket !== currentTicket) {
        finish();
        return;
      }
      if (video.readyState >= 2 && video.currentTime > initialTime && hasFrameChanged()) {
        finish();
      }
    };

    timer = setTimeout(finish, maxWaitMs);

    if (hasRvfc) {
      let seen = 0;
      const step = () => {
        if (settled || ticket !== currentTicket) {
          finish();
          return;
        }
        seen++;
        if (seen >= minFrames && hasFrameChanged()) {
          finish();
          return;
        }
        rvfcId = frameVideo.requestVideoFrameCallback!(step);
      };
      rvfcId = frameVideo.requestVideoFrameCallback!(step);
    } else if (hasEvents) {
      video.addEventListener('playing', onVideoEvent);
      video.addEventListener('loadeddata', onVideoEvent);
      if (previousGrid) {
        const check = () => {
          if (settled || ticket !== currentTicket) {
            finish();
            return;
          }
          if (video.readyState >= 2 && hasFrameChanged()) {
            finish();
            return;
          }
          pollTimer = setTimeout(check, 60);
        };
        pollTimer = setTimeout(check, 60);
      }
    } else {
      finish();
    }
  });
}

function clearCanvasBuffer(canvas: HTMLCanvasElement | null) {
  if (!canvas) return;
  try {
    const ctx = canvas.getContext?.('2d');
    if (ctx && typeof ctx.clearRect === 'function' && canvas.width > 0 && canvas.height > 0) {
      ctx.clearRect(0, 0, canvas.width, canvas.height);
    }
  } catch {
    // Ignore canvas cleanup errors on mocked or detached elements.
  }
  canvas.width = 0;
  canvas.height = 0;
}

function clearVideoBuffer(video: HTMLVideoElement | null) {
  if (!video) return;
  if (typeof video.pause === 'function') {
    try { video.pause(); } catch {}
  }
  video.srcObject = null;
  if (typeof video.removeAttribute === 'function') {
    try { video.removeAttribute('src'); } catch {}
  }
  if (typeof video.load === 'function') {
    try { video.load(); } catch {}
  }
}

/**
 * Start camera feed and setup processing loop
 */
async function startScanner(explicitSelection = false, targetDeviceId?: string) {
  const isExplicitSwitch = explicitSelection === true;
  const hadLiveStream = !!mediaStream;
  const requestedDevice = targetDeviceId ?? selectedDeviceId.value;
  stopScanner();
  if (isExplicitSwitch && requestedDevice) {
    selectedDeviceId.value = requestedDevice;
  }
  const previousFrameGrid = lastStoppedFrameGrid;
  reopenDuplicateDigest = lastCameraScanDigest;
  duplicateSuppressed.value = false;
  isLoading.value = true;
  cameraWaitingFreshFrame.value = false;
  cameraError.value = '';
  parseError.value = '';
  scanSuccess.value = false;
  const ticket = ++currentTicket;

  const insecureContext = typeof window !== 'undefined' && window.isSecureContext === false;
  if (!navigator.mediaDevices?.getUserMedia) {
    isLoading.value = false;
    cameraError.value = insecureContext
      ? formatCameraOpenError('SecurityError', true)
      : 'Trình duyệt không hỗ trợ truy cập Camera. Vui lòng chuyển sang tab Máy quét USB hoặc tải ảnh lên.';
    return;
  }

  try {
    // Allow USB/virtual camera drivers (e.g. DroidCam) enough time to release & flush the previous session buffer.
    const elapsedSinceStop = lastStreamStoppedAt > 0 ? Date.now() - lastStreamStoppedAt : CAMERA_RELEASE_COOLDOWN_MS;
    const releaseWaitMs = Math.max(
      isExplicitSwitch && hadLiveStream ? 180 : 0,
      lastStreamStoppedAt > 0 && elapsedSinceStop < CAMERA_RELEASE_COOLDOWN_MS
        ? CAMERA_RELEASE_COOLDOWN_MS - elapsedSinceStop
        : 0
    );
    if (releaseWaitMs > 0) {
      await new Promise(resolve => setTimeout(resolve, releaseWaitMs));
      if (ticket !== currentTicket) return;
    }
    const stream = await acquireCameraStream(requestedDevice, isExplicitSwitch);
    if (ticket !== currentTicket) {
      stream.getTracks().forEach(t => t.stop());
      return;
    }

    mediaStream = stream;
    // Force a fresh <video> element so Chromium discards any previous compositor texture on restart/switch.
    videoInstanceKey.value++;
    await nextTick();
    if (ticket !== currentTicket) return;
    if (!videoRef.value) {
      await nextTick();
      if (ticket !== currentTicket) return;
    }

    if (!videoRef.value) {
      stopScanner();
      cameraError.value = 'Không thể khởi tạo khung hình Camera. Vui lòng nhấn "Thử lại camera" hoặc mở lại hộp thoại quét.';
      return;
    }

    videoRef.value.muted = true;
    videoRef.value.playsInline = true;
    videoRef.value.srcObject = stream;
    try {
      await videoRef.value.play();
    } catch (playErr) {
      const playErrorName = extractErrorName(playErr);
      if (playErrorName === 'NotAllowedError' || playErrorName === 'PermissionDeniedError') {
        throw playErr;
      }
      // Transient AbortError/NotSupportedError on play() should not discard a live camera stream.
    }
    if (ticket !== currentTicket) return;
    const track = stream.getVideoTracks?.()[0];
    if (track) {
      let capabilities: CameraCapabilities = {};
      let settings: CameraSettings = {};
      let supportedConstraints: (MediaTrackSupportedConstraints & { pointsOfInterest?: boolean }) | undefined;
      try {
        capabilities = (track.getCapabilities?.() || {}) as CameraCapabilities;
      } catch {
        capabilities = {};
      }
      try {
        settings = (track.getSettings?.() || {}) as CameraSettings;
      } catch {
        settings = {};
      }
      try {
        supportedConstraints = navigator.mediaDevices?.getSupportedConstraints?.() as (MediaTrackSupportedConstraints & { pointsOfInterest?: boolean }) | undefined;
      } catch {
        supportedConstraints = undefined;
      }
      hasTorch.value = !!capabilities.torch;
      supportsSingleShot = capabilities.focusMode?.includes('single-shot') === true;
      supportsContinuous = capabilities.focusMode?.includes('continuous') === true;
      supportsPointFocus = capabilities.pointsOfInterest !== undefined || supportedConstraints?.pointsOfInterest === true;
      canRefocus.value = supportsSingleShot || supportsContinuous || supportsPointFocus;
      if (
        capabilities.zoom &&
        typeof capabilities.zoom.min === 'number' &&
        typeof capabilities.zoom.max === 'number' &&
        capabilities.zoom.max > capabilities.zoom.min
      ) {
        hasZoom.value = true;
        zoomMode.value = 'hardware';
        zoomMin.value = capabilities.zoom.min;
        zoomMax.value = capabilities.zoom.max;
        zoomStep.value = capabilities.zoom.step && capabilities.zoom.step > 0 ? capabilities.zoom.step : 0.1;
        const initialZoom = typeof settings.zoom === 'number' ? settings.zoom : capabilities.zoom.min;
        zoomLevel.value = Math.max(zoomMin.value, Math.min(zoomMax.value, initialZoom));
        baseZoomLevel = zoomLevel.value;
      } else {
        hasZoom.value = true;
        zoomMode.value = 'digital';
        zoomMin.value = 1;
        zoomMax.value = 3;
        zoomStep.value = 0.25;
        zoomLevel.value = 1;
        baseZoomLevel = 1;
      }
      if (supportsContinuous) {
        void setCameraControls(track, { focusMode: 'continuous' }).catch(() => {});
      }
      void enumerateCameras(ticket, settings.deviceId, isExplicitSwitch ? requestedDevice : selectedDeviceId.value);
    }

    cameraWaitingFreshFrame.value = !!previousFrameGrid;
    await waitForFreshFrames(videoRef.value, ticket, previousFrameGrid);
    if (ticket !== currentTicket) return;

    cameraWaitingFreshFrame.value = false;
    scannerStartedAt = Date.now();
    isStreaming.value = true;
    isLoading.value = false;

    // Begin scanning loop
    startDecodingLoop(ticket);
  } catch (err: unknown) {
    if (ticket !== currentTicket) return;
    stopScanner();
    cameraError.value = formatCameraOpenError(extractErrorName(err), insecureContext);
  }
}

/**
 * Dual-engine frame decoding: BarcodeDetector + jsQR fallback
 */
function startDecodingLoop(ticket: number) {
  let softwareFrame = 0;
  let clearFramesSinceLastQr = 0;
  const canvas = canvasRef.value;
  const context = canvas?.getContext('2d', { willReadFrequently: true });

  const DetectorClass = (globalThis as { BarcodeDetector?: BarcodeDetectorConstructor }).BarcodeDetector;
  let nativeDetector: BarcodeDetectorLike | null = null;
  if (DetectorClass) {
    try {
      nativeDetector = new DetectorClass({ formats: ['qr_code'] });
    } catch {
      nativeDetector = null;
    }
  }

  async function processFrame() {
    if (ticket !== currentTicket || !props.isOpen || scanSuccess.value || activeMode.value !== 'camera') return;
    const video = videoRef.value;
    if (!video || video.readyState < 2 || !video.videoWidth || !video.videoHeight) {
      scanTimer = setTimeout(processFrame, 40);
      return;
    }

    try {
      let qrData: string | undefined;
      let qrRect: FrameRect | null = null;
      let candidateBox: FrameRect | null = null;
      const digitalZoom = zoomMode.value === 'digital' && zoomLevel.value > 1.01 ? zoomLevel.value : 1;
      if (nativeDetector) {
        try {
          const detected = await nativeDetector.detect(video);
          const first = detected[0];
          qrData = first?.rawValue;
          if (first?.boundingBox && first.boundingBox.width > 0 && first.boundingBox.height > 0) {
            const b = first.boundingBox;
            const rect = { x: b.x, y: b.y, width: b.width, height: b.height };
            if (qrData) qrRect = rect;
            else candidateBox = rect;
          }
        } catch {
          nativeDetector = null;
        }
      }
      if (ticket !== currentTicket) return;

      if (!qrData && canvas && context) {
        // Multi-scale native-resolution ROI decoding for dense CCCD QR codes (avoid shrinking tiny QR modules).
        const target = scanTarget.value;
        const frameNo = ++softwareFrame;
        const { videoWidth: width, videoHeight: height } = video;
        const useDigitalZoomCrop = digitalZoom > 1.01;
        const cycle = frameNo % 3;
        const fullFrame = !useDigitalZoomCrop && cycle === 0;
        const baseRatio = target ? 0.5 : (useDigitalZoomCrop ? 0.9 : (cycle === 1 ? 0.5 : 0.72));
        const effectiveRatio = fullFrame ? 1 : Math.max(0.25, baseRatio / digitalZoom);
        const crop = fullFrame
          ? { x: 0, y: 0, width, height }
          : computeRoiCrop(width, height, effectiveRatio, target);
        const cropLongEdge = Math.max(crop.width, crop.height);
        const maxLongEdge = fullFrame ? 1280 : 960;
        const upscaleTarget = !fullFrame && cropLongEdge < 480 ? Math.min(2, 600 / cropLongEdge) : 1;
        const scale = cropLongEdge > maxLongEdge ? maxLongEdge / cropLongEdge : upscaleTarget;
        const drawW = Math.max(1, Math.round(crop.width * scale));
        const drawH = Math.max(1, Math.round(crop.height * scale));
        if (canvas.width !== drawW || canvas.height !== drawH) {
          canvas.width = drawW;
          canvas.height = drawH;
        } else if (typeof context.clearRect === 'function') {
          context.clearRect(0, 0, drawW, drawH);
        }
        if ('imageSmoothingEnabled' in context) {
          context.imageSmoothingEnabled = true;
        }
        context.drawImage(video, crop.x, crop.y, crop.width, crop.height, 0, 0, drawW, drawH);

        // If native BarcodeDetector is available and user digitally zoomed, also detect directly on the zoomed crop.
        if (nativeDetector && useDigitalZoomCrop) {
          try {
            const zoomedDetected = await nativeDetector.detect(canvas);
            const first = zoomedDetected[0];
            if (first?.rawValue) {
              qrData = first.rawValue;
              if (first.boundingBox && first.boundingBox.width > 0 && first.boundingBox.height > 0 && scale > 0) {
                const b = first.boundingBox;
                qrRect = { x: crop.x + b.x / scale, y: crop.y + b.y / scale, width: b.width / scale, height: b.height / scale };
              }
            } else if (!candidateBox && first?.boundingBox && first.boundingBox.width > 0 && first.boundingBox.height > 0 && scale > 0) {
              const b = first.boundingBox;
              candidateBox = { x: crop.x + b.x / scale, y: crop.y + b.y / scale, width: b.width / scale, height: b.height / scale };
            }
          } catch {
            // Fall through to jsQR.
          }
        }

        if (!qrData) {
          const pixels = context.getImageData(0, 0, drawW, drawH);
          const inversionAttempts = fullFrame ? 'attemptBoth' : 'dontInvert';
          const decoded = jsQR(pixels.data, drawW, drawH, { inversionAttempts });
          if (decoded?.data) {
            qrData = decoded.data;
            qrRect = jsqrLocationToFrameRect(decoded.location, crop.x, crop.y, scale);
          } else if (!fullFrame) {
            const processed = frameNo % 2 === 0
              ? enhanceImageData(pixels.data, drawW, drawH)
              : adaptiveThresholdImageData(pixels.data, drawW, drawH);
            if (processed) {
              const retry = jsQR(processed, drawW, drawH, {
                inversionAttempts: frameNo % 2 === 0 ? 'attemptBoth' : 'dontInvert'
              });
              if (retry?.data) {
                qrData = retry.data;
                qrRect = jsqrLocationToFrameRect(retry.location, crop.x, crop.y, scale);
              }
            }
          }
        }
      }

      const now = Date.now();
      if (!qrData && candidateBox) {
        lastQrSeenAt = now;
        const cx = clampUnit((candidateBox.x + candidateBox.width / 2) / video.videoWidth);
        const cy = clampUnit((candidateBox.y + candidateBox.height / 2) / video.videoHeight);
        const viewportEl = viewportRef.value;
        const vpPoint = viewportEl
          ? framePointToViewportPercent({ x: cx, y: cy }, viewportEl.clientWidth, viewportEl.clientHeight, video.videoWidth, video.videoHeight, digitalZoom)
          : { x: cx * 100, y: cy * 100 };

        if (!hasManualTarget) {
          if (canRefocus.value && now - lastAutoFocusAt > AUTO_FOCUS_BOX_COOLDOWN_MS) {
            lastAutoFocusAt = now;
            void applyFocusAtPoint({ x: cx, y: cy }, vpPoint, false);
          } else if (!canRefocus.value && Math.hypot(cx - 0.5, cy - 0.5) > 0.08) {
            pinScanTarget({ x: cx, y: cy }, vpPoint, false);
          }
        }
        void maybeAutoZoom(candidateBox, video.videoWidth, video.videoHeight, now);
      } else if (!qrData) {
        maybeResetAutoZoom(now);
        if (
          canRefocus.value &&
          !hasManualTarget &&
          !refocusing.value &&
          scannerStartedAt > 0 &&
          now - scannerStartedAt > 1800 &&
          now - lastQrSeenAt > 2200 &&
          now - lastAutoFocusAt > AUTO_FOCUS_BLUR_COOLDOWN_MS
        ) {
          lastAutoFocusAt = now;
          void applyFocusAtPoint(undefined, undefined, false);
        }
      }

      if (qrData) {
        const digest = fingerprintQr(qrData);
        const matchesPreviousScan = !!reopenDuplicateDigest && digest === reopenDuplicateDigest;
        if (matchesPreviousScan) {
          clearFramesSinceLastQr = 0;
          duplicateSuppressed.value = true;
          if (!focusIndicator.value && !scanSuccess.value && now - lastDuplicateHintAt > 900) {
            lastDuplicateHintAt = now;
            focusStatus.value = 'Đã quét mã này — đưa mã mới vào khung';
            if (focusUiTimer) clearTimeout(focusUiTimer);
            focusUiTimer = setTimeout(() => {
              if (!focusIndicator.value) focusStatus.value = '';
              focusUiTimer = null;
            }, 1100);
          }
        } else {
          reopenDuplicateDigest = '';
          lastCameraScanDigest = '';
          duplicateSuppressed.value = false;
          await handleDetectedCode(qrData, qrRect, true);
        }
      } else if (reopenDuplicateDigest) {
        clearFramesSinceLastQr++;
        if (clearFramesSinceLastQr >= 3) {
          reopenDuplicateDigest = '';
          lastCameraScanDigest = '';
          duplicateSuppressed.value = false;
          if (focusStatus.value.startsWith('Đã quét mã này')) {
            focusStatus.value = '';
          }
        }
      }
    } catch {
      // Keep scanning after an unreadable frame.
    }

    if (ticket === currentTicket && props.isOpen && !scanSuccess.value && activeMode.value === 'camera') {
      scanTimer = setTimeout(processFrame, 75);
    }
  }

  processFrame();
}

/**
 * Handle and parse raw QR string
 */
async function handleDetectedCode(rawString: string, frameRect?: FrameRect | null, fromCamera = false) {
  if (scanSuccess.value || !props.isOpen) return;
  const ticket = currentTicket;
  parseError.value = '';
  try {
    const code = props.parseCode?.(rawString);
    if (props.parseCode && !code) throw Error('Invalid QR');
    const identity = props.parseCode ? null : await decodeCitizenQr(rawString);
    if (ticket !== currentTicket || !props.isOpen || scanSuccess.value) return;
    if (fromCamera) {
      lastCameraScanDigest = fingerprintQr(rawString);
    }
    const viewportEl = viewportRef.value;
    const videoEl = videoRef.value;
    if (frameRect && viewportEl && videoEl && videoEl.videoWidth > 0 && videoEl.videoHeight > 0) {
      const digitalZoom = zoomMode.value === 'digital' && zoomLevel.value > 1.01 ? zoomLevel.value : 1;
      detectedBox.value = frameRectToViewportPercent(
        frameRect,
        viewportEl.clientWidth,
        viewportEl.clientHeight,
        videoEl.videoWidth,
        videoEl.videoHeight,
        digitalZoom
      );
    } else {
      detectedBox.value = null;
    }
    focusIndicator.value = null;
    focusStatus.value = '';
    scanSuccess.value = true;
    playSuccessBeep();

    // Small delay so user sees visual green confirmation before closing
    if (closeTimer) clearTimeout(closeTimer);
    closeTimer = setTimeout(() => {
      closeTimer = null;
      if (ticket !== currentTicket || !props.isOpen) return;
      stopScanner();
      if (identity) emit('success', { raw: rawString, identity });
      else if (code) emit('decoded-code', code);
      handleClose();
    }, 180);
  } catch {
    if (ticket === currentTicket) parseError.value = props.parseCode
      ? 'Mã QR không hợp lệ. Vui lòng quét QR trên đơn thuốc.'
      : 'Mã quét không đúng định dạng CCCD gắn chip (cần có số CCCD 12 số, họ tên, ngày sinh). Vui lòng quét lại.';
  }
}

/**
 * Handle static file upload
 */
function handleFileUpload(event: Event) {
  const input = event.target as HTMLInputElement;
  const file = input.files?.[0];
  if (!file) return;

  const reader = new FileReader();
  reader.onload = async (e) => {
    const img = new Image();
    img.onload = async () => {
      if (!canvasRef.value) return;
      const canvas = canvasRef.value;
      canvas.width = img.width;
      canvas.height = img.height;
      const ctx = canvas.getContext('2d');
      if (!ctx) return;
      ctx.drawImage(img, 0, 0);
      const imgData = ctx.getImageData(0, 0, img.width, img.height);
      let code = jsQR(imgData.data, img.width, img.height, { inversionAttempts: 'attemptBoth' });
      if (!code?.data) {
        const enhanced = enhanceImageData(imgData.data, img.width, img.height);
        if (enhanced) code = jsQR(enhanced, img.width, img.height, { inversionAttempts: 'attemptBoth' });
      }
      if (!code?.data) {
        const thresholded = adaptiveThresholdImageData(imgData.data, img.width, img.height);
        if (thresholded) code = jsQR(thresholded, img.width, img.height, { inversionAttempts: 'dontInvert' });
      }
      if (code && code.data) {
        await handleDetectedCode(code.data);
      } else {
        parseError.value = 'Không tìm thấy mã QR trong ảnh đã chọn. Vui lòng thử ảnh rõ nét hơn.';
      }
    };
    img.src = e.target?.result as string;
  };
  reader.readAsDataURL(file);
  input.value = '';
}

/**
 * Switch camera device
 */
function switchCamera(event?: Event) {
  const selectEl = event?.target as HTMLSelectElement | null | undefined;
  const nextDeviceId = selectEl && typeof selectEl.value === 'string' && selectEl.value
    ? selectEl.value
    : selectedDeviceId.value;
  selectedDeviceId.value = nextDeviceId;
  return startScanner(true, nextDeviceId);
}

async function setCameraControls(track: MediaStreamTrack, controls: CameraControls) {
  const constraints = track.getConstraints?.() || {};
  const previous = (constraints.advanced?.[0] || {}) as CameraControls;
  const merged: CameraControls = { ...previous, ...controls };
  if (!('pointsOfInterest' in controls)) delete merged.pointsOfInterest;
  try {
    return await track.applyConstraints({ ...constraints, advanced: [merged] });
  } catch (err) {
    // Some browsers/USB webcam drivers reject unrelated top-level constraints during advanced updates.
    if (Object.keys(constraints).length > 0) {
      return await track.applyConstraints({ advanced: [controls] });
    }
    throw err;
  }
}

function showFocusFeedback(viewportX: number, viewportY: number, statusText: string, active: boolean) {
  if (focusUiTimer) {
    clearTimeout(focusUiTimer);
    focusUiTimer = null;
  }
  focusIndicator.value = { id: ++focusSeq, x: viewportX, y: viewportY, active };
  focusStatus.value = statusText;
  focusUiTimer = setTimeout(() => {
    focusIndicator.value = null;
    focusStatus.value = '';
    focusUiTimer = null;
  }, 1100);
}

function resetScanTarget() {
  if (scanTargetTimer) {
    clearTimeout(scanTargetTimer);
    scanTargetTimer = null;
  }
  hasManualTarget = false;
  scanTarget.value = null;
  scanTargetViewport.value = { x: 50, y: 50 };
}

function pinScanTarget(point: FocusPoint, viewportPoint: FocusPoint | undefined, manual: boolean) {
  const ticket = currentTicket;
  const isOffCenter = Math.hypot(point.x - 0.5, point.y - 0.5) > 0.08;
  if (isOffCenter) {
    hasManualTarget = manual;
    scanTarget.value = point;
    scanTargetViewport.value = viewportPoint ?? { x: point.x * 100, y: point.y * 100 };
    if (scanTargetTimer) clearTimeout(scanTargetTimer);
    scanTargetTimer = setTimeout(() => {
      if (ticket === currentTicket) resetScanTarget();
    }, 10000);
  } else {
    resetScanTarget();
  }
}

async function applyFocusAtPoint(point?: FocusPoint, viewportPoint?: FocusPoint, manual = true) {
  const track = mediaStream?.getVideoTracks()[0];
  if (!track || scanSuccess.value) return;
  const ticket = currentTicket;
  const hasHardwareFocus = canRefocus.value;
  if (point) {
    pinScanTarget(point, viewportPoint, manual);
  } else if (manual) {
    resetScanTarget();
  }

  if (viewportPoint) {
    showFocusFeedback(
      viewportPoint.x,
      viewportPoint.y,
      hasHardwareFocus ? 'Đang lấy nét vào mã QR…' : 'Đang ưu tiên quét vùng đã chọn',
      hasHardwareFocus
    );
  }

  if (!hasHardwareFocus) return;
  if (focusTimer) {
    clearTimeout(focusTimer);
    focusTimer = null;
  }
  const attemptId = ++focusAttemptId;
  refocusing.value = true;
  try {
    const targetPoint = point ?? { x: 0.5, y: 0.5 };
    if (supportsSingleShot) {
      if (supportsPointFocus && point) {
        try {
          await setCameraControls(track, { focusMode: 'single-shot', pointsOfInterest: [targetPoint] });
        } catch {
          supportsPointFocus = false;
          await setCameraControls(track, { focusMode: 'single-shot' });
        }
      } else {
        await setCameraControls(track, { focusMode: 'single-shot' });
      }
    } else if (supportsPointFocus && point) {
      try {
        const next: CameraControls = supportsContinuous
          ? { focusMode: 'continuous', pointsOfInterest: [targetPoint] }
          : { pointsOfInterest: [targetPoint] };
        await setCameraControls(track, next);
      } catch {
        supportsPointFocus = false;
        if (supportsContinuous) {
          await setCameraControls(track, { focusMode: 'continuous' });
        }
      }
    } else if (supportsContinuous) {
      await setCameraControls(track, { focusMode: 'continuous' });
    }
    if (ticket !== currentTicket || attemptId !== focusAttemptId) return;
    if (focusStatus.value) focusStatus.value = 'Đã lấy nét';
    focusTimer = setTimeout(async () => {
      if (ticket !== currentTicket || attemptId !== focusAttemptId) return;
      if (supportsSingleShot && supportsContinuous) {
        await setCameraControls(track, { focusMode: 'continuous' }).catch(() => {});
      }
      if (ticket === currentTicket && attemptId === focusAttemptId) {
        refocusing.value = false;
        focusTimer = null;
      }
    }, 650);
  } catch {
    if (ticket === currentTicket && attemptId === focusAttemptId) refocusing.value = false;
  }
}

async function handleViewportFocus(event: MouseEvent) {
  if (!isStreaming.value || scanSuccess.value || cameraError.value || isLoading.value) return;
  const el = viewportRef.value;
  const video = videoRef.value;
  if (!el) return;
  const rect = el.getBoundingClientRect();
  if (rect.width <= 0 || rect.height <= 0) return;
  const px = Math.max(0, Math.min(rect.width, event.clientX - rect.left));
  const py = Math.max(0, Math.min(rect.height, event.clientY - rect.top));
  const viewportPercent = { x: (px / rect.width) * 100, y: (py / rect.height) * 100 };
  const digitalZoom = zoomMode.value === 'digital' && zoomLevel.value > 1.01 ? zoomLevel.value : 1;
  const framePoint = viewportPointToFrameNormalized(
    px,
    py,
    rect.width,
    rect.height,
    video?.videoWidth || rect.width,
    video?.videoHeight || rect.height,
    digitalZoom
  );
  await applyFocusAtPoint(framePoint, viewportPercent, true);
}

async function refocusCamera() {
  if (!canRefocus.value || scanSuccess.value) return;
  await applyFocusAtPoint(undefined, undefined, true);
}

function syncScanTargetViewport(digitalZoom: number) {
  const viewportEl = viewportRef.value;
  const videoEl = videoRef.value;
  if (scanTarget.value && viewportEl && videoEl && videoEl.videoWidth > 0 && videoEl.videoHeight > 0) {
    scanTargetViewport.value = framePointToViewportPercent(
      scanTarget.value,
      viewportEl.clientWidth,
      viewportEl.clientHeight,
      videoEl.videoWidth,
      videoEl.videoHeight,
      digitalZoom > 1.01 ? digitalZoom : 1
    );
  }
}

async function applyZoomInternal(value: number) {
  if (!hasZoom.value || !Number.isFinite(value)) return;
  const clamped = Math.max(zoomMin.value, Math.min(zoomMax.value, Number(value.toFixed(2))));
  zoomLevel.value = clamped;
  if (zoomMode.value === 'digital') {
    syncScanTargetViewport(clamped);
    return;
  }
  if (zoomMode.value !== 'hardware') return;
  const track = mediaStream?.getVideoTracks()[0];
  if (!track) return;
  const ticket = currentTicket;
  try {
    await setCameraControls(track, { zoom: clamped });
  } catch {
    if (ticket === currentTicket) {
      const settings = (track.getSettings?.() || {}) as CameraSettings;
      if (typeof settings.zoom === 'number') zoomLevel.value = settings.zoom;
    }
  }
}

async function maybeAutoZoom(box: FrameRect, videoWidth: number, videoHeight: number, now: number) {
  if (!autoZoomEnabled.value || !hasZoom.value || scanSuccess.value) return;
  const minEdge = Math.min(videoWidth, videoHeight);
  if (minEdge <= 0 || box.width <= 0 || box.height <= 0) return;
  const qrRatio = Math.max(box.width, box.height) / minEdge;
  if (qrRatio <= 0 || qrRatio >= AUTO_ZOOM_TRIGGER_RATIO) return;
  if (now - lastAutoZoomAt < AUTO_ZOOM_COOLDOWN_MS) return;

  const maxAllowed = Math.min(zoomMax.value, AUTO_ZOOM_MAX);
  if (zoomLevel.value >= maxAllowed - 0.01) return;

  const rawDesired = zoomLevel.value * (AUTO_ZOOM_TARGET_RATIO / qrRatio);
  const stepSize = Math.max(zoomStep.value, zoomMode.value === 'hardware' ? 0.5 : 0.35);
  const nextZoom = Math.min(maxAllowed, Math.min(rawDesired, zoomLevel.value + stepSize));
  const rounded = Math.max(zoomMin.value, Math.min(maxAllowed, Number(nextZoom.toFixed(2))));
  if (rounded <= zoomLevel.value + 0.01) return;

  lastAutoZoomAt = now;
  autoZoomActive.value = true;
  await applyZoomInternal(rounded);
  if (!focusIndicator.value && !scanSuccess.value) {
    focusStatus.value = `Tự zoom ${rounded.toFixed(1)}×`;
    if (focusUiTimer) clearTimeout(focusUiTimer);
    focusUiTimer = setTimeout(() => {
      if (!focusIndicator.value) focusStatus.value = '';
      focusUiTimer = null;
    }, 950);
  }
}

function maybeResetAutoZoom(now: number) {
  if (!autoZoomActive.value || !autoZoomEnabled.value || lastQrSeenAt <= 0) return;
  if (now - lastQrSeenAt < AUTO_ZOOM_RESET_MS) return;
  autoZoomActive.value = false;
  lastAutoZoomAt = now;
  void applyZoomInternal(baseZoomLevel);
  if (!hasManualTarget && scanTarget.value) {
    resetScanTarget();
  }
}

async function setZoom(value: number) {
  if (!hasZoom.value || !Number.isFinite(value)) return;
  // Manual zoom immediately takes over so auto-zoom never fights user adjustment.
  autoZoomEnabled.value = false;
  autoZoomActive.value = false;
  await applyZoomInternal(value);
}

function adjustZoom(delta: number) {
  void setZoom(zoomLevel.value + delta);
}

/**
 * Toggle flashlight
 */
async function toggleTorch() {
  if (!mediaStream) return;
  const track = mediaStream.getVideoTracks()[0];
  if (!track) return;
  const ticket = currentTicket;
  try {
    torchOn.value = !torchOn.value;
    await setCameraControls(track, { torch: torchOn.value });
  } catch {
    if (ticket === currentTicket) torchOn.value = false;
  }
}

/**
 * Stop media stream and cleanup timers
 */
function stopScanner() {
  currentTicket++;
  if (scanTimer) {
    clearTimeout(scanTimer);
    scanTimer = null;
  }
  if (closeTimer) {
    clearTimeout(closeTimer);
    closeTimer = null;
  }
  if (focusTimer) {
    clearTimeout(focusTimer);
    focusTimer = null;
  }
  if (focusUiTimer) {
    clearTimeout(focusUiTimer);
    focusUiTimer = null;
  }
  if (scanTargetTimer) {
    clearTimeout(scanTargetTimer);
    scanTargetTimer = null;
  }
  if (mediaStream) {
    const outgoingGrid = videoRef.value ? computeLumaGrid(videoRef.value) : null;
    if (outgoingGrid) lastStoppedFrameGrid = outgoingGrid;
    lastStreamStoppedAt = Date.now();
    mediaStream.getTracks().forEach(t => t.stop());
    mediaStream = null;
  }
  clearVideoBuffer(videoRef.value);
  clearCanvasBuffer(canvasRef.value);
  isStreaming.value = false;
  isLoading.value = false;
  cameraWaitingFreshFrame.value = false;
  duplicateSuppressed.value = false;
  torchOn.value = false;
  hasTorch.value = false;
  canRefocus.value = false;
  refocusing.value = false;
  supportsSingleShot = false;
  supportsContinuous = false;
  supportsPointFocus = false;
  hasManualTarget = false;
  baseZoomLevel = 1;
  scannerStartedAt = 0;
  lastQrSeenAt = 0;
  lastAutoZoomAt = 0;
  lastAutoFocusAt = 0;
  focusAttemptId++;
  hasZoom.value = false;
  zoomMode.value = 'none';
  zoomMin.value = 1;
  zoomMax.value = 1;
  zoomStep.value = 0.1;
  zoomLevel.value = 1;
  autoZoomEnabled.value = true;
  autoZoomActive.value = false;
  scanTarget.value = null;
  scanTargetViewport.value = { x: 50, y: 50 };
  focusIndicator.value = null;
  focusStatus.value = '';
  detectedBox.value = null;
}

function handleClose() {
  stopScanner();
  usbCode.value = '';
  emit('close');
}

watch(
  () => props.isOpen,
  (open) => {
    if (typeof document !== 'undefined') {
      if (open) {
        document.body.style.overflow = 'hidden';
      } else {
        document.body.style.overflow = '';
      }
    }
    if (open) {
      usbCode.value = '';
      scanSuccess.value = false;
      parseError.value = '';
      if (activeMode.value === 'camera') {
        startScanner();
      } else {
        nextTick(() => {
          usbModeInput.value?.focus();
        });
      }
    } else {
      stopScanner();
      scanSuccess.value = false;
      parseError.value = '';
    }
  },
  { immediate: true }
);

onBeforeUnmount(() => {
  stopScanner();
  lastCameraScanDigest = '';
  reopenDuplicateDigest = '';
  lastStoppedFrameGrid = null;
  lastStreamStoppedAt = 0;
  if (typeof document !== 'undefined') {
    document.body.style.overflow = '';
  }
});
</script>

<style scoped>
.scanner-backdrop {
  position: fixed;
  inset: 0;
  top: 0;
  left: 0;
  width: 100vw;
  height: 100vh;
  background-color: rgba(15, 23, 42, 0.75);
  backdrop-filter: blur(4px);
  -webkit-backdrop-filter: blur(4px);
  z-index: 99999;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 1.25rem;
  box-sizing: border-box;
}

.scanner-modal {
  background: var(--color-surface-card, #ffffff);
  border-radius: var(--radius-xl, 18px);
  box-shadow: 0 25px 50px -12px rgba(15, 23, 42, 0.45);
  width: 100%;
  max-width: 560px;
  max-height: min(92vh, 680px);
  display: flex;
  flex-direction: column;
  overflow: hidden;
  border: 1px solid var(--color-border-subtle, #e2e8f0);
  margin: auto;
}

.scanner-header {
  padding: 1.15rem 1.5rem;
  background: var(--color-surface-subtle, #f8fafc);
  border-bottom: 1px solid var(--color-border-subtle, #e2e8f0);
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
}

.scanner-title-group {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}

.scanner-icon {
  font-size: 1.5rem;
  line-height: 1;
}

.scanner-title {
  margin: 0;
  font-size: var(--font-size-base, 1.1rem);
  font-weight: 750;
  color: var(--color-primary, #102e56);
}

.scanner-subtitle {
  margin: 0.2rem 0 0;
  font-size: var(--font-size-xs, 0.8rem);
  color: var(--color-text-subtle, #64748b);
}

.scanner-close-btn {
  background: transparent;
  border: none;
  font-size: 1.25rem;
  font-weight: 700;
  color: var(--color-text-subtle, #64748b);
  cursor: pointer;
  padding: 0.4rem 0.6rem;
  border-radius: var(--radius-sm, 6px);
  line-height: 1;
  transition: background-color 0.15s, color 0.15s;
}

.scanner-close-btn:hover {
  background: var(--color-surface-muted, #e2e8f0);
  color: var(--color-text-main, #0f172a);
}

/* Tabs */
.scan-mode-tabs {
  display: flex;
  background: var(--color-surface-subtle, #f8fafc);
  border-bottom: 1px solid var(--color-border-subtle, #e2e8f0);
  padding: 0 1rem;
  gap: 0.5rem;
}

.scan-mode-tab {
  background: transparent;
  border: none;
  padding: 0.75rem 1rem;
  font-size: var(--font-size-sm, 0.875rem);
  font-weight: 600;
  color: var(--color-text-muted, #475569);
  cursor: pointer;
  border-bottom: 2px solid transparent;
  transition: color 0.15s, border-color 0.15s;
}

.scan-mode-tab.active {
  color: var(--color-primary-hover, #1857b6);
  border-bottom-color: var(--color-primary-hover, #1857b6);
}

.scanner-body {
  padding: 1.25rem 1.5rem;
  display: flex;
  flex-direction: column;
  gap: 1rem;
  overflow-y: auto;
}

.scanner-viewport {
  position: relative;
  width: 100%;
  height: 250px;
  max-height: 40vh;
  background: #000000;
  border-radius: var(--radius-lg, 14px);
  overflow: hidden;
  display: flex;
  align-items: center;
  justify-content: center;
  box-shadow: inset 0 0 20px rgba(0, 0, 0, 0.6);
  user-select: none;
}

.scanner-viewport--interactive {
  cursor: crosshair;
}

.scanner-video {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
}

.scanner-video--hidden {
  opacity: 0;
}

.duplicate-guard-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
  flex-wrap: wrap;
  padding: 0.65rem 0.9rem;
  border-radius: var(--radius-md, 10px);
  border: 1px solid #f59e0b;
  background: #fffbeb;
  color: #92400e;
  font-size: var(--font-size-xs, 0.8rem);
  font-weight: 600;
}

.duplicate-guard-text {
  flex: 1 1 220px;
  line-height: 1.4;
}

.scanner-canvas-hidden {
  display: none;
}

/* Targeting Reticle Box */
.scanner-reticle {
  position: absolute;
  width: 200px;
  height: 200px;
  max-width: 80%;
  max-height: 80%;
  border-radius: 12px;
  pointer-events: none;
  box-shadow: 0 0 0 9999px rgba(0, 0, 0, 0.45);
  transition: border-color 0.2s ease, box-shadow 0.2s ease;
}

.scanner-reticle--success {
  box-shadow: 0 0 0 9999px rgba(22, 163, 74, 0.4);
}

.scanner-reticle--focusing .reticle-corner {
  border-color: #38bdf8;
  transition: border-color 0.15s ease;
}

.focus-ring {
  position: absolute;
  width: 64px;
  height: 64px;
  transform: translate(-50%, -50%);
  border: 2px solid #facc15;
  border-radius: 10px;
  pointer-events: none;
  display: flex;
  align-items: center;
  justify-content: center;
  box-shadow: 0 0 12px rgba(250, 204, 21, 0.65);
  animation: focusPulse 0.9s ease-out forwards;
  z-index: 4;
}

.focus-ring--active {
  border-color: #38bdf8;
  box-shadow: 0 0 14px rgba(56, 189, 248, 0.75);
}

.focus-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: currentColor;
  color: #facc15;
}

.focus-ring--active .focus-dot {
  color: #38bdf8;
}

@keyframes focusPulse {
  0% { transform: translate(-50%, -50%) scale(1.35); opacity: 0.95; }
  45% { transform: translate(-50%, -50%) scale(0.95); opacity: 1; }
  100% { transform: translate(-50%, -50%) scale(1); opacity: 0.15; }
}

.roi-pin {
  position: absolute;
  width: 44px;
  height: 44px;
  transform: translate(-50%, -50%);
  border: 2px dashed rgba(250, 204, 21, 0.85);
  border-radius: 8px;
  pointer-events: none;
  z-index: 3;
}

.qr-lock-box {
  position: absolute;
  border: 3px solid #22c55e;
  border-radius: 6px;
  background: rgba(34, 197, 94, 0.18);
  box-shadow: 0 0 0 2px rgba(255, 255, 255, 0.85), 0 0 16px rgba(34, 197, 94, 0.85);
  pointer-events: none;
  z-index: 5;
  transition: all 0.12s ease-out;
}

.focus-status-pill {
  position: absolute;
  top: 0.65rem;
  left: 50%;
  transform: translateX(-50%);
  padding: 0.28rem 0.7rem;
  border-radius: 999px;
  background: rgba(15, 23, 42, 0.82);
  color: #f8fafc;
  font-size: 0.75rem;
  font-weight: 600;
  white-space: nowrap;
  pointer-events: none;
  z-index: 6;
}

.reticle-corner {
  position: absolute;
  width: 24px;
  height: 24px;
  border-color: var(--color-accent, #e5b95e);
  border-style: solid;
}

.reticle-tl { top: -2px; left: -2px; border-width: 4px 0 0 4px; border-top-left-radius: 10px; }
.reticle-tr { top: -2px; right: -2px; border-width: 4px 4px 0 0; border-top-right-radius: 10px; }
.reticle-bl { bottom: -2px; left: -2px; border-width: 0 0 4px 4px; border-bottom-left-radius: 10px; }
.reticle-br { bottom: -2px; right: -2px; border-width: 0 4px 4px 0; border-bottom-right-radius: 10px; }

.scanner-reticle--success .reticle-corner {
  border-color: var(--color-success, #16a34a);
}

/* Red / Gold laser scan line */
.scanner-laser {
  position: absolute;
  left: 5%;
  right: 5%;
  height: 3px;
  background: linear-gradient(90deg, transparent, #ef4444 20%, #ef4444 80%, transparent);
  box-shadow: 0 0 8px #ef4444;
  animation: laserScan 2s infinite ease-in-out;
}

@keyframes laserScan {
  0% { top: 8%; opacity: 0.8; }
  50% { top: 90%; opacity: 1; }
  100% { top: 8%; opacity: 0.8; }
}

.success-indicator {
  position: absolute;
  inset: 0;
  background: rgba(22, 163, 74, 0.85);
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 0.5rem;
  color: #ffffff;
  border-radius: 12px;
}

.success-icon {
  font-size: 2.5rem;
  font-weight: 800;
}

.success-text {
  font-size: 1rem;
  font-weight: 700;
}

/* Loading & Error Overlays */
.scanner-loading-overlay,
.scanner-error-overlay {
  position: absolute;
  inset: 0;
  background: rgba(15, 23, 42, 0.85);
  color: #ffffff;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 0.75rem;
  padding: 1.5rem;
  text-align: center;
}

.error-icon {
  font-size: 2rem;
}

.error-text {
  margin: 0;
  font-size: 0.9rem;
  color: #fca5a5;
  max-width: 320px;
}

/* Controls Toolbar */
.scanner-toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
}

.toolbar-item {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.toolbar-label {
  font-size: var(--font-size-xs, 0.8rem);
  font-weight: 600;
  color: var(--color-text-muted, #475569);
}

.camera-select {
  padding: 0.35rem 0.65rem;
  font-size: var(--font-size-xs, 0.825rem);
  border: 1px solid var(--color-border-medium, #cbd5e1);
  border-radius: var(--radius-sm, 6px);
  background: #ffffff;
  color: var(--color-text-main, #0f172a);
}

.zoom-control {
  gap: 0.35rem;
  background: var(--color-surface-subtle, #f8fafc);
  border: 1px solid var(--color-border-medium, #cbd5e1);
  border-radius: var(--radius-sm, 6px);
  padding: 0.2rem 0.45rem;
}

.zoom-step-btn {
  width: 24px;
  height: 24px;
  border: 1px solid var(--color-border-medium, #cbd5e1);
  border-radius: 4px;
  background: #ffffff;
  color: var(--color-text-main, #0f172a);
  font-weight: 700;
  line-height: 1;
  cursor: pointer;
}

.zoom-step-btn:disabled {
  opacity: 0.45;
  cursor: not-allowed;
}

.zoom-slider {
  width: 84px;
  accent-color: var(--color-primary-hover, #1857b6);
  cursor: pointer;
}

.zoom-badge {
  min-width: 2.35rem;
  text-align: right;
  font-size: var(--font-size-xs, 0.78rem);
  font-weight: 700;
  color: var(--color-text-muted, #475569);
  font-variant-numeric: tabular-nums;
}

.file-upload-btn {
  cursor: pointer;
  position: relative;
  overflow: hidden;
}

.file-input-hidden {
  position: absolute;
  inset: 0;
  opacity: 0;
  cursor: pointer;
}

/* Quick USB trigger bar */
.quick-usb-bar {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.5rem 0.75rem;
  background: var(--color-surface-subtle, #f8fafc);
  border: 1px dashed var(--color-border-medium, #cbd5e1);
  border-radius: var(--radius-md, 10px);
}

.quick-usb-icon {
  font-size: 1.1rem;
}

.quick-usb-input {
  flex: 1;
  background: transparent;
  border: none;
  font-size: var(--font-size-sm, 0.85rem);
  color: var(--color-text-main, #0f172a);
  outline: none;
}

/* USB Mode Dedicated Panel */
.usb-mode-panel {
  display: flex;
  flex-direction: column;
  align-items: center;
  text-align: center;
  padding: 1.5rem 1rem;
  background: var(--color-surface-subtle, #f8fafc);
  border: 1px solid var(--color-border-subtle, #e2e8f0);
  border-radius: var(--radius-lg, 14px);
}

.usb-icon-box {
  font-size: 2.75rem;
  line-height: 1;
  margin-bottom: 0.75rem;
}

.usb-heading {
  margin: 0 0 0.4rem;
  font-size: 1.15rem;
  color: var(--color-primary, #102e56);
  font-weight: 750;
}

.usb-instructions {
  margin: 0 0 1.5rem;
  font-size: 0.85rem;
  color: var(--color-text-muted, #475569);
  max-width: 440px;
  line-height: 1.45;
}

.usb-form {
  width: 100%;
  max-width: 460px;
  display: flex;
  flex-direction: column;
  gap: 1.25rem;
}

.usb-input-label {
  display: block;
  text-align: left;
  font-size: var(--font-size-xs, 0.825rem);
  font-weight: 600;
  color: var(--color-text-main, #0f172a);
  margin-bottom: 0.4rem;
}

.usb-large-input {
  width: 100%;
  min-height: 48px;
  padding: 0.75rem 1rem;
  border: 2px solid var(--color-primary-border, #bfdbfe);
  border-radius: var(--radius-md, 10px);
  font-size: 1rem;
  box-sizing: border-box;
  background: #ffffff;
}

.usb-large-input:focus {
  outline: none;
  border-color: var(--color-primary-hover, #1857b6);
  box-shadow: var(--shadow-focus, 0 0 0 3px rgba(2, 132, 199, 0.2));
}

.usb-actions-row {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  justify-content: center;
}

.scanner-alert {
  padding: 0.65rem 0.85rem;
  border-radius: var(--radius-md, 8px);
  font-size: var(--font-size-xs, 0.825rem);
  font-weight: 500;
  line-height: 1.4;
}

.scanner-alert--warning {
  background: var(--color-warning-light, #fff7ed);
  color: var(--color-warning, #ea580c);
  border: 1px solid var(--color-warning-border, #fed7aa);
}

.scanner-footer {
  padding: 1rem 1.5rem;
  background: var(--color-surface-subtle, #f8fafc);
  border-top: 1px solid var(--color-border-subtle, #e2e8f0);
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
}

.scanner-hint {
  font-size: var(--font-size-xs, 0.775rem);
  color: var(--color-text-subtle, #64748b);
  line-height: 1.35;
}

@media (max-width: 640px) {
  .scanner-footer {
    flex-direction: column;
    align-items: stretch;
  }
}
</style>
