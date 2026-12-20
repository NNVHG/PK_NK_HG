<template>
  <div class="booking-page">
    <header v-if="!auth.isAuthenticated" class="booking-header">
      <div class="header-inner">
        <RouterLink to="/" class="brand-link" aria-label="Nha khoa Hoàng Gia - Trang chủ">
          <img src="/logo-ngang.svg" alt="Nha khoa Hoàng Gia" class="brand-logo" width="158" height="42" />
        </RouterLink>
        <nav class="header-actions" aria-label="Điều hướng công khai">
          <RouterLink to="/" class="header-link">Trang chủ</RouterLink>
          <RouterLink to="/login" class="login-link">Đăng nhập</RouterLink>
        </nav>
      </div>
    </header>

    <section class="booking-content" aria-labelledby="booking-title">
      <div class="intro">
        <RouterLink to="/" class="back-link">← Về trang chủ</RouterLink>
        <p class="eyebrow">Nha khoa Hoàng Gia</p>
        <h1 id="booking-title">Đặt lịch khám</h1>
        <p class="intro-copy">Chọn ngày và nhập giờ mong muốn, hoặc dùng một giờ gợi ý. Không cần đăng nhập hoặc mã OTP để gửi yêu cầu.</p>
      </div>

      <div class="booking-layout">
        <div class="form-card">
          <div class="card-heading">
            <div><p class="card-kicker">Yêu cầu khám</p><h2>Thông tin đặt lịch</h2></div>
            <span class="step-label">Trực tuyến</span>
          </div>

          <div class="card-body">
            <p class="status-message" :class="{ 'status-visible': receipt }" role="status" aria-live="polite">{{ receiptMessage }}</p>
            <div v-if="(!catalog || receipt) && error" class="alert-message" role="alert">
              <p class="alert-single">{{ error }}</p>
            </div>
            <p v-if="profilesError" class="alert-message" role="alert">{{profilesError}}</p>
            <p v-if="busy && !catalog" class="loading-message" role="status">Đang tải khung hẹn…</p>
            <button v-if="!catalog" class="secondary-button" type="button" :disabled="busy" @click="load">Tải lại khung hẹn</button>

            <form v-if="catalog&&!receipt" novalidate @submit.prevent="submit()">
              <fieldset :disabled="busy||!!retryBody">
                <legend class="sr-only">Thông tin đặt lịch</legend>
                <p v-if="patient" class="patient-notice">Đặt lịch cho tài khoản cá nhân: <strong>{{patient.fullName}}</strong> · {{patient.patientCode}} · <RouterLink to="/patient/appointments/mine?tab=book" class="portal-inline-link">Mở cổng lịch hẹn cá nhân</RouterLink></p>
                <div class="field-grid">
                  <label class="field field-wide" :class="{ 'has-error': !!fieldErrors.fullName }">
                    <span>Họ và tên <span class="required" aria-hidden="true">*</span></span>
                    <input
                      id="guest-full-name"
                      v-model="form.fullName"
                      :readonly="patientId>0"
                      maxlength="100"
                      autocomplete="name"
                      required
                      :aria-invalid="fieldErrors.fullName ? 'true' : undefined"
                      @input="onGuestNameInput"
                      @blur="onGuestNameBlur"
                    />
                    <span v-if="fieldErrors.fullName" class="field-error" role="alert">{{ fieldErrors.fullName }}</span>
                  </label>

                  <label class="field" :class="{ 'has-error': !!fieldErrors.phone }">
                    <span>{{ isChild ? 'Số điện thoại người giám hộ' : 'Số điện thoại liên hệ' }} <span class="required" aria-hidden="true">*</span></span>
                    <input
                      id="guest-phone"
                      v-model="form.phone"
                      type="tel"
                      inputmode="numeric"
                      maxlength="10"
                      autocomplete="tel"
                      required
                      :aria-invalid="fieldErrors.phone ? 'true' : undefined"
                      @input="clearFieldError('phone')"
                    />
                    <span v-if="fieldErrors.phone" class="field-error" role="alert">{{ fieldErrors.phone }}</span>
                    <span class="field-hint">{{ isChild ? 'Dùng để đối chiếu và liên kết tài khoản người giám hộ tại quầy.' : 'Phòng khám dùng số này để liên hệ khi cần.' }}</span>
                  </label>

                  <label class="field" :class="{ 'has-error': !!fieldErrors.gender }">
                    <span>Giới tính <span class="required" aria-hidden="true">*</span></span>
                    <select
                      id="guest-gender"
                      v-model="form.gender"
                      required
                      :aria-invalid="fieldErrors.gender ? 'true' : undefined"
                      @change="clearFieldError('gender')"
                    >
                      <option value="">Chọn giới tính</option>
                      <option value="Male">Nam</option>
                      <option value="Female">Nữ</option>
                      <option value="Other">Khác</option>
                    </select>
                    <span v-if="fieldErrors.gender" class="field-error" role="alert">{{ fieldErrors.gender }}</span>
                  </label>

                  <div class="field field-wide" :class="{ 'has-error': !!fieldErrors.dateOfBirth }">
                    <label for="guest-dob">Ngày sinh <span class="required" aria-hidden="true">*</span></label>
                    <BookingDatePicker
                      v-model="form.dateOfBirth"
                      input-id="guest-dob"
                      compact-label="Ngày sinh"
                      compact
                      editable-month-year
                      birth-date
                      :min="minBirthDate"
                      :max="catalog.today"
                      :today="catalog.today"
                      :calendar-target="calendarTarget"
                      calendar-target-hint="Lịch ở bên phải"
                      highlight-open
                      :disabled="busy || !!retryBody || patientId > 0"
                      required
                      @update:model-value="onBirthDateInput"
                    />
                    <span v-if="fieldErrors.dateOfBirth" class="field-error" role="alert">{{ fieldErrors.dateOfBirth }}</span>
                  </div>

                  <label class="field field-wide" :class="{ 'has-error': !!fieldErrors.email }">
                    <span>Email <span class="optional">(không bắt buộc)</span></span>
                    <input
                      id="guest-email"
                      v-model="form.email"
                      type="email"
                      maxlength="100"
                      autocomplete="email"
                      :aria-invalid="fieldErrors.email ? 'true' : undefined"
                      @input="clearFieldError('email')"
                    />
                    <span v-if="fieldErrors.email" class="field-error" role="alert">{{ fieldErrors.email }}</span>
                  </label>
                </div>

                <div v-if="isChild" class="guardian-section">
                  <div class="child-badge-notice">
                    <span class="child-badge-pill">👶 <strong>Đối tượng: Trẻ em (&lt; 14 tuổi) — Không yêu cầu CCCD của trẻ</strong></span>
                    <p class="field-hint">Theo quy định (§1.6), trẻ dưới 14 tuổi không có tài khoản riêng và không yêu cầu CCCD. Vui lòng cung cấp thông tin người giám hộ đi cùng để đối chiếu tại quầy.</p>
                  </div>
                  <div class="field-grid">
                    <label class="field" :class="{ 'has-error': !!fieldErrors.guardianFullName }">
                      <span>Họ tên người giám hộ <span class="required" aria-hidden="true">*</span></span>
                      <input
                        id="guest-guardian-name"
                        v-model="guardianForm.fullName"
                        maxlength="100"
                        placeholder="Họ tên cha/mẹ/người giám hộ"
                        :required="isChild"
                        :aria-invalid="fieldErrors.guardianFullName ? 'true' : undefined"
                        @input="onGuardianNameInput"
                        @blur="onGuardianNameBlur"
                      />
                      <span v-if="fieldErrors.guardianFullName" class="field-error" role="alert">{{ fieldErrors.guardianFullName }}</span>
                    </label>
                    <label class="field"><span>Quan hệ với trẻ <span class="required" aria-hidden="true">*</span></span><select v-model="guardianForm.relationship" :required="isChild"><option value="Bố/Mẹ">Bố/Mẹ</option><option value="Ông/Bà">Ông/Bà</option><option value="Người giám hộ hợp pháp">Người giám hộ hợp pháp</option></select></label>
                  </div>
                </div>

                <div class="section-divider"></div>
                <div class="section-heading"><div><p class="card-kicker">Thời gian phù hợp</p><h3>Chọn lịch khám</h3></div></div>
                <div class="field-grid">
                  <div class="field field-wide" :class="{ 'has-error': !!fieldErrors.appointmentDate }">
                    <label for="guest-appointment-date" class="field-label">Ngày khám <span class="required" aria-hidden="true">*</span></label>
                    <BookingDatePicker
                      v-model="form.appointmentDate"
                      input-id="guest-appointment-date"
                      compact-label="Ngày khám"
                      compact
                      editable-month-year
                      show-quick-days
                      :min="minBookingDate"
                      :max="bookingWindow.maxDate"
                      :today="catalog.today"
                      :calendar-target="calendarTarget"
                      calendar-target-hint="Lịch ở bên phải"
                      highlight-open
                      :disabled="busy || !!retryBody"
                      required
                      @input="onDateInput"
                    />
                    <span v-if="fieldErrors.appointmentDate" class="field-error" role="alert">{{ fieldErrors.appointmentDate }}</span>
                    <small>{{ BOOKING_DATE_LIMIT_NOTICE }}</small>
                    <p v-if="isAfterHoursToday" class="after-hours-notice" role="status">
                      🌙 {{ AFTER_HOURS_BOOKING_NOTICE }}
                    </p>
                  </div>

                  <div class="field field-wide slot-field-wrap" :class="{ 'has-error': !!fieldErrors.slot }">
                    <span class="field-label">Buổi khám <span class="required" aria-hidden="true">*</span></span>
                    <div class="session-grid" role="radiogroup" aria-label="Chọn buổi khám">
                      <button
                        id="guest-session-morning"
                        type="button"
                        role="radio"
                        class="session-card"
                        :class="{ selected: selectedSession === 'morning' }"
                        :aria-checked="selectedSession === 'morning'"
                        :disabled="busy || !!retryBody || !morningSlots.length"
                        @click="pickSession('morning')"
                      >
                        <span class="session-icon" aria-hidden="true">🌤️</span>
                        <span class="session-info">
                          <strong class="session-title">Buổi sáng</strong>
                          <span class="session-window">{{ morningRangeLabel }}</span>
                        </span>
                        <span v-if="selectedSession === 'morning'" class="session-check" aria-hidden="true">✓</span>
                      </button>

                      <button
                        id="guest-session-afternoon"
                        type="button"
                        role="radio"
                        class="session-card"
                        :class="{ selected: selectedSession === 'afternoon' }"
                        :aria-checked="selectedSession === 'afternoon'"
                        :disabled="busy || !!retryBody || !afternoonSlots.length"
                        @click="pickSession('afternoon')"
                      >
                        <span class="session-icon" aria-hidden="true">🌇</span>
                        <span class="session-info">
                          <strong class="session-title">Buổi chiều</strong>
                          <span class="session-window">{{ afternoonRangeLabel }}</span>
                        </span>
                        <span v-if="selectedSession === 'afternoon'" class="session-check" aria-hidden="true">✓</span>
                      </button>
                    </div>
                    <span v-if="fieldErrors.slot" class="field-error" role="alert">{{ fieldErrors.slot }}</span>
                    <p v-if="!morningSlots.length && !afternoonSlots.length" class="slot-empty-hint">
                      {{ AFTER_HOURS_BOOKING_NOTICE }}
                    </p>
                    <p v-else-if="!morningSlots.length" class="slot-empty-hint">
                      Buổi sáng hôm nay đã hết giờ nhận lịch trực tuyến; vui lòng chọn Buổi chiều hoặc ngày khác.
                    </p>
                  </div>

                  <label class="field field-wide" :class="{ 'has-error': !!fieldErrors.notes }">
                    <span>Nội dung đặt lịch <span class="optional">(không bắt buộc)</span></span>
                    <textarea
                      id="guest-notes"
                      v-model="form.notes"
                      maxlength="500"
                      rows="3"
                      placeholder="Bạn có thể ghi chú thêm cho phòng khám"
                      :aria-invalid="fieldErrors.notes ? 'true' : undefined"
                      @input="clearFieldError('notes')"
                    />
                    <span v-if="fieldErrors.notes" class="field-error" role="alert">{{ fieldErrors.notes }}</span>
                  </label>
                </div>
              </fieldset>

              <div class="form-footer" :class="{ 'has-error': !!fieldErrors.confirmed }">
                <label class="consent">
                  <input
                    id="guest-confirmed"
                    v-model="confirmed"
                    type="checkbox"
                    :disabled="busy||!!retryBody"
                    required
                    :aria-invalid="fieldErrors.confirmed ? 'true' : undefined"
                    @change="clearFieldError('confirmed')"
                  />
                  <span>Tôi đã kiểm tra thông tin và đồng ý gửi yêu cầu</span>
                </label>
                <span v-if="fieldErrors.confirmed" class="field-error consent-error" role="alert">{{ fieldErrors.confirmed }}</span>
                <button v-if="!retryBody" class="primary-button" :disabled="busy">{{busy?'Đang gửi…':'Gửi yêu cầu đặt lịch'}}</button>
                <button v-if="retryBody" class="primary-button" type="button" :disabled="busy" @click="submit">Gửi lại cùng yêu cầu để đối chiếu kết quả</button>
                <div v-if="validationMessages.length || error" class="alert-message submit-alert" role="alert">
                  <template v-if="validationMessages.length > 1">
                    <p class="alert-title">Vui lòng nhập hoặc kiểm tra lại các thông tin còn thiếu hoặc chưa hợp lệ:</p>
                    <ul class="alert-list">
                      <li v-for="(msg, idx) in validationMessages" :key="idx">{{ msg }}</li>
                    </ul>
                  </template>
                  <p v-else class="alert-single">{{ validationMessages[0] || error }}</p>
                </div>
              </div>
            </form>

            <div v-if="receipt" class="receipt-card">
              <p class="receipt-label">Mã tiếp nhận</p><p class="receipt-code">{{receipt.requestId}}</p>
              <p v-if="lastSubmittedIsChild" class="receipt-child-note">👶 Yêu cầu dành cho trẻ dưới 14 tuổi (không tạo tài khoản riêng, không cần CCCD của trẻ). Khi đến khám, người giám hộ vui lòng mang CCCD hoặc hộ chiếu để đối chiếu và liên kết giám hộ tại quầy.</p>
              <RouterLink to="/" class="secondary-link">Về trang chủ</RouterLink>
            </div>
          </div>
        </div>

        <aside class="booking-aside" aria-label="Thông tin lịch hẹn">
          <div v-if="catalog&&!receipt" class="summary-card">
            <h2>Tóm tắt lịch hẹn</h2>
            <p>Kiểm tra lại trước khi gửi yêu cầu.</p>
            <dl>
              <div><dt>Ngày khám</dt><dd>{{form.appointmentDate ? form.appointmentDate.split('-').reverse().join('/') : 'Chưa chọn'}}</dd></div>
              <div><dt>Buổi khám</dt><dd>{{formatSessionLabel(form.slot)}}</dd></div>
              <div v-if="isChild"><dt>Đối tượng</dt><dd><span class="child-summary-tag">👶 Trẻ em (&lt; 14 tuổi)</span></dd></div>
              <div v-if="isChild"><dt>Người giám hộ</dt><dd>{{ guardianForm.fullName.trim() ? `${guardianForm.fullName.trim()} (${guardianForm.relationship})` : guardianForm.relationship }}</dd></div>
            </dl>
          </div>
          <div class="info-card">
            <span class="info-icon" aria-hidden="true">i</span>
            <div><h2>Trước khi đến khám</h2><p>Lịch hẹn hợp lệ được đưa trực tiếp vào <strong>Lịch Hẹn Chờ Đến</strong> của phòng khám. Phòng khám sẽ sắp xếp nha sĩ phù hợp.</p><p v-if="isChild || lastSubmittedIsChild">Trẻ dưới 14 tuổi không cần CCCD riêng; người giám hộ vui lòng đi cùng và mang CCCD hoặc hộ chiếu để đối chiếu tại quầy.</p><p v-else>Khi đến, vui lòng mang CCCD hoặc hộ chiếu để đối chiếu thông tin (hoặc tạo hồ sơ/tài khoản nếu khám lần đầu) và nhận số thứ tự.</p></div>
          </div>
          <div v-if="catalog && !receipt && useAsideCalendar" ref="bookingCalendarPane" class="booking-calendar-pane"></div>
        </aside>
      </div>
    </section>
  </div>
</template>
<script setup lang="ts">
import {computed,onMounted,onUnmounted,reactive,ref,watch} from 'vue';
import {isAxiosError} from 'axios';
import {useAuthStore} from '@/stores/auth';
import {patientsService,type PatientSummary} from '@/services/patients';
import {bookingRequestsService,type BookingCatalog,type BookingIntent,type BookingSubmission,type BookingReceipt} from '@/services/bookingRequests';
import {isUnderFourteen} from '@/utils/patientAge';
import {capitalizeVietnameseName} from '@/utils/vietnameseName';
import {
  AFTER_HOURS_BOOKING_NOTICE,
  BOOKING_DATE_LIMIT_NOTICE,
  getVietnamNow,
  isValidIsoDay,
  resolveBookingDateWindow,
  validateAppointmentDateChoice,
  validateAppointmentSlotChoice
} from '@/utils/bookingWindow';
import BookingDatePicker from '@/components/BookingDatePicker.vue';

const preselectedService = typeof window !== 'undefined'
  ? new URLSearchParams(window.location.search).get('service')?.trim() || ''
  : '';

const auth=useAuthStore(),catalog=ref<BookingCatalog|null>(null),patient=ref<PatientSummary|null>(null),patientId=ref(0),profilesError=ref('');
const form=reactive({fullName:'',phone:'',dateOfBirth:'',gender:'',email:'',appointmentDate:'',slot:'',notes:''});
const guardianForm=reactive({fullName:'',relationship:'Bố/Mẹ'});
const isChild=computed(()=>!!form.dateOfBirth&&isUnderFourteen(form.dateOfBirth,catalog.value?.today));
const bookingCalendarPane = ref<HTMLElement | null>(null);
const useAsideCalendar = ref(false);
const calendarTarget = computed(() => useAsideCalendar.value ? bookingCalendarPane.value : null);
let asideCalendarMedia: MediaQueryList | undefined;

function syncAsideCalendar() {
  useAsideCalendar.value = asideCalendarMedia?.matches ?? false;
}

const minBirthDate = computed(() => {
  const today = catalog.value?.today;
  if (!today || !validDay(today)) return '';
  const minBirth = new Date(today + 'T00:00:00Z');
  const month = minBirth.getUTCMonth();
  minBirth.setUTCFullYear(minBirth.getUTCFullYear() - 120);
  if (minBirth.getUTCMonth() !== month) minBirth.setUTCDate(0);
  return minBirth.toISOString().slice(0, 10);
});

const nowTick=ref(0);
const currentVietnamNow=computed(()=>{void nowTick.value;return getVietnamNow();});
const bookingWindow=computed(()=>resolveBookingDateWindow(catalog.value?.today??'',catalog.value?.slots??[],currentVietnamNow.value));
const minBookingDate=computed(()=>bookingWindow.value.minDate);
const isAfterHoursToday=computed(()=>bookingWindow.value.isAfterHours);
const visibleSlots=computed(()=>{
  const all = catalog.value?.slots || [];
  const now = currentVietnamNow.value;
  return form.appointmentDate === now.date ? all.filter(s => s > now.time) : all;
});
const morningSlots=computed(()=>visibleSlots.value.filter(s=>s<'12:00'));
const afternoonSlots=computed(()=>visibleSlots.value.filter(s=>s>='12:00'));
const selectedSession=computed<'morning'|'afternoon'|''>(()=>!form.slot?'':form.slot.slice(0,5)<'12:00'?'morning':'afternoon');
const morningRangeLabel=computed(()=>{const first=(catalog.value?.slots||[]).find(s=>s<'12:00');return first?`Từ ${first} – 12:00`:'08:00 – 12:00';});
const afternoonRangeLabel=computed(()=>{const first=(catalog.value?.slots||[]).find(s=>s>='12:00');return first?`Từ ${first} – 20:00`:'13:30 – 20:00';});
const busy=ref(false),confirmed=ref(false),error=ref(''),receipt=ref<BookingReceipt|null>(null),retryBody=ref<BookingSubmission|null>(null),lastSubmittedIsChild=ref(false);let snapshot:BookingIntent|null=null,generation=0,disposed=false;
const receiptMessage = computed(() => {
  switch (receipt.value?.status) {
    case 'Scheduled': return 'Đặt lịch thành công. Lễ tân sẽ đối chiếu thông tin và cấp số khi bạn đến khám.';
    case 'Approved': return 'Lễ tân đã xác nhận lịch. Liên hệ phòng khám nếu cần đối chiếu thêm.';
    case 'Pending': return 'Đã nhận yêu cầu và giữ chỗ. Vui lòng chờ Lễ tân xác nhận lịch.';
    case 'Rejected': return 'Yêu cầu đã bị từ chối và chỗ đã được nhả. Vui lòng liên hệ phòng khám.';
    case 'Cancelled': return 'Lịch hẹn đã bị hủy và chỗ đã được nhả. Vui lòng liên hệ phòng khám.';
    default: return '';
  }
});
let nowTimer:ReturnType<typeof setInterval>|null=null;
const identity=()=>`${auth.user?.userId}/${auth.role}`;
function alive(ticket:number,owner:string){return !disposed&&ticket===generation&&owner===identity();}
type GuestBookingField =
  | 'fullName'
  | 'phone'
  | 'gender'
  | 'dateOfBirth'
  | 'email'
  | 'guardianFullName'
  | 'appointmentDate'
  | 'slot'
  | 'notes'
  | 'confirmed';

const fieldErrors = reactive<Partial<Record<GuestBookingField, string>>>({});
const validationMessages = computed(() => Object.values(fieldErrors).filter((msg): msg is string => Boolean(msg)));

function clearFieldError(field: GuestBookingField) {
  delete fieldErrors[field];
  error.value = validationMessages.value.join(' ');
}

function onBirthDateInput() {
  clearFieldError('dateOfBirth');
  if (!isChild.value && fieldErrors.guardianFullName) {
    clearFieldError('guardianFullName');
  }
}

function clearFieldErrors() {
  for (const key of Object.keys(fieldErrors) as GuestBookingField[]) {
    delete fieldErrors[key];
  }
}

function focusFirstInvalidField(field: GuestBookingField | undefined) {
  if (typeof document === 'undefined' || !field) return;
  const selectorMap: Record<GuestBookingField, string> = {
    fullName: '#guest-full-name',
    phone: '#guest-phone',
    gender: '#guest-gender',
    dateOfBirth: '#guest-dob',
    email: '#guest-email',
    guardianFullName: '#guest-guardian-name',
    appointmentDate: '#guest-appointment-date',
    slot: '#guest-session-morning:not(:disabled), #guest-session-afternoon:not(:disabled)',
    notes: '#guest-notes',
    confirmed: '#guest-confirmed'
  };
  const el = document.querySelector<HTMLElement>(selectorMap[field]);
  if (!el) return;
  el.scrollIntoView?.({ behavior: 'smooth', block: 'center' });
  el.focus?.({ preventScroll: true });
}

function onGuestNameInput(){if(patientId.value===0)form.fullName=capitalizeVietnameseName(form.fullName,false);clearFieldError('fullName');}
function onGuestNameBlur(){if(patientId.value===0)form.fullName=capitalizeVietnameseName(form.fullName,true);}
function onGuardianNameInput(){guardianForm.fullName=capitalizeVietnameseName(guardianForm.fullName,false);clearFieldError('guardianFullName');}
function onGuardianNameBlur(){guardianForm.fullName=capitalizeVietnameseName(guardianForm.fullName,true);}
function formatSessionLabel(slot?: string | null): string {
  if (!slot) return 'Chưa chọn';
  return slot.slice(0, 5) < '12:00' ? 'Buổi sáng' : 'Buổi chiều';
}
function pickSession(session: 'morning' | 'afternoon') {
  const list = session === 'morning' ? morningSlots.value : afternoonSlots.value;
  if (!list.length) return;
  form.slot = list[0];
  confirmed.value = false;
  clearFieldError('slot');
}
function onDateInput() {
  confirmed.value = false;
  clearFieldError('appointmentDate');
  if (!form.slot) return;
  const now = currentVietnamNow.value;
  if (form.appointmentDate === now.date && form.slot <= now.time) {
    const list = selectedSession.value === 'morning' ? morningSlots.value : afternoonSlots.value;
    form.slot = list[0] ?? '';
  }
}
watch(minBookingDate, minDate => {
  if (minDate && form.appointmentDate && form.appointmentDate < minDate) {
    form.appointmentDate = minDate;
    onDateInput();
  }
});
function clear(){catalog.value=null;patient.value=null;patientId.value=0;Object.assign(form,{fullName:'',phone:'',dateOfBirth:'',gender:'',email:'',appointmentDate:'',slot:'',notes:''});guardianForm.fullName='';guardianForm.relationship='Bố/Mẹ';lastSubmittedIsChild.value=false;snapshot=null;retryBody.value=null;receipt.value=null;confirmed.value=false;error.value='';profilesError.value='';clearFieldErrors();}
async function readCatalog() {
  const data = await bookingRequestsService.catalog();
  if (!/^\d{4}-\d{2}-\d{2}$/.test(data.today) || !Array.isArray(data.slots) || !data.slots.length ||
      data.slots.some(time => !/^(?:[01]\d|2[0-3]):[0-5]\d$/.test(time)) || !/^[A-F0-9]{64}$/.test(data.revision) ||
      !Number.isInteger(data.durationMinutes) || data.durationMinutes < 1 || data.durationMinutes > 1440)
    throw new Error('Invalid booking catalog');
  return data;
}
async function load(){
 const ticket=++generation,owner=identity();clear();busy.value=true;
 try{const data=await readCatalog();if(!alive(ticket,owner))return;
  catalog.value=data;
  form.appointmentDate=bookingWindow.value.defaultDate;
  if(preselectedService){form.notes=`Tư vấn ${preselectedService}`.slice(0,500);}
  if(auth.role==='PATIENT'){try{const mine=await patientsService.getMyPatient();if(alive(ticket,owner)){patient.value=mine;patientId.value=mine.patientId;Object.assign(form,{fullName:mine.fullName,phone:mine.phone,dateOfBirth:mine.dateOfBirth,gender:mine.gender});}}catch{if(alive(ticket,owner))profilesError.value='Không tải được hồ sơ cá nhân. Tải lại trước khi tiếp tục.';}}
 }catch{if(alive(ticket,owner))error.value='Không tải được khung hẹn. Vui lòng thử lại.';}
 finally{if(alive(ticket,owner))busy.value=false;}
}
function validDay(value:string){return isValidIsoDay(value);}
function collectBookingValidation(): {
  payload: BookingIntent | null;
  errors: Partial<Record<GuestBookingField, string>>;
} {
  const s = catalog.value;
  if (!s) return { payload: null, errors: {} };
  const errors: Partial<Record<GuestBookingField, string>> = {};
  const minDate = minBookingDate.value || s.today;

  const cleanFullName = patientId.value > 0 ? form.fullName.trim() : capitalizeVietnameseName(form.fullName, true);
  if (!cleanFullName) {
    errors.fullName = 'Vui lòng nhập họ và tên.';
  } else if (cleanFullName.length > 100 || cleanFullName.includes('\0')) {
    errors.fullName = 'Họ và tên không vượt quá 100 ký tự và không chứa ký tự không hợp lệ.';
  } else if (
    patientId.value > 0 &&
    (!patient.value || patient.value.patientId !== patientId.value || patient.value.fullName !== cleanFullName || patient.value.dateOfBirth !== form.dateOfBirth)
  ) {
    errors.fullName = 'Thông tin hồ sơ cá nhân không khớp. Vui lòng tải lại khung hẹn.';
  }

  const cleanPhone = form.phone.trim();
  const phoneTarget = isChild.value ? 'số điện thoại người giám hộ' : 'số điện thoại liên hệ';
  if (!cleanPhone) {
    errors.phone = `Vui lòng nhập ${phoneTarget}.`;
  } else if (!/^0\d{9}$/.test(cleanPhone)) {
    errors.phone = `Vui lòng nhập ${phoneTarget} gồm đúng 10 chữ số, bắt đầu bằng số 0.`;
  }

  if (!['Male', 'Female', 'Other'].includes(form.gender)) {
    errors.gender = 'Vui lòng chọn giới tính.';
  }

  if (!form.dateOfBirth) {
    errors.dateOfBirth = 'Vui lòng chọn ngày sinh.';
  } else if (!validDay(form.dateOfBirth)) {
    errors.dateOfBirth = 'Ngày sinh không hợp lệ.';
  } else if (form.dateOfBirth > s.today) {
    errors.dateOfBirth = 'Ngày sinh không được lớn hơn ngày hôm nay.';
  } else if (minBirthDate.value && form.dateOfBirth < minBirthDate.value) {
    errors.dateOfBirth = 'Ngày sinh vượt quá giới hạn tối đa (120 tuổi).';
  }

  const cleanEmail = form.email.trim();
  if (cleanEmail.length > 100 || (cleanEmail && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(cleanEmail))) {
    errors.email = 'Vui lòng nhập địa chỉ email hợp lệ (tối đa 100 ký tự).';
  }

  const cleanGuardianName = capitalizeVietnameseName(guardianForm.fullName, true);
  if (isChild.value) {
    if (!cleanGuardianName) {
      errors.guardianFullName = 'Vui lòng nhập họ tên người giám hộ cho trẻ dưới 14 tuổi.';
    } else if (cleanGuardianName.length > 100 || cleanGuardianName.includes('\0')) {
      errors.guardianFullName = 'Họ tên người giám hộ không vượt quá 100 ký tự.';
    }
  }

  const dateError = validateAppointmentDateChoice(form.appointmentDate, {
    minDate,
    maxDate: bookingWindow.value.maxDate,
    isAfterHours: isAfterHoursToday.value
  });
  if (dateError) errors.appointmentDate = dateError;

  const slotError = validateAppointmentSlotChoice(form.slot);
  if (slotError) errors.slot = slotError;

  let combinedNotes = form.notes.trim() || '';
  if (form.notes.includes('\0')) {
    errors.notes = 'Nội dung đặt lịch chứa ký tự không hợp lệ.';
  } else if (form.notes.length > 500) {
    errors.notes = 'Nội dung đặt lịch không được vượt quá 500 ký tự.';
  } else if (isChild.value) {
    const guardianNote = `[Giám hộ: ${cleanGuardianName} - ${guardianForm.relationship}]`;
    combinedNotes = combinedNotes ? `${combinedNotes} ${guardianNote}` : guardianNote;
    if (combinedNotes.length > 500) {
      const maxUserNotes = Math.max(0, 500 - guardianNote.length - 1);
      errors.notes = `Nội dung đặt lịch quá dài khi kèm thông tin người giám hộ (tối đa ${maxUserNotes} ký tự).`;
    }
  }

  if (Object.keys(errors).length > 0) {
    return { payload: null, errors };
  }

  return {
    payload: {
      fullName: cleanFullName,
      phone: cleanPhone,
      dateOfBirth: form.dateOfBirth,
      gender: form.gender,
      email: cleanEmail || null,
      appointmentDate: form.appointmentDate,
      slotTime: `${form.slot}:00`,
      dentistId: null,
      notes: combinedNotes || null,
      scheduleRevision: s.revision,
      patientId: patientId.value || null
    },
    errors: {}
  };
}

function intent(): BookingIntent | null {
  return collectBookingValidation().payload;
}

async function submit() {
  if (disposed || busy.value || receipt.value) return;
  if (!retryBody.value) {
    clearFieldErrors();
    const { payload, errors } = collectBookingValidation();
    if (!confirmed.value) {
      errors.confirmed = 'Vui lòng đánh dấu xác nhận đã kiểm tra thông tin và đồng ý gửi yêu cầu.';
    }
    const invalidKeys = Object.keys(errors) as GuestBookingField[];
    if (invalidKeys.length > 0 || !payload) {
      Object.assign(fieldErrors, errors);
      const messages = invalidKeys.map((k) => errors[k]).filter((m): m is string => Boolean(m));
      error.value = messages.join(' ') || 'Không tải được khung hẹn. Vui lòng thử lại.';
      focusFirstInvalidField(invalidKeys[0]);
      return;
    }
    form.phone = payload.phone;
    snapshot = payload;
    retryBody.value = { intent: payload, clientRequestId: crypto.randomUUID(), confirmed: true };
  }
  const body = retryBody.value, ticket = generation, owner = identity();
  clearFieldErrors();
  busy.value = true;
  error.value = '';
 try {
  const data = await bookingRequestsService.submit(body);
  if (!alive(ticket, owner)) return;
  if (data.requestId !== body.clientRequestId ||
      !['Scheduled', 'Approved', 'Pending', 'Rejected', 'Cancelled'].includes(data.status)) throw Error();
  const submittedChild = isChild.value;
  receipt.value = data;
  lastSubmittedIsChild.value = submittedChild;
  retryBody.value = null;
  snapshot = null;
  confirmed.value = false;
  Object.assign(form, { fullName: '', phone: '', dateOfBirth: '', gender: '', email: '', notes: '' });
  guardianForm.fullName = '';
  guardianForm.relationship = 'Bố/Mẹ';
  patient.value = null;
  patientId.value = 0;
 }
 catch(cause){if(alive(ticket,owner)){
  const response=isAxiosError(cause)?cause.response:undefined;
  if(response&&[400,401,403,404,409].includes(response.status)){
    retryBody.value=null;snapshot=null;confirmed.value=false;
    const code = response.data?.code;
    if (code === 'APP_REQUEST_SCHEDULE') {
      try {
        const refreshed = await readCatalog();
        if (alive(ticket, owner)) {
          catalog.value = refreshed;
          if (!form.appointmentDate || form.appointmentDate < bookingWindow.value.minDate) {
            form.appointmentDate = bookingWindow.value.defaultDate;
          }
          error.value = 'Giờ làm việc vừa thay đổi. Hãy kiểm tra lại giờ hẹn.';
        }
      } catch {
        if (alive(ticket, owner)) error.value = 'Chưa tải được giờ làm việc mới. Vui lòng thử gửi lại sau.';
      }
    } else if (code === 'APP_REQUEST_DUPLICATE' || code === 'APP_005') {
      error.value = 'Bạn đã có lịch hẹn trong ngày này. Mỗi người chỉ đặt 1 lịch/ngày nên không thể đặt thêm buổi khác cùng ngày. Vui lòng chọn ngày khác hoặc liên hệ phòng khám để đổi buổi khám.';
    } else if (['APP_002', 'APP_003', 'APP_004', 'APP_DATE_LIMIT'].includes(code) && typeof response.data.message === 'string') {
      error.value = response.data.message;
    } else {
      catalog.value = null;
      error.value = 'Yêu cầu chưa được nhận: thông tin hoặc chỗ hẹn không còn hợp lệ. Tải lại khung hẹn trước khi gửi yêu cầu mới.';
    }
  }
  else error.value='Chưa xác minh kết quả. Gửi lại cùng yêu cầu để đối chiếu; không tạo yêu cầu khác khi chưa rõ kết quả.';
 }}
 finally{if(alive(ticket,owner))busy.value=false;}
}
watch(identity,()=>{generation++;busy.value=false;clear();if(!disposed)void load();});
onMounted(()=>{
  if(typeof window!=='undefined'){
    nowTimer=setInterval(()=>{nowTick.value++;},30_000);
    asideCalendarMedia = window.matchMedia?.('(min-width: 761px)');
    syncAsideCalendar();
    asideCalendarMedia?.addEventListener('change', syncAsideCalendar);
  }
  void load();
});
onUnmounted(()=>{
  disposed=true;
  generation++;
  asideCalendarMedia?.removeEventListener('change', syncAsideCalendar);
  if(nowTimer){clearInterval(nowTimer);nowTimer=null;}
  clear();
});
</script>
<style scoped>
.guardian-section{margin-top:16px;padding:16px;background:#eef7ff;border:1.5px solid #93c5fd;border-radius:12px}
.child-badge-notice{margin-bottom:12px;color:#1857b6}
.child-badge-pill{display:inline-flex;align-items:center;gap:6px;padding:4px 10px;border-radius:999px;background:#dbeafe;color:#1e40af;font-size:.86rem;margin-bottom:6px}
.child-summary-tag{display:inline-flex;align-items:center;gap:4px;padding:3px 9px;border-radius:999px;background:#dbeafe;color:#1e40af;font-size:.82rem;font-weight:750}
.slot-empty-hint{margin:0;font-size:.86rem;color:#9a3412;background:#fff7ed;border:1px solid #fed7aa;border-radius:8px;padding:10px 12px}
.after-hours-notice{margin:2px 0 0;font-size:.88rem;font-weight:650;line-height:1.45;color:#9a3412;background:#fff7ed;border:1.5px solid #fdba74;border-radius:10px;padding:10px 13px}
.child-badge-notice strong{font-size:.95rem}
.booking-page{min-height:100vh;background:var(--hg-canvas,#f4f8fc);color:var(--hg-ink,#18354c);font-family:var(--hg-font,"Segoe UI",system-ui,sans-serif)}
.booking-header{background:#fff;border-bottom:1px solid #e4edf5}
.header-inner{max-width:1160px;min-height:76px;margin:0 auto;padding:12px 24px;display:flex;align-items:center;justify-content:space-between;gap:20px;box-sizing:border-box}
.brand-link{display:inline-flex;align-items:center;gap:10px;text-decoration:none;color:var(--hg-navy,#102e56);font-size:1.05rem;line-height:1.2}.brand-logo{flex-shrink:0;display:block;width:158px;height:42px;object-fit:contain}
.header-actions{display:flex;align-items:center;gap:18px}.header-link,.back-link{font-size:.9rem;font-weight:600;text-decoration:none;color:#35556f}.login-link,.secondary-link{color:var(--hg-primary,#1857b6);font-weight:700;text-decoration:none}.login-link{border:1px solid #c8deeb;border-radius:9px;padding:9px 14px;white-space:nowrap}
.booking-content{max-width:1160px;margin:0 auto;padding:30px 24px 80px;box-sizing:border-box}.intro{margin-bottom:26px}.back-link{display:inline-block;margin-bottom:23px;color:var(--hg-primary,#1857b6)}.eyebrow,.card-kicker{margin:0 0 6px;font-size:.75rem;font-weight:750;letter-spacing:.07em;text-transform:uppercase;color:var(--hg-primary,#1857b6)}h1,h2,h3,p{margin-top:0}h1,h2,h3{color:var(--hg-navy,#102e56)}h1{font-size:clamp(1.75rem,3vw,2.35rem);line-height:1.2;margin-bottom:9px}.intro-copy{color:#4a6176;line-height:1.6;max-width:660px;margin-bottom:0}
.booking-layout{display:grid;grid-template-columns:minmax(0,1fr) minmax(250px,320px);align-items:start;gap:24px}.form-card,.summary-card{background:#fff;border:1px solid #e0ebf4;border-radius:16px;box-shadow:0 4px 18px rgba(16,46,86,.05);min-width:0}.card-heading{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:22px 26px;border-bottom:1px solid #edf2f7}.card-heading h2,.summary-card h2,.info-card h2{font-size:1.08rem;line-height:1.35;margin:0}.step-label{flex-shrink:0;border-radius:999px;background:#edf6fc;color:#1857b6;font-size:.75rem;font-weight:700;padding:6px 10px}.card-body{padding:24px 26px 28px}fieldset{min-width:0;margin:0;padding:0;border:0}fieldset:disabled{opacity:.72}.field-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:18px 20px}.field{display:flex;flex-direction:column;gap:8px;min-width:0;font-size:.9rem;font-weight:650;color:#18354c}.field-wide{grid-column:1/-1}.required{color:#b42318}.optional,.field-hint{font-weight:400;color:#536a7e}.field-hint{font-size:.78rem;line-height:1.4;margin-top:5px;color:#4a6378}
.slot-field-wrap{display:flex;flex-direction:column;gap:8px}
.field-label{font-size:.9rem;font-weight:650;color:#18354c}
.session-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px}
.session-card{display:flex;align-items:center;gap:12px;min-height:64px;padding:12px 14px;border:1.5px solid #c8d9e7;border-radius:12px;background:#f8fbff;color:#18354c;font:inherit;text-align:left;cursor:pointer;transition:all .15s ease}
.session-card:hover:not(:disabled):not(.selected){border-color:#1857b6;background:#eff6ff;transform:translateY(-1px)}
.session-card.selected,.session-card.selected:hover:not(:disabled){background:#1857b6;border-color:#1857b6;color:#fff;box-shadow:0 4px 12px rgba(24,87,182,.24)}
.session-card:disabled{opacity:.48;cursor:not-allowed;background:#f1f5f9}
.session-icon{display:inline-flex;align-items:center;justify-content:center;width:40px;height:40px;border-radius:10px;background:#fff;font-size:1.25rem;flex-shrink:0}
.session-card.selected .session-icon{background:rgba(255,255,255,.18)}
.session-info{display:flex;flex-direction:column;gap:2px;min-width:0;flex:1}
.session-title{font-size:.96rem;font-weight:800}
.session-window{font-size:.78rem;font-weight:600;opacity:.85}
.session-check{font-size:1rem;font-weight:900;flex-shrink:0}
@media(max-width:520px){.session-grid{grid-template-columns:minmax(0,1fr)}}
.field input,.field select,.field textarea{box-sizing:border-box;display:block;width:100%;min-width:0;min-height:46px;border:1px solid #c8d9e7;border-radius:9px;padding:10px 12px;background:#fff;color:#18354c;font:inherit;font-size:1rem}.field textarea{resize:vertical;line-height:1.5}.field input[readonly]{background:#f4f7fa;color:#445d72}.field input::placeholder,.field textarea::placeholder{color:#687e90}
.field.has-error input,.field.has-error select,.field.has-error textarea,.field.has-error :deep(.bdp-display-trigger){border-color:#dc2626;background:#fffafa}
.field.has-error .session-card:not(.selected){border-color:#fca5a5;background:#fffafa}
.field-error{display:block;color:#b91c1c;font-size:.82rem;font-weight:650;line-height:1.4}
.consent-error{margin-top:6px}
.alert-message{color:#9b1c1c;background:#fef2f2;border:1px solid #fecaca;border-radius:9px;padding:12px 14px;line-height:1.5;margin:0 0 16px}
.submit-alert{margin:10px 0 0;width:100%}
.alert-title{margin:0 0 6px;font-weight:750}
.alert-single{margin:0}
.alert-list{margin:0;padding-left:18px;display:flex;flex-direction:column;gap:4px}.section-divider{height:1px;background:#e9eff5;margin:26px 0}.section-heading{margin-bottom:18px}.section-heading h3{font-size:1rem;margin:0}.patient-notice,.loading-message{padding:12px 14px;background:#eef7fd;border-radius:9px;line-height:1.5;color:#214e72}.patient-notice{margin:0 0 20px;overflow-wrap:anywhere}.portal-inline-link{color:#1857b6;font-weight:700;text-decoration:underline}
.receipt-child-note{margin:10px 0 12px;padding:10px 12px;border-radius:8px;background:#eef7ff;border:1px solid #bfdbfe;color:#1e40af;font-size:.88rem;line-height:1.5}
.form-footer{border-top:1px solid #e9eff5;margin-top:26px;padding-top:22px}.consent{display:flex;align-items:flex-start;gap:10px;font-size:.9rem;line-height:1.5;color:#29465d}.consent input{width:18px;height:18px;margin:2px 0 0;flex:none;accent-color:#1857b6}.primary-button,.secondary-button{min-height:48px;border:0;border-radius:9px;padding:11px 20px;font:inherit;font-weight:750;cursor:pointer}.primary-button{margin-top:18px;background:var(--hg-primary,#1857b6);color:#fff}.secondary-button{background:#eaf3fb;color:#1857b6}.primary-button:hover:not(:disabled){background:#144c9e}.primary-button:disabled,.secondary-button:disabled{opacity:.55;cursor:not-allowed}.status-message:empty{display:none}.status-visible{color:#145c38;background:#e9f8ef;border:1px solid #b8e7c9;border-radius:9px;padding:12px 14px;line-height:1.5}.receipt-card{padding-top:4px}.receipt-label{font-size:.85rem;color:#536a7e;margin-bottom:4px}.receipt-code{font-weight:700;overflow-wrap:anywhere;color:#102e56}
.booking-aside{display:grid;gap:18px}.summary-card{padding:22px}.summary-card>p{color:#536a7e;font-size:.88rem;line-height:1.5;margin:8px 0 18px}.summary-card dl{margin:0}.summary-card dl div{display:flex;justify-content:space-between;gap:12px;padding:12px 0;border-top:1px solid #edf2f7}.summary-card dt{color:#536a7e}.summary-card dd{margin:0;text-align:right;font-weight:700;color:#102e56}.info-card{display:flex;gap:12px;background:#eaf5fc;border:1px solid #cfe6f5;border-radius:14px;padding:20px;color:#31546f}.info-icon{display:grid;place-items:center;flex:none;width:24px;height:24px;border-radius:50%;background:#1857b6;color:white;font-weight:750}.info-card h2{margin-bottom:9px}.info-card p{font-size:.88rem;line-height:1.55;margin:0 0 10px}.info-card p:last-child{margin:0}
.sr-only{position:absolute;width:1px;height:1px;padding:0;margin:-1px;overflow:hidden;clip:rect(0,0,0,0);white-space:nowrap;border:0}a:focus-visible,button:focus-visible,input:focus-visible,select:focus-visible,textarea:focus-visible{outline:3px solid #e5b95e;outline-offset:3px}
@media (min-width: 761px) {
  .booking-aside {
    display: flex;
    flex-direction: column;
    align-self: stretch;
    min-width: 0;
  }

  .booking-calendar-pane {
    position: sticky;
    inset-block-start: 1rem;
    max-block-size: calc(100dvh - 2rem);
    overflow-y: auto;
  }

  .booking-calendar-pane :deep(.bdp-calendar-panel--inline) {
    box-sizing: border-box;
    width: 100%;
  }
}
@media(max-width:760px){.booking-layout{grid-template-columns:minmax(0,1fr)}.booking-aside{grid-template-columns:repeat(2,minmax(0,1fr))}}
@media(max-width:540px){.header-inner{min-height:68px;padding:12px 16px;gap:10px}.header-actions{gap:10px}.header-link{display:none}.booking-content{padding:24px 16px 56px}.back-link{margin-bottom:18px}.intro{margin-bottom:20px}.card-heading{padding:19px 18px}.card-body{padding:20px 18px 24px}.field-grid{grid-template-columns:minmax(0,1fr);gap:16px}.field-wide{grid-column:auto}.booking-aside{grid-template-columns:minmax(0,1fr)}.primary-button{width:100%}}
</style>
