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
          <div class="scanner-viewport">
            <video
              ref="videoRef"
              class="scanner-video"
              playsinline
              muted
              autoplay
            ></video>

            <!-- Hidden offscreen canvas for frame analysis -->
            <canvas ref="canvasRef" class="scanner-canvas-hidden" aria-hidden="true"></canvas>

            <!-- Target Viewfinder & Laser Beam -->
            <div class="scanner-reticle" :class="{ 'scanner-reticle--success': scanSuccess }">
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

            <!-- Loading overlay when camera is initializing -->
            <div v-if="isLoading" class="scanner-loading-overlay">
              <span class="spin-icon">⏳</span>
              <span>Đang khởi động camera…</span>
            </div>

            <!-- Fallback or Error message inside viewport -->
            <div v-if="cameraError" class="scanner-error-overlay">
              <span class="error-icon">⚠️</span>
              <p class="error-text">{{ cameraError }}</p>
              <button type="button" class="app-btn app-btn--secondary app-btn--sm" @click="startScanner">
                Thử lại camera
              </button>
            </div>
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
                @change="switchCamera"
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
          Đặt mã QR trong khung. Nếu hình bị mờ, giữ yên và dịch mã ra xa một chút.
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

const videoRef = ref<HTMLVideoElement | null>(null);
const canvasRef = ref<HTMLCanvasElement | null>(null);
const quickUsbInput = ref<HTMLInputElement | null>(null);
const usbModeInput = ref<HTMLInputElement | null>(null);

const activeMode = ref<'camera' | 'usb'>('camera');
const usbCode = ref('');

const isLoading = ref(false);
const isStreaming = ref(false);
const cameraError = ref('');
const parseError = ref('');
const scanSuccess = ref(false);

const videoDevices = ref<MediaDeviceInfo[]>([]);
const selectedDeviceId = ref<string>('');
const hasTorch = ref(false);
const torchOn = ref(false);
const canRefocus = ref(false);
const refocusing = ref(false);

let mediaStream: MediaStream | null = null;
let scanTimer: ReturnType<typeof setTimeout> | null = null;
let focusTimer: ReturnType<typeof setTimeout> | null = null;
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
type CameraCapabilities = MediaTrackCapabilities & { torch?: boolean; focusMode?: string[] };
type CameraControls = MediaTrackConstraintSet & { torch?: boolean; focusMode?: string };
interface DetectedBarcodeLike {
  rawValue?: string;
}
interface BarcodeDetectorLike {
  detect(source: CanvasImageSource): Promise<DetectedBarcodeLike[]>;
}
type BarcodeDetectorConstructor = new (options?: { formats?: string[] }) => BarcodeDetectorLike;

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
async function enumerateCameras(ticket: number, deviceId?: string) {
  try {
    if (!navigator.mediaDevices?.enumerateDevices) return;
    const devices = await navigator.mediaDevices.enumerateDevices();
    if (ticket !== currentTicket) return;
    videoDevices.value = devices.filter(d => d.kind === 'videoinput' && d.deviceId);
    selectedDeviceId.value = deviceId ?? '';
  } catch {
    // Ignore enumeration failure
  }
}

/**
 * Start camera feed and setup processing loop
 */
async function startScanner() {
  stopScanner();
  isLoading.value = true;
  cameraError.value = '';
  parseError.value = '';
  scanSuccess.value = false;
  const ticket = ++currentTicket;

  if (!navigator.mediaDevices?.getUserMedia) {
    isLoading.value = false;
    cameraError.value = 'Trình duyệt không hỗ trợ truy cập Camera. Vui lòng chuyển sang tab Máy quét USB hoặc tải ảnh lên.';
    return;
  }

  try {
    const preferredDevice = selectedDeviceId.value;
    const videoPreferences = { width: { ideal: 1280 }, height: { ideal: 720 } };
    const constraints: MediaStreamConstraints = {
      video: preferredDevice
        ? { ...videoPreferences, deviceId: { ideal: preferredDevice } }
        : { ...videoPreferences, facingMode: { ideal: 'environment' } },
      audio: false
    };

    const stream = await navigator.mediaDevices.getUserMedia(constraints);
    if (ticket !== currentTicket) {
      stream.getTracks().forEach(t => t.stop());
      return;
    }

    mediaStream = stream;
    await nextTick();
    if (ticket !== currentTicket) return;

    if (!videoRef.value) {
      stopScanner();
      return;
    }

    videoRef.value.srcObject = stream;
    await videoRef.value.play();
    if (ticket !== currentTicket) return;
    const track = stream.getVideoTracks()[0];
    if (track) {
      const capabilities = (track.getCapabilities?.() || {}) as CameraCapabilities;
      hasTorch.value = !!capabilities.torch;
      canRefocus.value = capabilities.focusMode?.includes('single-shot') === true;
      if (capabilities.focusMode?.includes('continuous')) {
        void setCameraControls(track, { focusMode: 'continuous' }).catch(() => {});
      }
      void enumerateCameras(ticket, track.getSettings().deviceId);
    }

    isStreaming.value = true;
    isLoading.value = false;

    // Begin scanning loop
    startDecodingLoop(ticket);
  } catch (err: unknown) {
    if (ticket !== currentTicket) return;
    stopScanner();
    const errorName = err instanceof Error
      ? err.name
      : (typeof err === 'object' && err !== null && 'name' in err
        ? String((err as { name?: unknown }).name ?? '')
        : '');
    if (errorName === 'NotAllowedError' || errorName === 'PermissionDeniedError') {
      cameraError.value = 'Quyền Camera bị từ chối. Bạn có thể cho phép quyền hoặc chuyển sang tab "Máy quét mã vạch USB".';
    } else if (errorName === 'NotFoundError' || errorName === 'DevicesNotFoundError') {
      cameraError.value = 'Không tìm thấy thiết bị Camera. Vui lòng chuyển sang tab "Máy quét mã vạch USB".';
    } else {
      cameraError.value = 'Không thể mở Camera. Vui lòng kiểm tra thiết bị hoặc chuyển sang tab "Máy quét USB".';
    }
  }
}

/**
 * Dual-engine frame decoding: BarcodeDetector + jsQR fallback
 */
function startDecodingLoop(ticket: number) {
  let softwareFrame = 0;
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
      if (nativeDetector) {
        try {
          const detected = await nativeDetector.detect(video);
          qrData = detected[0]?.rawValue;
        } catch {
          nativeDetector = null;
        }
      }
      if (ticket !== currentTicket) return;

      if (!qrData && canvas && context) {
        // Prioritize the center and scan the full image periodically.
        const fullFrame = ++softwareFrame % 4 === 0;
        const { videoWidth: width, videoHeight: height } = video;
        const side = Math.max(1, Math.round(Math.min(width, height) * 0.8));
        const cropWidth = fullFrame ? width : side;
        const cropHeight = fullFrame ? height : side;
        const longEdge = fullFrame ? (softwareFrame % 8 === 0 ? 800 : 640) : 416;
        const scale = Math.min(1, longEdge / Math.max(cropWidth, cropHeight));
        const drawW = Math.max(1, Math.round(cropWidth * scale));
        const drawH = Math.max(1, Math.round(cropHeight * scale));
        if (canvas.width !== drawW || canvas.height !== drawH) {
          canvas.width = drawW;
          canvas.height = drawH;
        }
        context.drawImage(video, (width - cropWidth) / 2, (height - cropHeight) / 2,
          cropWidth, cropHeight, 0, 0, drawW, drawH);
        const pixels = context.getImageData(0, 0, drawW, drawH);
        qrData = jsQR(pixels.data, drawW, drawH, { inversionAttempts: 'dontInvert' })?.data;
      }
      if (qrData) await handleDetectedCode(qrData);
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
async function handleDetectedCode(rawString: string) {
  if (scanSuccess.value || !props.isOpen) return;
  const ticket = currentTicket;
  parseError.value = '';
  try {
    const code = props.parseCode?.(rawString);
    if (props.parseCode && !code) throw Error('Invalid QR');
    const identity = props.parseCode ? null : await decodeCitizenQr(rawString);
    if (ticket !== currentTicket || !props.isOpen || scanSuccess.value) return;
    scanSuccess.value = true;
    playSuccessBeep();

    // Small delay so user sees visual green confirmation before closing
    setTimeout(() => {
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
      const code = jsQR(imgData.data, img.width, img.height);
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
function switchCamera() {
  startScanner();
}

function setCameraControls(track: MediaStreamTrack, controls: CameraControls) {
  const constraints = track.getConstraints();
  return track.applyConstraints({ ...constraints, advanced: [{ ...constraints.advanced?.[0], ...controls }] });
}

async function refocusCamera() {
  const track = mediaStream?.getVideoTracks()[0];
  if (!track || !canRefocus.value || refocusing.value || scanSuccess.value) return;
  const ticket = currentTicket;
  refocusing.value = true;
  try {
    await setCameraControls(track, { focusMode: 'single-shot' });
    if (ticket !== currentTicket) return;
    focusTimer = setTimeout(async () => {
      if (ticket !== currentTicket) return;
      const capabilities = track.getCapabilities() as CameraCapabilities;
      if (capabilities.focusMode?.includes('continuous')) {
        await setCameraControls(track, { focusMode: 'continuous' }).catch(() => {});
      }
      if (ticket === currentTicket) refocusing.value = false;
    }, 650);
  } catch {
    if (ticket === currentTicket) refocusing.value = false;
  }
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
  if (focusTimer) {
    clearTimeout(focusTimer);
    focusTimer = null;
  }
  if (mediaStream) {
    mediaStream.getTracks().forEach(t => t.stop());
    mediaStream = null;
  }
  if (videoRef.value) {
    videoRef.value.srcObject = null;
  }
  isStreaming.value = false;
  isLoading.value = false;
  torchOn.value = false;
  hasTorch.value = false;
  canRefocus.value = false;
  refocusing.value = false;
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
      if (activeMode.value === 'camera') {
        startScanner();
      } else {
        nextTick(() => {
          usbModeInput.value?.focus();
        });
      }
    } else {
      stopScanner();
    }
  },
  { immediate: true }
);

onBeforeUnmount(() => {
  stopScanner();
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
}

.scanner-video {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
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
