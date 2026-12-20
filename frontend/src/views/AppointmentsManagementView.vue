<template>
  <main class="page appointments-page">
    <!-- Header banner điều hành lịch hẹn -->
    <header class="header-banner">
      <div class="header-icon-box" aria-hidden="true">📅</div>
      <div class="header-titles">
        <div class="header-title-row">
          <h1>Quản lý Lịch Hẹn &amp; Tiếp Nhận Khám</h1>
          <span class="header-count-pill">
            {{ deskSearchKeyword.trim() ? `${filteredDeskRows.length} / ${deskTotal}` : deskTotal }} lịch hẹn
          </span>
        </div>
        <p class="subtitle">Lịch đặt trực tuyến và tại quầy đi thẳng vào Lịch Hẹn Chờ Đến theo ngày; quá 7 ngày không đến khám tự động hủy.</p>
      </div>
      <div class="header-actions">
        <button
          type="button"
          class="app-btn app-btn--outline btn-qr-checkin"
          :disabled="deskBusy || qrCheckInBusy"
          @click="openQuickQrScanner"
        >
          <span class="btn-icon">📷</span>
          <span>{{ qrCheckInBusy ? 'Đang đối chiếu…' : 'Quét QR CCCD' }}</span>
        </button>
        <button
          type="button"
          class="app-btn app-btn--primary btn-book-appointment"
          @click="openBookingModal"
        >
          <span class="btn-icon">🛎️</span> + Đặt lịch tại quầy
        </button>
      </div>
    </header>

    <!-- Thông báo toàn trang -->
    <Transition name="alert-slide">
      <div v-if="globalSuccess" class="alert-box alert-success" role="status" aria-live="polite">
        ✅ {{ globalSuccess }}
      </div>
    </Transition>
    <Transition name="alert-slide">
      <div v-if="globalError" class="alert-box alert-error" role="alert">
        ⚠️ {{ globalError }}
      </div>
    </Transition>

    <!-- Kết quả check-in từ quét QR CCCD -->
    <Transition name="alert-slide">
      <div v-if="quickCheckInTicket" class="quick-ticket-banner" role="status" aria-live="polite">
        <div class="quick-ticket-info">
          <div class="quick-ticket-title-row">
            <span class="quick-ticket-badge">STT #{{ quickCheckInTicket.queueNumber }}</span>
            <strong>
              {{ quickCheckInAlreadyOpen ? 'Bệnh nhân đã có lượt chờ hôm nay:' : 'Đã tiếp đón &amp; cấp số thứ tự:' }}
              {{ quickCheckInTicket.patientName }}
            </strong>
            <span class="badge-code">#{{ quickCheckInTicket.patientCode }}</span>
            <span v-if="quickCheckInTicket.patientAccountCreated" class="cell-linked-badge">✨ Đã cấp tài khoản</span>
          </div>
          <p class="quick-ticket-sub">
            <template v-if="quickCheckInTicket.appointmentId">Khớp lịch hẹn #{{ quickCheckInTicket.appointmentId }} · </template>
            <template v-else>Tiếp đón vãng lai không hẹn trước · </template>
            Trạng thái hàng đợi: {{ quickCheckInTicket.statusText || 'Đang chờ' }}
          </p>
        </div>
        <div class="quick-ticket-actions">
          <button
            type="button"
            class="app-btn app-btn--outline app-btn--sm"
            @click="printQueueTicket(quickCheckInTicket)"
          >
            🖨️ In số thứ tự
          </button>
          <RouterLink
            class="app-btn app-btn--primary app-btn--sm"
            :to="`/management/queue/today?queueEntryId=${quickCheckInTicket.queueEntryId}`"
          >
            Mở lượt chờ →
          </RouterLink>
          <button
            type="button"
            class="dialog-close-btn"
            aria-label="Đóng thông báo số thứ tự"
            @click="quickCheckInTicket = null"
          >
            ✕
          </button>
        </div>
      </div>
    </Transition>

    <!-- ====================================================================== -->
    <!-- DANH SÁCH LỊCH HẸN CHỜ ĐẾN & LỊCH KHÁM THEO NGÀY (TRỰC TUYẾN + QUẦY) -->
    <!-- ====================================================================== -->
    <section
      class="section-card confirmed-section"
      aria-label="Lịch Hẹn Chờ Đến theo ngày"
    >
      <!-- Bộ lọc ngày & tìm kiếm bệnh nhân -->
      <form class="filters-card appointment-filters" aria-label="Lọc lịch hẹn" @submit.prevent="loadDesk(1)">
        <div class="filters-search">
          <label for="desk-search">Tìm bệnh nhân</label>
          <div class="filters-search-controls">
            <div class="filters-input-wrap search-input-wrap">
              <input
                id="desk-search"
                v-model="deskSearchKeyword"
                class="app-input"
                type="search"
                maxlength="100"
                autocomplete="off"
                placeholder="Nhập tên bệnh nhân, SĐT hoặc mã hồ sơ..."
                :disabled="deskBusy"
              />
              <button
                v-if="deskSearchKeyword"
                type="button"
                class="search-clear-btn"
                aria-label="Xóa từ khóa tìm kiếm"
                @click="deskSearchKeyword = ''"
              >
                ✕
              </button>
            </div>
            <button
              v-if="deskShowAllUpcoming || deskDate !== todayDateStr || deskSearchKeyword.trim() !== ''"
              type="button"
              class="app-btn app-btn--secondary"
              :disabled="deskBusy"
              @click="resetDeskFilters"
            >
              Mặc định
            </button>
            <button type="submit" class="app-btn app-btn--primary btn-filter-submit" :disabled="deskBusy">
              {{ deskLoading ? 'Đang tải…' : 'Tải lại' }}
            </button>
          </div>
        </div>

        <div class="filters-date">
          <label for="desk-day">Ngày hẹn</label>
          <div class="date-filter-controls">
            <DateFilterPicker v-model="deskDate" input-id="desk-day" label="Ngày hẹn"
              :today="todayDateStr" :disabled="deskBusy" required @change="onDeskDateChange" />
            <button type="button" class="date-today-chip" :aria-pressed="!deskShowAllUpcoming && deskDate === todayDateStr"
              :disabled="deskBusy" @click="setDeskToday">Hôm nay</button>
            <button type="button" class="date-today-chip date-upcoming-chip" :aria-pressed="deskShowAllUpcoming"
              :disabled="deskBusy"
              :title="`Hiện tất cả lịch hẹn từ ${formatDate(deskRangeFrom)} đến ${formatDate(upcomingEndDate)}`"
              @click="showAllUpcomingDesk">Tất cả (1 tháng)</button>
          </div>
          <small v-if="deskShowAllUpcoming" class="desk-range-hint">
            Đang hiện từ {{ formatDate(deskRangeFrom) }} đến {{ formatDate(upcomingEndDate) }}
          </small>
        </div>
      </form>

      <div v-if="deskLoading" class="loading-state" role="status">
        <div class="spinner"></div>
        <p>Đang tải danh sách lịch hẹn…</p>
      </div>

      <div v-else-if="!filteredDeskRows.length" class="empty-state">
        <p v-if="deskShowAllUpcoming">Không có lịch hẹn nào phù hợp từ {{ formatDate(deskRangeFrom) }} đến {{ formatDate(upcomingEndDate) }}.</p>
        <p v-else>Không có lịch hẹn nào phù hợp với điều kiện tìm kiếm ngày {{ formatDate(deskDate) }}.</p>
      </div>

      <Transition v-else name="appt-page-swap" mode="out-in">
        <div :key="'desk-page-' + (deskShowAllUpcoming ? 'all-month' : deskDate) + '-' + deskPage + '-' + deskSearchKeyword" class="confirmed-table-wrap">
          <table class="confirmed-table">
            <thead>
              <tr>
                <th>Buổi khám</th>
                <th>Mã lịch &amp; Nguồn</th>
                <th>Bệnh nhân &amp; Phân loại</th>
                <th>Trạng thái</th>
                <th>Ghi chú</th>
                <th class="col-actions">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="item in filteredDeskRows" :key="item.appointmentId">
                <td class="cell-time">
                  <div v-if="deskShowAllUpcoming" class="desk-appt-date" :class="{ 'desk-appt-date--today': item.appointmentDate === todayDateStr }">
                    {{ item.appointmentDate === todayDateStr ? `Hôm nay · ${formatDate(item.appointmentDate)}` : formatDate(item.appointmentDate) }}
                  </div>
                  <strong>{{ formatSessionLabel(item.slotTime) }}</strong>
                  <div class="patient-cell-code">{{ item.slotTime.slice(0, 5) }}</div>
                  <span v-if="item.queueNumber" class="badge-queue">STT #{{ item.queueNumber }}</span>
                </td>
                <td>
                  <strong>#{{ item.appointmentId }}</strong>
                  <div class="source-pill-row">
                    <span v-if="item.source === 'Online'" class="source-badge source-badge--online">🌐 Trực tuyến</span>
                    <span v-else class="source-badge source-badge--counter">🛎️ Tại quầy</span>
                  </div>
                </td>
                <td>
                  <div class="patient-cell-name">
                    <span>{{ item.patientName }}</span>
                    <span v-if="item.hasPatientAccount" class="cell-linked-badge">✅ Đã có TK</span>
                    <span v-else class="cell-missing-badge">🆕 Chưa có TK</span>
                    <span v-if="item.isChildPatient" class="cell-child-badge">👶 Trẻ em</span>
                  </div>
                  <div class="patient-cell-code">
                    <template v-if="item.patientId > 0">#{{ item.patientCode }}</template>
                    <template v-else>Chưa có hồ sơ</template>
                    <template v-if="item.patientPhone"> · 📞 {{ item.patientPhone }}</template>
                    <template v-if="item.patientDateOfBirth"> · 🎂 {{ formatDate(item.patientDateOfBirth) }}</template>
                  </div>
                </td>
                <td>
                  <span class="status-pill" :class="'status--' + item.status.toLowerCase()">
                    {{ formatStatus(item.status) }}
                  </span>
                </td>
                <td class="cell-notes">{{ item.notes || '—' }}</td>
                <td class="col-actions">
                  <div class="action-buttons">
                    <RouterLink
                      v-if="item.status === 'Scheduled' && item.appointmentDate === todayDateStr"
                      class="action-btn action-btn--checkin"
                      :to="`/management/queue/check-in?appointmentId=${item.appointmentId}`"
                    >
                      Tiếp đón →
                    </RouterLink>
                    <AppointmentRescheduling
                      v-if="item.status === 'Scheduled'"
                      :appointment-id="item.appointmentId"
                      :patient-name="item.patientName"
                      @rescheduled="loadDesk(deskPage)"
                    />
                    <button
                      v-if="item.status === 'Scheduled'"
                      type="button"
                      class="action-btn action-btn--cancel"
                      :disabled="deskBusy"
                      @click="chooseDeskCancel(item)"
                    >
                      Hủy hẹn
                    </button>
                  </div>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </Transition>

      <!-- Phân trang danh sách lịch hẹn -->
      <nav v-if="deskTotal > deskPageSize || deskPage > 1" class="pagination-bar" aria-label="Phân trang lịch hẹn">
        <span class="page-info">Trang <strong>{{ deskPage }}</strong> / Tổng <strong>{{ deskTotal }}</strong> cuộc hẹn</span>
        <div class="pagination-controls">
          <button
            type="button"
            class="app-btn app-btn--outline app-btn--sm"
            :disabled="deskBusy || deskPage === 1"
            @click="loadDesk(deskPage - 1)"
          >
            ← Trang trước
          </button>
          <button
            type="button"
            class="app-btn app-btn--outline app-btn--sm"
            :disabled="deskBusy || !deskHasNext"
            @click="loadDesk(deskPage + 1)"
          >
            Trang sau →
          </button>
        </div>
      </nav>
    </section>

    <!-- ====================================================================== -->
    <!-- MODAL ĐẶT LỊCH KHÁM: ĐIỀN THỦ CÔNG / QUÉT CCCD TỰ ĐỘNG CHECK HỒ SƠ -->
    <!-- ====================================================================== -->
    <Teleport to="body">
      <Transition name="modal-fade">
        <div v-if="isBookingModalOpen" class="modal-backdrop" @click.self="closeBookingModal">
        <div class="booking-dialog" role="dialog" aria-modal="true" aria-labelledby="modal-booking-title">
          <div class="dialog-header">
            <div class="dialog-title-wrap">
              <span class="dialog-icon">🛎️</span>
              <div>
                <h2 id="modal-booking-title">Đặt lịch khám tại quầy</h2>
                <p class="dialog-desc">Điền thông tin đặt lịch như trên web (kèm CCCD & địa chỉ). Hệ thống sẽ tự động kiểm tra hồ sơ và xác nhận lịch.</p>
              </div>
            </div>
            <button
              type="button"
              class="btn-close-dialog"
              :disabled="modalSubmitting"
              aria-label="Đóng hộp thoại"
              @click="closeBookingModal"
            >
              ✕
            </button>
          </div>

          <div class="dialog-body">
            <div class="booking-form-content">
              <!-- Thông báo lỗi trong modal -->
              <div v-if="modalError" class="alert-box alert-error" role="alert">
                ⚠️ {{ modalError }}
              </div>

              <!-- Banner quét CCCD nhập nhanh -->
              <div v-if="!isChild && form.documentType === 'citizenId'" class="quick-scan-banner">
                <div class="scan-info">
                  <strong>⚡ Nhập nhanh thông tin từ Căn cước công dân</strong>
                  <p>Tự động điền Họ tên, CCCD, Ngày sinh, Giới tính, Địa chỉ vào form bên dưới.</p>
                </div>
                <button
                  type="button"
                  class="app-btn app-btn--primary btn-quick-scan"
                  :disabled="modalSubmitting"
                  @click="openBookingCamera"
                >
                  <span class="btn-icon">📷</span> Quét CCCD
                </button>
              </div>

              <!-- THÔNG BÁO TỰ ĐỘNG NHẬN DIỆN HỒ SƠ -->
              <div v-if="checkingPatient" class="recognition-banner recognition-loading">
                <span class="spin-icon">⏳</span> Đang kiểm tra hồ sơ bệnh nhân trong hệ thống…
              </div>
              <div v-else-if="matchedPatient" class="recognition-banner recognition-matched">
                <div class="recog-title">
                  ✅ <strong>Đã nhận diện hồ sơ bệnh nhân cũ:</strong> {{ matchedPatient.fullName }}
                  <span class="badge-code">#{{ matchedPatient.patientCode }}</span>
                </div>
                <p class="recog-sub">Lịch hẹn mới sẽ được tự động gắn vào hồ sơ đã có của bệnh nhân này.</p>
              </div>
              <div v-else-if="patientCandidates.length" class="recognition-banner recognition-new">
                <div class="recog-title"><strong>Đã tìm thấy hồ sơ trùng thông tin</strong></div>
                <p class="recog-sub">Đối chiếu họ tên, ngày sinh và số liên hệ rồi chọn đúng hồ sơ. Không tự gộp hồ sơ theo số điện thoại.</p>
                <button
                  v-for="candidate in patientCandidates"
                  :key="candidate.patientId"
                  type="button"
                  class="candidate-patient-button"
                  @click="selectExistingPatient(candidate)"
                >
                  {{ candidate.fullName }} · {{ candidate.patientCode }} · {{ formatDate(candidate.dateOfBirth) }}
                </button>
              </div>
              <div v-else-if="form.fullName && form.phone.length === 10" class="recognition-banner recognition-new">
                <div class="recog-title">
                  ✨ <strong>Bệnh nhân mới (chưa có hồ sơ):</strong>
                </div>
                <p v-if="isChild" class="recog-sub">Trẻ dưới 14 tuổi không tạo tài khoản riêng và không yêu cầu CCCD; hồ sơ sẽ mang trạng thái <strong>Thiếu tài khoản</strong> nếu chưa xác nhận liên kết người giám hộ tại quầy.</p>
                <p v-else class="recog-sub">Hệ thống sẽ tự động tạo hồ sơ bệnh nhân mới khi bạn bấm "Xác nhận đặt lịch".</p>
              </div>

              <!-- Bước 1: Nhập & kiểm tra các trường đặt lịch tại quầy -->
              <form v-if="bookingStep === 'form'" novalidate @submit.prevent="proceedToBookingReview">
                <!-- ================= MỤC 1: THÔNG TIN BỆNH NHÂN ================= -->
                <fieldset class="form-section">
                  <legend class="section-legend">1. Thông tin bệnh nhân</legend>

                  <div class="form-grid">
                    <div class="form-group" :class="{ 'has-field-error': showCounterFieldError('fullName') }">
                      <label for="form-name">Họ và tên <span class="req">*</span></label>
                      <input
                        id="form-name"
                        v-model="form.fullName"
                        type="text"
                        placeholder="VD: Nguyễn Văn A"
                        maxlength="100"
                        :disabled="modalSubmitting"
                        :aria-invalid="showCounterFieldError('fullName') ? 'true' : undefined"
                        required
                        @input="onCounterNameInput"
                        @blur="markCounterFieldTouched('fullName'); onCounterNameBlur()"
                      />
                      <small v-if="showCounterFieldError('fullName')" class="field-error-text" role="alert">{{ counterFieldErrors.fullName }}</small>
                    </div>
                    <div class="form-group" :class="{ 'has-field-error': showCounterFieldError('phone') }">
                      <label for="form-phone">{{ isChild ? 'Số điện thoại liên hệ của người giám hộ' : 'Số điện thoại liên hệ' }} <span class="req">*</span></label>
                      <input
                        id="form-phone"
                        v-model.trim="form.phone"
                        type="tel"
                        placeholder="VD: 0912345678"
                        maxlength="10"
                        :disabled="modalSubmitting"
                        :aria-invalid="showCounterFieldError('phone') ? 'true' : undefined"
                        required
                        @blur="markCounterFieldTouched('phone'); checkExistingPatient()"
                      />
                      <small v-if="showCounterFieldError('phone')" class="field-error-text" role="alert">{{ counterFieldErrors.phone }}</small>
                    </div>
                  </div>

                  <div class="counter-birth-section">
                    <div class="form-grid counter-birth-grid">
                      <div class="form-group" :class="{ 'has-field-error': showCounterFieldError('dateOfBirth') }">
                        <label for="counter-dob">Ngày sinh <span class="req" aria-hidden="true">*</span></label>
                        <BookingDatePicker
                          v-model="form.dateOfBirth"
                          input-id="counter-dob"
                          compact-label="Ngày sinh"
                          compact
                          editable-month-year
                          birth-date
                          highlight-open
                          :min="minCounterBirthDate"
                          :max="bookingToday"
                          :today="bookingToday"
                          :calendar-target="birthCalendarPane"
                          :disabled="modalSubmitting"
                          required
                          @change="markCounterFieldTouched('dateOfBirth'); checkExistingPatient()"
                        />
                        <small v-if="showCounterFieldError('dateOfBirth')" class="field-error-text" role="alert">{{ counterFieldErrors.dateOfBirth }}</small>
                      </div>
                      <div ref="birthCalendarPane" class="booking-calendar-pane counter-birth-calendar"></div>
                      <div class="form-group counter-birth-gender" :class="{ 'has-field-error': showCounterFieldError('gender') }">
                        <label for="form-gender">Giới tính <span class="req">*</span></label>
                        <select
                          id="form-gender"
                          v-model="form.gender"
                          :disabled="modalSubmitting"
                          :aria-invalid="showCounterFieldError('gender') ? 'true' : undefined"
                          required
                          @change="markCounterFieldTouched('gender')"
                        >
                          <option value="Male">Nam</option>
                          <option value="Female">Nữ</option>
                          <option value="Other">Khác</option>
                        </select>
                        <small v-if="showCounterFieldError('gender')" class="field-error-text" role="alert">{{ counterFieldErrors.gender }}</small>
                      </div>
                    </div>
                  </div>

                  <!-- Trường CCCD và Địa chỉ (bổ sung so với web) -->
                  <div class="form-grid">
                    <div class="form-group" :class="{ 'has-field-error': showCounterFieldError('cccd') || showCounterFieldError('nationalityCode') }" v-if="!isChild">
                      <label for="form-document-type">Giấy tờ định danh <span class="req">*</span></label>
                      <select id="form-document-type" v-model="form.documentType" :disabled="modalSubmitting" @change="onCounterDocumentTypeChanged">
                        <option value="citizenId">CCCD</option>
                        <option value="passport">Hộ chiếu</option>
                      </select>
                      <label for="form-cccd">{{ form.documentType === 'passport' ? 'Số hộ chiếu' : 'Số CCCD' }} <span class="req">*</span></label>
                      <input
                        id="form-cccd"
                        v-model.trim="form.cccd"
                        type="text"
                        :placeholder="form.documentType === 'passport' ? '6–12 chữ cái hoặc chữ số' : '12 chữ số CCCD'"
                        maxlength="12"
                        :disabled="modalSubmitting"
                        :aria-invalid="showCounterFieldError('cccd') ? 'true' : undefined"
                        required
                        @blur="markCounterFieldTouched('cccd'); checkExistingPatient()"
                      />
                      <small v-if="showCounterFieldError('cccd')" class="field-error-text" role="alert">{{ counterFieldErrors.cccd }}</small>
                      <label v-if="form.documentType === 'passport'" for="form-nationality">Quốc gia cấp hộ chiếu <span class="req">*</span></label>
                      <input
                        v-if="form.documentType === 'passport'"
                        id="form-nationality"
                        v-model.trim="form.nationalityCode"
                        type="text"
                        placeholder="Ví dụ: VN"
                        maxlength="3"
                        :disabled="modalSubmitting"
                        :aria-invalid="showCounterFieldError('nationalityCode') ? 'true' : undefined"
                        required
                        @blur="markCounterFieldTouched('nationalityCode')"
                      />
                      <small v-if="showCounterFieldError('nationalityCode')" class="field-error-text" role="alert">{{ counterFieldErrors.nationalityCode }}</small>
                      <small class="form-hint">Đối chiếu giấy tờ định danh trước khi xác nhận tại quầy.</small>
                    </div>
                    <div class="form-group" :class="{ 'grid-full': isChild, 'has-field-error': showCounterFieldError('address') }">
                      <label for="form-address">Địa chỉ cư trú</label>
                      <input
                        id="form-address"
                        v-model.trim="form.address"
                        type="text"
                        placeholder="Địa chỉ số nhà, phường/xã..."
                        maxlength="200"
                        :disabled="modalSubmitting"
                        :aria-invalid="showCounterFieldError('address') ? 'true' : undefined"
                        @blur="markCounterFieldTouched('address')"
                      />
                      <small v-if="showCounterFieldError('address')" class="field-error-text" role="alert">{{ counterFieldErrors.address }}</small>
                    </div>
                  </div>

                  <div class="form-group" :class="{ 'has-field-error': showCounterFieldError('email') }">
                    <label for="form-email">Email <span class="optional">(không bắt buộc)</span></label>
                    <input
                      id="form-email"
                      v-model.trim="form.email"
                      type="email"
                      placeholder="example@gmail.com"
                      maxlength="100"
                      :disabled="modalSubmitting"
                      :aria-invalid="showCounterFieldError('email') ? 'true' : undefined"
                      @blur="markCounterFieldTouched('email')"
                    />
                    <small v-if="showCounterFieldError('email')" class="field-error-text" role="alert">{{ counterFieldErrors.email }}</small>
                  </div>

                  <!-- Người giám hộ nếu là Trẻ em (< 14 tuổi) theo chuẩn web & §1.6 -->
                  <div v-if="isChild" class="guardian-box">
                    <div class="child-badge-notice">
                      <div class="child-badge-row">
                        <span>👶 <strong>Bệnh nhân là Trẻ em (&lt; 14 tuổi)</strong></span>
                        <span v-if="confirmedGuardianPatient || matchedPatient?.hasActiveGuardian" class="cell-linked-badge">👨‍👩‍👧 Đã xác nhận giám hộ</span>
                      </div>
                      <p class="field-hint">Trẻ em không yêu cầu CCCD riêng và không có tài khoản riêng. Lễ tân kiểm tra hoặc xác nhận người giám hộ có tài khoản tại quầy; nếu chưa có tài khoản giám hộ phù hợp, hồ sơ trẻ vẫn được lưu với trạng thái Thiếu tài khoản.</p>
                    </div>
                    <div class="form-grid">
                      <div class="form-group" :class="{ 'has-field-error': showCounterFieldError('guardianName') }">
                        <label for="guardian-name">Họ tên người giám hộ <span class="req">*</span></label>
                        <input
                          id="guardian-name"
                          v-model="form.guardianName"
                          type="text"
                          placeholder="Họ tên cha / mẹ / người đại diện"
                          maxlength="100"
                          :disabled="modalSubmitting"
                          :aria-invalid="showCounterFieldError('guardianName') ? 'true' : undefined"
                          :required="isChild"
                          @input="onCounterGuardianInput"
                          @blur="markCounterFieldTouched('guardianName'); onCounterGuardianBlur()"
                        />
                        <small v-if="showCounterFieldError('guardianName')" class="field-error-text" role="alert">{{ counterFieldErrors.guardianName }}</small>
                      </div>
                      <div class="form-group" :class="{ 'has-field-error': showCounterFieldError('guardianRelation') }">
                        <label for="guardian-relation">Quan hệ với trẻ <span class="req">*</span></label>
                        <select
                          id="guardian-relation"
                          v-model="form.guardianRelation"
                          :disabled="modalSubmitting"
                          :required="isChild"
                          @change="markCounterFieldTouched('guardianRelation')"
                        >
                          <option value="Bố/Mẹ">Bố/Mẹ</option>
                          <option value="Ông/Bà">Ông/Bà</option>
                          <option value="Người giám hộ hợp pháp">Người giám hộ hợp pháp</option>
                        </select>
                        <small v-if="showCounterFieldError('guardianRelation')" class="field-error-text" role="alert">{{ counterFieldErrors.guardianRelation }}</small>
                      </div>
                    </div>
                    <div class="guardian-lookup-panel">
                      <label for="counter-guardian-search" class="guardian-lookup-label">Liên kết tài khoản người giám hộ (không tự động gắn theo SĐT)</label>
                      <div class="guardian-lookup-row">
                        <input
                          id="counter-guardian-search"
                          v-model.trim="guardianLookupKeyword"
                          type="text"
                          placeholder="Nhập SĐT hoặc họ tên người giám hộ để tra cứu"
                          :disabled="modalSubmitting || guardianLookupBusy"
                        />
                        <button
                          type="button"
                          class="app-btn app-btn--secondary"
                          :disabled="modalSubmitting || guardianLookupBusy"
                          @click="searchGuardianCandidates"
                        >
                          {{ guardianLookupBusy ? 'Đang tìm…' : '🔍 Tra cứu' }}
                        </button>
                      </div>
                      <div v-if="confirmedGuardianPatient" class="guardian-confirmed-pill">
                        <span>✓ Sẽ liên kết giám hộ: <strong>{{ confirmedGuardianPatient.fullName }}</strong> ({{ confirmedGuardianPatient.patientCode }} · {{ confirmedGuardianPatient.phone }})</span>
                        <button type="button" class="link-btn" :disabled="modalSubmitting" @click="clearConfirmedGuardian">Bỏ chọn</button>
                      </div>
                      <div v-else-if="guardianCandidates.length" class="guardian-candidate-picker">
                        <select v-model.number="selectedGuardianCandidateId" :disabled="modalSubmitting">
                          <option :value="0">Chọn hồ sơ người giám hộ đã đối chiếu…</option>
                          <option
                            v-for="candidate in guardianCandidates"
                            :key="candidate.patientId"
                            :value="candidate.patientId"
                            :disabled="candidate.hasUserAccount === false"
                          >
                            {{ candidate.fullName }} · {{ candidate.phone }} · {{ candidate.patientCode }}{{ candidate.hasUserAccount === false ? ' — Chưa có tài khoản' : ' — Có tài khoản' }}
                          </option>
                        </select>
                        <button
                          type="button"
                          class="app-btn app-btn--primary"
                          :disabled="modalSubmitting || !selectedGuardianCandidateId"
                          @click="confirmSelectedGuardian"
                        >
                          Xác nhận người giám hộ
                        </button>
                      </div>
                      <p v-else-if="guardianLookupSearched && !guardianLookupBusy" class="guardian-lookup-empty">
                        Chưa tìm thấy hồ sơ người lớn có tài khoản phù hợp. Nếu tiếp tục đặt lịch, hồ sơ trẻ vẫn được lưu với trạng thái <strong>Thiếu tài khoản</strong> để cập nhật sau.
                      </p>
                    </div>
                    <label class="confirm-checkbox guardian-counter-confirmation">
                      <input
                        id="guardian-verified-counter"
                        v-model="form.guardianVerifiedAtCounter"
                        type="checkbox"
                        @change="markCounterFieldTouched('guardianVerifiedAtCounter')"
                      />
                      <span>Tôi đã xác minh trực tiếp người giám hộ tại quầy.</span>
                    </label>
                    <small v-if="showCounterFieldError('guardianVerifiedAtCounter')" class="field-error-text" role="alert">{{ counterFieldErrors.guardianVerifiedAtCounter }}</small>
                  </div>
                </fieldset>

                <!-- ================= MỤC 2: CHỌN LỊCH KHÁM ================= -->
                <fieldset class="form-section">
                  <legend class="section-legend">2. Thời gian khám</legend>

                  <div class="form-grid">
                    <div class="form-group grid-full booking-date-field" :class="{ 'has-field-error': showCounterFieldError('appointmentDate') }">
                      <label for="modal-day">Ngày khám <span class="req">*</span></label>
                      <div class="booking-date-layout">
                        <BookingDatePicker
                          v-model="form.appointmentDate"
                          input-id="modal-day"
                          compact-label="Ngày khám"
                          :min="minCounterAppointmentDate"
                          :max="maxBookingDate"
                          :today="bookingToday"
                          :calendar-target="bookingCalendarPane"
                          compact editable-month-year show-quick-days
                          :disabled="modalSubmitting"
                          required
                          @change="markCounterFieldTouched('appointmentDate')"
                        />
                        <div ref="bookingCalendarPane" class="booking-calendar-pane"></div>
                      </div>
                      <small v-if="showCounterFieldError('appointmentDate')" class="field-error-text" role="alert">{{ counterFieldErrors.appointmentDate }}</small>
                      <small>{{ BOOKING_DATE_LIMIT_NOTICE }}</small>
                      <small v-if="counterBookingWindow.isAfterHours" class="form-hint" role="status">
                        🌙 {{ AFTER_HOURS_BOOKING_NOTICE }}
                      </small>
                    </div>
                    <div class="form-group grid-full" :class="{ 'has-field-error': showCounterFieldError('slot') }">
                      <label for="modal-slot">Buổi khám <span class="req">*</span></label>
                      <BookingTimeInput
                        input-id="modal-slot"
                        v-model="form.slot"
                        :slots="slots"
                        :selected-date="form.appointmentDate"
                        :slot-duration-minutes="scheduleDuration"
                        hide-ended-sessions
                        :disabled="modalSubmitting || scheduleLoading"
                        @update:model-value="markCounterFieldTouched('slot')"
                      />
                      <small v-if="showCounterFieldError('slot')" class="field-error-text" role="alert">{{ counterFieldErrors.slot }}</small>
                      <small v-if="scheduleLoading" class="form-hint">Đang tải cấu hình buổi khám…</small>
                    </div>
                  </div>

                  <div class="form-group" :class="{ 'has-field-error': showCounterFieldError('notes') }">
                    <label for="modal-notes">Nội dung đặt lịch / Triệu chứng ban đầu</label>
                    <textarea
                      id="modal-notes"
                      v-model.trim="form.notes"
                      rows="2"
                      maxlength="500"
                      placeholder="Ghi chú triệu chứng đau nhức, nhu cầu khám, nhổ răng, chỉnh nha..."
                      :disabled="modalSubmitting"
                      :aria-invalid="showCounterFieldError('notes') ? 'true' : undefined"
                      @blur="markCounterFieldTouched('notes')"
                    ></textarea>
                    <small v-if="showCounterFieldError('notes')" class="field-error-text" role="alert">{{ counterFieldErrors.notes }}</small>
                  </div>
                </fieldset>

                <!-- Dialog footer -->
                <div class="dialog-footer">
                  <button
                    type="button"
                    class="app-btn app-btn--secondary"
                    :disabled="modalSubmitting"
                    @click="closeBookingModal"
                  >
                    Hủy bỏ
                  </button>
                  <button
                    type="submit"
                    class="app-btn app-btn--primary btn-submit-booking"
                    :disabled="modalSubmitting || checkingPatient"
                  >
                    <span v-if="checkingPatient">Đang đối chiếu hồ sơ…</span>
                    <span v-else>Kiểm tra &amp; tiếp tục →</span>
                  </button>
                </div>
              </form>

              <!-- Bước 2: Đối chiếu & xác nhận toàn bộ thông tin trước khi đặt lịch -->
              <section v-else class="booking-review-panel" aria-labelledby="counter-review-title">
                <div class="booking-review-head">
                  <h3 id="counter-review-title">Kiểm tra &amp; xác nhận thông tin đặt lịch</h3>
                  <p>Vui lòng đối chiếu lại toàn bộ thông tin bên dưới với khách hàng trước khi lưu lịch hẹn.</p>
                </div>

                <div v-if="counterWillAutoCheckIn" class="recognition-banner recognition-matched">
                  <div class="recog-title">🎫 <strong>Sẽ tự động cấp số chờ ngay sau khi xác nhận</strong></div>
                  <p class="recog-sub">Khách đặt trong buổi đang diễn ra hôm nay nên hệ thống tạo lịch hẹn và đưa thẳng vào hàng đợi.</p>
                </div>

                <dl class="booking-review-grid">
                  <div>
                    <dt>Hồ sơ bệnh nhân</dt>
                    <dd>
                      <template v-if="matchedPatient">
                        Hồ sơ cũ: <strong>{{ matchedPatient.fullName }}</strong> (#{{ matchedPatient.patientCode }})
                      </template>
                      <template v-else>
                        <strong>Bệnh nhân mới</strong> (sẽ tự động tạo hồ sơ)
                      </template>
                    </dd>
                  </div>
                  <div>
                    <dt>Họ và tên</dt>
                    <dd><strong>{{ form.fullName.trim() }}</strong></dd>
                  </div>
                  <div>
                    <dt>{{ isChild ? 'SĐT người giám hộ' : 'Số điện thoại' }}</dt>
                    <dd>{{ form.phone.trim() }}</dd>
                  </div>
                  <div>
                    <dt>Ngày sinh</dt>
                    <dd>{{ formatDate(form.dateOfBirth) }} <span v-if="isChild" class="cell-linked-badge">Trẻ &lt;14 tuổi</span></dd>
                  </div>
                  <div>
                    <dt>Giới tính</dt>
                    <dd>{{ counterGenderLabel }}</dd>
                  </div>
                  <div v-if="!isChild">
                    <dt>{{ form.documentType === 'passport' ? 'Hộ chiếu' : 'CCCD' }}</dt>
                    <dd>
                      {{ maskCitizenId(form.cccd.trim()) }}
                      <template v-if="form.documentType === 'passport' && form.nationalityCode.trim()">
                        · Quốc gia: {{ form.nationalityCode.trim().toUpperCase() }}
                      </template>
                    </dd>
                  </div>
                  <template v-else>
                    <div>
                      <dt>Người giám hộ</dt>
                      <dd>{{ form.guardianName.trim() }} ({{ form.guardianRelation }})</dd>
                    </div>
                    <div>
                      <dt>Liên kết giám hộ</dt>
                      <dd>
                        <template v-if="confirmedGuardianPatient">
                          {{ confirmedGuardianPatient.fullName }} (#{{ confirmedGuardianPatient.patientCode }})
                        </template>
                        <template v-else-if="matchedPatient?.hasActiveGuardian">
                          Đã có người giám hộ liên kết
                        </template>
                        <template v-else>
                          Chưa liên kết (hồ sơ sẽ ghi trạng thái <strong>Thiếu tài khoản</strong>)
                        </template>
                      </dd>
                    </div>
                  </template>
                  <div>
                    <dt>Email</dt>
                    <dd>{{ form.email.trim() || 'Không cung cấp' }}</dd>
                  </div>
                  <div>
                    <dt>Địa chỉ</dt>
                    <dd>{{ form.address.trim() || 'Không cung cấp' }}</dd>
                  </div>
                  <div>
                    <dt>Ngày khám</dt>
                    <dd><strong>{{ formatDate(form.appointmentDate) }}</strong></dd>
                  </div>
                  <div>
                    <dt>Buổi khám</dt>
                    <dd><strong>{{ formatSessionLabel(form.slot) }}</strong></dd>
                  </div>
                  <div class="booking-review-full">
                    <dt>Ghi chú / Triệu chứng</dt>
                    <dd>{{ form.notes.trim() || 'Không có ghi chú' }}</dd>
                  </div>
                </dl>

                <label class="confirm-checkbox booking-review-confirm">
                  <input
                    id="counter-review-confirmed"
                    v-model="bookingReviewConfirmed"
                    type="checkbox"
                    :disabled="modalSubmitting"
                  />
                  <span>Tôi đã kiểm tra và xác nhận toàn bộ thông tin trên chính xác với khách hàng.</span>
                </label>

                <div class="dialog-footer">
                  <button
                    type="button"
                    class="app-btn app-btn--secondary"
                    :disabled="modalSubmitting"
                    @click="backToBookingForm"
                  >
                    ← Quay lại chỉnh sửa
                  </button>
                  <button
                    type="button"
                    class="app-btn app-btn--primary btn-submit-booking"
                    :disabled="modalSubmitting || !bookingReviewConfirmed || !isFormValid"
                    @click="submitBookingModal"
                  >
                    <span v-if="modalSubmitting">Đang kiểm tra &amp; đặt lịch…</span>
                    <span v-else>✓ Xác nhận đặt lịch</span>
                  </button>
                </div>
              </section>
            </div>
          </div>
        </div>
      </div>
      </Transition>
    </Teleport>

    <!-- Hộp thoại Camera quét CCCD -->
    <CameraCccdScanner
      :is-open="isCameraOpen"
      @close="closeCameraScanner"
      @success="handleCccdScanned"
    />

    <!-- Dialog kiểm tra & xác nhận tiếp đón / in số thứ tự sau khi quét QR CCCD -->
    <dialog
      ref="quickQrDialog"
      class="custom-dialog quick-qr-dialog"
      aria-labelledby="quick-qr-title"
      @cancel.prevent="closeQuickQrDialog"
    >
      <div v-if="quickQrReview" class="dialog-content">
        <div class="dialog-header">
          <div class="dialog-title-wrap">
            <span class="dialog-icon">📷</span>
            <div>
              <h2 id="quick-qr-title" class="dialog-title">Kiểm tra &amp; xác nhận thông tin từ QR CCCD</h2>
              <p class="dialog-subtitle">Đối chiếu thông tin công dân, lịch hẹn và nhấn xác nhận để cấp / in số thứ tự.</p>
            </div>
          </div>
          <button type="button" class="dialog-close-btn" :disabled="qrCheckInBusy" @click="closeQuickQrDialog">✕</button>
        </div>

        <div class="quick-qr-body">
          <div class="quick-qr-citizen-card">
            <div class="summary-main-row">
              <strong>{{ quickQrReview.identity.fullName }}</strong>
              <span class="badge-code">CCCD: {{ quickQrReview.maskedCitizenId }}</span>
            </div>
            <div class="summary-meta-row">
              <span>🎂 {{ formatDate(quickQrReview.identity.dateOfBirth) }}</span>
              <span>⚧ {{ quickQrReview.identity.gender === 'Male' ? 'Nam' : quickQrReview.identity.gender === 'Female' ? 'Nữ' : 'Khác' }}</span>
              <span v-if="quickQrReview.existingPatient">🏷️ Hồ sơ #{{ quickQrReview.patientCode || quickQrReview.existingPatient.patientId }}</span>
              <span v-else>🆕 Khách chưa có hồ sơ (tạo hồ sơ &amp; tài khoản khi xác nhận)</span>
            </div>
            <div v-if="quickQrReview.existingPatient?.phone" class="summary-meta-row">
              <span>📞 SĐT hồ sơ: {{ quickQrReview.existingPatient.phone }}</span>
            </div>
          </div>

          <div v-if="quickQrReview.mode === 'already-open' && quickQrReview.existingTicket" class="quick-qr-match-box">
            <strong>🎫 Bệnh nhân đã có lượt chờ hôm nay: STT #{{ quickQrReview.existingTicket.queueNumber }}</strong>
            <span>Trạng thái hiện tại: {{ quickQrReview.existingTicket.statusText || 'Đang chờ / đang phục vụ' }}. Bạn có thể in lại phiếu số thứ tự cho khách hàng hoặc mở lượt chờ.</span>
          </div>

          <div v-if="quickQrReview.matchedAppointment" class="quick-qr-match-box">
            <strong>📅 Khớp lịch hẹn hôm nay #{{ quickQrReview.matchedAppointment.appointmentId }}</strong>
            <span>
              {{ formatSessionLabel(quickQrReview.matchedAppointment.slotTime) }} ({{ quickQrReview.matchedAppointment.slotTime.slice(0, 5) }})
              · {{ quickQrReview.matchedAppointment.source === 'Online' ? 'Trực tuyến' : 'Tại quầy' }}
              <template v-if="quickQrReview.matchedAppointment.patientPhone"> · 📞 {{ quickQrReview.matchedAppointment.patientPhone }}</template>
            </span>
          </div>

          <div v-if="quickQrReview.debtCheckFailed" class="alert-box alert-error" role="alert">
            ⚠️ Không kiểm tra được công nợ hiện tại của hồ sơ. Vui lòng đối chiếu trước khi xác nhận cấp số.
          </div>
          <div v-else-if="quickQrReview.debt && quickQrReview.debt.totalOutstandingDebt > 0" class="quick-qr-debt-box" role="alert">
            <strong>⚠️ Cảnh báo dư nợ chưa thanh toán: {{ formatCurrency(quickQrReview.debt.totalOutstandingDebt) }}</strong>
            <span v-if="quickQrReview.debt.invoiceCodes.length">Hóa đơn: {{ quickQrReview.debt.invoiceCodes.join(', ') }}</span>
          </div>
          <div v-else-if="quickQrReview.existingPatient && quickQrReview.mode === 'ready-confirm'" class="quick-qr-clean-box">
            <strong>✓ Hồ sơ hợp lệ · Không có dư nợ chưa thanh toán</strong>
            <span>Sẵn sàng xác nhận tiếp đón và in phiếu số thứ tự cho khách hàng.</span>
          </div>

          <div v-if="quickQrReview.mode === 'soft-guest-confirm' || (quickQrReview.mode === 'ready-confirm' && !quickQrReview.existingPatient && quickQrReview.matchedAppointment)" class="dialog-form">
            <p class="quick-qr-hint">
              {{ quickQrReview.mode === 'ready-confirm'
                ? 'Kiểm tra lại số điện thoại liên hệ trên lịch đặt trực tuyến trước khi xác nhận cấp hồ sơ, tài khoản và in số thứ tự:'
                : 'Tìm thấy lịch đặt trực tuyến khớp tên và ngày sinh. Vui lòng xác nhận số điện thoại liên hệ để tạo hồ sơ, cấp tài khoản và in số thứ tự:' }}
            </p>
            <div class="form-group">
              <label for="quick-qr-phone">Số điện thoại liên hệ (10 số) <span class="req">*</span></label>
              <input
                id="quick-qr-phone"
                v-model.trim="quickQrPhone"
                type="tel"
                maxlength="10"
                placeholder="09xxxxxxxx"
                :disabled="qrCheckInBusy"
              />
            </div>
          </div>

          <div v-else-if="quickQrReview.mode === 'existing-walkin'" class="quick-qr-hint">
            Bệnh nhân chưa có lịch hẹn chờ đến hôm nay. Chọn Đặt lịch tại quầy để mở biểu mẫu đã điền sẵn thông tin.
          </div>

          <div v-else-if="quickQrReview.mode === 'ambiguous' || quickQrReview.mode === 'phone-mismatch'" class="quick-qr-candidates">
            <p class="quick-qr-hint">
              {{ quickQrReview.mode === 'phone-mismatch'
                ? 'Họ tên và ngày sinh khớp lịch đặt trực tuyến nhưng số điện thoại khác hồ sơ. Vui lòng mở Tiếp đón chi tiết để đối chiếu:'
                : 'Có nhiều lịch hẹn phù hợp hôm nay. Chọn đúng lịch cần tiếp đón:' }}
            </p>
            <div v-for="appt in quickQrReview.candidateAppointments" :key="appt.appointmentId" class="quick-qr-candidate-row">
              <div>
                <strong>#{{ appt.appointmentId }} · {{ formatSessionLabel(appt.slotTime) }} ({{ appt.slotTime.slice(0, 5) }})</strong>
                <div class="patient-cell-code">
                  {{ appt.patientName }}
                  <template v-if="appt.patientPhone"> · 📞 {{ appt.patientPhone }}</template>
                </div>
              </div>
              <RouterLink
                class="action-btn action-btn--checkin"
                :to="`/management/queue/check-in?appointmentId=${appt.appointmentId}`"
                @click="closeQuickQrDialog"
              >
                Tiếp đón →
              </RouterLink>
            </div>
          </div>

          <div v-else-if="quickQrReview.mode === 'no-appointment'" class="quick-qr-hint">
            Không tìm thấy hồ sơ hay lịch hẹn chờ đến hôm nay khớp với CCCD vừa quét. Nhấn nút bên dưới để đặt lịch tại quầy (tự điền sẵn thông tin CCCD).
          </div>
          <div v-else-if="quickQrReview.mode === 'future-appointment'" class="quick-qr-candidates">
            <p>Khách đã có lịch hẹn sắp tới. Tiếp đón vào đúng ngày hẹn.</p>
            <ul>
              <li v-for="appt in quickQrReview.candidateAppointments" :key="appt.appointmentId">
                #{{ appt.appointmentId }} · {{ formatDate(appt.appointmentDate) }} · {{ appt.slotTime.slice(0, 5) }}
              </li>
            </ul>
          </div>

          <div v-if="quickQrError" class="alert-box alert-error" role="alert">
            ⚠️ {{ quickQrError }}
          </div>
        </div>

        <div class="dialog-actions">
          <button type="button" class="app-btn app-btn--secondary" :disabled="qrCheckInBusy" @click="closeQuickQrDialog">Đóng</button>
          <button
            v-if="quickQrReview.mode === 'existing-walkin' || quickQrReview.mode === 'no-appointment'"
            type="button"
            class="app-btn app-btn--outline"
            :disabled="qrCheckInBusy"
            @click="openBookingFromQuickQr"
          >
            🛎️ Đặt lịch tại quầy
          </button>
          <RouterLink
            v-if="quickQrReview.mode === 'already-open' && quickQrReview.existingTicket"
            class="app-btn app-btn--outline"
            :to="`/management/queue/today?queueEntryId=${quickQrReview.existingTicket.queueEntryId}`"
            @click="closeQuickQrDialog"
          >
            Mở lượt chờ →
          </RouterLink>
          <button
            v-if="quickQrReview.mode === 'already-open' && quickQrReview.existingTicket"
            type="button"
            class="app-btn app-btn--primary"
            :disabled="qrCheckInBusy"
            @click="confirmPrintOpenQuickQrTicket"
          >
            🖨️ In số thứ tự
          </button>
          <button
            v-if="quickQrReview.mode === 'ready-confirm' || quickQrReview.mode === 'debt-confirm' || quickQrReview.mode === 'soft-guest-confirm'"
            type="button"
            class="app-btn app-btn--primary"
            :disabled="qrCheckInBusy || (!quickQrReview.existingPatient && !/^0[0-9]{9}$/.test(quickQrPhone.trim()))"
            @click="confirmQuickQrDialogCheckIn"
          >
            {{ qrCheckInBusy ? 'Đang cấp số…' : 'Xác nhận tiếp đón & in số thứ tự' }}
          </button>
        </div>
      </div>
    </dialog>

    <!-- Phôi in Phiếu Số Thứ Tự (chỉ hiển thị khi @media print được kích hoạt) -->
    <Teleport to="body">
      <div
        v-if="printableQueueTicket"
        class="queue-ticket-print-root"
        aria-hidden="true"
      >
        <article class="queue-ticket-slip">
          <header class="queue-ticket-slip-header">
            <strong class="queue-ticket-slip-clinic">PHÒNG KHÁM NHA KHOA HOÀNG GIA</strong>
            <span class="queue-ticket-slip-title">PHIẾU SỐ THỨ TỰ KHÁM BỆNH</span>
          </header>
          <div class="queue-ticket-slip-number-wrap">
            <span class="queue-ticket-slip-label">SỐ THỨ TỰ</span>
            <strong class="queue-ticket-slip-number">#{{ printableQueueTicket.queueNumber }}</strong>
          </div>
          <div class="queue-ticket-slip-meta">
            <div><span>Thời gian:</span> <strong>{{ printableTicketTime }}</strong></div>
          </div>
        </article>
      </div>
    </Teleport>

    <!-- Dialog xác nhận hủy lịch hẹn đã chốt -->
    <dialog
      ref="cancelDialog"
      class="custom-dialog"
      aria-labelledby="cancel-title"
      @cancel.prevent="closeDeskCancel"
    >
      <div v-if="selectedCancelItem" class="dialog-content">
        <div class="dialog-header">
          <div class="dialog-title-wrap">
            <span class="dialog-icon">⚠️</span>
            <div>
              <h2 id="cancel-title" class="dialog-title">Hủy lịch hẹn #{{ selectedCancelItem.appointmentId }}</h2>
              <p class="dialog-subtitle">Bệnh nhân: <strong>{{ selectedCancelItem.patientName }}</strong></p>
            </div>
          </div>
          <button type="button" class="dialog-close-btn" :disabled="deskBusy" @click="closeDeskCancel">✕</button>
        </div>
        <form class="dialog-form" @submit.prevent="submitDeskCancel">
          <div class="form-group">
            <label for="desk-cancel-reason">Lý do hủy <span class="req">*</span></label>
            <textarea
              id="desk-cancel-reason"
              v-model.trim="deskCancelReason"
              rows="3"
              maxlength="500"
              placeholder="Nhập lý do hủy lịch khám..."
              required
            ></textarea>
          </div>
          <label class="confirm-checkbox">
            <input v-model="deskCancelConfirmed" type="checkbox" />
            <span>Xác nhận hủy cuộc hẹn này và giải phóng giờ khám.</span>
          </label>
          <div class="dialog-actions">
            <button type="button" class="app-btn app-btn--secondary" :disabled="deskBusy" @click="closeDeskCancel">Hủy</button>
            <button type="submit" class="app-btn app-btn--danger" :disabled="deskBusy || !deskCancelConfirmed || !deskCancelReason.trim()">
              Xác nhận hủy hẹn
            </button>
          </div>
        </form>
      </div>
    </dialog>
  </main>
</template>

<script setup lang="ts">
import DateFilterPicker from '@/components/DateFilterPicker.vue';
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import axios from 'axios';
import {
  appointmentsService,
  type AppointmentResponse
} from '@/services/appointments';
import {
  patientsService,
  type PatientSummary,
  type PatientDetails,
  type PatientPayload
} from '@/services/patients';
import { patientGuardiansService } from '@/services/patientGuardians';
import {
  qrPatientIntakeService,
  type ScannedIdentity
} from '@/services/qrPatientIntake';
import {
  queueService,
  type OutstandingDebtResponse,
  type QueueEntryResponse
} from '@/services/queue';
import {
  findPrioritizedQrMatch,
  maskCitizenId,
  matchesDeskSearch,
  type ExistingPatientSnapshot
} from '@/utils/appointmentQrMatch';
import { useBookingSchedule } from '@/composables/useBookingSchedule';
import { isUnderFourteen } from '@/utils/patientAge';
import { capitalizeVietnameseName } from '@/utils/vietnameseName';
import BookingDatePicker from '@/components/BookingDatePicker.vue';
import {
  AFTER_HOURS_BOOKING_NOTICE,
  BOOKING_DATE_LIMIT_NOTICE,
  addIsoDays,
  getVietnamNow,
  isValidIsoDay,
  latestBookingDate
} from '@/utils/bookingWindow';
import BookingTimeInput from '@/components/BookingTimeInput.vue';
import AppointmentRescheduling from '@/components/AppointmentRescheduling.vue';
import CameraCccdScanner from '@/components/CameraCccdScanner.vue';
import { formatIsoDateDdMmYyyy, formatVnd } from '@/utils/formatters';

// ============================================================================
// STATE CHUNG
// ============================================================================
const route = useRoute();
const router = useRouter();

function syncTabFromQuery(tabQuery: unknown) {
  if (tabQuery === 'counter') {
    openBookingModal();
  }
}

const globalSuccess = ref('');
const globalError = ref('');

function showSuccess(msg: string) {
  globalSuccess.value = msg;
  globalError.value = '';
  setTimeout(() => {
    if (globalSuccess.value === msg) globalSuccess.value = '';
  }, 6000);
}

function showError(msg: string) {
  globalError.value = msg;
}

const todayDateStr = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'Asia/Ho_Chi_Minh',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit'
}).format(new Date());
const bookingToday = ref(todayDateStr);
const minCounterBirthDate = computed(() => `${Number(bookingToday.value.slice(0, 4)) - 120}-01-01`);
const maxBookingDate = computed(() => latestBookingDate(bookingToday.value));
function vietnamDateTime(): { date: string; time: string } {
  const date = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Asia/Ho_Chi_Minh', year: 'numeric', month: '2-digit', day: '2-digit'
  }).format(new Date());
  const time = new Intl.DateTimeFormat('en-GB', {
    timeZone: 'Asia/Ho_Chi_Minh', hour: '2-digit', minute: '2-digit', hourCycle: 'h23'
  }).format(new Date());
  return { date, time };
}

function formatDate(iso: string): string {
  return formatIsoDateDdMmYyyy(iso, '—', { preserveUnparsed: true });
}

function formatSessionLabel(slot?: string | null): string {
  if (!slot) return 'Chưa chọn buổi';
  return slot.slice(0, 5) < '12:00' ? 'Buổi sáng' : 'Buổi chiều';
}

function parseRequestNotes(notes?: string | null): { guardian: string | null; note: string | null } {
  if (!notes) return { guardian: null, note: null };
  const match = notes.match(/\[Giám hộ:\s*([^\]]+)\]/);
  const guardian = match ? match[1].trim() : null;
  const cleaned = notes.replace(/\[Giám hộ:\s*[^\]]+\]/g, '').trim();
  return { guardian, note: cleaned || null };
}

function onCounterNameInput() {
  if (!matchedPatient.value) form.value.fullName = capitalizeVietnameseName(form.value.fullName, false);
}

function onCounterNameBlur() {
  if (!matchedPatient.value) form.value.fullName = capitalizeVietnameseName(form.value.fullName, true);
  void checkExistingPatient();
}

function onCounterGuardianInput() {
  form.value.guardianName = capitalizeVietnameseName(form.value.guardianName, false);
}

function onCounterGuardianBlur() {
  form.value.guardianName = capitalizeVietnameseName(form.value.guardianName, true);
}

function formatStatus(st: string): string {
  switch (st) {
    case 'Scheduled': return 'Đang chờ đến';
    case 'CheckedIn': return 'Đã tiếp đón';
    case 'Completed': return 'Hoàn tất';
    case 'Cancelled': return 'Đã hủy';
    default: return st;
  }
}

function formatCurrency(amount: number): string {
  return formatVnd(amount);
}

// ============================================================================
// 1. LOGIC LỊCH HẸN CHỜ ĐẾN THEO NGÀY (DESK APPOINTMENTS - TRỰC TUYẾN & QUẦY)
// ============================================================================
const deskPageSize = 100;
const deskDate = ref(todayDateStr);
const deskRangeFrom = ref(todayDateStr);
const deskShowAllUpcoming = ref(false);
const upcomingEndDate = computed(() => latestBookingDate(deskRangeFrom.value));
const deskSearchKeyword = ref('');
const deskRows = ref<AppointmentResponse[]>([]);
const filteredDeskRows = computed(() =>
  deskRows.value.filter(row => matchesDeskSearch(row, deskSearchKeyword.value))
);
const deskPage = ref(1);
const deskTotal = ref(0);
const deskHasNext = ref(false);
const deskBusy = ref(false);
const deskLoading = ref(false);

const cancelDialog = ref<HTMLDialogElement | null>(null);
const selectedCancelItem = ref<AppointmentResponse | null>(null);
const deskCancelReason = ref('');
const deskCancelConfirmed = ref(false);

async function loadDesk(page = 1) {
  deskLoading.value = true;
  deskBusy.value = true;
  try {
    const data = deskShowAllUpcoming.value
      ? await appointmentsService.getForDesk(
          undefined,
          page,
          'Scheduled',
          deskPageSize,
          deskRangeFrom.value,
          upcomingEndDate.value
        )
      : await appointmentsService.getForDesk(
          deskDate.value,
          page,
          'Scheduled',
          deskPageSize
        );
    deskRows.value = data.items;
    deskPage.value = page;
    deskTotal.value = data.totalCount;
    deskHasNext.value = data.hasNextPage;
  } catch {
    // Không block view chính nếu API desk lỗi
  } finally {
    deskLoading.value = false;
    deskBusy.value = false;
  }
}

function onDeskDateChange() {
  deskShowAllUpcoming.value = false;
  void loadDesk(1);
}

function setDeskToday() {
  if (!deskShowAllUpcoming.value && deskDate.value === todayDateStr) return;
  deskShowAllUpcoming.value = false;
  deskDate.value = todayDateStr;
  void loadDesk(1);
}

function showAllUpcomingDesk() {
  deskRangeFrom.value = vietnamDateTime().date;
  deskShowAllUpcoming.value = true;
  void loadDesk(1);
}

function resetDeskFilters() {
  deskShowAllUpcoming.value = false;
  deskDate.value = todayDateStr;
  deskSearchKeyword.value = '';
  void loadDesk(1);
}

function chooseDeskCancel(item: AppointmentResponse) {
  selectedCancelItem.value = item;
  deskCancelReason.value = '';
  deskCancelConfirmed.value = false;
  cancelDialog.value?.showModal();
}

function closeDeskCancel() {
  selectedCancelItem.value = null;
  cancelDialog.value?.close();
}

interface ApiErrorLike {
  response?: {
    data?: {
      message?: string;
    };
  };
  message?: string;
}

function asApiError(error: unknown): ApiErrorLike {
  return typeof error === 'object' && error !== null ? (error as ApiErrorLike) : {};
}

async function submitDeskCancel() {
  if (!selectedCancelItem.value || !deskCancelConfirmed.value || !deskCancelReason.value.trim()) return;
  deskBusy.value = true;
  try {
    await appointmentsService.cancel(selectedCancelItem.value.appointmentId, deskCancelReason.value.trim());
    showSuccess(`Đã hủy lịch hẹn #${selectedCancelItem.value.appointmentId} thành công.`);
    closeDeskCancel();
    loadDesk(deskPage.value);
  } catch (err: unknown) {
    showError(asApiError(err).response?.data?.message || 'Không thể hủy lịch hẹn.');
  } finally {
    deskBusy.value = false;
  }
}

// ============================================================================
// 3. LOGIC MODAL ĐẶT LỊCH KHÁM (ĐIỀN THỦ CÔNG / QUÉT CCCD TỰ ĐỘNG CHECK HỒ SƠ)
// ============================================================================
type QuickQrReviewMode =
  | 'ready-confirm'
  | 'debt-confirm'
  | 'soft-guest-confirm'
  | 'existing-walkin'
  | 'already-open'
  | 'ambiguous'
  | 'phone-mismatch'
  | 'future-appointment'
  | 'no-appointment';

interface QuickQrReviewState {
  mode: QuickQrReviewMode;
  identity: ScannedIdentity;
  maskedCitizenId: string;
  existingPatient: ExistingPatientSnapshot | null;
  patientCode?: string;
  matchedAppointment: AppointmentResponse | null;
  candidateAppointments: AppointmentResponse[];
  debt: OutstandingDebtResponse | null;
  debtCheckFailed: boolean;
  existingTicket?: QueueEntryResponse | null;
}

const isBookingModalOpen = ref(false);
const bookingStep = ref<'form' | 'confirm'>('form');
const bookingReviewConfirmed = ref(false);
const bookingValidationAttempted = ref(false);
const touchedCounterFields = ref<Record<string, boolean>>({});
const lookupBlockingError = ref('');
const bookingCalendarPane = ref<HTMLElement | null>(null);
const birthCalendarPane = ref<HTMLElement | null>(null);
const isCameraOpen = ref(false);
const cameraScanMode = ref<'booking' | 'quickCheckIn'>('booking');
const modalSubmitting = ref(false);
const modalError = ref('');

let disposed = false;
let quickQrSequence = 0;
const quickQrDialog = ref<HTMLDialogElement | null>(null);
const qrCheckInBusy = ref(false);
const quickQrIdentity = ref<ScannedIdentity | null>(null);
const quickQrReview = ref<QuickQrReviewState | null>(null);
const quickQrPhone = ref('');
const quickQrError = ref('');
const quickCheckInTicket = ref<QueueEntryResponse | null>(null);
const quickCheckInAlreadyOpen = ref(false);
const printableQueueTicket = ref<QueueEntryResponse | null>(null);
const printableTicketTime = ref('');

// Bệnh nhân đã nhận diện được trong hệ thống
const matchedPatient = ref<PatientSummary | PatientDetails | null>(null);
const patientCandidates = ref<PatientSummary[]>([]);
const checkingPatient = ref(false);
const lastScannedIdentity = ref<ScannedIdentity | null>(null);
const guardianLookupKeyword = ref('');
const guardianLookupBusy = ref(false);
const guardianLookupSearched = ref(false);
const guardianCandidates = ref<PatientSummary[]>([]);
const selectedGuardianCandidateId = ref(0);
const confirmedGuardianPatient = ref<PatientSummary | null>(null);

// Form nhập thông tin đặt lịch (tương tự trang web + thêm CCCD & Địa chỉ)
const form = ref({
  fullName: '',
  phone: '',
  dateOfBirth: '',
  gender: 'Male' as 'Male' | 'Female' | 'Other',
  cccd: '',
  documentType: 'citizenId' as 'citizenId' | 'passport',
  nationalityCode: '',
  address: '',
  email: '',
  guardianName: '',
  guardianRelation: 'Bố/Mẹ',
  guardianVerifiedAtCounter: false,
  appointmentDate: todayDateStr,
  slot: '',
  notes: ''
});

// Dùng mốc ngày Việt Nam thống nhất với check-in và booking công khai.
const isChild = computed(() => !!form.value.dateOfBirth && isUnderFourteen(form.value.dateOfBirth));

watch(isChild, (child) => {
  if (child) {
    form.value.cccd = '';
    form.value.nationalityCode = '';
    lastScannedIdentity.value = null;
    isCameraOpen.value = false;
  }
  guardianLookupKeyword.value = '';
  guardianLookupSearched.value = false;
  guardianCandidates.value = [];
  selectedGuardianCandidateId.value = 0;
  confirmedGuardianPatient.value = null;
});

async function searchGuardianCandidates() {
  const keyword = guardianLookupKeyword.value.trim() || form.value.phone.trim();
  if (!keyword) return;
  guardianLookupKeyword.value = keyword;
  guardianLookupBusy.value = true;
  guardianLookupSearched.value = true;
  confirmedGuardianPatient.value = null;
  selectedGuardianCandidateId.value = 0;
  try {
    const page = await patientsService.search({ keyword, page: 1, pageSize: 20 });
    guardianCandidates.value = page.items.filter(
      p => !isUnderFourteen(p.dateOfBirth) && p.patientId !== matchedPatient.value?.patientId
    );
  } catch {
    guardianCandidates.value = [];
  } finally {
    guardianLookupBusy.value = false;
  }
}

function confirmSelectedGuardian() {
  const chosen = guardianCandidates.value.find(c => c.patientId === selectedGuardianCandidateId.value);
  if (!chosen || chosen.hasUserAccount === false) return;
  confirmedGuardianPatient.value = chosen;
  if (!form.value.guardianName.trim()) {
    form.value.guardianName = chosen.fullName;
  }
  form.value.guardianVerifiedAtCounter = true;
}

function clearConfirmedGuardian() {
  confirmedGuardianPatient.value = null;
  selectedGuardianCandidateId.value = 0;
}

const { slots, revision: scheduleRevision, duration: scheduleDuration, loading: scheduleLoading, load: loadSchedule } = useBookingSchedule(false);

function addMinutesToHhmm(hhmm: string, minutes: number): string {
  const [h, m] = hhmm.slice(0, 5).split(':').map(Number);
  if (!Number.isFinite(h) || !Number.isFinite(m)) return hhmm;
  const total = Math.min(24 * 60, h * 60 + m + Math.max(0, minutes));
  return `${String(Math.floor(total / 60)).padStart(2, '0')}:${String(total % 60).padStart(2, '0')}`;
}

function resolveCounterSessionEnds(slotList: readonly string[], durationMinutes?: number): { morningEnd: string; afternoonEnd: string } {
  const duration = durationMinutes && durationMinutes > 0 ? durationMinutes : 30;
  const morningSlots = slotList.filter(s => s < '12:00');
  const afternoonSlots = slotList.filter(s => s >= '12:00');
  const lastMorning = morningSlots[morningSlots.length - 1];
  const lastAfternoon = afternoonSlots[afternoonSlots.length - 1];
  return {
    morningEnd: lastMorning ? addMinutesToHhmm(lastMorning, duration) : '12:00',
    afternoonEnd: lastAfternoon ? addMinutesToHhmm(lastAfternoon, duration) : '20:00'
  };
}

const counterBookingWindow = computed(() => {
  const now = getVietnamNow();
  const today = bookingToday.value;
  const maxDate = latestBookingDate(today);
  const { afternoonEnd } = resolveCounterSessionEnds(slots.value, scheduleDuration?.value);
  const isClosedToday = today === now.date && slots.value.length > 0 && now.time >= afternoonEnd;
  if (isClosedToday) {
    const tomorrow = addIsoDays(today, 1);
    return { minDate: tomorrow, maxDate, defaultDate: tomorrow, isAfterHours: true };
  }
  return { minDate: today, maxDate, defaultDate: today, isAfterHours: false };
});

const minCounterAppointmentDate = computed(() => counterBookingWindow.value.minDate);

function isCounterSlotEnded(appointmentDate: string, slot: string): boolean {
  if (!appointmentDate || !slot || !slots.value.length) return false;
  const now = getVietnamNow();
  if (appointmentDate !== now.date) return false;
  const { morningEnd, afternoonEnd } = resolveCounterSessionEnds(slots.value, scheduleDuration?.value);
  const sessionEnd = slot.slice(0, 5) < '12:00' ? morningEnd : afternoonEnd;
  return now.time >= sessionEnd;
}

watch(
  [() => counterBookingWindow.value.minDate, () => slots.value],
  () => {
    if (!isBookingModalOpen.value) return;
    if (form.value.appointmentDate && form.value.appointmentDate < minCounterAppointmentDate.value) {
      form.value.appointmentDate = minCounterAppointmentDate.value;
      form.value.slot = '';
      return;
    }
    if (form.value.slot && isCounterSlotEnded(form.value.appointmentDate, form.value.slot)) {
      form.value.slot = '';
    }
  }
);

function resetForm() {
  bookingToday.value = vietnamDateTime().date;
  bookingStep.value = 'form';
  bookingReviewConfirmed.value = false;
  bookingValidationAttempted.value = false;
  touchedCounterFields.value = {};
  lookupBlockingError.value = '';
  form.value = {
    fullName: '',
    phone: '',
    dateOfBirth: '',
    gender: 'Male',
    cccd: '',
    documentType: 'citizenId',
    nationalityCode: '',
    address: '',
    email: '',
    guardianName: '',
    guardianRelation: 'Bố/Mẹ',
    guardianVerifiedAtCounter: false,
    appointmentDate: minCounterAppointmentDate.value,
    slot: '',
    notes: ''
  };
  matchedPatient.value = null;
  patientCandidates.value = [];
  lastScannedIdentity.value = null;
  guardianLookupKeyword.value = '';
  guardianLookupSearched.value = false;
  guardianCandidates.value = [];
  selectedGuardianCandidateId.value = 0;
  confirmedGuardianPatient.value = null;
  modalError.value = '';
}

function openBookingModal() {
  resetForm();
  isBookingModalOpen.value = true;
  void loadSchedule();
}

function closeBookingModal() {
  if (modalSubmitting.value) return;
  isBookingModalOpen.value = false;
}

// Tự động kiểm tra hồ sơ bệnh nhân khi Lễ tân điền CCCD hoặc Số điện thoại
let checkSeq = 0;
async function checkExistingPatient() {
  const currentSeq = ++checkSeq;
  const cccd = form.value.cccd.trim();
  const phone = form.value.phone.trim();
  matchedPatient.value = null;
  patientCandidates.value = [];
  lookupBlockingError.value = '';
  modalError.value = '';
  if (!cccd && (!phone || !form.value.fullName.trim() || !form.value.dateOfBirth)) return;

  checkingPatient.value = true;
  try {
    // CCCD đối soát chính xác; không tự nhận diện theo số điện thoại dùng chung.
    if (form.value.documentType === 'citizenId' && /^[0-9]{12}$/.test(cccd)) {
      const check = await qrPatientIntakeService.lookup(cccd);
      if (currentSeq !== checkSeq) return;
      if (check.existing && !check.existing.isActive) {
        lookupBlockingError.value = 'Hồ sơ theo CCCD đã ngừng hoạt động. Vui lòng nhờ Admin đối soát trước khi đặt lịch.';
        modalError.value = lookupBlockingError.value;
        return;
      }
      if (check.existing?.isActive) {
        const patient = await patientsService.getById(check.existing.patientId);
        if (currentSeq === checkSeq) {
          matchedPatient.value = patient;
          // Nếu người nhập có thông tin mâu thuẫn, yêu cầu đối chiếu thay vì ghi đè âm thầm.
          if (form.value.fullName && form.value.fullName.trim().toLocaleLowerCase('vi') !== patient.fullName.trim().toLocaleLowerCase('vi') ||
              form.value.dateOfBirth && form.value.dateOfBirth !== patient.dateOfBirth.slice(0, 10) ||
              form.value.phone && form.value.phone !== patient.phone) {
            matchedPatient.value = null;
            lookupBlockingError.value = 'Thông tin trên hồ sơ không khớp dữ liệu đã nhập. Vui lòng kiểm tra lại trước khi tiếp tục.';
            modalError.value = lookupBlockingError.value;
            return;
          }
          if (!form.value.fullName) form.value.fullName = patient.fullName;
          if (!form.value.phone) form.value.phone = patient.phone;
          if (!form.value.dateOfBirth) form.value.dateOfBirth = patient.dateOfBirth.slice(0, 10);
          if (!form.value.gender && patient.gender) form.value.gender = patient.gender as 'Male' | 'Female' | 'Other';
          if (!form.value.address && patient.address) form.value.address = patient.address;
          return;
        }
      }
    }
    if (!form.value.fullName.trim() || !form.value.dateOfBirth || !/^0[0-9]{9}$/.test(phone)) return;
    const searchRes = await patientsService.search({ keyword: form.value.fullName.trim(), page: 1, pageSize: 50 });
    if (currentSeq !== checkSeq) return;
    const candidates = searchRes.items.filter(patient =>
      patient.phone === phone &&
      patient.dateOfBirth.slice(0, 10) === form.value.dateOfBirth &&
      patient.fullName.trim().toLocaleLowerCase('vi') === form.value.fullName.trim().toLocaleLowerCase('vi')
    );
    if (candidates.length) {
      if (currentSeq !== checkSeq) return;
      patientCandidates.value = candidates;
    }
  } catch {
    if (currentSeq === checkSeq) matchedPatient.value = null;
  } finally {
    if (currentSeq === checkSeq) checkingPatient.value = false;
  }
}

function onCounterDocumentTypeChanged() {
  form.value.cccd = '';
  form.value.nationalityCode = '';
  lastScannedIdentity.value = null;
  matchedPatient.value = null;
  patientCandidates.value = [];
  lookupBlockingError.value = '';
  modalError.value = '';
  if (touchedCounterFields.value.cccd) touchedCounterFields.value.cccd = false;
  if (touchedCounterFields.value.nationalityCode) touchedCounterFields.value.nationalityCode = false;
}

function selectExistingPatient(patient: PatientSummary) {
  matchedPatient.value = patient;
  patientCandidates.value = [];
  form.value.fullName = patient.fullName;
  form.value.phone = patient.phone;
  form.value.dateOfBirth = patient.dateOfBirth.slice(0, 10);
  form.value.gender = (patient.gender as 'Male' | 'Female' | 'Other') || 'Other';
}

function openBookingCamera() {
  cameraScanMode.value = 'booking';
  isCameraOpen.value = true;
}

function openQuickQrScanner() {
  if (deskBusy.value || qrCheckInBusy.value) return;
  cameraScanMode.value = 'quickCheckIn';
  isCameraOpen.value = true;
}

function closeCameraScanner() {
  isCameraOpen.value = false;
}

function clearQuickQrMemory() {
  quickQrIdentity.value = null;
  quickQrReview.value = null;
  quickQrPhone.value = '';
  quickQrError.value = '';
}

function finishQueueTicketPrint() {
  if (typeof document !== 'undefined') {
    document.body.classList.remove('queue-ticket-printing');
  }
  if (typeof window !== 'undefined') {
    window.removeEventListener('afterprint', finishQueueTicketPrint);
  }
  printableQueueTicket.value = null;
  printableTicketTime.value = '';
}

async function printQueueTicket(entry: QueueEntryResponse) {
  if (disposed) return;
  finishQueueTicketPrint();
  printableQueueTicket.value = entry;
  printableTicketTime.value = `${formatDate(entry.queueDate)} · ${vietnamDateTime().time}`;
  await nextTick();
  if (disposed || printableQueueTicket.value?.queueEntryId !== entry.queueEntryId) return;
  if (typeof document !== 'undefined') {
    document.body.classList.add('queue-ticket-printing');
  }
  if (typeof window !== 'undefined') {
    window.addEventListener('afterprint', finishQueueTicketPrint, { once: true });
    try {
      window.print();
    } catch {
      finishQueueTicketPrint();
    }
  }
}

function closeQuickQrDialog() {
  if (qrCheckInBusy.value) return;
  clearQuickQrMemory();
  quickQrDialog.value?.close();
}

async function fetchScheduledAppointments(date?: string): Promise<AppointmentResponse[]> {
  const items: AppointmentResponse[] = [];
  for (let page = 1; ; page++) {
    const res = await appointmentsService.getForDesk(date, page, 'Scheduled', 100);
    items.push(...res.items);
    if (!res.hasNextPage) break;
  }
  return items;
}

async function executeQuickCheckIn(
  patientId: number,
  matchedAppointmentId: number | null,
  citizenId: string,
  phone: string,
  guestIdentity: ScannedIdentity | null,
  guestAppointment: AppointmentResponse | null = null
): Promise<QueueEntryResponse> {
  const payload = patientId === 0 && matchedAppointmentId && guestIdentity
    ? {
        patientId: 0,
        appointmentId: matchedAppointmentId,
        dentistId: null,
        notes: guestAppointment?.notes || null,
        citizenId: citizenId.trim(),
        phone: phone.trim(),
        documentType: 1 as const,
        nationalityCode: null,
        fullName: (guestIdentity.fullName || guestAppointment?.patientName || '').trim(),
        dateOfBirth: guestIdentity.dateOfBirth.slice(0, 10),
        gender: guestIdentity.gender || 'Other',
        email: guestAppointment?.patientEmail || null,
        address: guestIdentity.address?.trim() || null
      }
    : {
        patientId,
        appointmentId: matchedAppointmentId,
        dentistId: null,
        notes: null,
        citizenId: citizenId.trim(),
        phone: phone.trim(),
        documentType: 1 as const,
        nationalityCode: null
      };

  const entry = await queueService.checkIn(payload);
  quickCheckInAlreadyOpen.value = false;
  quickCheckInTicket.value = entry;
  showSuccess(
    `Đã tiếp đón ${entry.patientName} (STT #${entry.queueNumber})` +
    (matchedAppointmentId ? ` theo lịch hẹn #${matchedAppointmentId}.` : ' (vãng lai).')
  );
  if (deskShowAllUpcoming.value || deskDate.value === todayDateStr) {
    await loadDesk(1);
  }
  return entry;
}

async function handleQuickQrCheckInScan(data: { raw: string; identity: ScannedIdentity }) {
  globalError.value = '';
  quickQrError.value = '';
  quickCheckInTicket.value = null;
  quickCheckInAlreadyOpen.value = false;

  if (isUnderFourteen(data.identity.dateOfBirth)) {
    showError('Trẻ dưới 14 tuổi không dùng CCCD riêng. Vui lòng tiếp đón cùng người giám hộ tại Tiếp đón & Check-in.');
    return;
  }

  const seq = ++quickQrSequence;
  qrCheckInBusy.value = true;
  quickQrIdentity.value = data.identity;
  const masked = maskCitizenId(data.identity.citizenId);

  try {
    const scanDate = new Intl.DateTimeFormat('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh', dateStyle: 'short' }).format(new Date());
    const [lookupRes, todayScheduled] = await Promise.all([
      qrPatientIntakeService.lookup(data.identity.citizenId),
      fetchScheduledAppointments(scanDate)
    ]);
    if (disposed || seq !== quickQrSequence) return;

    if (lookupRes.existing && !lookupRes.existing.isActive) {
      clearQuickQrMemory();
      showError('Hồ sơ theo CCCD đã ngừng hoạt động. Vui lòng nhờ Admin đối soát trước khi tiếp đón.');
      return;
    }

    let existingPatientDetails: PatientDetails | null = null;
    let existingSnapshot: ExistingPatientSnapshot | null = null;
    let debt: OutstandingDebtResponse | null = null;
    let debtCheckFailed = false;

    if (lookupRes.existing?.isActive) {
      existingPatientDetails = await patientsService.getById(lookupRes.existing.patientId);
      if (disposed || seq !== quickQrSequence) return;

      const openEntries = await queueService.getOpenCheckInEntries([existingPatientDetails.patientId]);
      if (disposed || seq !== quickQrSequence) return;

      if (openEntries.length > 0) {
        const open = openEntries[0];
        const openTicket: QueueEntryResponse = {
          queueEntryId: open.queueEntryId,
          patientId: existingPatientDetails.patientId,
          patientCode: existingPatientDetails.patientCode,
          patientName: existingPatientDetails.fullName,
          appointmentId: null,
          dentistId: null,
          dentistName: null,
          chairNumber: null,
          roomName: null,
          visitId: null,
          queueDate: open.queueDate,
          queueNumber: open.queueNumber,
          isPriority: false,
          status: 1,
          statusText: 'Đang chờ / đang phục vụ',
          canMarkAbsent: false,
          canCancelConsultation: false,
          notes: null
        };
        quickQrReview.value = {
          mode: 'already-open',
          identity: data.identity,
          maskedCitizenId: masked,
          existingPatient: {
            patientId: existingPatientDetails.patientId,
            fullName: existingPatientDetails.fullName,
            dateOfBirth: existingPatientDetails.dateOfBirth,
            phone: existingPatientDetails.phone
          },
          patientCode: existingPatientDetails.patientCode,
          matchedAppointment: null,
          candidateAppointments: [],
          debt: null,
          debtCheckFailed: false,
          existingTicket: openTicket
        };
        quickQrDialog.value?.showModal();
        return;
      }

      try {
        debt = await queueService.getOutstandingDebt(existingPatientDetails.patientId);
      } catch {
        debtCheckFailed = true;
      }
      if (disposed || seq !== quickQrSequence) return;

      existingSnapshot = {
        patientId: existingPatientDetails.patientId,
        fullName: existingPatientDetails.fullName,
        dateOfBirth: existingPatientDetails.dateOfBirth,
        phone: existingPatientDetails.phone
      };
    }

    const match = findPrioritizedQrMatch(data.identity, existingSnapshot, todayScheduled);
    if (match.kind === 'existing-patient-walkin' || match.kind === 'no-appointment') {
      const futureScheduled = (await fetchScheduledAppointments()).filter(row => row.appointmentDate > scanDate);
      if (disposed || seq !== quickQrSequence) return;
      const futureMatch = findPrioritizedQrMatch(data.identity, existingSnapshot, futureScheduled);
      const candidates = ('appointment' in futureMatch ? [futureMatch.appointment]
        : 'appointments' in futureMatch ? futureMatch.appointments : []);
      if (candidates.length) {
        quickQrReview.value = {
          mode: 'future-appointment', identity: data.identity, maskedCitizenId: masked,
          existingPatient: existingSnapshot, matchedAppointment: null, candidateAppointments: candidates,
          debt: null, debtCheckFailed: false
        };
        quickQrDialog.value?.showModal();
        return;
      }
    }

    if (match.kind === 'linked-appointment' || match.kind === 'existing-patient-unlinked-appointment') {
      const hasDebtOrCheckFailure = debtCheckFailed || (debt !== null && debt.totalOutstandingDebt > 0);
      quickQrReview.value = {
        mode: hasDebtOrCheckFailure ? 'debt-confirm' : 'ready-confirm',
        identity: data.identity,
        maskedCitizenId: masked,
        existingPatient: existingSnapshot,
        patientCode: existingPatientDetails?.patientCode,
        matchedAppointment: match.appointment,
        candidateAppointments: [],
        debt,
        debtCheckFailed
      };
    } else if (match.kind === 'existing-patient-walkin') {
      quickQrReview.value = {
        mode: 'existing-walkin',
        identity: data.identity,
        maskedCitizenId: masked,
        existingPatient: existingSnapshot,
        patientCode: existingPatientDetails?.patientCode,
        matchedAppointment: null,
        candidateAppointments: [],
        debt,
        debtCheckFailed
      };
    } else if (match.kind === 'phone-mismatch-unlinked') {
      quickQrReview.value = {
        mode: 'phone-mismatch',
        identity: data.identity,
        maskedCitizenId: masked,
        existingPatient: existingSnapshot,
        patientCode: existingPatientDetails?.patientCode,
        matchedAppointment: null,
        candidateAppointments: match.appointments,
        debt,
        debtCheckFailed
      };
    } else if (match.kind === 'guest-appointment') {
      quickQrPhone.value = (match.appointment.patientPhone ?? '').trim();
      const hasValidPhone = /^0[0-9]{9}$/.test(quickQrPhone.value);
      quickQrReview.value = {
        mode: match.exactMatch && hasValidPhone ? 'ready-confirm' : 'soft-guest-confirm',
        identity: data.identity,
        maskedCitizenId: masked,
        existingPatient: null,
        matchedAppointment: match.appointment,
        candidateAppointments: [],
        debt: null,
        debtCheckFailed: false
      };
    } else if (match.kind === 'ambiguous-appointments') {
      quickQrReview.value = {
        mode: 'ambiguous',
        identity: data.identity,
        maskedCitizenId: masked,
        existingPatient: null,
        matchedAppointment: null,
        candidateAppointments: match.appointments,
        debt: null,
        debtCheckFailed: false
      };
    } else {
      quickQrReview.value = {
        mode: 'no-appointment',
        identity: data.identity,
        maskedCitizenId: masked,
        existingPatient: null,
        matchedAppointment: null,
        candidateAppointments: [],
        debt: null,
        debtCheckFailed: false
      };
    }

    quickQrDialog.value?.showModal();
  } catch (err: unknown) {
    clearQuickQrMemory();
    const message = axios.isAxiosError(err)
      ? err.response?.data?.message || 'Không thể tự động tiếp đón từ CCCD vừa quét. Vui lòng thử lại hoặc đối chiếu thủ công.'
      : 'Không thể tự động tiếp đón từ CCCD vừa quét. Vui lòng thử lại hoặc đối chiếu thủ công.';
    showError(message);
  } finally {
    if (seq === quickQrSequence) {
      qrCheckInBusy.value = false;
    }
  }
}

async function confirmPrintOpenQuickQrTicket() {
  const existing = quickQrReview.value?.existingTicket;
  if (!existing || qrCheckInBusy.value) return;
  quickCheckInAlreadyOpen.value = true;
  quickCheckInTicket.value = existing;
  clearQuickQrMemory();
  quickQrDialog.value?.close();
  await printQueueTicket(existing);
}

async function confirmQuickQrDialogCheckIn() {
  const review = quickQrReview.value;
  if (!review?.matchedAppointment || qrCheckInBusy.value) return;
  quickQrError.value = '';
  qrCheckInBusy.value = true;
  try {
    let createdEntry: QueueEntryResponse | null = null;
    if (review.existingPatient) {
      createdEntry = await executeQuickCheckIn(
        review.existingPatient.patientId,
        review.matchedAppointment?.appointmentId ?? null,
        review.identity.citizenId,
        review.existingPatient.phone,
        null
      );
    } else if (review.matchedAppointment) {
      const phone = quickQrPhone.value.trim();
      if (!/^0[0-9]{9}$/.test(phone)) {
        quickQrError.value = 'Vui lòng nhập số điện thoại 10 số bắt đầu bằng 0 trước khi cấp số.';
        return;
      }
      createdEntry = await executeQuickCheckIn(
        0,
        review.matchedAppointment.appointmentId,
        review.identity.citizenId,
        phone,
        review.identity,
        review.matchedAppointment
      );
    }
    clearQuickQrMemory();
    quickQrDialog.value?.close();
    if (createdEntry) {
      await printQueueTicket(createdEntry);
    }
  } catch (err: unknown) {
    quickQrError.value = axios.isAxiosError(err)
      ? err.response?.data?.message || 'Không thể check-in từ thông tin đối chiếu. Vui lòng kiểm tra lại.'
      : 'Không thể check-in từ thông tin đối chiếu.';
  } finally {
    qrCheckInBusy.value = false;
  }
}

function openBookingModalWithIdentity(identity: ScannedIdentity, phone = '') {
  resetForm();
  isBookingModalOpen.value = true;
  void loadSchedule();
  lastScannedIdentity.value = identity;
  form.value.fullName = identity.fullName;
  form.value.dateOfBirth = identity.dateOfBirth;
  form.value.gender = identity.gender;
  form.value.cccd = identity.citizenId;
  form.value.documentType = 'citizenId';
  form.value.nationalityCode = '';
  form.value.address = identity.address;
  form.value.phone = phone;
  void checkExistingPatient();
}

function openBookingFromQuickQr() {
  const review = quickQrReview.value;
  if (!review) return;
  const scanned = review.identity;
  const phone = review.existingPatient?.phone;
  clearQuickQrMemory();
  quickQrDialog.value?.close();
  openBookingModalWithIdentity(scanned, phone);
}

// Xử lý khi quét thẻ CCCD thành công: điều hướng theo ngữ cảnh nút gọi
async function handleCccdScanned(data: { raw: string; identity: ScannedIdentity }) {
  isCameraOpen.value = false;
  if (cameraScanMode.value === 'booking') isBookingModalOpen.value = false;
  await handleQuickQrCheckInScan(data);
}

type CounterFieldKey =
  | 'fullName'
  | 'phone'
  | 'dateOfBirth'
  | 'gender'
  | 'cccd'
  | 'nationalityCode'
  | 'address'
  | 'email'
  | 'guardianName'
  | 'guardianRelation'
  | 'guardianVerifiedAtCounter'
  | 'appointmentDate'
  | 'slot'
  | 'notes';

const COUNTER_FIELD_FOCUS_IDS: Partial<Record<CounterFieldKey, string>> = {
  fullName: 'form-name',
  phone: 'form-phone',
  dateOfBirth: 'counter-dob',
  gender: 'form-gender',
  cccd: 'form-cccd',
  nationalityCode: 'form-nationality',
  address: 'form-address',
  email: 'form-email',
  guardianName: 'guardian-name',
  guardianRelation: 'guardian-relation',
  guardianVerifiedAtCounter: 'guardian-verified-counter',
  appointmentDate: 'modal-day',
  slot: 'modal-slot',
  notes: 'modal-notes'
};

const COUNTER_EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

function markCounterFieldTouched(field: CounterFieldKey) {
  touchedCounterFields.value = { ...touchedCounterFields.value, [field]: true };
}

function getCounterFieldErrors(): Partial<Record<CounterFieldKey, string>> {
  const f = form.value;
  const errors: Partial<Record<CounterFieldKey, string>> = {};
  const name = f.fullName.trim();
  const phone = f.phone.trim();
  const email = f.email.trim();
  const address = f.address.trim();
  const notes = f.notes.trim();
  const cccd = f.cccd.trim();
  const nationality = f.nationalityCode.trim();

  if (!name || name.length < 2) {
    errors.fullName = 'Vui lòng nhập họ và tên bệnh nhân (tối thiểu 2 ký tự).';
  } else if (name.length > 100) {
    errors.fullName = 'Họ và tên tối đa 100 ký tự.';
  }

  if (!/^0[0-9]{9}$/.test(phone)) {
    errors.phone = 'Số điện thoại phải gồm đúng 10 chữ số và bắt đầu bằng số 0.';
  }

  if (!f.dateOfBirth) {
    errors.dateOfBirth = 'Vui lòng chọn ngày sinh.';
  } else if (!isValidIsoDay(f.dateOfBirth)) {
    errors.dateOfBirth = 'Ngày sinh không hợp lệ.';
  } else if (f.dateOfBirth < minCounterBirthDate.value || f.dateOfBirth > bookingToday.value) {
    errors.dateOfBirth = `Ngày sinh phải trong khoảng ${formatDate(minCounterBirthDate.value)} – ${formatDate(bookingToday.value)}.`;
  }

  if (!['Male', 'Female', 'Other'].includes(f.gender)) {
    errors.gender = 'Vui lòng chọn giới tính.';
  }

  if (isChild.value) {
    const guardianName = f.guardianName.trim();
    if (!guardianName || guardianName.length < 2) {
      errors.guardianName = 'Vui lòng nhập họ tên người giám hộ (tối thiểu 2 ký tự).';
    }
    if (!f.guardianRelation.trim()) {
      errors.guardianRelation = 'Vui lòng chọn quan hệ với trẻ.';
    }
    if (!f.guardianVerifiedAtCounter) {
      errors.guardianVerifiedAtCounter = 'Vui lòng xác nhận đã đối chiếu người giám hộ trực tiếp tại quầy.';
    }
  } else if (f.documentType === 'citizenId') {
    if (!/^[0-9]{12}$/.test(cccd)) {
      errors.cccd = 'Số CCCD phải gồm đúng 12 chữ số.';
    }
  } else if (f.documentType === 'passport') {
    if (!/^[A-Za-z0-9]{6,12}$/.test(cccd)) {
      errors.cccd = 'Số hộ chiếu gồm 6–12 chữ cái hoặc chữ số.';
    }
    if (!/^[A-Za-z]{2,3}$/.test(nationality)) {
      errors.nationalityCode = 'Mã quốc gia cấp hộ chiếu gồm 2–3 chữ cái (ví dụ: VN).';
    }
  }

  if (email && (email.length > 100 || !COUNTER_EMAIL_RE.test(email))) {
    errors.email = 'Địa chỉ email không đúng định dạng.';
  }

  if (address.length > 200) {
    errors.address = 'Địa chỉ cư trú tối đa 200 ký tự.';
  }

  if (!f.appointmentDate) {
    errors.appointmentDate = 'Vui lòng chọn ngày khám.';
  } else if (!isValidIsoDay(f.appointmentDate)) {
    errors.appointmentDate = 'Ngày khám không hợp lệ.';
  } else if (f.appointmentDate > maxBookingDate.value) {
    errors.appointmentDate = BOOKING_DATE_LIMIT_NOTICE;
  } else if (f.appointmentDate < minCounterAppointmentDate.value) {
    errors.appointmentDate = counterBookingWindow.value.isAfterHours
      ? AFTER_HOURS_BOOKING_NOTICE
      : 'Không thể đặt lịch hẹn trong quá khứ.';
  }

  if (!f.slot) {
    errors.slot = 'Vui lòng chọn buổi khám.';
  } else if (isCounterSlotEnded(f.appointmentDate, f.slot)) {
    errors.slot = 'Buổi khám đã kết thúc trong ngày. Vui lòng chọn buổi còn hoạt động hoặc ngày khác.';
  }

  if (notes.length > 500) {
    errors.notes = 'Ghi chú đặt lịch tối đa 500 ký tự.';
  }

  return errors;
}

const counterFieldErrors = computed(() => getCounterFieldErrors());

function showCounterFieldError(field: CounterFieldKey): boolean {
  return Boolean(
    counterFieldErrors.value[field] &&
    (bookingValidationAttempted.value || touchedCounterFields.value[field])
  );
}

const counterGenderLabel = computed(() => {
  if (form.value.gender === 'Male') return 'Nam';
  if (form.value.gender === 'Female') return 'Nữ';
  return 'Khác';
});

const counterWillAutoCheckIn = computed(() => {
  const f = form.value;
  if (!f.appointmentDate || !f.slot) return false;
  const now = getVietnamNow();
  return f.appointmentDate === now.date && now.time >= f.slot.slice(0, 5) && !isCounterSlotEnded(f.appointmentDate, f.slot);
});

// Kiểm tra tính hợp lệ của toàn bộ form đặt lịch
const isFormValid = computed(() => {
  if (lookupBlockingError.value) return false;
  if (patientCandidates.value.length && !matchedPatient.value) return false;
  return Object.keys(counterFieldErrors.value).length === 0;
});

function validateCounterBookingBeforeConfirm(): string | null {
  bookingToday.value = vietnamDateTime().date;
  const errors = getCounterFieldErrors();
  if (errors.appointmentDate) return errors.appointmentDate;
  if (errors.slot) {
    if (form.value.slot && isCounterSlotEnded(form.value.appointmentDate, form.value.slot)) {
      form.value.slot = '';
    }
    return errors.slot;
  }
  if (lookupBlockingError.value) return lookupBlockingError.value;
  if (patientCandidates.value.length && !matchedPatient.value) {
    return 'Đã tìm thấy hồ sơ trùng thông tin. Vui lòng chọn đúng hồ sơ bệnh nhân trước khi tiếp tục.';
  }
  const orderedKeys = Object.keys(COUNTER_FIELD_FOCUS_IDS) as CounterFieldKey[];
  const firstKey = orderedKeys.find(key => errors[key]);
  if (firstKey) return errors[firstKey]!;
  return null;
}

function proceedToBookingReview() {
  if (modalSubmitting.value || checkingPatient.value) return;
  bookingValidationAttempted.value = true;
  modalError.value = '';
  const problem = validateCounterBookingBeforeConfirm();
  if (problem) {
    modalError.value = problem;
    const errors = getCounterFieldErrors();
    const firstKey = (Object.keys(COUNTER_FIELD_FOCUS_IDS) as CounterFieldKey[]).find(key => errors[key]);
    const focusId = firstKey ? COUNTER_FIELD_FOCUS_IDS[firstKey] : undefined;
    if (focusId && typeof document !== 'undefined') {
      void nextTick(() => {
        document.getElementById(focusId)?.focus?.();
      });
    }
    return;
  }
  bookingReviewConfirmed.value = false;
  bookingStep.value = 'confirm';
}

function backToBookingForm() {
  if (modalSubmitting.value) return;
  bookingReviewConfirmed.value = false;
  bookingStep.value = 'form';
}

// XÁC NHẬN ĐẶT LỊCH: Tạo hồ sơ nếu chưa có -> Tạo lịch hẹn (coi như đã duyệt)
async function submitBookingModal() {
  if (modalSubmitting.value) return;
  const problem = validateCounterBookingBeforeConfirm();
  if (problem) {
    bookingValidationAttempted.value = true;
    bookingStep.value = 'form';
    modalError.value = problem;
    return;
  }
  modalSubmitting.value = true;
  modalError.value = '';

  try {
    let patientId = 0;
    let patientName = form.value.fullName.trim();

    // 1. Nếu đã nhận diện được bệnh nhân cũ -> dùng luôn ID
    if (matchedPatient.value) {
      patientId = matchedPatient.value.patientId;
      patientName = matchedPatient.value.fullName;
    } else {
      // 2. Nếu chưa có hồ sơ -> Tạo mới
      // Nếu có CCCD từ quét mã: dùng qr-intake để lưu cả dữ liệu thẻ
      if (!isChild.value && form.value.documentType === 'citizenId' && /^[0-9]{12}$/.test(form.value.cccd.trim())) {
        const payload: PatientPayload = {
          fullName: form.value.fullName.trim(),
          dateOfBirth: form.value.dateOfBirth,
          gender: form.value.gender,
          phone: form.value.phone.trim(),
          email: form.value.email.trim() || null,
          address: form.value.address.trim() || null,
          confirmNotDuplicate: true
        };
        const created = lastScannedIdentity.value && form.value.cccd === lastScannedIdentity.value.citizenId
          ? await qrPatientIntakeService.create(lastScannedIdentity.value, payload)
          : await qrPatientIntakeService.createWithCitizenId(form.value.cccd.trim(), payload);
        patientId = created.patientId;
        patientName = created.fullName;
      } else {
        // Tạo hồ sơ thủ công bình thường
        const payload: PatientPayload = {
          fullName: form.value.fullName.trim(),
          dateOfBirth: form.value.dateOfBirth,
          gender: form.value.gender,
          phone: form.value.phone.trim(),
          email: form.value.email.trim() || null,
          address: form.value.address.trim() || null,
          confirmNotDuplicate: true
        };
        const created = await patientsService.create(payload);
        patientId = created.patientId;
        patientName = created.fullName;
      }
    }

    // 3. Tạo lịch hẹn chính thức (coi như đã duyệt)
    let notesText = form.value.notes.trim() || '';
    const appointment = await appointmentsService.create({
      patientId,
      appointmentDate: form.value.appointmentDate,
      slotTime: `${form.value.slot}:00`,
      notes: notesText || null,
      expectedScheduleRevision: scheduleRevision.value,
      citizenId: !isChild.value ? form.value.cccd.trim() : null,
      contactPhone: form.value.phone.trim(),
      guardianFullName: isChild.value ? form.value.guardianName.trim() : null,
      guardianRelationship: isChild.value ? form.value.guardianRelation : null,
      guardianVerifiedAtCounter: isChild.value && form.value.guardianVerifiedAtCounter,
      documentType: isChild.value ? null : form.value.documentType === 'passport' ? 2 : 1,
      nationalityCode: !isChild.value && form.value.documentType === 'passport' ? form.value.nationalityCode.trim().toUpperCase() : null
    });

    let guardianLinked = false;
    if (isChild.value && confirmedGuardianPatient.value && patientId > 0) {
      try {
        await patientGuardiansService.assign({
          guardianPatientId: confirmedGuardianPatient.value.patientId,
          wardPatientId: patientId,
          relationship: form.value.guardianRelation,
          verifiedAtCounter: true,
          notes: 'Liên kết người giám hộ khi đặt lịch tại quầy'
        });
        guardianLinked = true;
      } catch {
        // Non-fatal if ward already has an active guardian or needs manual follow-up in PatientDetailView.
      }
    }

    // Thông báo thành công kèm số thứ tự (nếu ca hôm nay)
    let successMessage = `Đặt lịch thành công cho bệnh nhân ${patientName} (Mã lịch #${appointment.appointmentId} · ${formatSessionLabel(form.value.slot)}). Lịch hẹn đã được duyệt và xác nhận!`;
    if (appointment.queueNumber) {
      successMessage += ` Số thứ tự tiếp đón: #${appointment.queueNumber}.`;
    }
    if (appointment.patientAccountCreated) {
      successMessage += ' Đã tạo tài khoản cá nhân; người bệnh cần kích hoạt lần đầu bằng OTP và đổi mật khẩu.';
    } else if (isChild.value) {
      successMessage += guardianLinked
        ? ' Đã liên kết tài khoản người giám hộ.'
        : (!matchedPatient.value?.hasActiveGuardian ? ' Hồ sơ trẻ đang mang trạng thái Thiếu tài khoản (chưa liên kết tài khoản người giám hộ).' : '');
    }

    isBookingModalOpen.value = false;
    showSuccess(successMessage);

    // Làm mới lại danh sách lịch hẹn
    loadDesk(1);
  } catch (err: unknown) {
    const apiErr = asApiError(err);
    modalError.value =
      apiErr.response?.data?.message || apiErr.message || 'Không thể hoàn tất đặt lịch. Vui lòng kiểm tra lại thông tin.';
  } finally {
    modalSubmitting.value = false;
  }
}

// Khởi chạy khi mount
watch(
  () => route?.query?.tab,
  (tabQuery) => {
    syncTabFromQuery(tabQuery);
  }
);

onMounted(() => {
  syncTabFromQuery(route?.query?.tab);
  if (route?.query?.scan === '1') {
    openQuickQrScanner();
    const { scan, ...query } = route.query;
    void router.replace({ query });
  }
  loadDesk(1);
});

onBeforeUnmount(() => {
  disposed = true;
  quickQrSequence++;
  isCameraOpen.value = false;
  finishQueueTicketPrint();
  clearQuickQrMemory();
  lastScannedIdentity.value = null;
  form.value.cccd = '';
});
</script>

<style scoped src="../assets/desk-filters.css"></style>

<style scoped>
.appointments-page {
  width: 100%;
  max-width: none;
  margin: 0;
  padding: 0;
  box-sizing: border-box;
  display: flex;
  flex-direction: column;
  gap: 1.25rem;
}

/* Header */
.header-banner {
  display: flex;
  align-items: center;
  justify-content: space-between;
  background: linear-gradient(135deg, #102e56 0%, #1a4275 100%);
  color: #ffffff;
  padding: 1.25rem 1.6rem;
  border-radius: 14px;
  box-shadow: 0 4px 16px rgba(16, 46, 86, 0.15);
  gap: 1rem 1.25rem;
  flex-wrap: wrap;
}

.header-icon-box {
  font-size: 2.35rem;
  background: rgba(255, 255, 255, 0.12);
  width: 56px;
  height: 56px;
  flex-shrink: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  border-radius: 12px;
}

.header-titles {
  flex: 1 1 280px;
  min-width: 0;
}

.header-title-row {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 0.65rem;
  margin: 0 0 0.35rem;
}

.header-titles h1 {
  font-size: 1.45rem;
  font-weight: 700;
  color: #ffffff;
  margin: 0;
}

.header-count-pill {
  display: inline-flex;
  align-items: center;
  padding: 0.25rem 0.75rem;
  border-radius: 9999px;
  font-size: 0.82rem;
  font-weight: 600;
  background: rgba(255, 255, 255, 0.16);
  border: 1px solid rgba(255, 255, 255, 0.28);
  color: #ffffff;
}

.header-titles .subtitle {
  font-size: 0.92rem;
  color: rgba(255, 255, 255, 0.92);
  opacity: 0.95;
  margin: 0;
}

.header-actions {
  display: flex;
  flex-shrink: 0;
  flex-wrap: wrap;
  gap: 0.65rem;
  align-items: center;
}

/* Nút bấm giao diện chung */
.app-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  box-sizing: border-box;
  gap: 0.45rem;
  padding: 0.55rem 1.05rem;
  font-size: 0.9rem;
  font-weight: 600;
  border-radius: 8px;
  border: 1px solid transparent;
  cursor: pointer;
  transition: all 0.15s ease;
  white-space: nowrap;
}

.app-btn:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.app-btn--primary {
  background: #2563eb;
  color: #ffffff;
}

.app-btn--primary:hover:not(:disabled) {
  background: #1d4ed8;
}

.app-btn--outline {
  background: #ffffff;
  color: #102e56;
  border-color: #cbd5e1;
}

.app-btn--outline:hover:not(:disabled) {
  background: #f8fafc;
  border-color: #94a3b8;
}

.app-btn--success {
  background: #16a34a;
  color: #ffffff;
}

.app-btn--success:hover:not(:disabled) {
  background: #15803d;
}

.app-btn--danger-outline {
  background: transparent;
  color: #dc2626;
  border-color: #fca5a5;
}

.app-btn--danger-outline:hover:not(:disabled) {
  background: #fef2f2;
  border-color: #ef4444;
}

.app-btn--danger {
  background: #dc2626;
  color: #ffffff;
}

.app-btn--danger:hover:not(:disabled) {
  background: #b91c1c;
}

.app-btn--secondary {
  background: #f1f5f9;
  color: #334155;
  border-color: #cbd5e1;
}

.app-btn--secondary:hover:not(:disabled) {
  background: #e2e8f0;
}

.app-btn--sm {
  padding: 0.4rem 0.8rem;
  font-size: 0.82rem;
}

.app-btn--xs {
  padding: 0.25rem 0.55rem;
  font-size: 0.78rem;
}

.btn-book-appointment {
  background: #e5b95e;
  color: #102e56;
  font-weight: 700;
  box-shadow: 0 2px 8px rgba(229, 185, 94, 0.4);
}

.btn-book-appointment:hover:not(:disabled) {
  background: #d8aa4e;
}

/* Thông báo alert */
.alert-box {
  padding: 0.85rem 1.25rem;
  border-radius: 8px;
  font-size: 0.92rem;
  font-weight: 500;
}

.alert-success {
  background: #f0fdf4;
  color: #166534;
  border: 1px solid #bbf7d0;
}

.alert-error {
  background: #fef2f2;
  color: #991b1b;
  border: 1px solid #fecaca;
}

/* Thanh chuyển Tab */
.appointments-tabs {
  display: flex;
  flex-wrap: wrap;
  gap: 0.45rem;
  padding: 0.4rem;
  background: #f1f5f9;
  border: 1px solid #dbe5ed;
  border-radius: 12px;
}

.appointments-tab-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 0.45rem;
  min-height: 42px;
  padding: 0.5rem 1rem;
  border: 1px solid transparent;
  border-radius: 9px;
  background: transparent;
  color: #475569;
  font-size: 0.9rem;
  font-weight: 700;
  cursor: pointer;
  transition: background-color 0.18s ease, color 0.18s ease, box-shadow 0.18s ease, transform 0.15s ease;
}

.appointments-tab-btn:hover:not(.is-active) {
  background: #e2e8f0;
  color: #102e56;
}

.appointments-tab-btn.is-active {
  background: #102e56;
  color: #ffffff;
  box-shadow: 0 3px 10px rgba(16, 46, 86, 0.22);
}

.appointments-tab-btn:focus-visible {
  outline: 3px solid rgba(2, 132, 199, 0.35);
  outline-offset: 2px;
}

.tab-badge {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: 1.5rem;
  padding: 0.1rem 0.45rem;
  border-radius: 9999px;
  background: rgba(15, 23, 42, 0.09);
  color: inherit;
  font-size: 0.76rem;
  font-weight: 750;
}

.appointments-tab-btn.is-active .tab-badge {
  background: rgba(255, 255, 255, 0.2);
}

.tab-badge--warn {
  background: #fef3c7;
  color: #b45309;
}

.appointments-tab-btn.is-active .tab-badge--warn {
  background: #e5b95e;
  color: #102e56;
}

.appointments-tab-stage {
  display: flex;
  flex-direction: column;
  gap: 1.5rem;
  min-width: 0;
}

/* Section Card */
.section-card {
  background: #ffffff;
  border: 1px solid #e2e8f0;
  border-radius: 12px;
  box-shadow: 0 2px 8px rgba(0, 0, 0, 0.04);
  padding: 1.5rem;
  min-width: 0;
}

/* Danh sách yêu cầu */
.empty-requests-state {
  text-align: center;
  padding: 3rem 1.5rem;
  background: #f8fafc;
  border-radius: 10px;
  border: 1px dashed #cbd5e1;
}

.empty-icon {
  font-size: 2.8rem;
  margin-bottom: 0.5rem;
}

.empty-requests-state h3 {
  font-size: 1.1rem;
  font-weight: 600;
  color: #334155;
  margin: 0 0 0.4rem;
}

.empty-requests-state p {
  color: #64748b;
  font-size: 0.9rem;
  margin: 0 0 1.25rem;
}

.requests-page-frame {
  min-width: 0;
}

.requests-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(100%, 340px), 1fr));
  gap: 1.15rem;
  list-style: none;
  padding: 0;
  margin: 0;
}

.request-card {
  border: 1px solid #e2e8f0;
  border-radius: 12px;
  padding: 1.25rem;
  background: #ffffff;
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
  min-width: 0;
  box-shadow: 0 1px 4px rgba(0, 0, 0, 0.03);
  transition: border-color 0.18s ease, box-shadow 0.18s ease, transform 0.18s ease;
}

.request-card:hover {
  border-color: #cbd5e1;
  box-shadow: 0 6px 18px rgba(16, 46, 86, 0.07);
  transform: translateY(-2px);
}

.request-card--active {
  border-color: #0284c7;
  box-shadow: 0 0 0 3px rgba(2, 132, 199, 0.16);
}

.request-card-header {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 0.5rem;
}

.patient-name {
  font-size: 1.05rem;
  font-weight: 700;
  color: #0f172a;
  margin: 0 0 0.25rem;
}

.badge-returning {
  display: inline-block;
  background: #dbeafe;
  color: #1e40af;
  font-size: 0.75rem;
  font-weight: 600;
  padding: 0.15rem 0.5rem;
  border-radius: 4px;
}

.badge-new {
  display: inline-block;
  background: #f1f5f9;
  color: #475569;
  font-size: 0.75rem;
  font-weight: 600;
  padding: 0.15rem 0.5rem;
  border-radius: 4px;
}

.badge-child {
  display: inline-flex;
  align-items: center;
  gap: 0.25rem;
  background: #e0f2fe;
  color: #0369a1;
  border: 1px solid #bae6fd;
  font-size: 0.75rem;
  font-weight: 700;
  padding: 0.15rem 0.5rem;
  border-radius: 999px;
}

.badge-overdue {
  display: inline-flex;
  align-items: center;
  gap: 0.25rem;
  background: #fffbeb;
  color: #92400e;
  border: 1px solid #fcd34d;
  font-size: 0.74rem;
  font-weight: 700;
  padding: 0.15rem 0.5rem;
  border-radius: 999px;
}

.request-guardian {
  background: #eff8ff;
  border: 1px solid #bfdbfe;
  border-left: 3px solid #1857b6;
  padding: 0.5rem 0.75rem;
  border-radius: 6px;
  font-size: 0.84rem;
  color: #102e56;
}

.summary-guardian {
  margin: 0.35rem 0 0;
  padding: 0.45rem 0.65rem;
  background: #eff8ff;
  border-radius: 6px;
  font-size: 0.84rem;
  color: #102e56;
}

.request-code {
  font-size: 0.78rem;
  font-weight: 600;
  color: #64748b;
  background: #f8fafc;
  padding: 0.2rem 0.45rem;
  border-radius: 4px;
}

.request-details {
  display: flex;
  flex-direction: column;
  gap: 0.4rem;
  font-size: 0.88rem;
}

.detail-item {
  display: flex;
  flex-wrap: wrap;
  gap: 0.3rem 0.5rem;
  min-width: 0;
}

.detail-label {
  color: #64748b;
  min-width: 105px;
}

.detail-val {
  color: #1e293b;
  font-weight: 500;
  overflow-wrap: anywhere;
}

.highlight-time {
  color: #0369a1;
  font-weight: 600;
}

.request-notes {
  background: #f8fafc;
  padding: 0.6rem 0.75rem;
  border-radius: 6px;
  font-size: 0.84rem;
  color: #334155;
  border-left: 3px solid #94a3b8;
  overflow-wrap: anywhere;
}

.notes-tag {
  font-weight: 600;
  color: #475569;
}

.request-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 0.6rem;
  margin-top: auto;
  padding-top: 0.6rem;
  border-top: 1px solid #f1f5f9;
}

.request-actions .app-btn {
  flex: 1 1 8.5rem;
}

.rejection-hint {
  font-size: 0.84rem;
  color: #991b1b;
  background: #fff5f5;
  border: 1px solid #fecaca;
  border-radius: 8px;
  padding: 0.65rem 0.85rem;
  margin: 0;
}

/* Lịch khám đã chốt */
.appointment-filters {
  margin-bottom: 1.25rem;
}

.search-input-wrap {
  position: relative;
  display: flex;
  align-items: center;
}

.search-input-wrap input {
  width: 100%;
  padding-right: 2.2rem;
}

.search-clear-btn {
  position: absolute;
  right: 0.45rem;
  width: 26px;
  height: 26px;
  border: none;
  border-radius: 50%;
  background: #e2e8f0;
  color: #475569;
  font-size: 0.78rem;
  font-weight: 700;
  cursor: pointer;
  display: inline-flex;
  align-items: center;
  justify-content: center;
}

.search-clear-btn:hover {
  background: #cbd5e1;
  color: #0f172a;
}

.quick-ticket-banner {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 0.85rem 1.25rem;
  padding: 0.95rem 1.2rem;
  background: linear-gradient(135deg, #ecfdf5 0%, #f0f9ff 100%);
  border: 1px solid #86efac;
  border-radius: 12px;
  box-shadow: 0 2px 8px rgba(15, 45, 89, 0.06);
}

.quick-ticket-info {
  display: flex;
  flex-direction: column;
  gap: 0.25rem;
  min-width: 0;
}

.quick-ticket-title-row {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 0.5rem;
  color: #0f172a;
}

.quick-ticket-badge {
  display: inline-flex;
  align-items: center;
  padding: 0.2rem 0.6rem;
  border-radius: 999px;
  background: #0f766e;
  color: #ffffff;
  font-size: 0.85rem;
  font-weight: 700;
}

.quick-ticket-sub {
  margin: 0;
  font-size: 0.86rem;
  color: #334155;
}

.quick-ticket-actions {
  display: flex;
  align-items: center;
  gap: 0.6rem;
}

.quick-qr-dialog {
  width: min(580px, calc(100% - 1.25rem));
}

.quick-qr-body {
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
  margin-top: 0.85rem;
}

.quick-qr-citizen-card {
  padding: 0.85rem 1rem;
  border-radius: 10px;
  background: #f8fafc;
  border: 1px solid #cbd5e1;
  display: grid;
  gap: 0.35rem;
}

.quick-qr-match-box {
  padding: 0.75rem 0.95rem;
  border-radius: 9px;
  background: #eff6ff;
  border: 1px solid #bfdbfe;
  display: flex;
  flex-direction: column;
  gap: 0.2rem;
  font-size: 0.88rem;
  color: #1e3a8a;
}

.quick-qr-debt-box {
  padding: 0.75rem 0.95rem;
  border-radius: 9px;
  background: #fffbeb;
  border: 1px solid #fcd34d;
  display: flex;
  flex-direction: column;
  gap: 0.2rem;
  font-size: 0.88rem;
  color: #92400e;
}

.quick-qr-clean-box {
  padding: 0.75rem 0.95rem;
  border-radius: 9px;
  background: #f0fdf4;
  border: 1px solid #86efac;
  display: flex;
  flex-direction: column;
  gap: 0.2rem;
  font-size: 0.88rem;
  color: #166534;
}

.quick-qr-hint {
  margin: 0;
  font-size: 0.88rem;
  color: #475569;
  line-height: 1.45;
}

.quick-qr-candidates {
  display: grid;
  gap: 0.55rem;
}

.quick-qr-candidate-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
  padding: 0.7rem 0.85rem;
  border: 1px solid #dbe5ed;
  border-radius: 8px;
  background: #f8fafc;
}

.appointment-filters {
  --desk-filter-date-width: 28rem;
}

.date-filter-controls {
  position: relative;
  display: grid;
  grid-template-columns: minmax(9.5rem, 1fr) auto auto;
  align-items: center;
  gap: .35rem;
}
.date-filter-controls :deep(.bdp-root) { position: static; }
.date-filter-controls :deep(.bdp-calendar-panel) { width: min(19rem, 100%); }
.date-today-chip {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 42px;
  padding: 0 .65rem;
  border: 1px solid #cbd5e1;
  border-radius: .55rem;
  background: #fff;
  color: #334155;
  font: inherit;
  font-size: .85rem;
  font-weight: 650;
  white-space: nowrap;
  cursor: pointer;
}
.date-today-chip:hover:not(:disabled),
.date-today-chip[aria-pressed="true"] {
  border-color: #93c5fd;
  background: #eff6ff;
  color: #1d4ed8;
}
.date-today-chip:disabled { opacity: .55; cursor: not-allowed; }
.desk-range-hint {
  display: block;
  margin-top: .35rem;
  color: #1d4ed8;
  font-size: .8rem;
  font-weight: 500;
}
.desk-appt-date {
  margin-bottom: .15rem;
  color: #334155;
  font-size: .78rem;
  font-weight: 600;
}
.desk-appt-date--today {
  color: #1d4ed8;
}
@media (max-width: 560px) {
  .date-filter-controls {
    grid-template-columns: minmax(0, 1fr) auto;
  }
  .date-filter-controls .date-upcoming-chip {
    grid-column: 1 / -1;
  }
}

.confirmed-table-wrap {
  overflow-x: auto;
  border: 1px solid #e2e8f0;
  border-radius: 8px;
}

.confirmed-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.88rem;
}

.confirmed-table th {
  background: #f8fafc;
  color: #475569;
  font-weight: 600;
  padding: 0.72rem 0.85rem;
  text-align: left;
  white-space: nowrap;
  border-bottom: 1px solid #e2e8f0;
}

.confirmed-table td {
  padding: 0.72rem 0.85rem;
  border-bottom: 1px solid #f1f5f9;
  color: #1e293b;
  vertical-align: middle;
}

.confirmed-table tr:hover td {
  background: #f8fafc;
}

.cell-time {
  white-space: nowrap;
  width: 1%;
}

.cell-notes {
  min-width: 150px;
  max-width: 280px;
  overflow-wrap: anywhere;
}

.col-actions {
  width: 1%;
  white-space: nowrap;
}

.badge-queue {
  display: inline-block;
  margin-left: 0.4rem;
  background: #dbeafe;
  color: #1e40af;
  font-size: 0.75rem;
  font-weight: 700;
  padding: 0.15rem 0.45rem;
  border-radius: 4px;
  white-space: nowrap;
}

.patient-cell-name {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.35rem;
  font-weight: 600;
  color: #0f172a;
}

.cell-child-badge,
.cell-missing-badge,
.cell-linked-badge {
  display: inline-flex;
  align-items: center;
  padding: 0.12rem 0.45rem;
  border-radius: 999px;
  font-size: 0.72rem;
  font-weight: 700;
  white-space: nowrap;
}

.cell-child-badge {
  background: #dbeafe;
  color: #1e40af;
}

.cell-missing-badge {
  background: #fef3c7;
  border: 1px solid #f59e0b;
  color: #92400e;
}

.cell-linked-badge {
  background: #dcfce7;
  color: #166534;
}

.patient-cell-code {
  font-size: 0.78rem;
  color: #64748b;
}

.status-pill {
  display: inline-block;
  padding: 0.2rem 0.6rem;
  border-radius: 9999px;
  font-size: 0.76rem;
  font-weight: 600;
  white-space: nowrap;
}

.status--scheduled {
  background: #e0f2fe;
  color: #0369a1;
}

.status--checkedin {
  background: #fef3c7;
  color: #b45309;
}

.status--completed {
  background: #dcfce7;
  color: #15803d;
}

.status--cancelled {
  background: #fee2e2;
  color: #b91c1c;
}

.action-buttons {
  display: inline-flex;
  align-items: center;
  flex-wrap: nowrap;
  gap: 0.4rem;
  white-space: nowrap;
}

.action-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  box-sizing: border-box;
  height: 34px;
  padding: 0 0.72rem;
  font-size: 0.8rem;
  font-weight: 600;
  line-height: 1;
  white-space: nowrap;
  border-radius: 6px;
  border: 1px solid transparent;
  cursor: pointer;
}

.action-btn--cancel {
  background: transparent;
  color: #dc2626;
  border-color: #fca5a5;
}

.action-btn--cancel:hover {
  background: #fef2f2;
}

.action-btn--checkin {
  background: #ecfdf5;
  color: #15803d;
  border-color: #86efac;
  text-decoration: none;
}

.action-btn--checkin:hover {
  background: #dcfce7;
}

.source-pill-row {
  margin-top: 0.2rem;
}

.source-badge {
  display: inline-flex;
  align-items: center;
  padding: 0.1rem 0.45rem;
  border-radius: 999px;
  font-size: 0.72rem;
  font-weight: 700;
  white-space: nowrap;
}

.source-badge--online {
  background: #eff6ff;
  color: #1d4ed8;
  border: 1px solid #bfdbfe;
}

.source-badge--counter {
  background: #f1f5f9;
  color: #475569;
  border: 1px solid #cbd5e1;
}

/* Phân trang */
.pagination-bar {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-top: 1.25rem;
  padding-top: 1rem;
  border-top: 1px solid #f1f5f9;
}

.page-info {
  font-size: 0.85rem;
  color: #64748b;
}

.pagination-controls {
  display: flex;
  gap: 0.5rem;
}

/* ============================================================================ */
/* MODAL ĐẶT LỊCH KHÁM TẠI QUẦY */
/* ============================================================================ */
.modal-backdrop {
  position: fixed;
  inset: 0;
  width: 100vw;
  height: 100vh;
  background: rgba(15, 23, 42, 0.6);
  backdrop-filter: blur(4px);
  z-index: 9999;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 1rem;
  overflow-y: auto;
}

.booking-dialog {
  background: #ffffff;
  border-radius: 14px;
  width: 100%;
  max-width: 820px;
  max-height: 90vh;
  display: flex;
  flex-direction: column;
  box-shadow: 0 20px 25px -5px rgba(0, 0, 0, 0.2), 0 10px 10px -5px rgba(0, 0, 0, 0.1);
  overflow: hidden;
}

.dialog-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 1.25rem 1.5rem;
  border-bottom: 1px solid #e2e8f0;
  background: #f8fafc;
}

.dialog-title-wrap {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}

.dialog-icon {
  font-size: 1.8rem;
}

.dialog-header h2 {
  font-size: 1.2rem;
  font-weight: 700;
  color: #0f172a;
  margin: 0;
}

.dialog-desc {
  font-size: 0.82rem;
  color: #64748b;
  margin: 0.15rem 0 0;
}

.btn-close-dialog {
  background: transparent;
  border: none;
  font-size: 1.25rem;
  color: #64748b;
  cursor: pointer;
  padding: 0.4rem;
  border-radius: 6px;
}

.btn-close-dialog:hover {
  background: #e2e8f0;
  color: #0f172a;
}

.dialog-body {
  padding: 1.25rem 1.5rem;
  overflow-y: auto;
  display: flex;
  flex-direction: column;
  gap: 1.15rem;
}

.booking-form-content {
  display: flex;
  flex-direction: column;
  min-width: 0;
  gap: 1.15rem;
}

.counter-birth-section { container: counter-birth / inline-size; }
.counter-birth-grid { align-items: start; }
.counter-birth-grid > * { min-width: 0; }
.counter-birth-calendar { grid-column: 1 / -1; }

@container counter-birth (min-width: 34rem) {
  .counter-birth-grid:has(.bdp-calendar-panel) {
    grid-template-columns: minmax(0, 1fr) minmax(17rem, 20rem);
    grid-template-rows: auto 1fr;
  }

  .counter-birth-calendar { grid-area: 1 / 2 / 3; }
  .counter-birth-grid:has(.bdp-calendar-panel) .counter-birth-gender {
    grid-column: 1;
  }
}

.booking-date-field { container: booking-date / inline-size; }

.booking-date-layout {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  align-items: start;
  gap: .85rem;
}

.booking-calendar-pane { min-width: 0; }
.booking-calendar-pane:not(:has(.bdp-calendar-panel)) { display: none; }

@container booking-date (min-width: 34rem) {
  .booking-date-layout:has(.bdp-calendar-panel) {
    grid-template-columns: minmax(0, 1fr) minmax(17rem, 20rem);
  }
}

/* Banner quét CCCD nhanh */
.quick-scan-banner {
  display: flex;
  align-items: center;
  justify-content: space-between;
  background: linear-gradient(135deg, #eff6ff 0%, #dbeafe 100%);
  border: 1px solid #bfdbfe;
  padding: 0.85rem 1.15rem;
  border-radius: 10px;
  gap: 1rem;
  flex-wrap: wrap;
}

.scan-info strong {
  color: #1e3a8a;
  font-size: 0.92rem;
}

.scan-info p {
  color: #3b82f6;
  font-size: 0.8rem;
  margin: 0.15rem 0 0;
}

.btn-quick-scan {
  background: #1d4ed8;
  color: #ffffff;
  padding: 0.45rem 0.95rem;
  font-size: 0.85rem;
}

.btn-quick-scan:hover {
  background: #1e40af;
}

/* Banners nhận diện hồ sơ tự động */
.recognition-banner {
  padding: 0.75rem 1rem;
  border-radius: 8px;
  font-size: 0.86rem;
  display: flex;
  flex-direction: column;
  gap: 0.2rem;
}

.recognition-loading {
  background: #f8fafc;
  color: #475569;
  border: 1px solid #e2e8f0;
}

.recognition-matched {
  background: #f0fdf4;
  color: #166534;
  border: 1px solid #bbf7d0;
}

.recognition-new {
  background: #fffbeb;
  color: #92400e;
  border: 1px solid #fde68a;
}

.recog-title {
  font-size: 0.9rem;
}

.badge-code {
  background: rgba(22, 101, 52, 0.15);
  padding: 0.1rem 0.4rem;
  border-radius: 4px;
  font-size: 0.8rem;
  margin-left: 0.35rem;
}

.recog-sub {
  margin: 0;
  font-size: 0.78rem;
  opacity: 0.9;
}

/* Form Sections trong Modal */
.form-section {
  min-inline-size: 0;
  border: 1px solid #e2e8f0;
  border-radius: 10px;
  padding: 1rem 1.2rem;
  margin: 0 0 1.25rem;
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
}

.section-legend {
  font-size: 0.92rem;
  font-weight: 700;
  color: #1e293b;
  padding: 0 0.4rem;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0.75rem;
}

.grid-full {
  grid-column: 1 / -1;
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
}

.form-group label {
  font-size: 0.82rem;
  font-weight: 600;
  color: #334155;
}

.req {
  color: #dc2626;
}

.optional {
  font-size: 0.75rem;
  font-weight: 400;
  color: #64748b;
}

.form-group input,
.form-group select,
.form-group textarea {
  padding: 0.55rem 0.75rem;
  border: 1px solid #cbd5e1;
  border-radius: 6px;
  font-size: 0.88rem;
  font-family: inherit;
}

.form-group input:focus,
.form-group select:focus,
.form-group textarea:focus {
  outline: none;
  border-color: #3b82f6;
  box-shadow: 0 0 0 2px rgba(59, 130, 246, 0.15);
}

.form-hint {
  font-size: 0.76rem;
  color: #64748b;
}

.has-field-error input,
.has-field-error select,
.has-field-error textarea {
  border-color: #dc2626;
  background-color: #fef2f2;
}

.field-error-text {
  font-size: 0.78rem;
  font-weight: 600;
  color: #dc2626;
}

.booking-review-panel {
  display: flex;
  flex-direction: column;
  gap: 0.9rem;
}

.booking-review-head h3 {
  margin: 0;
  font-size: 1rem;
  color: #0f2d59;
}

.booking-review-head p {
  margin: 0.2rem 0 0;
  font-size: 0.84rem;
  color: #475569;
}

.booking-review-grid {
  margin: 0;
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0.65rem 1rem;
  padding: 0.9rem 1rem;
  border-radius: 10px;
  border: 1px solid #dbe5ed;
  background: #f8fafc;
}

.booking-review-grid > div {
  display: flex;
  flex-direction: column;
  gap: 0.12rem;
  min-width: 0;
}

.booking-review-grid dt {
  font-size: 0.75rem;
  font-weight: 600;
  color: #64748b;
}

.booking-review-grid dd {
  margin: 0;
  font-size: 0.88rem;
  color: #0f172a;
  overflow-wrap: anywhere;
}

.booking-review-full {
  grid-column: 1 / -1;
}

.booking-review-confirm {
  padding: 0.7rem 0.85rem;
  border-radius: 8px;
  border: 1px solid #bfdbfe;
  background: #eff6ff;
  font-size: 0.85rem;
  font-weight: 600;
  color: #1e3a8a;
}

@media (max-width: 640px) {
  .booking-review-grid {
    grid-template-columns: 1fr;
  }
}

/* Hộp người giám hộ cho trẻ em */
.guardian-box {
  background: #f8fafc;
  border: 1px dashed #cbd5e1;
  border-radius: 8px;
  padding: 0.85rem;
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}

.child-badge-row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.45rem;
}

.child-badge-notice strong {
  color: #0369a1;
}

.child-badge-notice .field-hint {
  margin: 0.15rem 0 0;
  color: #64748b;
  font-size: 0.78rem;
}

.guardian-lookup-panel {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
  padding: 0.65rem;
  border-radius: 8px;
  background: #ffffff;
  border: 1px solid #dbe5ed;
}

.guardian-lookup-label {
  font-size: 0.8rem;
  font-weight: 700;
  color: #1e3a5f;
}

.guardian-lookup-row,
.guardian-candidate-picker {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
}

.guardian-lookup-row input,
.guardian-candidate-picker select {
  flex: 1 1 200px;
  min-width: 0;
  padding: 0.45rem 0.65rem;
  border: 1px solid #cbd5e1;
  border-radius: 6px;
  font-size: 0.86rem;
}

.guardian-confirmed-pill {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  align-items: center;
  gap: 0.5rem;
  padding: 0.5rem 0.65rem;
  border-radius: 6px;
  background: #ecfdf5;
  border: 1px solid #86efac;
  color: #166534;
  font-size: 0.84rem;
}

.guardian-lookup-empty {
  margin: 0;
  font-size: 0.8rem;
  color: #92400e;
}

.link-btn {
  border: 0;
  background: transparent;
  color: #0369a1;
  font-weight: 700;
  cursor: pointer;
  text-decoration: underline;
  padding: 0;
}

.dialog-footer {
  display: flex;
  justify-content: flex-end;
  gap: 0.75rem;
  padding: 1rem 1.5rem;
  border-top: 1px solid #e2e8f0;
  background: #f8fafc;
}

.btn-submit-booking {
  padding: 0.55rem 1.25rem;
}

/* Dialog popup dùng chung & Popup duyệt / từ chối */
.custom-dialog {
  box-sizing: border-box;
  margin: auto;
  padding: 0;
  border: 1px solid #dbe5ed;
  border-radius: 16px;
  box-shadow: 0 24px 60px rgba(15, 23, 42, 0.28);
  width: min(520px, calc(100% - 1.25rem));
  max-height: calc(100dvh - 1.5rem);
  overflow: hidden;
  background: #ffffff;
  color: #1e293b;
}

.custom-dialog:modal {
  overscroll-behavior: contain;
}

.custom-dialog[open] {
  animation: dialogPopIn 0.22s cubic-bezier(0.22, 1, 0.36, 1) both;
}

.custom-dialog::backdrop {
  background: rgba(15, 23, 42, 0.56);
  backdrop-filter: blur(4px);
  overflow: hidden;
  overscroll-behavior: contain;
}

.approval-modal-dialog {
  width: min(760px, calc(100% - 1.5rem));
}

.reject-modal-dialog {
  width: min(540px, calc(100% - 1.25rem));
}

.modal-shell {
  display: flex;
  flex-direction: column;
  max-height: calc(100dvh - 1.5rem);
  min-width: 0;
}

.modal-shell .dialog-body {
  flex: 1 1 auto;
  min-height: 0;
  overflow-y: auto;
  overscroll-behavior: contain;
}

.dialog-header--danger {
  background: #fff5f5;
  border-bottom-color: #fecaca;
}

.dialog-header--danger h2 {
  color: #991b1b;
}

.modal-title-badges {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 0.45rem;
}

.approval-request-summary {
  display: grid;
  gap: 0.45rem;
  padding: 0.9rem 1rem;
  border: 1px solid #dbe5ed;
  border-radius: 10px;
  background: #f8fafc;
  overflow-wrap: anywhere;
}

.summary-main-row {
  display: flex;
  justify-content: space-between;
  align-items: baseline;
  flex-wrap: wrap;
  gap: 0.45rem;
}

.summary-main-row strong {
  color: #0f2d59;
  font-size: 1rem;
}

.summary-meta-row {
  display: flex;
  flex-wrap: wrap;
  gap: 0.45rem 1rem;
  font-size: 0.85rem;
  color: #475569;
}

.summary-notes {
  margin: 0.15rem 0 0;
  padding-top: 0.45rem;
  border-top: 1px dashed #cbd5e1;
  font-size: 0.85rem;
  color: #334155;
}

.approval-panel {
  margin: 0;
}

.dialog-content {
  padding: 1.25rem;
}

.dialog-form {
  margin-top: 1rem;
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
}

.confirm-checkbox {
  display: flex;
  align-items: flex-start;
  gap: 0.5rem;
  font-size: 0.85rem;
  color: #475569;
  cursor: pointer;
}

.confirm-checkbox input {
  margin-top: 0.15rem;
  flex: none;
}

.dialog-actions {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
  margin-top: 0.5rem;
}

.loading-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 3rem;
  gap: 0.75rem;
  color: #64748b;
}

.spinner {
  width: 32px;
  height: 32px;
  border: 3px solid #e2e8f0;
  border-top-color: #2563eb;
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

@keyframes dialogPopIn {
  from {
    opacity: 0;
    transform: translateY(10px) scale(0.97);
  }
  to {
    opacity: 1;
    transform: translateY(0) scale(1);
  }
}

/* Hiệu ứng chuyển Tab, chuyển Trang, danh sách Card, Modal & Alert */
.appt-tab-switch-enter-active,
.appt-tab-switch-leave-active {
  transition: opacity 0.22s ease, transform 0.22s cubic-bezier(0.22, 1, 0.36, 1);
}

.appt-tab-switch-enter-from {
  opacity: 0;
  transform: translateY(8px);
}

.appt-tab-switch-leave-to {
  opacity: 0;
  transform: translateY(-6px);
}

.appt-page-swap-enter-active,
.appt-page-swap-leave-active {
  transition: opacity 0.2s ease, transform 0.2s cubic-bezier(0.22, 1, 0.36, 1);
}

.appt-page-swap-enter-from {
  opacity: 0;
  transform: translateX(10px);
}

.appt-page-swap-leave-to {
  opacity: 0;
  transform: translateX(-10px);
}

.request-card-list-move,
.request-card-list-enter-active,
.request-card-list-leave-active {
  transition: opacity 0.24s ease, transform 0.24s cubic-bezier(0.22, 1, 0.36, 1);
}

.request-card-list-enter-from,
.request-card-list-leave-to {
  opacity: 0;
  transform: scale(0.96) translateY(6px);
}

.request-card-list-leave-active {
  position: relative;
}

.modal-fade-enter-active,
.modal-fade-leave-active {
  transition: opacity 0.2s ease;
}

.modal-fade-enter-active .booking-dialog,
.modal-fade-leave-active .booking-dialog {
  transition: transform 0.22s cubic-bezier(0.22, 1, 0.36, 1), opacity 0.2s ease;
}

.modal-fade-enter-from,
.modal-fade-leave-to {
  opacity: 0;
}

.modal-fade-enter-from .booking-dialog,
.modal-fade-leave-to .booking-dialog {
  opacity: 0;
  transform: translateY(10px) scale(0.97);
}

.alert-slide-enter-active,
.alert-slide-leave-active {
  transition: opacity 0.2s ease, transform 0.2s ease;
}

.alert-slide-enter-from,
.alert-slide-leave-to {
  opacity: 0;
  transform: translateY(-6px);
}

@media (max-width: 768px) {
  .appointments-page {
    padding: 0;
  }
  .header-banner {
    padding: 1.25rem;
  }
  .header-actions {
    flex-basis: 100%;
    min-inline-size: 0;
  }
  .section-card {
    padding: 1rem;
  }
  .form-grid {
    grid-template-columns: minmax(0, 1fr);
  }
  .requests-grid {
    grid-template-columns: 1fr;
  }
  .appointments-tabs {
    display: grid;
    grid-template-columns: 1fr;
  }
  .appointments-tab-btn {
    justify-content: space-between;
  }
  .pagination-bar {
    flex-direction: column;
    align-items: stretch;
    gap: 0.6rem;
  }
  .pagination-controls {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
  .dialog-footer {
    flex-wrap: wrap;
    padding: 0.85rem 1rem;
  }
}

@media (prefers-reduced-motion: reduce) {
  .custom-dialog[open],
  .spinner {
    animation: none;
  }
  .appt-tab-switch-enter-active,
  .appt-tab-switch-leave-active,
  .appt-page-swap-enter-active,
  .appt-page-swap-leave-active,
  .request-card-list-move,
  .request-card-list-enter-active,
  .request-card-list-leave-active,
  .modal-fade-enter-active,
  .modal-fade-leave-active,
  .modal-fade-enter-active .booking-dialog,
  .modal-fade-leave-active .booking-dialog,
  .alert-slide-enter-active,
  .alert-slide-leave-active,
  .appointments-tab-btn,
  .request-card {
    transition: none;
  }
}
</style>

<style>
.queue-ticket-print-root {
  display: none;
}

.queue-ticket-slip {
  width: 72mm;
  margin: 0 auto;
  padding: 4mm;
  background: #ffffff;
  color: #0f172a;
  font-family: Arial, Helvetica, sans-serif;
  font-size: 10pt;
  line-height: 1.4;
}

.queue-ticket-slip-header {
  text-align: center;
  border-bottom: 1px dashed #64748b;
  padding-bottom: 3mm;
  margin-bottom: 3mm;
}

.queue-ticket-slip-clinic {
  display: block;
  font-size: 10.5pt;
  font-weight: 700;
}

.queue-ticket-slip-title {
  display: block;
  margin-top: 1mm;
  font-size: 9.5pt;
  font-weight: 600;
}

.queue-ticket-slip-number-wrap {
  text-align: center;
  padding: 3mm 2mm;
  border: 1px solid #0f172a;
  border-radius: 2mm;
  margin-bottom: 3mm;
}

.queue-ticket-slip-label {
  display: block;
  font-size: 8.5pt;
  letter-spacing: 0.06em;
  font-weight: 700;
}

.queue-ticket-slip-number {
  display: block;
  font-size: 28pt;
  line-height: 1.1;
  font-weight: 800;
  margin: 1mm 0;
}

.queue-ticket-slip-meta {
  display: grid;
  gap: 1.5mm;
  font-size: 9pt;
  margin-bottom: 3mm;
}

.queue-ticket-slip-meta div {
  display: flex;
  justify-content: space-between;
  gap: 2mm;
}

@page queue-ticket-page {
  size: 80mm auto;
  margin: 4mm;
}

@media print {
  .queue-ticket-print-root {
    display: none !important;
  }
  body.queue-ticket-printing > *:not(.queue-ticket-print-root) {
    display: none !important;
  }
  body.queue-ticket-printing > .queue-ticket-print-root {
    display: block !important;
    position: static;
    padding: 0;
    background: #ffffff;
  }
  body.queue-ticket-printing .queue-ticket-slip {
    page: queue-ticket-page;
    width: 100%;
    max-width: 72mm;
    padding: 0;
    margin: 0;
  }
  body.queue-ticket-printing {
    margin: 0;
    padding: 0;
    min-width: 0;
    background: #ffffff;
  }
}
</style>
