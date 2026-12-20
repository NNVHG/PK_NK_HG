<template>
  <div class="booking-grid">
    <div class="panel form-panel">
      <div class="panel-header">
        <div class="panel-title-wrap">
          <span class="panel-icon">📅</span>
          <div>
            <h2 class="panel-title">Thông tin lịch hẹn</h2>
            <p class="panel-subtitle">Điền thông tin và lựa chọn buổi khám phù hợp</p>
          </div>
        </div>
        <span class="step-badge">Trực tuyến</span>
      </div>

      <div class="panel-body">
        <div v-if="validationMessages.length || errorMessage" class="alert alert-error" role="alert">
          <span class="alert-icon">⚠️</span>
          <div v-if="validationMessages.length > 1">
            <strong>Vui lòng nhập hoặc kiểm tra lại các thông tin còn thiếu hoặc chưa hợp lệ:</strong>
            <ul class="alert-list">
              <li v-for="(msg, idx) in validationMessages" :key="idx">{{ msg }}</li>
            </ul>
          </div>
          <span v-else>{{ validationMessages[0] || errorMessage }}</span>
        </div>

        <div v-if="success" class="alert alert-success" role="status">
          <span class="alert-icon">✅</span>
          <div>
            <strong>Đặt lịch thành công!</strong>
            <p>Đã ghi nhận lịch hẹn cho <strong>{{ success.patientName }}</strong> vào <strong>{{ formatDate(success.appointmentDate) }}</strong> · <strong>{{ formatSessionLabel(success.slotTime) }}</strong>.</p>
            <div style="margin-top: 0.5rem;">
              <button type="button" class="button button-sm button-secondary" @click="$emit('success', success)">
                Xem trong danh sách lịch hẹn →
              </button>
            </div>
          </div>
        </div>

        <form novalidate @submit.prevent="submit">
          <div v-if="wards.length > 0" class="form-group" :class="{ 'has-error': !!fieldErrors.patientId }">
            <label for="booking-target" class="form-label">
              <span>Đặt lịch cho bệnh nhân <b class="req">*</b></span>
            </label>
            <select id="booking-target" v-model.number="selectedPatientId" :disabled="submitting || loadingProfiles" class="form-select" @change="clearFieldError('patientId')">
              <option v-if="patient" :value="patient.patientId">Bản thân: {{ patient.fullName }} ({{ patient.patientCode }})</option>
              <option v-for="w in wards" :key="w.wardPatientId" :value="w.wardPatientId">
                Trẻ: {{ w.fullName }} ({{ w.wardPatientCode }}) · {{ w.relationship }}
              </option>
            </select>
            <span v-if="fieldErrors.patientId" class="field-error" role="alert">{{ fieldErrors.patientId }}</span>
          </div>

          <div v-if="currentProfile" class="profile-preview-box">
            <span class="preview-icon">{{ currentProfile.isWard || currentProfile.isChild ? '👶' : '👤' }}</span>
            <div class="preview-content">
              <div class="preview-meta-row">
                <span class="preview-label">Hồ sơ khám:</span>
                <strong class="preview-name">{{ currentProfile.fullName }}</strong>
                <span class="code-badge">{{ currentProfile.code }}</span>
                <span v-if="currentProfile.isWard" class="ward-child-badge">👶 Trẻ em (&lt; 14 tuổi) · Giám hộ: {{ currentProfile.relationship }}</span>
                <span v-else-if="currentProfile.isChild" class="ward-child-badge">👶 Trẻ em (&lt; 14 tuổi)</span>
              </div>
              <div class="preview-details-grid">
                <span>SĐT liên hệ: <strong>{{ currentProfile.phone || 'Chưa cập nhật' }}</strong></span>
                <span>Ngày sinh: <strong>{{ currentProfile.dateOfBirth ? formatDate(currentProfile.dateOfBirth) : 'Chưa cập nhật' }}</strong></span>
                <span>Giới tính: <strong>{{ formatGender(currentProfile.gender) }}</strong></span>
              </div>
            </div>
          </div>
          <div v-else-if="!loadingProfiles" class="hint-box">
            <span>Chưa tìm thấy hồ sơ cá nhân. Liên hệ Lễ tân tại phòng khám để đối soát thông tin.</span>
          </div>

          <div class="form-group" :class="{ 'has-error': !!fieldErrors.appointmentDate }">
            <label for="appointment-date" class="form-label">
              <span>Ngày khám <b class="req">*</b></span>
            </label>
            <BookingDatePicker
              id="appointment-date-picker"
              v-model="appointmentDate"
              input-id="appointment-date"
              compact-label="Ngày khám"
              compact
              editable-month-year
              show-quick-days
              highlight-open
              :calendar-target="useAsideCalendar ? bookingCalendarPane : null"
              calendar-target-hint="Lịch ở bên phải"
              :min="minBookingDate"
              :max="bookingWindow.maxDate"
              :today="today"
              :disabled="submitting"
              required
              @update:model-value="clearFieldError('appointmentDate')"
            />
            <span v-if="fieldErrors.appointmentDate" class="field-error" role="alert">{{ fieldErrors.appointmentDate }}</span>
            <small>{{ BOOKING_DATE_LIMIT_NOTICE }}</small>
            <p v-if="isAfterHoursToday" class="after-hours-notice" role="status">
              🌙 {{ AFTER_HOURS_BOOKING_NOTICE }}
            </p>
          </div>

          <div id="appointment-slot-wrap" class="form-group" :class="{ 'has-error': !!fieldErrors.slotTime }">
            <label for="appointment-slot" class="form-label">
              <span>Buổi khám <b class="req">*</b></span>
            </label>
            <BookingTimeInput input-id="appointment-slot" v-model="slotTime" :slots="slots" :selected-date="appointmentDate" hide-past-slots :disabled="submitting || scheduleLoading" @update:model-value="clearFieldError('slotTime')" />
            <span v-if="fieldErrors.slotTime" class="field-error" role="alert">{{ fieldErrors.slotTime }}</span>
          </div>

          <div v-if="scheduleError" class="schedule-error-wrap" role="alert">
            <span>{{ scheduleError }}</span>
            <button type="button" class="button button-sm button-secondary" :disabled="submitting || scheduleLoading" @click="loadSchedule">
              Tải lại giờ
            </button>
          </div>

          <div class="form-group" :class="{ 'has-error': !!fieldErrors.notes }">
            <label for="appointment-notes" class="form-label">
              <span>Lý do khám bệnh <small class="text-muted">(không bắt buộc)</small></span>
            </label>
            <textarea
              id="appointment-notes"
              v-model.trim="notes"
              :disabled="submitting"
              rows="3"
              maxlength="500"
              placeholder="Ví dụ: Đau nhức răng hàm dưới, kiểm tra răng định kỳ, cạo vôi răng…"
              class="form-textarea"
              @input="clearFieldError('notes')"
            />
            <span v-if="fieldErrors.notes" class="field-error" role="alert">{{ fieldErrors.notes }}</span>
            <span class="char-count">{{ notes.length }}/500 ký tự</span>
          </div>

          <div class="form-actions">
            <button type="submit" class="button button-primary button-lg" :disabled="submitting || loadingProfiles || !selectedPatientId">
              <span v-if="submitting" class="spin-icon">⏳</span>
              <span>{{ submitting ? 'Đang đặt lịch…' : 'Xác nhận đặt lịch hẹn' }}</span>
            </button>
          </div>
        </form>
      </div>
    </div>

    <aside class="booking-aside">
      <div class="panel summary-card">
        <h3 class="aside-title">Tóm tắt lịch hẹn</h3>
        <p class="aside-subtitle">Thông tin dự kiến gửi tới phòng khám</p>

        <div class="summary-list">
          <div class="summary-item">
            <span class="item-label">Bệnh nhân</span>
            <span class="item-val">{{ currentProfile?.fullName || 'Chưa xác định' }}</span>
          </div>
          <div class="summary-item">
            <span class="item-label">Ngày khám</span>
            <span class="item-val">{{ appointmentDate ? formatDate(appointmentDate) : 'Chưa chọn ngày' }}</span>
          </div>
          <div class="summary-item">
            <span class="item-label">Buổi khám</span>
            <span class="item-val highlight">{{ formatSessionLabel(slotTime) }}</span>
          </div>
        </div>
      </div>

      <div class="panel notice-card">
        <div class="notice-header">
          <span class="notice-icon">ℹ️</span>
          <h4>Lưu ý trước khi đến khám</h4>
        </div>
        <ul class="notice-list">
          <li v-if="currentProfile?.isWard || currentProfile?.isChild">
            Trẻ dưới 14 tuổi <strong>không cần CCCD riêng</strong>; người giám hộ vui lòng đi cùng và mang <strong>CCCD / Hộ chiếu</strong> để đối chiếu tại quầy.
          </li>
          <li v-else>Vui lòng mang theo <strong>CCCD / Hộ chiếu</strong> để nhân viên đối soát hồ sơ tại quầy.</li>
          <li>Đến trước giờ hẹn <strong>10–15 phút</strong> để đo sinh hiệu và kiểm tra tiền sử dị ứng thuốc.</li>
          <li>Bạn có thể tự đổi hoặc hủy lịch trực tuyến tối thiểu trước <strong>2 giờ</strong>.</li>
        </ul>
      </div>
      <div v-if="useAsideCalendar" ref="bookingCalendarPane" class="booking-calendar-pane"></div>
    </aside>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, onUnmounted, reactive, ref, watch } from 'vue';
import { useRoute } from 'vue-router';
import axios from 'axios';
import { appointmentsService, type AppointmentResponse } from '@/services/appointments';
import { patientsService, type PatientSummary } from '@/services/patients';
import { patientGuardiansService, type WardSummary } from '@/services/patientGuardians';
import { isUnderFourteen } from '@/utils/patientAge';
import { useBookingSchedule } from '@/composables/useBookingSchedule';
import {
  AFTER_HOURS_BOOKING_NOTICE,
  BOOKING_DATE_LIMIT_NOTICE,
  getVietnamNow,
  resolveBookingDateWindow,
  validateAppointmentDateChoice,
  validateAppointmentSlotChoice
} from '@/utils/bookingWindow';
import BookingTimeInput from '@/components/BookingTimeInput.vue';
import BookingDatePicker from '@/components/BookingDatePicker.vue';
import { formatViDateFromIso } from '@/utils/formatters';

const route = useRoute();

const emit = defineEmits<{
  (e: 'success', appointment: AppointmentResponse): void;
}>();

const patient = ref<PatientSummary | null>(null);
const wards = ref<WardSummary[]>([]);
const selectedPatientId = ref<number>(0);
const appointmentDate = ref('');
const slotTime = ref('');
const notes = ref('');
const loadingProfiles = ref(true);
const submitting = ref(false);
const errorMessage = ref('');
type PatientBookingField = 'patientId' | 'appointmentDate' | 'slotTime' | 'notes';
const fieldErrors = reactive<Partial<Record<PatientBookingField, string>>>({});
const validationMessages = computed(() => Object.values(fieldErrors).filter((msg): msg is string => Boolean(msg)));
const success = ref<AppointmentResponse | null>(null);
const nowTick = ref(0);
const bookingCalendarPane = ref<HTMLElement | null>(null);
const useAsideCalendar = ref(false);
let asideCalendarMedia: MediaQueryList | undefined;
let nowTimer: ReturnType<typeof setInterval> | null = null;
let version = 0;

function syncAsideCalendar() {
  useAsideCalendar.value = asideCalendarMedia?.matches ?? false;
}

const today = computed(() => {
  void nowTick.value;
  return getVietnamNow().date;
});

const currentProfile = computed(() => {
  if (patient.value && selectedPatientId.value === patient.value.patientId) {
    return {
      fullName: patient.value.fullName,
      code: patient.value.patientCode,
      phone: patient.value.phone,
      dateOfBirth: patient.value.dateOfBirth,
      gender: patient.value.gender,
      isWard: false,
      relationship: '',
      isChild: isUnderFourteen(patient.value.dateOfBirth)
    };
  }
  const ward = wards.value.find(w => w.wardPatientId === selectedPatientId.value);
  if (ward) {
    return {
      fullName: ward.fullName,
      code: ward.wardPatientCode,
      phone: ward.phone || patient.value?.phone || '',
      dateOfBirth: ward.dateOfBirth,
      gender: ward.gender,
      isWard: true,
      relationship: ward.relationship,
      isChild: true
    };
  }
  return null;
});

function formatGender(gender: string | null): string {
  if (gender === 'Male') return 'Nam';
  if (gender === 'Female') return 'Nữ';
  if (gender === 'Other') return 'Khác';
  return 'Chưa cập nhật';
}

const { slots, revision: scheduleRevision, loading: scheduleLoading, error: scheduleError, load: loadSchedule } = useBookingSchedule();

const bookingWindow = computed(() => {
  void nowTick.value;
  return resolveBookingDateWindow(today.value, slots.value, getVietnamNow());
});
const minBookingDate = computed(() => bookingWindow.value.minDate);
const isAfterHoursToday = computed(() => bookingWindow.value.isAfterHours);

watch(
  [minBookingDate, slots],
  ([minDate, currentSlots]) => {
    if (!currentSlots.length) return;
    if (!appointmentDate.value || appointmentDate.value < minDate) {
      appointmentDate.value = minDate;
      slotTime.value = '';
    }
  },
  { immediate: true }
);

onMounted(async () => {
  if (typeof window !== 'undefined') {
    nowTimer = setInterval(() => { nowTick.value++; }, 30_000);
    asideCalendarMedia = window.matchMedia?.('(min-width: 861px)');
    syncAsideCalendar();
    asideCalendarMedia?.addEventListener('change', syncAsideCalendar);
  }
  const serviceParam = typeof route?.query?.service === 'string' ? route.query.service.trim() : '';
  if (serviceParam && !notes.value) {
    notes.value = `Tư vấn ${serviceParam}`.slice(0, 500);
  }
  const ticket = version;
  try {
    const [pResult, wResult] = await Promise.allSettled([
      patientsService.getMyPatient(),
      patientGuardiansService.getMyWards()
    ]);
    if (ticket !== version) return;
    if (pResult.status === 'fulfilled') {
      patient.value = pResult.value;
      selectedPatientId.value = pResult.value.patientId;
    }
    if (wResult.status === 'fulfilled') {
      wards.value = wResult.value;
      if (!selectedPatientId.value && wResult.value.length > 0) {
        selectedPatientId.value = wResult.value[0].wardPatientId;
      }
    }
    if (!patient.value && wards.value.length === 0) {
      errorMessage.value = 'Không thể tải hồ sơ của bạn. Hãy đăng nhập lại hoặc thử sau.';
    }
  } catch {
    if (ticket === version) errorMessage.value = 'Không thể tải hồ sơ của bạn. Hãy đăng nhập lại hoặc thử sau.';
  } finally {
    if (ticket === version) loadingProfiles.value = false;
  }
});

function clearFieldError(field: PatientBookingField) {
  delete fieldErrors[field];
  if (!Object.keys(fieldErrors).length) errorMessage.value = '';
}

function clearFieldErrors() {
  for (const key of Object.keys(fieldErrors) as PatientBookingField[]) {
    delete fieldErrors[key];
  }
}

function focusFirstInvalidField(field: PatientBookingField | undefined) {
  if (typeof document === 'undefined' || !field) return;
  const selectorMap: Record<PatientBookingField, string> = {
    patientId: '#booking-target',
    appointmentDate: '#appointment-date',
    slotTime: '#appointment-slot-wrap .session-card:not(:disabled)',
    notes: '#appointment-notes'
  };
  const el = document.querySelector<HTMLElement>(selectorMap[field]);
  if (!el) return;
  el.scrollIntoView?.({ behavior: 'smooth', block: 'center' });
  el.focus?.({ preventScroll: true });
}

async function submit() {
  if (submitting.value || loadingProfiles.value || scheduleLoading.value || !scheduleRevision.value) return;
  errorMessage.value = '';
  success.value = null;
  clearFieldErrors();

  const errors: Partial<Record<PatientBookingField, string>> = {};
  if (!selectedPatientId.value) {
    errors.patientId = 'Vui lòng chọn hồ sơ bệnh nhân đặt lịch.';
  }
  const dateError = validateAppointmentDateChoice(appointmentDate.value, bookingWindow.value);
  if (dateError) errors.appointmentDate = dateError;
  const slotError = validateAppointmentSlotChoice(slotTime.value);
  if (slotError) errors.slotTime = slotError;
  if (notes.value.length > 500) {
    errors.notes = 'Lý do khám bệnh không được vượt quá 500 ký tự.';
  }

  const invalidKeys = Object.keys(errors) as PatientBookingField[];
  if (invalidKeys.length > 0) {
    Object.assign(fieldErrors, errors);
    const messages = invalidKeys.map((k) => errors[k]).filter((m): m is string => Boolean(m));
    errorMessage.value = messages.join(' ');
    focusFirstInvalidField(invalidKeys[0]);
    return;
  }

  submitting.value = true;
  const ticket = version;
  try {
    const result = await appointmentsService.create({
      patientId: selectedPatientId.value,
      appointmentDate: appointmentDate.value,
      slotTime: `${slotTime.value}:00`,
      notes: notes.value || null,
      expectedScheduleRevision: scheduleRevision.value
    });
    if (ticket !== version) return;
    success.value = result;
    notes.value = '';
    emit('success', result);
  } catch (error) {
    if (ticket !== version) return;
    const response = axios.isAxiosError(error) ? error.response?.data : null;
    if (response?.code === 'APP_SCHEDULE') await loadSchedule();
    if (ticket !== version) return;
    errorMessage.value = response?.message
      ?? response?.errors?.[0]?.message
      ?? 'Không thể đặt lịch. Khung giờ có thể đã đầy hoặc thông tin không hợp lệ.';
  } finally {
    if (ticket === version) submitting.value = false;
  }
}

function formatDate(value: string): string {
  return formatViDateFromIso(value, '');
}

function formatSessionLabel(slot?: string | null): string {
  if (!slot) return 'Chưa chọn buổi';
  return slot.slice(0, 5) < '12:00' ? 'Buổi sáng' : 'Buổi chiều';
}

onUnmounted(() => {
  version++;
  asideCalendarMedia?.removeEventListener('change', syncAsideCalendar);
  if (nowTimer) { clearInterval(nowTimer); nowTimer = null; }
  patient.value = null;
  wards.value = [];
  notes.value = '';
  success.value = null;
});
</script>

<style scoped>
.booking-grid {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 340px;
  gap: 1.5rem;
}

@media (max-width: 860px) {
  .booking-grid {
    grid-template-columns: minmax(0, 1fr);
  }
}

.panel {
  background: #ffffff;
  border-radius: 12px;
  border: 1px solid #e2e8f0;
}

.form-panel {
  padding: 1.5rem;
}

.panel-header {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  margin-bottom: 1.25rem;
  border-bottom: 1px solid #f1f5f9;
  padding-bottom: 0.85rem;
}

.panel-title-wrap {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}

.panel-icon {
  font-size: 1.5rem;
}

.panel-title {
  font-size: 1.15rem;
  font-weight: 800;
  color: #0f172a;
  margin: 0 0 0.15rem 0;
}

.panel-subtitle {
  font-size: 0.825rem;
  color: #64748b;
  margin: 0;
}

.step-badge {
  background: #e0f2fe;
  color: #0369a1;
  font-size: 0.75rem;
  font-weight: 800;
  padding: 0.2rem 0.5rem;
  border-radius: 4px;
}

.form-group {
  margin-bottom: 1rem;
}

.form-label {
  display: flex;
  align-items: center;
  gap: 0.35rem;
  font-size: 0.85rem;
  font-weight: 750;
  color: #334155;
  margin-bottom: 0.35rem;
}

.req { color: #dc2626; }
.label-hint { color: #64748b; font-weight: normal; font-size: 0.75rem; }

.form-input, .form-select, .form-textarea {
  width: 100%;
  padding: 0.6rem 0.85rem;
  border: 1px solid #cbd5e1;
  border-radius: 8px;
  font-size: 0.9rem;
  color: #0f172a;
  background: #ffffff;
  box-sizing: border-box;
}

.form-input:focus, .form-select:focus, .form-textarea:focus {
  outline: none;
  border-color: #0284c7;
  box-shadow: 0 0 0 3px rgba(2, 132, 199, 0.12);
}

.fields-row {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 1rem;
}

@media (max-width: 520px) {
  .fields-row { grid-template-columns: 1fr; }
}

.profile-preview-box {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  background: #f0f9ff;
  border: 1px solid #bae6fd;
  padding: 0.65rem 0.85rem;
  border-radius: 8px;
  margin-bottom: 1rem;
}

.preview-label { font-size: 0.8rem; color: #0369a1; margin-right: 0.35rem; }
.preview-name { font-size: 0.925rem; color: #0c4a6e; margin-right: 0.5rem; }
.code-badge {
  font-size: 0.75rem;
  font-family: monospace;
  background: #e0f2fe;
  color: #0369a1;
  padding: 0.1rem 0.4rem;
  border-radius: 4px;
}

.preview-meta-row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.35rem;
}

.preview-content {
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
  min-width: 0;
}

.preview-details-grid {
  display: flex;
  flex-wrap: wrap;
  gap: 0.35rem 0.9rem;
  font-size: 0.8rem;
  color: #475569;
}

.preview-details-grid strong {
  color: #0f2d59;
}

.ward-child-badge {
  display: inline-flex;
  align-items: center;
  padding: 0.12rem 0.5rem;
  border-radius: 999px;
  background: #dbeafe;
  color: #1e40af;
  font-size: 0.75rem;
  font-weight: 700;
}

.hint-box {
  background: #fffbeb;
  border: 1px solid #fef3c7;
  color: #92400e;
  padding: 0.65rem 0.85rem;
  border-radius: 8px;
  font-size: 0.825rem;
  margin-bottom: 1rem;
}

.char-count {
  display: block;
  text-align: right;
  font-size: 0.75rem;
  color: #94a3b8;
  margin-top: 0.25rem;
}

.schedule-error-wrap {
  background: #fef2f2;
  color: #991b1b;
  border: 1px solid #fecaca;
  padding: 0.5rem 0.75rem;
  border-radius: 6px;
  font-size: 0.825rem;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
  margin-bottom: 1rem;
}

.after-hours-notice {
  margin: 0.55rem 0 0;
  font-size: 0.86rem;
  font-weight: 650;
  line-height: 1.45;
  color: #9a3412;
  background: #fff7ed;
  border: 1.5px solid #fdba74;
  border-radius: 10px;
  padding: 0.65rem 0.85rem;
}

.button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 0.4rem;
  padding: 0.55rem 1.15rem;
  border-radius: 8px;
  font-size: 0.875rem;
  font-weight: 750;
  cursor: pointer;
  border: 1px solid transparent;
  text-decoration: none;
  transition: all 0.15s ease;
}

.button-primary {
  background: #0284c7;
  color: #ffffff;
  box-shadow: 0 1px 3px rgba(2, 132, 199, 0.25);
}
.button-primary:hover:not(:disabled) {
  background: #0369a1;
}

.button-secondary {
  background: #ffffff;
  color: #334155;
  border-color: #cbd5e1;
}
.button-secondary:hover:not(:disabled) {
  background: #f8fafc;
  border-color: #94a3b8;
}

.button-sm {
  padding: 0.35rem 0.75rem;
  font-size: 0.8rem;
}
.button-lg {
  padding: 0.75rem 1.5rem;
  font-size: 1rem;
}

.button:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.form-group.has-error .form-input,
.form-group.has-error .form-select,
.form-group.has-error .form-textarea,
.form-group.has-error :deep(.bdp-display-trigger) {
  border-color: #dc2626;
  background: #fffafa;
}

.form-group.has-error :deep(.session-card:not(.selected)) {
  border-color: #fca5a5;
  background: #fffafa;
}

.field-error {
  display: block;
  margin-top: 0.35rem;
  font-size: 0.82rem;
  font-weight: 650;
  color: #b91c1c;
}

.alert-list {
  margin: 0.35rem 0 0;
  padding-left: 1.15rem;
}

.alert {
  display: flex;
  align-items: flex-start;
  gap: 0.75rem;
  padding: 0.85rem 1rem;
  border-radius: 8px;
  font-size: 0.875rem;
  line-height: 1.45;
  margin-bottom: 1rem;
}
.alert-success { background: #ecfdf5; color: #065f46; border: 1px solid #a7f3d0; }
.alert-error { background: #fef2f2; color: #991b1b; border: 1px solid #fecaca; }
.alert-icon { font-size: 1.15rem; flex-shrink: 0; }

.booking-aside {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}

.booking-calendar-pane {
  position: sticky;
  inset-block-start: .75rem;
  max-block-size: calc(90dvh - 8rem);
  overflow-y: auto;
}

.booking-calendar-pane :deep(.bdp-calendar-panel--inline) {
  box-sizing: border-box;
  width: 100%;
}

.summary-card, .notice-card {
  padding: 1.15rem;
}

.aside-title {
  font-size: 1rem;
  font-weight: 800;
  color: #0f172a;
  margin: 0 0 0.15rem 0;
}

.aside-subtitle {
  font-size: 0.785rem;
  color: #64748b;
  margin: 0 0 0.85rem 0;
}

.summary-list {
  display: flex;
  flex-direction: column;
  gap: 0.65rem;
}

.summary-item {
  display: flex;
  justify-content: space-between;
  align-items: center;
  font-size: 0.85rem;
  padding-bottom: 0.5rem;
  border-bottom: 1px dashed #e2e8f0;
}

.summary-item:last-child { border-bottom: none; }
.item-label { color: #64748b; }
.item-val { font-weight: 750; color: #0f172a; }
.item-val.highlight { color: #0284c7; }

.notice-header {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  margin-bottom: 0.65rem;
}

.notice-header h4 {
  font-size: 0.9rem;
  font-weight: 800;
  margin: 0;
  color: #0f172a;
}

.notice-list {
  margin: 0;
  padding-left: 1.15rem;
  font-size: 0.825rem;
  color: #475569;
  line-height: 1.5;
  display: flex;
  flex-direction: column;
  gap: 0.4rem;
}
</style>
