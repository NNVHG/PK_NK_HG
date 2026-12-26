<template>
  <main class="page">
    <header class="queue-context">
      <div class="queue-context-info">
        <div class="queue-context-date">
          <h1 class="queue-page-title">Hàng đợi hôm nay</h1>
          <time :datetime="todayVN()">{{ todayLabel }}</time>
        </div>

        <details class="queue-rollover">
          <summary>Chuyển ngày · 00:00</summary>
          <p>Lượt chưa bắt đầu khám tự chuyển sang Lịch Hẹn Chờ Đến của ngày mới nếu còn chỗ. Ca đang khám hoặc đã khóa được giữ nguyên.</p>
        </details>
      </div>

      <nav class="queue-shortcuts" :class="{ 'queue-shortcuts--with-check-in': canViewBookingRequests }" aria-label="Lối tắt hàng đợi">
        <RouterLink v-if="canViewBookingRequests" to="/management/queue/check-in">
          Lịch Hẹn Chờ Đến
        </RouterLink>
        <RouterLink :to="{ path: '/', query: { tv: '1' } }" target="_blank" rel="noopener">
          TV phòng chờ <span aria-hidden="true">↗</span>
        </RouterLink>
      </nav>
    </header>

    <section v-if="linkedEntryId" class="queue-link-panel" aria-label="Lượt mở từ quầy">
      <p v-if="linkedEntryLoading" role="status">Đang tải lượt được chọn…</p>
      <p v-else-if="linkedEntryError" class="notice notice-error" role="alert">{{ linkedEntryError }}</p>
      <template v-else-if="linkedEntry">
        <strong>{{ numberLabel(linkedEntry.queueNumber) }} · {{ linkedEntry.patientName }}</strong>
        <span>{{ linkedEntry.statusText }} · {{ linkedEntry.queueDate }}</span>
        <a :href="'#queue-entry-' + linkedEntry.queueEntryId" v-if="rows.some(row => row.queueEntryId === linkedEntry?.queueEntryId)">Đến lượt trong danh sách</a>
      </template>
    </section>

    <section class="control-dock" aria-label="Điều khiển hàng đợi">
      <div class="queue-toolbar">
        <div class="queue-filters">
          <div class="queue-field">
            <label for="status">Trạng thái</label>
            <select id="status" v-model.number="status" :disabled="writing" @change="load(1)">
              <option :value="0">Tất cả</option>
              <option :value="1">Đang chờ</option>
              <option :value="6">Đang mời</option>
              <option :value="2">Đang khám</option>
              <option :value="5">Đang chụp ảnh</option>
              <option :value="8">Tạm dừng</option>
              <option :value="7">Vắng mặt</option>
              <option :value="3">Khám xong</option>
              <option :value="4">Đã hủy</option>
            </select>
          </div>
          <button type="button" class="button-secondary" :disabled="loading || dentistsLoading || writing" @click="refreshQueue">
            Tải lại
          </button>
          <label v-if="teamDentistId" class="queue-team-filter">
            <input id="queue-team" v-model="showTeamOnly" type="checkbox" :disabled="writing" @change="load(1)" />
            Nhóm tôi hỗ trợ
          </label>
        </div>

        <div v-if="canCallNext" class="queue-call-controls">
          <div v-if="authStore.role === 'ADMIN'" class="queue-field queue-field-dentist">
            <label for="call-dentist">Nha sĩ gọi khám</label>
            <select id="call-dentist" v-model.number="callDentistId" :disabled="writing || dentistsLoading">
              <option :value="0">Chọn nha sĩ</option>
              <option v-for="dentist in dentists" :key="dentist.dentistId" :value="dentist.dentistId">
                {{ dentist.dentistName }} · {{ locationLabel(dentist) }}
              </option>
            </select>
          </div>
          <button
            type="button"
            :disabled="loading || writing || cancelRow !== null || imagingRow !== null || absenceRow !== null || transferRow !== null || needsReview || (needsCallingDentist && (dentistsLoading || !callDentistId))"
            class="btn-call-next"
            aria-describedby="queue-call-hint"
            @click="handleCallNext"
          >
            {{ callingNext ? 'Đang gọi…' : (authStore.role === 'ASSISTANT' ? 'Gọi số & đo sinh hiệu' : 'Gọi số tiếp theo') }}
          </button>
        </div>
      </div>

      <p v-if="canCallNext" id="queue-call-hint" class="workflow-hint">
        <template v-if="authStore.role === 'ASSISTANT' && !callDentistId && !dentistsLoading && !dentistError">
          Nha sĩ đang hỗ trợ chưa sẵn sàng gọi lượt.
        </template>
        <template v-else>
          <template v-if="authStore.role === 'ASSISTANT'">Chỉ gọi lượt đã phân cho nhóm. </template>
          Gọi số chỉ mời bệnh nhân lên TV (chưa bắt đầu khám); có thể quay lại gọi lại hoặc mời bệnh nhân khác trước khi bấm <strong>Bắt đầu khám</strong>.
        </template>
      </p>
    </section>

    <p v-if="loading" class="notice notice-loading" role="status">Đang tải hàng đợi…</p>
    <p v-if="actionMsg" class="notice notice-success" role="status">
      <span>{{ actionMsg }}</span>
      <button
        v-if="showSkippedQueueHint"
        type="button"
        class="notice-inline-action"
        @click="viewAllTodayAfterAbsence"
      >
        Xem tất cả lượt hôm nay
      </button>
    </p>
    <p v-if="error" class="notice notice-error" role="alert">{{ error }}</p>
    <p v-if="dentistError" class="notice notice-error" role="alert">{{ dentistError }}</p>
    <p v-if="needsReview" class="notice notice-warning" role="alert">Hãy tải lại hàng đợi để đối chiếu trạng thái trước khi thao tác tiếp.</p>

    <div v-if="!loading && !error" class="queue-summary" role="status">
      <div class="summary-stat">
        <span class="summary-label">Tổng số lượt</span>
        <strong>{{ total }} lượt</strong>
      </div>
      <span class="summary-divider" aria-hidden="true">·</span>
      <span>Trang {{ page }}</span>
      <span class="summary-divider" aria-hidden="true">·</span>
      <span>Cập nhật {{ updatedAt || 'chưa có dữ liệu' }}</span>
    </div>

    <div v-if="!loading && !error && !rows.length" class="empty-state">
      <div role="status">
        <strong>{{ hasQueueFilters ? 'Không có lượt phù hợp với bộ lọc' : 'Hôm nay chưa có lượt tiếp đón' }}</strong>
      </div>
      <button v-if="hasQueueFilters" type="button" class="button-secondary" :disabled="writing" @click="clearQueueFilters">
        Xem tất cả lượt
      </button>
    </div>

    <ol class="entries" aria-label="Danh sách hàng đợi hôm nay">
      <li v-for="row in rows" :id="'queue-entry-' + row.queueEntryId" :key="row.queueEntryId" class="queue-entry" :class="[{ priority: row.isPriority }, `entry-status-${row.status}`]">
        <div class="queue-entry-header">
          <span class="queue-ticket" :class="`ticket-status-${row.status}`">{{ numberLabel(row.queueNumber) }}</span>
          <div class="queue-patient">
            <div class="queue-patient-row">
              <strong>{{ row.patientName }}</strong>
              <span v-if="row.isChildPatient" class="child-pill">👶 Trẻ &lt;14</span>
              <span v-if="row.isPriority" class="priority-pill">Lịch hẹn đúng giờ</span>
              <span v-else class="queue-type">Lượt thường</span>
            </div>
            <span class="patient-sub">{{ row.patientCode }} · {{ row.queueDate }}</span>
          </div>
          <span class="status-pill" :class="`status-${row.status}`">{{ row.statusText }}</span>
        </div>

        <div class="queue-entry-meta">
          <span class="meta-chip"><b>Nha sĩ:</b> {{ row.dentistName || 'Chưa phân công' }}</span>
          <span class="meta-chip"><b>Phòng:</b> {{ locationLabel(row) }}</span>
        </div>

        <p v-if="row.notes" class="care-note"><strong>Ghi chú cần lưu ý</strong>{{ row.notes }}</p>

        <div class="queue-card-actions">
          <button v-if="canCallOnTv(row)" type="button" class="btn-recall-tv"
            :disabled="loading || writing || needsReview || tvCallSeconds(row) > 0" @click="handleCallOnTv(row)">
            {{ callingOnTv ? 'Đang gửi lời mời…' : tvCallSeconds(row) > 0 ? `TV đang gọi · ${tvCallSeconds(row)}s` : 'Gọi lại trên TV' }}
          </button>
          <button v-if="canAssistCalledEntry(row)" type="button" class="btn-open-clinical"
            :disabled="loading || writing || needsReview" @click="startForDentist(row)">
            {{ startingForDentist ? 'Đang bắt đầu…' : 'Bắt đầu khám cho Nha sĩ' }}
          </button>
          <RouterLink
            v-if="canOpenClinical(row)"
            v-slot="{ href, navigate }"
            :to="clinicalLocation(row)"
            custom
          >
            <a
              :href="href"
              :class="[
                [2, 6].includes(row.status) ? 'btn-open-clinical' : 'btn-open-clinical-secondary',
                { 'is-disabled': loading || writing },
              ]"
              :aria-disabled="loading || writing ? 'true' : undefined"
              @click="handleOpenClinical(row, $event, navigate)"
            >{{ openingClinicalId === row.queueEntryId ? 'Đang gọi TV & mở…' : clinicalLinkLabel(row) }}</a>
          </RouterLink>
          <template v-if="canOpenAssistantVitals(row)">
            <RouterLink
              :to="assistantVitalsLocation(row)"
              :class="!isAssistantReadOnlyCase(row) && [2, 6].includes(row.status) ? 'btn-open-clinical' : 'btn-open-clinical-secondary'"
            >{{ isAssistantReadOnlyCase(row) ? 'Xem tiền khám' : 'Đo sinh hiệu →' }}</RouterLink>
            <RouterLink v-if="!isAssistantReadOnlyCase(row)" :to="patientLocation(row, 'images')">Ảnh hồ sơ</RouterLink>
          </template>
          <button v-if="canCancelWaiting && row.status === 1 && row.canCancelConsultation !== true" :disabled="loading || writing || imagingRow !== null || absenceRow !== null || transferRow !== null || needsReview" @click="openCancellation(row)">Hủy lượt chờ</button>
          <button v-if="canCancelClinical(row)" class="action-danger" :disabled="loading || writing || imagingRow !== null || absenceRow !== null || transferRow !== null || needsReview" @click="openCancellation(row, true)">Hủy ca đang khám</button>
          <button v-if="canRouteImaging(row)" :disabled="loading || writing || cancelRow !== null || absenceRow !== null || transferRow !== null || needsReview" @click="openImaging(row)">{{ row.status === 2 ? 'Chỉ định chụp ảnh' : 'Hoàn tất chụp → chờ nha sĩ' }}</button>
          <button
            v-if="canChangeAbsence(row)"
            :class="row.status === 7 ? 'btn-absence-recall' : 'btn-absence-skip'"
            :disabled="loading || writing || cancelRow !== null || imagingRow !== null || absenceRow !== null || pauseRow !== null || resumeRow !== null || transferRow !== null || needsReview"
            @click="openAbsence(row)"
          >{{ row.status === 7 ? 'Gọi lại → hàng chờ' : 'Vắng mặt' }}</button>
          <button v-if="canPause(row)" :disabled="visitActionBlocked" @click="openPause(row)">Tạm dừng ca</button>
          <button v-if="canResume(row)" :disabled="visitActionBlocked" @click="openResume(row)">Tiếp tục ca</button>
          <button v-if="canTransfer(row)" :disabled="loading || writing || cancelRow !== null || imagingRow !== null || absenceRow !== null || pauseRow !== null || resumeRow !== null || transferRow !== null || needsReview" @click="openTransfer(row)">Chuyển nha sĩ</button>
        </div>
      </li>
    </ol>

    <section v-if="cancelRow" aria-labelledby="cancel-title" class="cancel-panel">
      <h2 id="cancel-title">{{ cancelClinical ? 'Hủy ca đã bắt đầu khám' : 'Hủy lượt chờ chưa khám' }}</h2>
      <p>{{ numberLabel(cancelRow.queueNumber) }} · {{ cancelRow.patientName }} · {{ cancelRow.patientCode }} · {{ cancelRow.queueDate }}</p>
      <p v-if="cancelClinical">Hủy ca sẽ hủy bỏ toàn bộ dữ liệu khám (chẩn đoán, ghi chú, sơ đồ răng FDI, dịch vụ, ảnh tải lên trong ca, đơn thuốc chưa cấp phát &amp; hóa đơn nháp), không lưu vào lịch sử khám và giải phóng phòng điều trị. Sinh hiệu và tiền sử/dị ứng (nếu có) vẫn được giữ lại. Ca đã phát sinh thanh toán hoặc đã cấp phát thuốc không thể hủy qua thao tác này.</p>
      <p v-else>Chỉ hủy lượt đang chờ trước lần khám. Lượt đã bắt đầu khám hoặc trở về sau chụp ảnh cần xử lý theo quy trình chuyên môn.</p>
      <form @submit.prevent="handleCancellation">
        <label for="cancel-reason">Lý do ({{ cancelClinical ? 'bắt buộc' : 'không bắt buộc' }}, tối đa 500 ký tự)</label>
        <textarea id="cancel-reason" v-model="cancelReason" :required="cancelClinical" maxlength="500" :disabled="cancelling" />
        <label><input v-model="cancelConfirmed" type="checkbox" :disabled="cancelling || transferRow !== null || needsReview" /> Tôi đã đối chiếu đúng bệnh nhân và xác nhận {{ cancelClinical ? 'hủy ca cùng Draft chưa thu' : 'hủy lượt chờ chưa khám' }}.</label>
        <div class="panel-actions">
          <button type="submit" class="action-danger" :disabled="cancelling || loading || transferRow !== null || needsReview || !cancelConfirmed">{{ cancelling ? 'Đang hủy…' : 'Xác nhận hủy lượt' }}</button>
          <button type="button" :disabled="cancelling" @click="closeCancellation">Quay lại</button>
        </div>
      </form>
    </section>

    <section v-if="imagingRow" aria-labelledby="imaging-title" class="imaging-panel">
      <h2 id="imaging-title">{{ imagingRow.status === 2 ? 'Chuyển sang chụp ảnh' : 'Hoàn tất chụp ảnh' }}</h2>
      <p>{{ numberLabel(imagingRow.queueNumber) }} · {{ imagingRow.patientName }} · {{ imagingRow.patientCode }}</p>
      <p>Nha sĩ phụ trách: {{ imagingRow.dentistName }} · #{{ imagingRow.dentistId }}</p>
      <p v-if="imagingRow.status === 5">Sau xác nhận, bệnh nhân về hàng chờ ưu tiên cao nhất để nha sĩ cũ gọi lại. Lần khám hiện tại được giữ nguyên.</p>
      <form @submit.prevent="handleImaging">
        <label for="imaging-reason">{{ imagingRow.status === 2 ? 'Chỉ định/nhu cầu chụp (bắt buộc)' : 'Ghi chú hoàn tất (không bắt buộc)' }}</label>
        <textarea id="imaging-reason" v-model="imagingReason" maxlength="500" :required="imagingRow.status === 2" :disabled="routingImaging" />
        <label><input v-model="imagingConfirmed" type="checkbox" :disabled="routingImaging || transferRow !== null || needsReview" />
          {{ imagingRow.status === 2 ? 'Tôi đã đối chiếu đúng bệnh nhân và chỉ định chụp ảnh.' : 'Tôi xác nhận bệnh nhân đã hoàn tất chụp theo quy trình phòng khám.' }}
        </label>
        <div class="panel-actions">
          <button type="submit" class="btn-call-next" :disabled="routingImaging || loading || transferRow !== null || needsReview || !imagingConfirmed">{{ routingImaging ? 'Đang chuyển…' : 'Xác nhận chuyển bước' }}</button>
          <button type="button" :disabled="routingImaging" @click="closeImaging">Quay lại</button>
        </div>
      </form>
    </section>

    <dialog v-if="transferRow" :ref="mountTransferDialog" class="transfer-panel" aria-labelledby="transfer-title" @cancel.prevent="closeTransfer">
      <h2 id="transfer-title">Chuyển nha sĩ phụ trách</h2>
      <p>{{ numberLabel(transferRow.queueNumber) }} · {{ transferRow.patientName }} · {{ transferRow.patientCode }}</p>
      <p v-if="transferRow.canCancelConsultation">Ca đang diễn ra sẽ chuyển sang phòng nha sĩ mới đang chọn. Phòng đích phải sẵn sàng.</p>
      <p v-else>Lượt chưa bắt đầu khám sẽ giữ nguyên số thứ tự và trạng thái.</p>
      <form @submit.prevent="handleTransfer">
        <label for="transfer-dentist">Nha sĩ tiếp nhận</label>
        <select id="transfer-dentist" v-model.number="transferDentistId" required :disabled="transferring || dentistsLoading || needsReview" @change="transferConfirmed = false">
          <option :value="0" disabled>Chọn nha sĩ</option>
          <option v-for="dentist in transferTargets" :key="dentist.dentistId" :value="dentist.dentistId">
            {{ dentist.dentistName }} · {{ locationLabel(dentist) }} · #{{ dentist.dentistId }}
          </option>
        </select>
        <button type="button" :disabled="transferring || dentistsLoading" @click="loadDentists">Tải lại nha sĩ</button>
        <label for="transfer-reason">Lý do hoặc ghi chú (không bắt buộc, tối đa 500 ký tự)</label>
        <textarea id="transfer-reason" v-model="transferReason" maxlength="500" :disabled="transferring || needsReview" @input="transferConfirmed = false" />
        <label><input v-model="transferConfirmed" type="checkbox" :disabled="transferring || loading || needsReview" /> Tôi đã đối chiếu đúng lượt và xác nhận nha sĩ tiếp nhận.</label>
        <p v-if="error || dentistError" class="notice notice-error transfer-notice" role="alert">{{ error || dentistError }}</p>
        <p v-if="needsReview" class="notice notice-warning transfer-notice" role="status">Quay lại và tải lại hàng đợi trước khi thử lại.</p>
        <div class="transfer-actions">
          <button type="button" :disabled="transferring" @click="closeTransfer">Quay lại</button>
          <button type="submit" class="btn-call-next" :disabled="transferring || loading || needsReview || !transferConfirmed || !transferDentistId">
            {{ transferring ? 'Đang chuyển…' : 'Xác nhận chuyển nha sĩ' }}
          </button>
        </div>
      </form>
    </dialog>

    <dialog
      v-if="absenceRow"
      :ref="mountAbsenceDialog"
      class="transfer-panel visit-action-dialog absence-dialog"
      :class="{ 'absence-dialog--recall': absenceRow.status === 7 }"
      aria-labelledby="absence-title"
      @cancel.prevent="closeAbsence"
    >
      <header class="absence-head">
        <div class="absence-head-main">
          <span class="absence-head-icon" :class="{ 'absence-head-icon--recall': absenceRow.status === 7 }" aria-hidden="true">
            {{ absenceRow.status === 7 ? '↩' : '⏱' }}
          </span>
          <div>
            <h2 id="absence-title">{{ absenceRow.status === 7 ? 'Phục hồi lượt vắng mặt' : 'Xác nhận bệnh nhân vắng mặt' }}</h2>
            <div class="absence-transition" aria-label="Thay đổi trạng thái">
              <span class="absence-state-chip">{{ absenceRow.status === 7 ? 'Vắng mặt' : 'Đang mời' }}</span>
              <span class="absence-arrow" aria-hidden="true">→</span>
              <span class="absence-state-chip absence-state-chip--target" :class="{ 'is-recall': absenceRow.status === 7 }">
                {{ absenceRow.status === 7 ? 'Đang chờ' : 'Vắng mặt' }}
              </span>
            </div>
          </div>
        </div>
        <button
          type="button"
          class="absence-close-btn"
          :disabled="changingAbsence"
          aria-label="Đóng hộp thoại"
          @click="closeAbsence"
        >✕</button>
      </header>

      <div class="absence-patient-card">
        <div class="absence-queue-badge">{{ numberLabel(absenceRow.queueNumber) }}</div>
        <div class="absence-patient-info">
          <strong>{{ absenceRow.patientName }}</strong>
          <span>{{ absenceRow.patientCode }} · {{ absenceRow.dentistName || 'Chưa phân công' }} · {{ locationLabel(absenceRow) }}</span>
        </div>
      </div>

      <div class="absence-guarantee" :class="{ 'absence-guarantee--recall': absenceRow.status === 7 }">
        <strong>{{ absenceRow.status === 7 ? 'Sau khi phục hồi:' : 'Bệnh nhân vẫn được giữ trong Hàng đợi hôm nay:' }}</strong>
        <ul v-if="absenceRow.status === 7">
          <li>Đưa về đầu hàng chờ (ngay sau lượt trở lại từ chụp ảnh).</li>
          <li>Giữ nguyên số thứ tự và nha sĩ phụ trách; cần gọi số trên TV để mời vào phòng.</li>
        </ul>
        <ul v-else>
          <li>Vẫn hiển thị trong danh sách <strong>Hàng đợi hôm nay</strong> (trạng thái <strong>Vắng mặt</strong>).</li>
          <li>Giữ nguyên số thứ tự, nha sĩ và hồ sơ khám (chưa bắt đầu khám).</li>
          <li>Khi bệnh nhân quay lại, Lễ tân/Admin vẫn có thể bấm <strong>Gọi lại → hàng chờ</strong>.</li>
        </ul>
      </div>

      <form class="absence-form" @submit.prevent="handleAbsence">
        <div v-if="absenceRow.status !== 7" class="absence-quick-notes" role="group" aria-label="Ghi chú nhanh">
          <button
            v-for="preset in ABSENCE_QUICK_NOTES"
            :key="preset"
            type="button"
            class="absence-chip-btn"
            :class="{ 'is-active': absenceReason === preset }"
            :disabled="changingAbsence"
            @click="absenceReason = preset"
          >{{ preset }}</button>
        </div>

        <div class="absence-note-field">
          <div class="absence-note-label-row">
            <label for="absence-reason">Ghi chú (không bắt buộc)</label>
            <span class="absence-char-count">{{ absenceReason.length }}/500</span>
          </div>
          <textarea
            id="absence-reason"
            v-model="absenceReason"
            maxlength="500"
            placeholder="Ví dụ: Đã gọi 2 lần chưa thấy bệnh nhân có mặt..."
            :disabled="changingAbsence"
          />
        </div>

        <label class="absence-confirm-box">
          <input
            v-model="absenceConfirmed"
            type="checkbox"
            :disabled="changingAbsence || transferRow !== null || needsReview"
          />
          <span>Tôi đã đối chiếu đúng bệnh nhân và xác nhận thao tác.</span>
        </label>

        <p v-if="error" class="notice notice-error transfer-notice" role="alert">{{ error }}</p>
        <p v-if="needsReview" class="notice notice-warning transfer-notice" role="status">Quay lại và tải lại hàng đợi trước khi thử lại.</p>

        <div class="panel-actions absence-actions">
          <button type="button" class="button-secondary" :disabled="changingAbsence" @click="closeAbsence">Quay lại</button>
          <button
            type="submit"
            class="absence-submit-btn"
            :class="{ 'absence-submit-btn--recall': absenceRow.status === 7 }"
            :disabled="writing || loading || transferRow !== null || needsReview || !absenceConfirmed"
          >
            {{
              changingAbsence
                ? 'Đang xử lý…'
                : absenceRow.status === 7
                  ? 'Phục hồi về hàng chờ'
                  : 'Xác nhận vắng mặt'
            }}
          </button>
        </div>
      </form>
    </dialog>

    <dialog v-if="pauseRow" :ref="mountVisitDialog" class="transfer-panel visit-action-dialog" aria-labelledby="pause-title"
      @cancel.prevent="closePause">
      <h2 id="pause-title">Tạm dừng ca khám</h2>
      <p class="visit-action-patient"><strong>{{ pauseRow.patientName }}</strong> · {{ numberLabel(pauseRow.queueNumber) }} · Lần khám #{{ pauseRow.visitId }}</p>
      <p>Phòng được nhả. Lần khám, nội dung đã lưu và vị trí hàng đợi được giữ nguyên.</p>
      <form @submit.prevent="handlePause">
        <label for="pause-reason">Lý do tạm dừng (không bắt buộc)</label>
        <textarea id="pause-reason" v-model="pauseReason" maxlength="500" :disabled="pausing" />
        <p v-if="error" class="notice notice-error transfer-notice" role="alert">{{ error }}</p>
        <div class="panel-actions">
          <button type="button" class="button-secondary" :disabled="pausing" @click="closePause" autofocus>Quay lại</button>
          <button type="submit" class="btn-call-next" :disabled="pausing || loading || needsReview">{{ pausing ? 'Đang tạm dừng…' : 'Xác nhận tạm dừng' }}</button>
        </div>
      </form>
    </dialog>

    <dialog v-if="resumeRow" :ref="mountVisitDialog" class="transfer-panel visit-action-dialog" aria-labelledby="resume-title"
      @cancel.prevent="closeResume">
      <h2 id="resume-title">Tiếp tục ca khám</h2>
      <p class="visit-action-patient"><strong>{{ resumeRow.patientName }}</strong> · {{ numberLabel(resumeRow.queueNumber) }} · Lần khám #{{ resumeRow.visitId }}</p>
      <p>Phòng của nha sĩ tiếp nhận sẽ được gắn vào lần khám hiện tại.</p>
      <form @submit.prevent="handleResume">
        <template v-if="authStore.role === 'ADMIN'">
          <label for="resume-dentist">Nha sĩ tiếp nhận</label>
          <select id="resume-dentist" v-model.number="resumeDentistId" required :disabled="resuming || dentistsLoading || needsReview">
            <option :value="0" disabled>Chọn nha sĩ</option>
            <option v-for="dentist in dentists" :key="dentist.dentistId" :value="dentist.dentistId">
              {{ dentist.dentistName }} · {{ locationLabel(dentist) }} · #{{ dentist.dentistId }}
            </option>
          </select>
        </template>
        <label for="resume-reason">Ghi chú (không bắt buộc)</label>
        <textarea id="resume-reason" v-model="resumeReason" maxlength="500" :disabled="resuming" />
        <p v-if="error || (authStore.role === 'ADMIN' && dentistError)" class="notice notice-error transfer-notice" role="alert">{{ error || dentistError }}</p>
        <div class="panel-actions">
          <button type="button" class="button-secondary" :disabled="resuming" @click="closeResume" autofocus>Quay lại</button>
          <button type="submit" class="btn-call-next" :disabled="resuming || loading || needsReview || (authStore.role === 'ADMIN' && !resumeDentistId)">{{ resuming ? 'Đang tiếp tục…' : 'Xác nhận tiếp tục' }}</button>
        </div>
      </form>
    </dialog>

    <nav aria-label="Phân trang hàng đợi">
      <button :disabled="loading || writing || page <= 1" @click="load(page - 1)">Trang trước</button>
      <button :disabled="loading || writing || !hasNext" @click="load(page + 1)">Trang sau</button>
    </nav>
  </main>
</template>
<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch, type ComponentPublicInstance } from 'vue';
import { useRouter } from 'vue-router';
import { useAuthStore } from '@/stores/auth';
import { useQueueTvCountdown } from '@/composables/useQueueTvCountdown';
import { queueService, type QueueEntryResponse, type CallingDentist } from '@/services/queue';
import { WORKSPACE_UPDATED_EVENT, workspacesService } from '@/services/workspaces';
import { formatQueueNumber } from '@/utils/statusLabels';

const router = useRouter();
const todayLabel = new Intl.DateTimeFormat('vi-VN', {
  timeZone: 'Asia/Ho_Chi_Minh',
  weekday: 'long',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
}).format(new Date());

const linkedEntry = ref<QueueEntryResponse | null>(null), linkedEntryLoading = ref(false), linkedEntryError = ref('');
const linkedEntryId = computed(() => {
  const raw = router.currentRoute?.value.query.queueEntryId;
  const id = typeof raw === 'string' && /^\d+$/.test(raw) ? Number(raw) : 0;
  return Number.isSafeInteger(id) && id > 0 && id <= 2147483647 ? id : null;
});
let linkedVersion = 0;

async function loadLinkedEntry() {
  const version = ++linkedVersion;
  const id = linkedEntryId.value;
  linkedEntry.value = null; linkedEntryError.value = ''; linkedEntryLoading.value = Boolean(id);
  if (!id) return;
  try {
    const entry = await queueService.getEntry(id);
    if (version !== linkedVersion) return;
    if (entry.queueEntryId !== id) throw new Error('Queue entry mismatch');
    linkedEntry.value = entry;
  } catch {
    if (version === linkedVersion) linkedEntryError.value = 'Không tải được lượt được chọn. Kiểm tra lại danh sách bên dưới.';
  } finally {
    if (version === linkedVersion) linkedEntryLoading.value = false;
  }
}
watch(linkedEntryId, loadLinkedEntry, { immediate: true });

const authStore = useAuthStore();
const status = ref(authStore.role === 'ASSISTANT' ? 0 : 1);
const rows = ref<QueueEntryResponse[]>([]), page = ref(1), total = ref(0), hasNext = ref(false);
function clearQueueFilters() {
  if (loading.value || writing.value) return;
  showTeamOnly.value = false;
  status.value = 0;
  void load(1);
}

function locationLabel(item: { roomName?: string | null; chairNumber?: string | null }): string {
  return item.roomName || 'Chưa nhận phòng';
}

const loading = ref(false), callingNext = ref(false), error = ref(''), actionMsg = ref(''), updatedAt = ref('');
const callingOnTv = ref(false);
const canCallNext = computed(() => ['ADMIN', 'DENTIST'].includes(authStore.role) || (authStore.role === 'ASSISTANT' && teamDentistId.value !== null));
const canTransferQueue = computed(() => ['ADMIN', 'RECEPTIONIST', 'DENTIST'].includes(authStore.role));
const needsCallingDentist = computed(() => authStore.role === 'ADMIN' || teamDentistId.value !== null);
const canViewBookingRequests = computed(() => ['ADMIN', 'RECEPTIONIST'].includes(authStore.role));
const teamDentistId = ref<number | null>(null), showTeamOnly = ref(false);
const hasQueueFilters = computed(() => status.value !== 0 || showTeamOnly.value);
const canCancelWaiting = computed(() => ['ADMIN', 'RECEPTIONIST'].includes(authStore.role));
const cancelClinical = ref(false);
const cancelRow = ref<QueueEntryResponse | null>(null), cancelReason = ref(''), cancelConfirmed = ref(false), cancelling = ref(false);
const imagingRow = ref<QueueEntryResponse | null>(null), imagingReason = ref(''), imagingConfirmed = ref(false), routingImaging = ref(false);
const absenceRow = ref<QueueEntryResponse | null>(null), absenceReason = ref(''), absenceConfirmed = ref(false), changingAbsence = ref(false);
const ABSENCE_QUICK_NOTES = ['Đã gọi chưa thấy phản hồi', 'Bệnh nhân ra ngoài tạm thời', 'Đang nghe điện thoại'];
const showSkippedQueueHint = ref(false);
type VisitQueueAction = Pick<QueueEntryResponse, 'queueEntryId' | 'visitId' | 'queueDate' | 'queueNumber' | 'status' | 'dentistId' | 'patientName'>;
const pauseRow = ref<VisitQueueAction | null>(null), pauseReason = ref(''), pausing = ref(false);
const resumeRow = ref<VisitQueueAction | null>(null), resumeDentistId = ref(0), resumeReason = ref(''), resuming = ref(false);
const transferRow = ref<QueueEntryResponse | null>(null), transferDentistId = ref(0), transferReason = ref(''), transferConfirmed = ref(false), transferring = ref(false);
const startingForDentist = ref(false);
const openingClinicalId = ref<number | null>(null);
const writing = computed(() => startingForDentist.value || callingNext.value || callingOnTv.value || openingClinicalId.value !== null || cancelling.value || routingImaging.value || changingAbsence.value || pausing.value || resuming.value || transferring.value);
const dentists = ref<CallingDentist[]>([]), callDentistId = ref(0), dentistsLoading = ref(false), dentistError = ref(''), needsReview = ref(false);
const visitActionBlocked = computed(() => Boolean(loading.value || writing.value || needsReview.value ||
  cancelRow.value || imagingRow.value || absenceRow.value || pauseRow.value || resumeRow.value || transferRow.value));
const transferTargets = computed(() => dentists.value.filter(dentist => dentist.dentistId !== transferRow.value?.dentistId));
let version = 0, life = 0, dentistVersion = 0;

function clinicalLocation(row: Pick<QueueEntryResponse, 'queueEntryId' | 'visitId'>) {
  return { name: 'management-clinical-diagnosis', query: { queueEntryId: row.queueEntryId, visitId: row.visitId } };
}
function canOpenClinical(row: QueueEntryResponse): boolean {
  if (!row.visitId || row.status === 4) return false;
  if (authStore.role === 'ADMIN') return true;
  if (authStore.role !== 'DENTIST') return false;
  if ([2, 6, 3].includes(row.status)) return row.dentistId === authStore.user?.userId;
  if (row.status === 1) return row.dentistId === null || row.dentistId === authStore.user?.userId;
  return false;
}
function clinicalLinkLabel(row: QueueEntryResponse): string {
  if ([2, 6].includes(row.status)) return 'Vào khám ngay →';
  if (row.status === 3) return 'Xem hồ sơ khám';
  return 'Mở hồ sơ khám';
}
async function openDentistVisit(row: QueueEntryResponse) {
  if (authStore.role !== 'DENTIST' || !row.visitId || row.dentistId !== authStore.user?.userId) return false;
  return !await router.push(clinicalLocation(row));
}
function assistantVitalsLocation(row: QueueEntryResponse) {
  return { name: 'management-assistant-vitals', query: { queueEntryId: row.queueEntryId, visitId: row.visitId } };
}
function canOpenAssistantVitals(row: QueueEntryResponse): boolean {
  return authStore.role === 'ASSISTANT' && Boolean(row.visitId) && [1, 2, 5, 6].includes(row.status);
}
function isAssistantReadOnlyCase(row: QueueEntryResponse): boolean {
  return authStore.role === 'ASSISTANT' && teamDentistId.value === null && Boolean(row.dentistId) && [2, 6].includes(row.status);
}
async function openAssistantVitals(row: QueueEntryResponse) {
  if (authStore.role !== 'ASSISTANT' || !row.queueEntryId || !row.visitId) return false;
  return !await router.push(assistantVitalsLocation(row));
}
function patientLocation(row: QueueEntryResponse, tab: 'vitals' | 'images') {
  return { name: 'management-patient-detail', params: { id: row.patientId }, query: { tab, visitId: row.visitId } };
}
async function loadAssistantWorkspace() {
  if (authStore.role !== 'ASSISTANT' || !authStore.user) return;
  const ticket = life;
  const workspace = await workspacesService.get(authStore.user.userId).catch(() => null);
  if (ticket !== life || !workspace || workspace.userId !== authStore.user?.userId) return;
  const prior = teamDentistId.value;
  teamDentistId.value = workspace.workingDentistId;
  if (teamDentistId.value !== prior) {
    if (teamDentistId.value === null) showTeamOnly.value = false;
    callDentistId.value = teamDentistId.value ?? 0;
  }
}
async function refreshAssistantWorkspace() {
  if (authStore.role !== 'ASSISTANT') return;
  const ticket = life;
  await loadAssistantWorkspace();
  if (ticket === life) await Promise.all([load(), loadDentists()]);
}
async function refreshQueue() {
  if (loading.value || dentistsLoading.value || writing.value) return;
  await Promise.all([load(page.value), loadDentists()]);
}

async function loadDentists() {
  if (!(needsCallingDentist.value || transferRow.value !== null) || writing.value) return;
  transferConfirmed.value = false;
  transferDentistId.value = 0;
  const ticket = ++dentistVersion;
  dentistsLoading.value = true;
  dentistError.value = '';
  dentists.value = [];
  try {
    const result = await queueService.getCallingDentists();
    if (ticket !== dentistVersion) return;
    dentists.value = result;
    const preferredId = teamDentistId.value ?? callDentistId.value;
    callDentistId.value = result.find(dentist => dentist.dentistId === preferredId)?.dentistId ?? 0;
  } catch {
    if (ticket === dentistVersion) {
      callDentistId.value = 0;
      dentistError.value = 'Không tải được danh sách nha sĩ. Bấm Tải lại để thử lại.';
    }
  } finally {
    if (ticket === dentistVersion) dentistsLoading.value = false;
  }
}
function todayVN() {
  return new Intl.DateTimeFormat('sv-SE', {timeZone:'Asia/Ho_Chi_Minh', dateStyle:'short'}).format(new Date());
}
async function load(targetPage = 1) {
  if (cancelling.value || routingImaging.value || changingAbsence.value || pausing.value || resuming.value || transferring.value) return;
  if (!Number.isInteger(targetPage) || targetPage < 1 || targetPage > 1_000_000 || ![0, 1, 2, 3, 4, 5, 6, 7, 8].includes(status.value)) return;
  closeCancellation();
  closeImaging();
  closeAbsence();
  closePause();
  closeResume();
  closeTransfer();
  const ticket = ++version; loading.value = true; rows.value = []; error.value = ''; updatedAt.value = ''; total.value = 0; hasNext.value = false;
  try {
    const filter = status.value === 0 ? undefined : status.value;
    const dentistId = showTeamOnly.value ? teamDentistId.value : null;
    const result = dentistId ? await queueService.getToday(targetPage, filter, dentistId) : await queueService.getToday(targetPage, filter);
    if (ticket !== version) return;
    rows.value = result.items; page.value = result.page; total.value = result.totalCount; hasNext.value = result.hasNextPage;
    needsReview.value = false;
    updatedAt.value = new Intl.DateTimeFormat('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh', hour: '2-digit', minute: '2-digit', second: '2-digit' }).format(new Date());
  } catch { if (ticket === version) error.value = 'Không thể tải hàng đợi. Vui lòng tải lại.'; }
  finally {
    if (ticket === version) loading.value = false;
  }
}
function canAssistCalledEntry(entry: QueueEntryResponse) {
  return authStore.role === 'ASSISTANT' && teamDentistId.value !== null &&
    entry.dentistId === teamDentistId.value && entry.queueDate === todayVN() &&
    entry.status === 6 && Boolean(entry.visitId);
}
function canCallOnTv(entry: QueueEntryResponse) {
  return canAssistCalledEntry(entry) || (authStore.role === 'DENTIST' && entry.status === 6 &&
    entry.queueDate === todayVN() && entry.dentistId === authStore.user?.userId && Boolean(entry.visitId));
}
const tvCallSeconds = useQueueTvCountdown(computed(() => rows.value.some(canCallOnTv)));
async function startForDentist(entry: QueueEntryResponse) {
  const dentistId = teamDentistId.value;
  if (dentistId === null || !canAssistCalledEntry(entry) || loading.value || writing.value || needsReview.value) return;
  const ticket = life;
  startingForDentist.value = true;
  error.value = '';
  actionMsg.value = '';
  try {
    await queueService.startConsultation(entry.queueEntryId, dentistId);
    if (ticket !== life) return;
    actionMsg.value = `Đã bắt đầu khám cho lượt ${numberLabel(entry.queueNumber)}.`;
    await load(page.value);
  } catch (err: unknown) {
    if (ticket !== life) return;
    const failure = err as { response?: { data?: { message?: string } } };
    error.value = failure.response?.data?.message || 'Không thể bắt đầu khám. Vui lòng tải lại hàng đợi.';
  } finally {
    if (ticket === life) startingForDentist.value = false;
  }
}
async function publishCallOnTv(
  entry: QueueEntryResponse,
  setBusy: (active: boolean) => void
): Promise<QueueEntryResponse | null> {
  if (loading.value || writing.value || needsReview.value || !canCallOnTv(entry) || tvCallSeconds(entry) > 0) return null;
  const ticket = life;
  setBusy(true);
  error.value = '';
  actionMsg.value = '';
  try {
    const result = await queueService.callOnTv(entry.queueEntryId);
    if (ticket !== life) return null;
    if (result.queueEntryId !== entry.queueEntryId || !canCallOnTv(result)) throw new Error('Unexpected invitation');
    rows.value = rows.value.map(row => row.queueEntryId === result.queueEntryId ? result : row);
    actionMsg.value = `Đã gửi lời mời số ${numberLabel(result.queueNumber)} tới TV phòng chờ.`;
    return result;
  } catch (err: unknown) {
    if (ticket !== life) return null;
    const failure = err as { response?: { data?: { message?: string } } };
    error.value = failure.response?.data?.message || 'Không thể gửi lời mời tới TV. Tải lại hàng đợi và thử lại.';
    return null;
  } finally {
    if (ticket === life) setBusy(false);
  }
}
async function handleCallOnTv(entry: QueueEntryResponse) {
  await publishCallOnTv(entry, active => { callingOnTv.value = active; });
}
function isModifiedNavigation(event?: MouseEvent) {
  return Boolean(event && (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || (typeof event.button === 'number' && event.button !== 0)));
}
async function handleOpenClinical(
  entry: QueueEntryResponse,
  event?: MouseEvent,
  navigate?: (e?: MouseEvent) => Promise<unknown>
) {
  if (isModifiedNavigation(event)) return;
  if (!canOpenClinical(entry) || loading.value || writing.value) {
    event?.preventDefault();
    return;
  }
  if (authStore.role === 'DENTIST' && canCallOnTv(entry) && tvCallSeconds(entry) <= 0) {
    event?.preventDefault();
    if (needsReview.value) return;
    const result = await publishCallOnTv(entry, active => { openingClinicalId.value = active ? entry.queueEntryId : null; });
    if (!result) return;
    await router.push(clinicalLocation(result));
    return;
  }
  if (navigate) {
    await navigate(event);
  } else {
    event?.preventDefault();
    await router.push(clinicalLocation(entry));
  }
}

async function handleCallNext() {
  if (!canCallNext.value || writing.value || transferRow.value !== null || cancelRow.value !== null || imagingRow.value !== null || absenceRow.value !== null || loading.value || needsReview.value) return;
  if (needsCallingDentist.value && (dentistsLoading.value || !Number.isInteger(callDentistId.value) || !dentists.value.some(d => d.dentistId === callDentistId.value) || (authStore.role === 'ASSISTANT' && callDentistId.value !== teamDentistId.value))) { dentistError.value = 'Chọn nha sĩ hoạt động đã tải để gọi ca.'; return; }
  const ticket = life;
  callingNext.value = true; error.value = ''; actionMsg.value = '';
  try {
    const entry = await queueService.callNext(needsCallingDentist.value ? { dentistId: callDentistId.value } : undefined);
    if (ticket !== life) return;
    if (entry.status !== 6) throw new Error('Unexpected invitation status');
    const room = entry.roomName ? ` vào ${entry.roomName}` : '';
    actionMsg.value = `Đã mời số ${numberLabel(entry.queueNumber)} - ${entry.patientName}${room}.`;
    if (await openDentistVisit(entry)) return;
    if (await openAssistantVitals(entry)) return;
    needsReview.value = true;
    await load(page.value);
  } catch (err: unknown) {
    if (ticket !== life) return;
    const anyErr = err as { response?: { data?: { message?: string } } };
    if (authStore.role === 'DENTIST' && (err as {response?:{data?:{code?:string}}}).response?.data?.code === 'CHK_009') {
      if (ticket === life) {
        status.value = 2;
        error.value = '';
        actionMsg.value = 'Bạn còn ca khám đang mở trong hàng đợi hôm nay. Vui lòng hoàn tất hoặc hủy ca khám đó trước khi gọi lượt mới.';
        await load(1);
      }
      return;
    }
    error.value = anyErr?.response?.data?.message || 'Không thể gọi ca tiếp theo.';
    needsReview.value = true;
  } finally {
    if (ticket === life) callingNext.value = false;
  }
}
function canCancelClinical(row: QueueEntryResponse) {
  return row.canCancelConsultation === true && [1, 2, 5, 6].includes(row.status) &&
    (authStore.role === 'ADMIN' || (authStore.role === 'DENTIST' && row.dentistId === authStore.user?.userId));
}
function clearCancellation() { cancelRow.value = null; cancelReason.value = ''; cancelConfirmed.value = false; cancelClinical.value = false; }
function closeCancellation() { if (!cancelling.value) clearCancellation(); }
function openCancellation(row: QueueEntryResponse, clinical = false) {
  if (transferRow.value !== null || !(clinical ? canCancelClinical(row) : canCancelWaiting.value && row.status === 1 && row.canCancelConsultation !== true) || writing.value || imagingRow.value !== null || absenceRow.value !== null || loading.value || needsReview.value ||
      !Number.isInteger(row.queueEntryId) || row.queueEntryId <= 0 || !rows.value.some(r => r.queueEntryId === row.queueEntryId && r.status === row.status && (!clinical || r.canCancelConsultation === true && r.dentistId === row.dentistId))) return;
  clearCancellation(); cancelClinical.value = clinical; cancelRow.value = { ...row }; error.value = ''; actionMsg.value = '';
}
async function handleCancellation() {
  const selected = cancelRow.value;
  if (!selected || !(cancelClinical.value ? canCancelClinical(selected) : canCancelWaiting.value && selected.status === 1 && selected.canCancelConsultation !== true) || writing.value || loading.value || needsReview.value || !cancelConfirmed.value) return;
  if (cancelReason.value.length > 500 || (cancelClinical.value && !cancelReason.value.trim())) { error.value = 'Ghi lý do hủy ca, tối đa 500 ký tự.'; return; }
  const ticket = life; cancelling.value = true; error.value = ''; actionMsg.value = '';
  try {
    const clinical = cancelClinical.value;
    const result = clinical
      ? await queueService.cancelConsultation(selected.queueEntryId, cancelReason.value.trim())
      : await queueService.cancelWaiting(selected.queueEntryId, cancelReason.value.trim() || null);
    if (ticket !== life) return;
    if (clinical && (result.queueEntryId !== selected.queueEntryId || result.status !== 4 || result.dentistId !== selected.dentistId)) throw new Error('Invalid cancellation result');
    actionMsg.value = clinical ? `Đã hủy ca ${numberLabel(result.queueNumber)}; Draft chưa thu đã được hủy, lịch sử được giữ.` : `Đã hủy lượt ${numberLabel(result.queueNumber)} - ${result.patientName}.`;
    clearCancellation(); needsReview.value = true; cancelling.value = false; await load(page.value);
  } catch (err: unknown) {
    if (ticket !== life) return;
    const response = err as { response?: { data?: { message?: string } } };
    error.value = response?.response?.data?.message || 'Chưa xác minh được kết quả hủy. Tải lại hàng đợi để đối chiếu.';
    cancelConfirmed.value = false; needsReview.value = true;
  } finally { if (ticket === life) cancelling.value = false; }
}
function canRouteImaging(row: QueueEntryResponse) {
  if (!Number.isInteger(row.dentistId) || !row.dentistId || row.dentistId <= 0) return false;
  return (row.status === 2 && (authStore.role === 'ADMIN' || (authStore.role === 'DENTIST' && row.dentistId === authStore.user?.userId))) ||
    (row.status === 5 && ['ADMIN', 'ASSISTANT'].includes(authStore.role));
}
function clearImaging() { imagingRow.value = null; imagingReason.value = ''; imagingConfirmed.value = false; }
function closeImaging() { if (!routingImaging.value) clearImaging(); }
function openImaging(row: QueueEntryResponse) {
  if (transferRow.value !== null || !canRouteImaging(row) || writing.value || loading.value || cancelRow.value !== null || absenceRow.value !== null || needsReview.value ||
      !Number.isInteger(row.queueEntryId) || row.queueEntryId <= 0 || !rows.value.some(r => r.queueEntryId === row.queueEntryId && r.status === row.status)) return;
  clearImaging(); imagingRow.value = { ...row }; error.value = ''; actionMsg.value = '';
}
async function handleImaging() {
  const selected = imagingRow.value;
  if (!selected || !canRouteImaging(selected) || writing.value || loading.value || cancelRow.value !== null || absenceRow.value !== null || needsReview.value || !imagingConfirmed.value) return;
  if (imagingReason.value.length > 500 || (selected.status === 2 && !imagingReason.value.trim())) { error.value = 'Ghi chỉ định chụp ảnh, tối đa 500 ký tự.'; return; }
  const ticket = life; routingImaging.value = true; error.value = ''; actionMsg.value = '';
  try {
    const target = selected.status === 2 ? 5 : 1;
    const result = await queueService.routeImaging(selected.queueEntryId, target, imagingReason.value.trim() || null);
    if (ticket !== life) return;
    if (result.queueEntryId !== selected.queueEntryId || result.status !== target || result.dentistId !== selected.dentistId) throw new Error('Invalid routing result');
    actionMsg.value = target === 5 ? 'Đã chuyển bệnh nhân sang chụp ảnh.' : 'Đã hoàn tất chụp; bệnh nhân chờ ưu tiên để gặp lại nha sĩ phụ trách.';
    clearImaging(); needsReview.value = true; routingImaging.value = false; await load(page.value);
  } catch (err: unknown) {
    if (ticket !== life) return;
    const response = err as { response?: { data?: { message?: string } } };
    error.value = response?.response?.data?.message || 'Chưa xác minh được kết quả. Tải lại hàng đợi trước khi thao tác tiếp.';
    imagingConfirmed.value = false; needsReview.value = true;
  } finally { if (ticket === life) routingImaging.value = false; }
}
function canPause(row: VisitQueueAction) {
  if (row.status !== 2 || row.queueDate !== todayVN() || !row.visitId) return false;
  return authStore.role === 'ADMIN' || (authStore.role === 'DENTIST' && row.dentistId === authStore.user?.userId);
}
function canResume(row: VisitQueueAction) {
  if (row.status !== 8 || row.queueDate !== todayVN() || !row.visitId) return false;
  return ['ADMIN', 'DENTIST'].includes(authStore.role);
}
let visitDialog: HTMLDialogElement | null = null;
function mountVisitDialog(element: Element | ComponentPublicInstance | null) {
  visitDialog = element instanceof HTMLDialogElement ? element : null;
  if (visitDialog && !visitDialog.open) visitDialog.showModal();
}
function clearPause() {
  if (pauseRow.value) visitDialog?.close();
  pauseRow.value = null; pauseReason.value = '';
}
function closePause() { if (!pausing.value) clearPause(); }
function openPause(row: VisitQueueAction) {
  if (!canPause(row) || visitActionBlocked.value) return;
  clearPause(); pauseRow.value = { ...row }; error.value = ''; actionMsg.value = '';
}
async function handlePause() {
  const selected = pauseRow.value;
  if (!selected || !canPause(selected) || writing.value || loading.value || needsReview.value) return;
  if (pauseReason.value.length > 500) { error.value = 'Lý do tối đa 500 ký tự.'; return; }
  const ticket = life; pausing.value = true; error.value = ''; actionMsg.value = '';
  try {
    const result = await queueService.pauseVisit(selected.queueEntryId, pauseReason.value.trim() || null);
    if (ticket !== life) return;
    if (result.queueEntryId !== selected.queueEntryId || result.visitId !== selected.visitId ||
        result.queueNumber !== selected.queueNumber || result.queueDate !== selected.queueDate ||
        result.dentistId !== selected.dentistId || result.status !== 8) throw new Error('Unexpected pause result');
    actionMsg.value = `Đã tạm dừng ca ${numberLabel(result.queueNumber)} - ${result.patientName}, giải phóng phòng làm việc.`;
    clearPause(); needsReview.value = true; pausing.value = false; await load(page.value);
  } catch (err: unknown) {
    if (ticket !== life) return;
    const response = err as { response?: { data?: { message?: string } } };
    error.value = response?.response?.data?.message || 'Chưa xác minh được kết quả tạm dừng.';
    needsReview.value = true;
  } finally { if (ticket === life) pausing.value = false; }
}

function clearResume() {
  if (resumeRow.value) visitDialog?.close();
  resumeRow.value = null; resumeDentistId.value = 0; resumeReason.value = '';
}
function closeResume() { if (!resuming.value) clearResume(); }
function openResume(row: VisitQueueAction) {
  if (!canResume(row) || visitActionBlocked.value) return;
  clearResume(); resumeRow.value = { ...row }; error.value = ''; actionMsg.value = '';
  if (authStore.role === 'ADMIN' && !dentists.value.length) void loadDentists();
}
async function handleResume() {
  const selected = resumeRow.value;
  if (!selected || !canResume(selected) || writing.value || loading.value || needsReview.value) return;
  if (authStore.role === 'ADMIN' && !resumeDentistId.value) { error.value = 'Vui lòng chọn nha sĩ tiếp nhận ca.'; return; }
  if (resumeReason.value.length > 500) { error.value = 'Ghi chú tối đa 500 ký tự.'; return; }
  const ticket = life; resuming.value = true; error.value = ''; actionMsg.value = '';
  try {
    const targetDentist = authStore.role === 'DENTIST' ? authStore.user?.userId || null : resumeDentistId.value || null;
    const result = await queueService.resumeVisit(selected.queueEntryId, targetDentist, resumeReason.value.trim() || null);
    if (ticket !== life) return;
    if (result.queueEntryId !== selected.queueEntryId || result.visitId !== selected.visitId ||
        result.queueNumber !== selected.queueNumber || result.queueDate !== selected.queueDate ||
        result.dentistId !== targetDentist || result.status !== 2) throw new Error('Unexpected resume result');
    actionMsg.value = `Đã tiếp tục ca ${numberLabel(result.queueNumber)} - ${result.patientName} tại ${locationLabel(result)}.`;
    clearResume(); needsReview.value = true; resuming.value = false;
    if (!await openDentistVisit(result)) await load(page.value);
  } catch (err: unknown) {
    if (ticket !== life) return;
    const response = err as { response?: { data?: { message?: string } } };
    error.value = response?.response?.data?.message || 'Chưa xác minh được kết quả tiếp tục ca.';
    needsReview.value = true;
  } finally { if (ticket === life) resuming.value = false; }
}

function canChangeAbsence(row: QueueEntryResponse) {
  if (row.status === 7) return ['ADMIN', 'RECEPTIONIST'].includes(authStore.role);
  return row.status === 6 && row.canMarkAbsent === true &&
    (['ADMIN', 'RECEPTIONIST'].includes(authStore.role) || (authStore.role === 'DENTIST' && row.dentistId === authStore.user?.userId));
}
function canTransfer(row: QueueEntryResponse) {
  if (!canTransferQueue.value || !Number.isInteger(row.dentistId) || !row.dentistId) return false;
  if (authStore.role === 'DENTIST' && row.dentistId !== authStore.user?.userId) return false;
  if (row.status === 1) return true;
  return row.canCancelConsultation === true && [2, 5, 6].includes(row.status);
}
let transferDialog: HTMLDialogElement | null = null;
function mountTransferDialog(element: Element | ComponentPublicInstance | null) {
  transferDialog = element instanceof HTMLDialogElement ? element : null;
  if (transferDialog && !transferDialog.open) transferDialog.showModal();
}
function clearTransfer() {
  transferDialog?.close();
  transferRow.value = null; transferDentistId.value = 0; transferReason.value = ''; transferConfirmed.value = false;
}
function closeTransfer() { if (!transferring.value) clearTransfer(); }
function openTransfer(row: QueueEntryResponse) {
  if (!canTransfer(row) || writing.value || loading.value || cancelRow.value || imagingRow.value || absenceRow.value || needsReview.value ||
      !rows.value.some(item => item.queueEntryId === row.queueEntryId && item.status === row.status && item.dentistId === row.dentistId)) return;
  clearTransfer(); transferRow.value = { ...row }; error.value = ''; actionMsg.value = '';
  if (!dentists.value.length) void loadDentists();
}
async function handleTransfer() {
  const selected = transferRow.value, targetId = transferDentistId.value;
  if (!selected || !canTransfer(selected) || writing.value || loading.value || dentistsLoading.value || needsReview.value || !transferConfirmed.value ||
      cancelRow.value || imagingRow.value || absenceRow.value ||
      !Number.isInteger(targetId) || !transferTargets.value.some(dentist => dentist.dentistId === targetId) ||
      !rows.value.some(item => item.queueEntryId === selected.queueEntryId && item.status === selected.status && item.dentistId === selected.dentistId)) return;
  if (transferReason.value.length > 500) { error.value = 'Lý do chuyển tối đa 500 ký tự.'; return; }
  const ticket = life; transferring.value = true; error.value = ''; actionMsg.value = '';
  try {
    const result = await queueService.transferDentist(selected.queueEntryId, { targetDentistId: targetId, expectedDentistId: selected.dentistId!, expectedStatus: selected.status, confirmed: true, reason: transferReason.value.trim() || null });
    if (ticket !== life) return;
    if (result.queueEntryId !== selected.queueEntryId || result.dentistId !== targetId || result.status !== selected.status || result.visitId !== selected.visitId) throw new Error('Invalid transfer result');
    const target = dentists.value.find(dentist => dentist.dentistId === targetId);
    actionMsg.value = `Đã chuyển số ${numberLabel(result.queueNumber)} sang ${target?.dentistName || 'nha sĩ mới'} · ${locationLabel(result)}.`;
    clearTransfer(); needsReview.value = true; transferring.value = false; await load(page.value);
  } catch (err: unknown) {
    if (ticket !== life) return;
    const response = err as { response?: { data?: { message?: string } } };
    error.value = response?.response?.data?.message || 'Chưa xác minh được kết quả chuyển. Tải lại hàng đợi để đối chiếu.';
    transferConfirmed.value = false; needsReview.value = true;
  } finally { if (ticket === life) transferring.value = false; }
}
let absenceDialog: HTMLDialogElement | null = null;
function mountAbsenceDialog(element: Element | ComponentPublicInstance | null) {
  absenceDialog = element instanceof HTMLDialogElement ? element : null;
  if (absenceDialog && !absenceDialog.open) absenceDialog.showModal();
}
function clearAbsence() {
  absenceDialog?.close();
  absenceRow.value = null; absenceReason.value = ''; absenceConfirmed.value = false;
}
function viewAllTodayAfterAbsence() {
  showSkippedQueueHint.value = false;
  status.value = 0;
  void load(1);
}
function closeAbsence() { if (!changingAbsence.value) clearAbsence(); }
function openAbsence(row: QueueEntryResponse) {
  if (transferRow.value !== null || !canChangeAbsence(row) || writing.value || loading.value || needsReview.value || cancelRow.value !== null || imagingRow.value !== null ||
      !Number.isInteger(row.queueEntryId) || row.queueEntryId <= 0 || !rows.value.some(r => r.queueEntryId === row.queueEntryId && r.status === row.status && (row.status === 7 || r.canMarkAbsent))) return;
  clearAbsence(); showSkippedQueueHint.value = false; absenceRow.value = { ...row }; error.value = ''; actionMsg.value = '';
}
async function handleAbsence() {
  const selected = absenceRow.value;
  if (!selected || !canChangeAbsence(selected) || writing.value || loading.value || needsReview.value || !absenceConfirmed.value || cancelRow.value !== null || imagingRow.value !== null) return;
  if (absenceReason.value.length > 500) { error.value = 'Ghi chú tối đa 500 ký tự.'; return; }
  const ticket = life, recall = selected.status === 7; changingAbsence.value = true; error.value = ''; actionMsg.value = ''; showSkippedQueueHint.value = false;
  try {
    const result = await queueService.changeAbsence(selected.queueEntryId, recall, absenceReason.value.trim() || null);
    if (ticket !== life) return;
    if (result.queueEntryId !== selected.queueEntryId || result.status !== (recall ? 1 : 7) || result.dentistId !== selected.dentistId) throw new Error('Invalid absence result');
    actionMsg.value = recall
      ? 'Đã phục hồi lượt vào hàng chờ; cần gọi số để mời vào phòng.'
      : 'Đã ghi nhận vắng mặt. Bệnh nhân vẫn nằm trong Hàng đợi hôm nay để có thể gọi lại khi quay lại.';
    showSkippedQueueHint.value = !recall && status.value !== 0 && status.value !== 7;
    clearAbsence(); needsReview.value = true; changingAbsence.value = false; await load(page.value);
  } catch (err: unknown) {
    if (ticket !== life) return;
    const response = err as { response?: { data?: { message?: string } } };
    error.value = response?.response?.data?.message || 'Chưa xác minh được kết quả. Tải lại hàng đợi trước khi thao tác tiếp.';
    absenceConfirmed.value = false; needsReview.value = true;
  } finally { if (ticket === life) changingAbsence.value = false; }
}
const numberLabel = formatQueueNumber;

onMounted(async () => {
  const ticket = life;
  if (authStore.role === 'ASSISTANT') globalThis.window?.addEventListener(WORKSPACE_UPDATED_EVENT, refreshAssistantWorkspace);
  await loadAssistantWorkspace();
  if (ticket === life) await Promise.all([load(), loadDentists()]);
});
onUnmounted(() => {
  globalThis.window?.removeEventListener(WORKSPACE_UPDATED_EVENT, refreshAssistantWorkspace);
  life++; version++; dentistVersion++; linkedVersion++;
  clearCancellation(); clearImaging(); clearAbsence(); clearPause(); clearResume(); clearTransfer();
  rows.value = []; dentists.value = [];
  openingClinicalId.value = null; callingOnTv.value = false;
  callDentistId.value = 0; dentistError.value = ''; actionMsg.value = ''; error.value = '';
  needsReview.value = false; updatedAt.value = ''; total.value = 0;
});
</script>
<style scoped>
.page {
  --ink: #172b42;
  --muted: #5a6d7e;
  --line: #dbe4ed;
  --teal: #0f746f;
  --teal-dark: #0a5c59;
  --surface: #ffffff;
  container-type: inline-size;
  width: 100%;
  max-width: none;
  margin: 0 0 1.5rem;
  padding: 0;
  box-sizing: border-box;
  color: var(--ink);
  display: grid;
  gap: 1rem;
}

.queue-context,
.queue-context-info,
.queue-context-date,
.queue-shortcuts {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
}

.queue-context {
  justify-content: space-between;
  align-items: flex-start;
  gap: 0.3rem 1rem;
}

.queue-context-info {
  gap: 0.15rem 0.85rem;
  min-inline-size: 0;
}

.queue-context-date {
  gap: 0.2rem 0.7rem;
  min-block-size: 36px;
  color: var(--muted);
  font-size: 0.85rem;
}

.queue-context-date time {
  font-variant-numeric: tabular-nums;
  text-transform: capitalize;
}

.queue-page-title {
  margin: 0;
  color: var(--ink);
  font-size: 1rem;
  line-height: 1.3;
}

@media (min-width: 641px) {
  .queue-page-title {
    position: absolute;
    inline-size: 1px;
    block-size: 1px;
    overflow: hidden;
    clip-path: inset(50%);
    white-space: nowrap;
  }
}

.queue-rollover {
  min-inline-size: 0;
  color: var(--muted);
  font-size: 0.82rem;
}

.queue-rollover summary {
  width: fit-content;
  padding: 0.55rem 0.25rem;
  color: var(--teal-dark);
  font-weight: 650;
  cursor: pointer;
}

.queue-rollover summary:hover {
  text-decoration: underline;
}

.queue-rollover p {
  max-inline-size: 54ch;
  margin: 0 0 0.4rem;
  line-height: 1.45;
}

.queue-shortcuts {
  gap: 0.35rem;
}

.queue-shortcuts a {
  display: inline-flex;
  align-items: center;
  gap: 0.35rem;
  min-block-size: 36px;
  padding: 0.3rem 0.65rem;
  border: 1px solid var(--line);
  border-radius: 8px;
  background: var(--surface);
  color: var(--ink);
  font-size: 0.82rem;
  font-weight: 650;
  text-decoration: none;
}

.queue-shortcuts a:hover {
  border-color: var(--teal);
  color: var(--teal-dark);
}

.queue-rollover summary:focus-visible,
.queue-shortcuts a:focus-visible {
  outline: 2px solid var(--teal);
  outline-offset: 2px;
}

.queue-link-panel {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem 1rem;
  padding: 0.85rem 1rem;
  border: 1px solid #cbd5e1;
  border-radius: 12px;
  background: #ffffff;
  overflow-wrap: anywhere;
}

.control-dock {
  display: grid;
  gap: 0.5rem;
  padding: 0.7rem 0.85rem;
  border: 1px solid var(--line);
  border-radius: 12px;
  background: var(--surface);
}

.queue-toolbar,
.queue-filters,
.queue-call-controls {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  gap: 0.5rem;
  min-inline-size: 0;
}

.queue-toolbar {
  justify-content: space-between;
  gap: 0.6rem 1rem;
}

.queue-field {
  display: grid;
  gap: 0.2rem;
  min-inline-size: 0;
}

.queue-field label {
  color: var(--muted);
  font-size: 0.78rem;
  font-weight: 700;
}

.queue-field select {
  inline-size: 9.5rem;
}

.queue-field-dentist select {
  inline-size: clamp(11rem, 19vw, 17rem);
}

.queue-team-filter {
  display: inline-flex;
  align-items: center;
  gap: 0.45rem;
  min-block-size: 44px;
  font-size: 0.85rem;
  color: var(--ink);
  font-weight: 650;
  cursor: pointer;
}

.queue-team-filter input {
  margin: 0;
  inline-size: 1rem;
  block-size: 1rem;
  accent-color: var(--teal);
}

button,
select,
textarea,
input[type="text"] {
  max-width: 100%;
  min-height: 44px;
  box-sizing: border-box;
  font: inherit;
  border: 1px solid #c9d6e1;
  border-radius: 10px;
  background: #ffffff;
  color: #20384e;
}

select {
  width: 100%;
  padding: 0.6rem 0.75rem;
}

button {
  padding: 0.62rem 0.95rem;
  cursor: pointer;
  font-weight: 700;
  transition: background 0.15s ease, border-color 0.15s ease, color 0.15s ease;
}

button:hover:not(:disabled) {
  background: #f1f7f8;
  border-color: #93b7b5;
}

button:disabled {
  opacity: 0.56;
  cursor: not-allowed;
}

button:focus-visible,
select:focus-visible,
textarea:focus-visible,
a:focus-visible,
input:focus-visible {
  outline: 3px solid #64b5ad;
  outline-offset: 2px;
}

.btn-call-next {
  border-color: var(--teal);
  background: var(--teal);
  color: #ffffff;
}

.btn-call-next:hover:not(:disabled) {
  border-color: var(--teal-dark);
  background: var(--teal-dark);
  color: #ffffff;
}

.button-secondary {
  background: #f8fafc;
}

.workflow-hint {
  margin: 0;
  color: #566b7d;
  font-size: 0.85rem;
  line-height: 1.48;
}

.notice {
  margin: 0;
  padding: 0.85rem 1rem;
  border: 1px solid;
  border-radius: 12px;
  font-weight: 600;
  line-height: 1.5;
  overflow-wrap: anywhere;
}

.notice-loading {
  color: #355b72;
  background: #f2f8fb;
  border-color: #cfe1eb;
}

.notice-success {
  color: #155e50;
  background: #eef9f4;
  border-color: #b8dfd1;
}

.notice-warning {
  color: #7b5214;
  background: #fff8e8;
  border-color: #ecd59c;
}

.notice-error {
  color: #9b3434;
  background: #fff4f3;
  border-color: #efc4c0;
}

.queue-summary {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.55rem;
  padding: 0.2rem 0.15rem;
  color: var(--muted);
  font-size: 0.88rem;
}

.summary-stat {
  display: inline-flex;
  align-items: baseline;
  gap: 0.4rem;
}

.summary-label {
  color: var(--muted);
}

.queue-summary strong {
  color: #12314a;
  font-size: 1rem;
}

.entries {
  list-style: none;
  padding: 0;
  margin: 0;
  display: grid;
  gap: 0.85rem;
}

.entries > :only-child {
  grid-column: 1 / -1;
}

@container (min-width: 1120px) {
  .entries {
    grid-template-columns: repeat(2, minmax(0, 1fr));
    align-items: start;
  }
}

.queue-entry {
  min-width: 0;
  padding: 1.1rem 1.2rem;
  border: 1px solid var(--line);
  background: #ffffff;
  border-radius: 16px;
  box-shadow: 0 4px 14px rgb(23 43 66 / 4%);
  box-sizing: border-box;
  overflow-wrap: anywhere;
}

.queue-entry.priority {
  border-left: 4px solid #c89435;
}

.queue-entry.entry-status-2,
.queue-entry.entry-status-6 {
  border-color: #bfdbfe;
  box-shadow: 0 6px 18px rgb(37 99 235 / 8%);
}

.queue-entry-header {
  display: grid;
  grid-template-columns: 68px minmax(0, 1fr) auto;
  align-items: center;
  gap: 0.9rem;
}

.queue-ticket {
  display: grid;
  place-items: center;
  min-height: 48px;
  border-radius: 12px;
  color: #075f5e;
  background: #e6f5f3;
  font-size: 0.98rem;
  font-weight: 850;
  letter-spacing: 0.02em;
}

.ticket-status-2,
.ticket-status-6 {
  background: #dbeafe;
  color: #1e40af;
}

.ticket-status-8,
.ticket-status-7 {
  background: #ffedd5;
  color: #9a3412;
}

.ticket-status-5 {
  background: #ede9fe;
  color: #5b21b6;
}

.queue-patient {
  display: grid;
  min-width: 0;
  gap: 0.28rem;
}

.queue-patient-row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.45rem;
}

.queue-patient strong {
  color: #152e47;
  font-size: 1.05rem;
  line-height: 1.3;
}

.patient-sub {
  color: var(--muted);
  font-size: 0.82rem;
}

.child-pill,
.status-pill,
.priority-pill,
.queue-type {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: fit-content;
  border-radius: 999px;
  font-weight: 750;
  line-height: 1.2;
}

.child-pill {
  padding: 0.16rem 0.52rem;
  font-size: 0.73rem;
  background: #dbeafe;
  color: #1e40af;
}

.status-pill {
  min-height: 30px;
  padding: 0.3rem 0.75rem;
  font-size: 0.78rem;
  background: #f1f5f8;
  color: #53687b;
}

.status-1 {
  background: #fff4da;
  color: #87590d;
}

.status-2,
.status-6 {
  background: #eaf3ff;
  color: #1d4ed8;
}

.status-5 {
  background: #f3edff;
  color: #684c9b;
}

.status-7,
.status-8 {
  background: #fff0e8;
  color: #99502a;
}

.status-3 {
  background: #e9f6ee;
  color: #276846;
}

.status-4 {
  background: #f1f2f4;
  color: #697583;
}

.priority-pill {
  padding: 0.16rem 0.55rem;
  font-size: 0.73rem;
  color: #785313;
  background: #fff5df;
  border: 1px solid #efdfba;
}

.queue-type {
  padding: 0.16rem 0.55rem;
  font-size: 0.73rem;
  color: #526779;
  background: #f1f5f8;
}

.queue-entry-meta {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 0.9rem;
  margin: 0.8rem 0 0 5.15rem;
}

.meta-chip {
  display: inline-flex;
  flex-wrap: wrap;
  gap: 0.3rem;
  padding: 0.3rem 0.65rem;
  border-radius: 8px;
  background: #f6f9fb;
  border: 1px solid #e5edf4;
  color: #4c6377;
  font-size: 0.83rem;
}

.meta-chip b {
  color: #233c54;
}

.care-note {
  display: grid;
  gap: 0.22rem;
  margin: 0.75rem 0 0 5.15rem;
  padding: 0.65rem 0.85rem;
  border: 1px solid #efe1bc;
  border-radius: 10px;
  color: #675629;
  background: #fffaf0;
  font-size: 0.84rem;
  line-height: 1.45;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}

.care-note strong {
  color: #745419;
  font-size: 0.77rem;
}

.queue-card-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin: 0.9rem 0 0 5.15rem;
}

.queue-card-actions button,
.queue-card-actions a {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 44px;
  padding: 0.5rem 0.85rem;
  border: 1px solid #d4dfe7;
  border-radius: 9px;
  color: #35526a;
  background: #ffffff;
  text-decoration: none;
  font-size: 0.82rem;
  font-weight: 700;
  line-height: 1.25;
  text-align: center;
}

.queue-card-actions a {
  color: #ffffff;
  border-color: #255c81;
  background: #255c81;
}

.queue-card-actions a:hover {
  background: #194766;
}

.queue-card-actions a.btn-open-clinical {
  color: #ffffff;
  border-color: var(--teal);
  background: var(--teal);
}

.queue-card-actions a.btn-open-clinical:hover {
  background: var(--teal-dark);
  border-color: var(--teal-dark);
}

.queue-card-actions a.btn-open-clinical-secondary {
  color: #1e5273;
  border-color: #b9d0e6;
  background: #f4faff;
}

.queue-card-actions a.btn-open-clinical-secondary:hover {
  background: #e1f0fc;
  border-color: #89b7df;
}

.queue-card-actions a.is-disabled {
  opacity: 0.56;
  cursor: not-allowed;
  pointer-events: none;
}

.queue-card-actions .btn-recall-tv {
  color: #72520f;
  border-color: #ead69a;
  background: #fff7dc;
}

.action-danger {
  color: #a13e3b;
  border-color: #e7c2bf;
  background: #fff8f7;
}

.action-danger:hover:not(:disabled) {
  background: #feeceb;
  border-color: #dc9d98;
}

.empty-state {
  display: grid;
  justify-items: center;
  gap: 0.45rem;
  padding: 2.25rem 1rem;
  border: 1px dashed #c7d6df;
  border-radius: 16px;
  color: #5f7384;
  background: #ffffff;
  text-align: center;
}

.empty-state strong {
  color: #24445b;
}

.cancel-panel,
.imaging-panel,
.absence-panel {
  padding: 1.25rem;
  border: 1px solid var(--line);
  border-radius: 16px;
  background: #ffffff;
  box-shadow: 0 4px 15px rgb(29 56 80 / 5%);
  box-sizing: border-box;
}

.cancel-panel {
  border-color: #efc8c4;
  background: #fffafa;
}

.imaging-panel {
  border-color: #c9dfe6;
  background: #f8fcfd;
}

.absence-panel {
  border-color: #ecd9a6;
  background: #fffdf7;
}

.notice-inline-action {
  margin-left: 0.65rem;
  padding: 0.2rem 0.6rem;
  border-radius: 6px;
  border: 1px solid #047857;
  background: #ffffff;
  color: #065f46;
  font: inherit;
  font-size: 0.82rem;
  font-weight: 700;
  cursor: pointer;
}

.btn-absence-skip {
  border-color: #f59e0b;
  background: #fffbeb;
  color: #92400e;
}

.btn-absence-skip:hover:not(:disabled) {
  background: #fef3c7;
}

.btn-absence-recall {
  border-color: #2563eb;
  background: #eff6ff;
  color: #1d4ed8;
}

.btn-absence-recall:hover:not(:disabled) {
  background: #dbeafe;
}

.absence-dialog {
  width: min(35rem, calc(100% - 2rem));
  padding: 1.35rem;
  border: 1px solid #f2dfb3;
  border-radius: 18px;
  box-shadow: 0 24px 60px rgb(15 23 42 / 24%);
  background: #ffffff;
}

.absence-dialog--recall {
  border-color: #bfdbfe;
}

.absence-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 0.75rem;
}

.absence-head-main {
  display: flex;
  align-items: center;
  gap: 0.8rem;
  min-width: 0;
}

.absence-head-icon {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 44px;
  height: 44px;
  border-radius: 12px;
  background: #fef3c7;
  color: #b45309;
  font-size: 1.35rem;
  flex-shrink: 0;
}

.absence-head-icon--recall {
  background: #dbeafe;
  color: #1d4ed8;
}

.absence-head h2 {
  margin: 0;
  font-size: 1.15rem;
  color: #0f2d59;
}

.absence-transition {
  margin-top: 0.3rem;
  display: flex;
  align-items: center;
  gap: 0.4rem;
  flex-wrap: wrap;
}

.absence-state-chip {
  padding: 0.14rem 0.55rem;
  border-radius: 999px;
  font-size: 0.74rem;
  font-weight: 700;
  background: #f1f5f9;
  color: #334155;
}

.absence-state-chip--target {
  background: #fef3c7;
  color: #92400e;
}

.absence-state-chip--target.is-recall {
  background: #dbeafe;
  color: #1e40af;
}

.absence-arrow {
  color: #64748b;
  font-weight: 700;
}

.absence-close-btn {
  border: 0;
  background: transparent;
  color: #64748b;
  font-size: 1.15rem;
  padding: 0.3rem 0.45rem;
  border-radius: 8px;
  cursor: pointer;
}

.absence-close-btn:hover:not(:disabled) {
  background: #f1f5f9;
  color: #0f172a;
}

.absence-patient-card {
  display: flex;
  align-items: center;
  gap: 0.85rem;
  padding: 0.8rem 0.95rem;
  border-radius: 12px;
  background: #f8fafc;
  border: 1px solid #e2e8f0;
}

.absence-queue-badge {
  min-width: 58px;
  height: 44px;
  padding: 0 0.6rem;
  border-radius: 10px;
  background: #0f2d59;
  color: #ffffff;
  font-weight: 800;
  font-size: 1.05rem;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
}

.absence-patient-info {
  display: flex;
  flex-direction: column;
  gap: 0.18rem;
  min-width: 0;
}

.absence-patient-info strong {
  font-size: 1rem;
  color: #0f172a;
}

.absence-patient-info span {
  font-size: 0.82rem;
  color: #475569;
  overflow-wrap: anywhere;
}

.absence-guarantee {
  padding: 0.75rem 0.95rem;
  border-radius: 12px;
  background: #fffbeb;
  border: 1px solid #fde68a;
  color: #78350f;
  font-size: 0.84rem;
}

.absence-guarantee--recall {
  background: #eff6ff;
  border-color: #bfdbfe;
  color: #1e3a8a;
}

.absence-guarantee ul {
  margin: 0.35rem 0 0;
  padding-left: 1.15rem;
  display: grid;
  gap: 0.22rem;
}

.absence-form {
  display: grid;
  gap: 0.85rem;
}

.absence-quick-notes {
  display: flex;
  flex-wrap: wrap;
  gap: 0.45rem;
}

.absence-chip-btn {
  padding: 0.32rem 0.7rem;
  border-radius: 999px;
  border: 1px solid #cbd5e1;
  background: #ffffff;
  color: #334155;
  font-size: 0.78rem;
  font-weight: 600;
  cursor: pointer;
}

.absence-chip-btn:hover:not(:disabled) {
  border-color: #d97706;
  background: #fffbeb;
}

.absence-chip-btn.is-active {
  border-color: #b45309;
  background: #fef3c7;
  color: #92400e;
}

.absence-note-field {
  display: grid;
  gap: 0.35rem;
}

.absence-note-label-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font-size: 0.84rem;
  font-weight: 650;
  color: #334155;
}

.absence-char-count {
  font-size: 0.76rem;
  color: #64748b;
}

.absence-confirm-box {
  display: flex;
  align-items: center;
  gap: 0.55rem;
  padding: 0.65rem 0.8rem;
  border-radius: 10px;
  border: 1px solid #dbe5ed;
  background: #f8fafc;
  font-size: 0.85rem;
  font-weight: 600;
  color: #1e293b;
  cursor: pointer;
}

.absence-actions {
  margin-top: 0.15rem;
}

.absence-submit-btn {
  min-height: 2.55rem;
  padding: 0.6rem 1.15rem;
  border: 0;
  border-radius: 10px;
  background: #d97706;
  color: #ffffff;
  font: inherit;
  font-weight: 700;
  cursor: pointer;
  box-shadow: 0 3px 10px rgb(217 119 6 / 26%);
}

.absence-submit-btn:hover:not(:disabled) {
  background: #b45309;
}

.absence-submit-btn--recall {
  background: #2563eb;
  box-shadow: 0 3px 10px rgb(37 99 235 / 26%);
}

.absence-submit-btn--recall:hover:not(:disabled) {
  background: #1d4ed8;
}

.absence-submit-btn:disabled {
  opacity: 0.52;
  cursor: not-allowed;
  box-shadow: none;
}

.transfer-panel {
  position: fixed;
  inset: 0;
  margin: auto;
  width: min(34rem, calc(100% - 2rem));
  max-width: none;
  max-height: calc(100vh - 2rem);
  max-height: calc(100dvh - 2rem);
  box-sizing: border-box;
  overflow: auto;
  padding: clamp(1rem, 3vw, 1.5rem);
  border: 1px solid #c9dfe6;
  border-radius: 16px;
  background: #ffffff;
  color: var(--ink);
  box-shadow: 0 18px 52px rgb(29 56 80 / 22%);
}

.transfer-panel::backdrop {
  background: rgb(17 36 56 / 45%);
}

.transfer-panel p {
  overflow-wrap: anywhere;
}

.transfer-panel .transfer-notice {
  margin: 0;
}

.visit-action-patient {
  padding: 0.65rem 0.75rem;
  border-radius: 8px;
  background: #eef5fa;
  color: #1b354b;
}

.visit-action-dialog textarea {
  box-sizing: border-box;
}

.panel-actions,
.transfer-actions {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 0.5rem;
}

.cancel-panel h2,
.imaging-panel h2,
.absence-panel h2,
.transfer-panel h2 {
  margin: 0 0 0.6rem;
  font-size: 1.12rem;
  color: #1b354b;
}

.cancel-panel form,
.imaging-panel form,
.absence-panel form,
.transfer-panel form {
  display: grid;
  gap: 0.75rem;
}

textarea {
  width: 100%;
  min-height: 5.5rem;
  padding: 0.7rem 0.8rem;
  resize: vertical;
}

form label {
  color: #3d566b;
  font-size: 0.88rem;
  line-height: 1.45;
}

form label input[type="checkbox"] {
  width: 17px;
  height: 17px;
  min-height: 0;
  margin: 0 0.45rem 0 0;
  vertical-align: middle;
  accent-color: var(--teal);
}

nav[aria-label="Phân trang hàng đợi"] {
  display: flex;
  justify-content: flex-end;
  gap: 0.65rem;
}

[role="alert"] {
  overflow-wrap: anywhere;
}

@container (max-width: 760px) {
  .page {
    padding: 0 0 1.5rem;
  }
  .queue-entry-header {
    grid-template-columns: 56px minmax(0, 1fr);
    gap: 0.65rem;
  }
  .status-pill {
    grid-column: 2;
  }
  .queue-entry-meta,
  .care-note,
  .queue-card-actions {
    margin-left: 0;
  }
  .queue-card-actions > * {
    flex: 1 1 160px;
  }
}

@container (max-width: 640px) {
  .queue-context {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    column-gap: 0.45rem;
  }
  .queue-context-info {
    display: contents;
  }
  .queue-context-date,
  .queue-shortcuts--with-check-in {
    grid-column: 1 / -1;
  }
  .queue-context-date {
    min-block-size: 28px;
  }
  .queue-toolbar {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
  }
  .queue-filters {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
  }
  .queue-field select {
    inline-size: 100%;
  }
  .queue-team-filter {
    grid-column: 1 / -1;
  }
  .queue-call-controls > * {
    flex: 1 1 12rem;
  }
}

@container (max-width: 420px) {
  .queue-summary {
    flex-wrap: wrap;
  }
  .queue-entry {
    padding: 0.9rem;
  }
  .queue-card-actions {
    display: grid;
    grid-template-columns: 1fr;
  }
  .queue-card-actions > * {
    width: 100%;
    min-width: 0;
  }
}

@media (max-width: 760px) {
  .page {
    padding: 0 0 1.5rem;
  }
  .queue-entry-header {
    grid-template-columns: 56px minmax(0, 1fr);
    gap: 0.65rem;
  }
  .status-pill {
    grid-column: 2;
  }
  .queue-entry-meta,
  .care-note,
  .queue-card-actions {
    margin-left: 0;
  }
  .queue-card-actions > * {
    flex: 1 1 160px;
  }
}

@media (max-width: 640px) {
  .queue-context {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    column-gap: 0.45rem;
  }
  .queue-context-info {
    display: contents;
  }
  .queue-context-date,
  .queue-shortcuts--with-check-in {
    grid-column: 1 / -1;
  }
  .queue-context-date {
    min-block-size: 28px;
  }
  .queue-toolbar {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
  }
  .queue-filters {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
  }
  .queue-field select {
    inline-size: 100%;
  }
  .queue-team-filter {
    grid-column: 1 / -1;
  }
  .queue-call-controls > * {
    flex: 1 1 12rem;
  }
}

@media (max-width: 420px) {
  .queue-summary {
    flex-wrap: wrap;
  }
  .queue-entry {
    padding: 0.9rem;
  }
  .queue-card-actions {
    display: grid;
    grid-template-columns: 1fr;
  }
  .queue-card-actions > * {
    width: 100%;
    min-width: 0;
  }
}
</style>
