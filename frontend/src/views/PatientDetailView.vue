<template>
  <main class="detail-page">
    <div class="back-row"><router-link :to="backLinkLocation">{{ backLinkLabel }}</router-link></div>
    <section v-if="loadingPatient" class="panel state-panel" role="status">Đang tải hồ sơ bệnh nhân...</section>
    <section v-else-if="pageError" class="panel state-panel" role="alert">
      <h1>{{ notFound ? 'Không tìm thấy bệnh nhân' : 'Không tải được hồ sơ' }}</h1>
      <p>{{ pageError }}</p>
      <button v-if="!notFound" class="button button-primary" type="button" @click="loadPatient">Thử lại</button>
    </section>
    <template v-else-if="patient">
      <header class="profile-header panel">
        <div>
          <p class="eyebrow">HỒ SƠ BỆNH NHÂN · {{ patient.patientCode }}</p>
          <h1>{{ patientDisplayName(patient.fullName) }}</h1>
          <div class="quick-facts">
            <span>{{ calculateAge(patient.dateOfBirth) }} tuổi</span>
            <span v-if="isChildPatient" class="fact-child">👶 Trẻ em (&lt; 14 tuổi)</span>
            <span v-if="isChildPatient && !patient.hasActiveGuardian" class="fact-missing">⚠️ Thiếu tài khoản giám hộ</span>
            <span v-else-if="isChildPatient && patient.hasActiveGuardian" class="fact-linked">👨‍👩‍👧 Đã liên kết giám hộ</span>
            <span>{{ formatPatientGender(patient.gender) }}</span>
            <span v-if="isDemoPatient(patient.fullName)">Hồ sơ mẫu</span>
            <span>{{ patient.phone || 'Chưa cập nhật' }}</span>
          </div>
        </div>
        <button v-if="canCreateVisit" class="button button-primary" type="button" :disabled="creatingVisit || activeVisitLoading || hasVisitLink || Boolean(activeVisit)" @click="createVisit">
          {{ creatingVisit ? 'Đang tạo...' : activeVisit ? `Đang có lần khám mở #${activeVisit.visitId}` : '+ Tạo lần khám mới' }}
        </button>
      </header>

      <SafetyAlertBanner v-if="authStore.role !== 'PATIENT'" :patient-id="patient.patientId" :refresh-key="alertRefreshKey" />
      <p v-if="successMessage" class="notice success" role="status">{{ successMessage }}</p>
      <p v-if="visitError" class="notice error" role="alert">{{ visitError }}</p>

      <nav class="tabs" aria-label="Thông tin bệnh nhân">
        <button v-for="tab in tabs" :key="tab.id" type="button" :class="{ active: activeTab === tab.id }" :aria-current="activeTab === tab.id ? 'page' : undefined" @click="selectTab(tab.id)">{{ tab.label }}</button>
      </nav>

      <Transition name="detail-tab-fade" mode="out-in">
      <section v-if="activeTab === 'info'" key="tab-info" class="panel content-panel">
        <header class="section-heading">
          <div><p class="eyebrow">THÔNG TIN CƠ BẢN</p><h2>Hồ sơ cá nhân</h2></div>
          <button v-if="canEdit" class="button button-quiet" type="button" @click="openEditForm">Sửa hồ sơ</button>
        </header>
        <dl class="profile-grid">
          <div><dt>Họ và tên</dt><dd>{{ patientDisplayName(patient.fullName) }}</dd></div>
          <div><dt>Mã bệnh nhân</dt><dd>{{ patient.patientCode }}</dd></div>
          <div><dt>Ngày sinh</dt><dd>{{ formatDate(patient.dateOfBirth) }}</dd></div>
          <div><dt>Giới tính</dt><dd>{{ formatPatientGender(patient.gender) }}</dd></div>
          <div><dt>Số điện thoại</dt><dd>{{ patient.phone || 'Chưa cập nhật' }}</dd></div>
          <div><dt>Email</dt><dd>{{ patient.email || 'Chưa cập nhật' }}</dd></div>
          <div class="wide"><dt>Địa chỉ</dt><dd>{{ patientDisplayAddress(patient.fullName, patient.address) || 'Chưa cập nhật' }}</dd></div>
        </dl>
        <PatientCitizenId v-if="!isChildPatient" :patient-id="patient.patientId" />
        <PatientGuardianPanel :patient-id="patient.patientId" :ward-date-of-birth="patient.dateOfBirth" @promoted="loadPatient" />

      </section>

      <section v-else-if="activeTab === 'prescriptions'" key="tab-prescriptions" class="panel content-panel">
        <PatientPrescriptionHistory :key="patient.patientId" :patient-id="patient.patientId" />
      </section>

      <section v-else-if="activeTab === 'images'" key="tab-images" class="panel content-panel">
        <p v-if="hasVisitLink && !linkedVisitId" class="notice error" role="alert">Liên kết lần khám không hợp lệ.</p>
        <DentalImageAttachments v-else :patient-id="patient.patientId" :preferred-visit-id="linkedVisitId" />
      </section>

      <section v-else-if="activeTab === 'timeline'" key="tab-timeline" class="panel content-panel">
        <header class="section-heading">
          <div>
            <p class="eyebrow">CÁC LẦN KHÁM</p>
            <h2>Lịch sử khám</h2>
          </div>
          <span v-if="timeline.length" class="timeline-count-badge">
            {{ timelinePage.totalCount || timeline.length }} lần khám
          </span>
        </header>
        <p v-if="timelineError" class="notice error" role="alert">{{ timelineError }}</p>
        <p v-else-if="timelineLoading && !timeline.length" class="empty-state">Đang tải lịch sử khám...</p>
        <p v-else-if="!timeline.length" class="empty-state">Chưa có lần khám nào được ghi nhận.</p>
        <ol v-else class="timeline-list">
          <li v-for="visit in timeline" :key="visit.visitId" class="timeline-item">
            <span :class="['timeline-dot', `dot-${visit.status.toLowerCase()}`]" aria-hidden="true"></span>
            <article class="timeline-card">
              <div class="timeline-top">
                <div class="timeline-title-group">
                  <strong class="timeline-visit-title">Lần khám #{{ visit.visitId }}</strong>
                  <span class="timeline-time-inline">
                    <span class="meta-chip-icon" aria-hidden="true">🕒</span>
                    <span>
                      {{ visit.startedAt ? formatDateTime(visit.startedAt) : 'Chưa bắt đầu' }}<template v-if="visit.endedAt"> — {{ formatDateTime(visit.endedAt) }}</template>
                    </span>
                  </span>
                </div>
                <span :class="['status-pill', `status-${visit.status.toLowerCase()}`]">{{ formatVisitStatus(visit.status) }}</span>
              </div>

              <div class="timeline-body">
                <div class="timeline-meta">
                  <span class="timeline-meta-chip">
                    <span class="meta-chip-icon" aria-hidden="true">👨‍⚕️</span>
                    <span>Nha sĩ: <strong>{{ visit.dentistName || 'Chưa phân công' }}</strong></span>
                  </span>
                  <div v-if="!isPatientView" class="visit-flags">
                    <span>{{ visit.hasMedicalHistory ? 'Có tiền sử' : 'Chưa ghi tiền sử' }}</span>
                    <span>{{ visit.hasVitalSigns ? 'Có sinh hiệu' : 'Chưa ghi sinh hiệu' }}</span>
                  </div>
                </div>

                <p v-if="isPatientView && visit.diagnosis" class="visit-diagnosis">
                  <strong>Chẩn đoán:</strong> {{ visit.diagnosis }}
                </p>
              </div>

              <div class="timeline-footer">
                <div class="visit-links">
                  <RouterLink
                    :to="{ path: `${portalPrefix}/clinical/visits/${visit.visitId}/fdi`, query: timelineVisitNavQuery }"
                    class="visit-link-btn"
                  >
                    <span class="visit-link-icon" aria-hidden="true">🦷</span>
                    <span>{{ isPatientView ? 'Tình trạng răng' : 'Xem tình trạng răng của lần khám' }}</span>
                    <span class="visit-link-arrow" aria-hidden="true">→</span>
                  </RouterLink>
                  <RouterLink
                    :to="{ path: `${portalPrefix}/clinical/visits/${visit.visitId}/prescription`, query: timelineVisitNavQuery }"
                    class="visit-link-btn"
                  >
                    <span class="visit-link-icon" aria-hidden="true">💊</span>
                    <span>{{ authStore.role === 'PATIENT' ? 'Xem đơn thuốc' : 'Xem / kê đơn thuốc' }}</span>
                    <span class="visit-link-arrow" aria-hidden="true">→</span>
                  </RouterLink>
                  <RouterLink
                    v-if="['ADMIN', 'DENTIST', 'RECEPTIONIST', 'PATIENT'].includes(authStore.role)"
                    :to="{ path: `${portalPrefix}/clinical/visits/${visit.visitId}/invoice-draft`, query: timelineVisitNavQuery }"
                    class="visit-link-btn visit-link-btn--invoice"
                  >
                    <span class="visit-link-icon" aria-hidden="true">🧾</span>
                    <span>{{ authStore.role === 'PATIENT' ? 'Xem hóa đơn' : 'Xem hóa đơn nháp' }}</span>
                    <span class="visit-link-arrow" aria-hidden="true">→</span>
                  </RouterLink>
                </div>

                <div class="post-treatment-toolbar">
                  <button class="button button-quiet post-treatment-toggle" type="button" @click="togglePostTreatmentNotes(visit.visitId)">
                    {{ postTreatmentExpandedMap[visit.visitId] ? '▲ Đóng ghi chú hậu điều trị' : '▼ Ghi chú hậu điều trị' + (postTreatmentNotesMap[visit.visitId] ? ` (${postTreatmentNotesMap[visit.visitId].length})` : '') }}
                  </button>
                  <button
                    v-if="postTreatmentExpandedMap[visit.visitId]"
                    class="button button-quiet post-treatment-toggle"
                    type="button"
                    :disabled="savingAddendumMap[visit.visitId] || postTreatmentLoadingMap[visit.visitId]"
                    @click="loadPostTreatmentNotes(visit.visitId)"
                  >
                    🔄 Tải lại ghi chú
                  </button>
                </div>
              </div>

              <div v-if="postTreatmentExpandedMap[visit.visitId]" class="post-treatment-section">
                <div class="post-treatment-panel">
                  <p v-if="postTreatmentLoadingMap[visit.visitId]" class="empty-state">Đang tải ghi chú hậu điều trị...</p>
                  <p v-else-if="postTreatmentErrorMap[visit.visitId]" class="notice error" role="alert">{{ postTreatmentErrorMap[visit.visitId] }}</p>
                  <template v-else>
                    <p v-if="!postTreatmentNotesMap[visit.visitId]?.length" class="empty-state">Chưa có ghi chú hậu điều trị nào.</p>
                    <ul v-else class="post-treatment-list">
                      <li v-for="note in postTreatmentNotesMap[visit.visitId]" :key="note.id" class="post-treatment-item">
                        <strong class="note-author">[{{ formatDateTime(note.createdAt) }} - {{ note.createdByFullName || 'Nhân viên' }} ({{ note.createdByRoleName || 'Nha sĩ' }})]:</strong>
                        <span class="note-content">{{ note.note }}</span>
                      </li>
                    </ul>

                    <form v-if="canAddPostTreatmentNote(visit)" class="addendum-form" @submit.prevent="submitAddendum(visit.visitId)">
                      <label :for="`addendum-note-${visit.visitId}`">Bổ sung ghi chú lâm sàng hậu điều trị:</label>
                      <textarea
                        :id="`addendum-note-${visit.visitId}`"
                        v-model="addendumDraftMap[visit.visitId]"
                        rows="3"
                        maxlength="1000"
                        placeholder="Nhập ghi chú theo dõi diễn tiến lâm sàng, phản ứng hậu phẫu..."
                        :disabled="savingAddendumMap[visit.visitId]"
                        required
                      />
                      <div class="addendum-actions">
                        <small>{{ (addendumDraftMap[visit.visitId] || '').length }}/1000 ký tự</small>
                        <button
                          class="button button-primary"
                          type="submit"
                          :disabled="savingAddendumMap[visit.visitId] || !(addendumDraftMap[visit.visitId] || '').trim()"
                        >
                          {{ savingAddendumMap[visit.visitId] ? 'Đang lưu...' : '+ Thêm ghi chú bổ sung' }}
                        </button>
                      </div>
                      <p v-if="addendumErrorMap[visit.visitId]" class="notice error" role="alert">{{ addendumErrorMap[visit.visitId] }}</p>
                      <p v-if="addendumSuccessMap[visit.visitId]" class="notice success" role="status">{{ addendumSuccessMap[visit.visitId] }}</p>
                    </form>
                  </template>
                </div>
              </div>
            </article>
          </li>
        </ol>
        <button v-if="timelinePage.hasNextPage" class="button button-quiet load-more" type="button" :disabled="timelineLoading" @click="loadMoreTimeline">{{ timelineLoading ? 'Đang tải...' : 'Xem thêm' }}</button>
      </section>

      <section v-else-if="activeTab === 'history'" key="tab-history" class="panel content-panel">
        <header class="section-heading">
          <div><p class="eyebrow">BẢN CHỤP MỚI NHẤT</p><h2>Tiền sử &amp; dị ứng</h2></div>
          <button v-if="canWriteRecords" class="button button-quiet" type="button" :disabled="!activeVisit" @click="openMedicalHistoryForm">Cập nhật tiền sử</button>
        </header>
        <p v-if="clinicalContextError" class="notice error" role="alert">{{ clinicalContextError }}</p>
        <p v-else-if="canWriteRecords && !activeVisitLoading && !activeVisit" class="notice info" role="status">
          Cần tạo lần khám đang mở trước khi ghi tiền sử. Dùng nút “Tạo lần khám mới” ở đầu trang.
        </p>
        <form v-if="medicalHistoryFormVisible" class="record-form" @submit.prevent="saveMedicalHistory">
          <p class="form-context">Bản chụp này sẽ gắn với lần khám #{{ activeVisit?.visitId }}. Nội dung được lưu toàn bộ thành một lần ghi nhận mới.</p>
          <div v-for="(item, index) in medicalHistoryForm.items" :key="item.rowId" class="editable-record-row">
            <label>Loại
              <select v-model="item.type"><option value="Allergy">Dị ứng</option><option value="Condition">Bệnh nền</option></select>
            </label>
            <label>Tên mục <input v-model="item.name" maxlength="200" required /></label>
            <label>Chi tiết <input v-model="item.detail" maxlength="1000" /></label>
            <label class="critical-check"><input v-model="item.isCritical" type="checkbox" /> Quan trọng — cần cảnh báo</label>
            <button class="text-button remove-row" type="button" :aria-label="`Xóa mục ${index + 1}`" @click="removeMedicalHistoryItem(index)">Xóa dòng</button>
          </div>
          <button class="button button-quiet" type="button" :disabled="medicalHistoryForm.items.length >= 50" @click="addMedicalHistoryItem">+ Thêm mục</button>
          <label class="field-label">Ghi chú <textarea v-model="medicalHistoryForm.note" rows="3" maxlength="2000" /></label>
          <p v-if="medicalHistoryFormError" class="notice error" role="alert">{{ medicalHistoryFormError }}</p>
          <footer class="modal-actions"><button class="button button-quiet" type="button" :disabled="savingMedicalHistory" @click="medicalHistoryFormVisible = false">Hủy</button><button class="button button-primary" type="submit" :disabled="savingMedicalHistory">{{ savingMedicalHistory ? 'Đang lưu...' : 'Lưu bản chụp mới' }}</button></footer>
        </form>
        <p v-if="historyLoading" class="empty-state">Đang tải tiền sử...</p>
        <p v-else-if="historyError" class="notice error" role="alert">{{ historyError }}</p>
        <template v-else-if="latestHistory">
          <p class="record-meta">Ghi nhận {{ formatDateTime(latestHistory.createdAt) }} · Lần khám #{{ latestHistory.visitId }}</p>
          <p v-if="latestHistory.note" class="history-note">{{ latestHistory.note }}</p>
          <ul v-if="latestHistory.items.length" class="history-list">
            <li v-for="item in latestHistory.items" :key="item.itemId" :class="{ 'history-critical': item.isCritical }">
              <div><span class="history-kind">{{ item.type === 'Allergy' ? 'Dị ứng' : item.type === 'Condition' ? 'Bệnh nền' : item.type }}</span><strong>{{ item.name }}</strong><span v-if="item.isCritical" class="critical-tag">Cần lưu ý</span></div>
              <p v-if="item.detail">{{ item.detail }}</p>
            </li>
          </ul>
          <p v-else class="empty-state">Bản ghi mới nhất không có mục tiền sử.</p>
        </template>
        <p v-else-if="!historyLoading && !historyError" class="empty-state">Chưa có tiền sử bệnh/dị ứng được ghi nhận.</p>
        <section class="history-archive" aria-label="Lịch sử các lần ghi nhận tiền sử">
          <h3>Lịch sử các lần ghi nhận</h3>
          <p v-if="historyArchiveLoading && !historyRecords.length" class="empty-state">Đang tải lịch sử ghi nhận...</p>
          <p v-else-if="historyArchiveError" class="notice error" role="alert">{{ historyArchiveError }}</p>
          <p v-else-if="!historyRecords.length" class="empty-state">Chưa có lần ghi nhận nào.</p>
          <article v-for="record in historyRecords" :key="record.recordId" class="archive-card">
            <header><strong>{{ formatDateTime(record.createdAt) }}</strong><span>Lần khám #{{ record.visitId }}</span></header>
            <p v-if="record.note">{{ record.note }}</p>
            <ul><li v-for="item in record.items" :key="item.itemId">{{ item.type === 'Allergy' ? 'Dị ứng' : 'Bệnh nền' }}: {{ item.name }}<span v-if="item.isCritical"> · Cần cảnh báo</span></li></ul>
          </article>
          <button v-if="historyArchivePage.hasNextPage" class="button button-quiet load-more" type="button" :disabled="historyArchiveLoading" @click="loadMoreHistory">{{ historyArchiveLoading ? 'Đang tải...' : 'Xem thêm lịch sử' }}</button>
        </section>
      </section>

      <section v-else key="tab-vitals" class="panel content-panel">
        <header class="section-heading">
          <div><p class="eyebrow">GHI NHẬN THEO LẦN KHÁM</p><h2>Sinh hiệu</h2></div>
          <button v-if="canWriteRecords" class="button button-quiet" type="button" :disabled="!activeVisit" @click="openVitalForm">Ghi sinh hiệu</button>
        </header>
        <p v-if="clinicalContextError" class="notice error" role="alert">{{ clinicalContextError }}</p>
        <p v-else-if="canWriteRecords && !activeVisitLoading && !activeVisit" class="notice info" role="status">
          Cần tạo lần khám đang mở trước khi ghi sinh hiệu. Dùng nút “Tạo lần khám mới” ở đầu trang.
        </p>
        <p v-if="vitalSignsError" class="notice error" role="alert">{{ vitalSignsError }}</p>
        <form v-if="vitalFormVisible" class="record-form vital-form" @submit.prevent="saveVitalSigns">
          <p class="form-context">Bản ghi sẽ gắn với lần khám #{{ activeVisit?.visitId }}. Không có kết luận tự động từ các chỉ số.</p>
          <label>Huyết áp tâm thu (mmHg) <input v-model="vitalForm.systolicBp" type="number" min="50" max="260" step="1" /></label>
          <label>Huyết áp tâm trương (mmHg) <input v-model="vitalForm.diastolicBp" type="number" min="30" max="160" step="1" /></label>
          <label>Mạch (lần/phút) <input v-model="vitalForm.pulseBpm" type="number" min="20" max="220" step="1" /></label>
          <label>Thân nhiệt (°C) <input v-model="vitalForm.temperatureC" type="number" min="30" max="43" step="0.1" /></label>
          <label class="field-label">Ghi chú <textarea v-model="vitalForm.note" rows="3" maxlength="2000" /></label>
          <p v-if="vitalFormError" class="notice error" role="alert">{{ vitalFormError }}</p>
          <footer class="modal-actions"><button class="button button-quiet" type="button" :disabled="savingVitalSigns" @click="vitalFormVisible = false">Hủy</button><button class="button button-primary" type="submit" :disabled="savingVitalSigns">{{ savingVitalSigns ? 'Đang lưu...' : 'Lưu sinh hiệu' }}</button></footer>
        </form>
        <p v-if="vitalSignsLoading && !vitalSigns.length" class="empty-state">Đang tải sinh hiệu...</p>
        <p v-else-if="!vitalSignsLoading && !vitalSigns.length" class="empty-state">Chưa có sinh hiệu được ghi nhận.</p>
        <section v-else class="vital-history" aria-label="Các lần ghi sinh hiệu">
          <article v-for="record in vitalSigns" :key="record.vitalSignRecordId" class="archive-card">
            <header><strong>{{ formatDateTime(record.createdAt) }}</strong><span>Lần khám #{{ record.visitId }}</span></header>
            <dl class="vital-grid">
              <div><dt>Huyết áp</dt><dd>{{ record.systolicBp ?? '—' }} / {{ record.diastolicBp ?? '—' }} mmHg</dd></div>
              <div><dt>Mạch</dt><dd>{{ record.pulseBpm === null ? '—' : `${record.pulseBpm} lần/phút` }}</dd></div>
              <div><dt>Nhiệt độ</dt><dd>{{ record.temperatureC === null ? '—' : `${record.temperatureC} °C` }}</dd></div>
            </dl>
            <p v-if="record.note">{{ record.note }}</p>
          </article>
          <button v-if="vitalSignsPage.hasNextPage" class="button button-quiet load-more" type="button" :disabled="vitalSignsLoading" @click="loadMoreVitalSigns">{{ vitalSignsLoading ? 'Đang tải...' : 'Xem thêm sinh hiệu' }}</button>
        </section>
      </section>
      </Transition>
    </template>

    <div v-if="editVisible" class="modal-backdrop" @click.self="closeEditForm">
      <section class="modal-card" role="dialog" aria-modal="true" aria-labelledby="edit-title">
        <header class="section-heading"><div><p class="eyebrow">CẬP NHẬT HỒ SƠ</p><h2 id="edit-title">Sửa thông tin bệnh nhân</h2></div><button class="close-button" type="button" :disabled="saving" aria-label="Đóng" @click="closeEditForm">×</button></header>
        <form class="edit-form" @submit.prevent="saveEdit">
          <label>Họ và tên <input v-model="editForm.fullName" maxlength="100" required /></label>
          <label>Ngày sinh <input v-model="editForm.dateOfBirth" type="date" required /></label>
          <label>Giới tính <select v-model="editForm.gender"><option value="">Chưa cung cấp</option><option value="Male">Nam</option><option value="Female">Nữ</option><option value="Other">Khác</option></select></label>
          <label>Số điện thoại <input v-model="editForm.phone" type="tel" inputmode="numeric" maxlength="10" required /></label>
          <label>Email <input v-model="editForm.email" type="email" maxlength="100" /></label>
          <label>Địa chỉ <textarea v-model="editForm.address" maxlength="500" rows="3" /></label>
          <p v-if="editError" class="notice error" role="alert">{{ editError }}</p>
          <footer class="modal-actions"><button class="button button-quiet" type="button" :disabled="saving" @click="closeEditForm">Hủy</button><button class="button button-primary" type="submit" :disabled="saving">{{ saving ? 'Đang lưu...' : 'Lưu thay đổi' }}</button></footer>
        </form>
      </section>
    </div>

    <div v-if="duplicateVisible" class="modal-backdrop" @click.self="cancelDuplicate">
      <section class="modal-card" role="dialog" aria-modal="true" aria-labelledby="duplicate-title">
        <p class="eyebrow">KIỂM TRA HỒ SƠ TRÙNG</p><h2 id="duplicate-title">Có hồ sơ có thể trùng</h2>
        <p>Kiểm tra danh sách trước khi xác nhận cập nhật. Hệ thống không tự hợp nhất hồ sơ.</p>
        <ul class="duplicate-list"><li v-for="item in duplicates" :key="item.patientCode"><strong>{{ item.patientCode }} · {{ item.fullName }}</strong><span>Ngày sinh: {{ formatDate(item.dateOfBirth) }} · SĐT: {{ item.phone }}</span></li></ul>
        <p v-if="duplicateError" class="notice error" role="alert">{{ duplicateError }}</p>
        <footer class="modal-actions"><button class="button button-quiet" type="button" :disabled="saving" @click="cancelDuplicate">Hủy</button><button class="button button-primary" type="button" :disabled="saving" @click="confirmDuplicate">{{ saving ? 'Đang lưu...' : 'Đây là hồ sơ khác — vẫn cập nhật' }}</button></footer>
      </section>
    </div>
  </main>
</template>

<script setup lang="ts">
import axios from 'axios';
import { computed, onMounted, onUnmounted, reactive, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import SafetyAlertBanner from '@/components/SafetyAlertBanner.vue';
import PatientPrescriptionHistory from '@/components/PatientPrescriptionHistory.vue';
import PatientCitizenId from '@/components/PatientCitizenId.vue';
import DentalImageAttachments from '@/components/DentalImageAttachments.vue';
import PatientGuardianPanel from '@/components/PatientGuardianPanel.vue';

import {
  patientsService,
  type MedicalHistoryRecord,
  type MedicalHistoryPayload,
  type PatientApiProblem,
  type PatientDetails,
  type PatientDuplicateInfo,
  type PatientPayload,
  type PatientTimelineItem,
  type PagedResult,
  type VitalSignRecord,
  type VisitDetails
} from '@/services/patients';
import { useAuthStore } from '@/stores/auth';
import { isUnderFourteen } from '@/utils/patientAge';
import { formatPatientGender, isDemoPatient, patientDisplayAddress, patientDisplayName, patientGenderValue } from '@/utils/patientDisplay';
import { visitsService, type PostTreatmentNote } from '@/services/visits';
import { formatIsoDateDdMmYyyy } from '@/utils/formatters';
import { formatVisitStatus } from '@/utils/statusLabels';

type TabId = 'info' | 'timeline' | 'history' | 'vitals' | 'prescriptions' | 'images';
interface EditForm { fullName: string; dateOfBirth: string; gender: string; phone: string; email: string; address: string }
interface MedicalHistoryFormItem { rowId: number; type: 'Allergy' | 'Condition'; name: string; detail: string; isCritical: boolean }
interface VitalForm { systolicBp: string; diastolicBp: string; pulseBpm: string; temperatureC: string; note: string }

const route = useRoute();
const router = useRouter();
const authStore = useAuthStore();
const portalPrefix = computed(() => authStore.role === 'PATIENT' ? '/patient' : '/management');
const patientId = Number(route.params.id);
function positiveIntQuery(value: unknown): string | null {
  const raw = Array.isArray(value) ? value[0] : value;
  if (typeof raw !== 'string' || !/^\d+$/.test(raw)) return null;
  const parsed = Number(raw);
  return Number.isSafeInteger(parsed) && parsed > 0 && parsed <= 2147483647 ? String(parsed) : null;
}

const returnPreExamContext = computed(() => {
  const returnTo = Array.isArray(route.query?.returnTo) ? route.query.returnTo[0] : route.query?.returnTo;
  if (returnTo !== 'pre-exam' || !['ADMIN', 'ASSISTANT'].includes(authStore.role)) return null;
  const queueEntryId = positiveIntQuery(route.query?.queueEntryId);
  const visitId = positiveIntQuery(route.query?.visitId);
  return { queueEntryId, visitId };
});

const backLinkLocation = computed(() => {
  if (returnPreExamContext.value) {
    const query: Record<string, string> = {};
    if (returnPreExamContext.value.queueEntryId && returnPreExamContext.value.visitId) {
      query.queueEntryId = returnPreExamContext.value.queueEntryId;
      query.visitId = returnPreExamContext.value.visitId;
    }
    return Object.keys(query).length
      ? { name: 'management-assistant-vitals', query }
      : { name: 'management-assistant-vitals' };
  }
  return { name: authStore.role === 'PATIENT' ? 'patient-portal-my-record' : 'management-patients' };
});

const backLinkLabel = computed(() => {
  if (returnPreExamContext.value) return '← Quay lại Đo sinh hiệu & Tiền khám';
  return authStore.role === 'PATIENT' ? '← Hồ sơ của tôi' : '← Danh sách bệnh nhân';
});

const timelineVisitNavQuery = computed(() => {
  const id = patient.value?.patientId ?? patientId;
  if (!Number.isSafeInteger(id) || id <= 0 || id > 2147483647) return undefined;
  const query: Record<string, string> = { returnTo: 'timeline', patientId: String(id) };
  if (returnPreExamContext.value) {
    query.from = 'pre-exam';
    if (returnPreExamContext.value.queueEntryId && returnPreExamContext.value.visitId) {
      query.preQueueEntryId = returnPreExamContext.value.queueEntryId;
      query.preVisitId = returnPreExamContext.value.visitId;
    }
  }
  return query;
});
const hasVisitLink = computed(() => route.query.visitId !== undefined);
const linkedVisitId = computed(() => {
  const value = typeof route.query.visitId === 'string' && /^\d+$/.test(route.query.visitId) ? Number(route.query.visitId) : 0;
  return Number.isSafeInteger(value) && value > 0 && value <= 2147483647 ? value : null;
});
const patient = ref<PatientDetails | null>(null);
const loadingPatient = ref(true);
const pageError = ref('');
const notFound = ref(false);
const tabIds: TabId[] = ['info', 'timeline', 'history', 'vitals', 'prescriptions', 'images'];
const requestedTab = computed(() => {
  const tab = Array.isArray(route.query.tab) ? route.query.tab[0] : route.query.tab;
  return tabIds.find(id => id === tab) ?? 'info';
});
const activeTab = ref<TabId>(requestedTab.value);
const isPatientView = computed(() => authStore.role === 'PATIENT');
const isChildPatient = computed(() => Boolean(patient.value?.dateOfBirth && isUnderFourteen(patient.value.dateOfBirth)));
const tabs: Array<{ id: TabId; label: string }> = [
  { id: 'info', label: 'Thông tin' }, { id: 'timeline', label: 'Lịch sử khám' },
  { id: 'prescriptions', label: 'Đơn thuốc' }, { id: 'images', label: 'Ảnh hồ sơ' }, { id: 'history', label: 'Tiền sử & dị ứng' }, { id: 'vitals', label: 'Sinh hiệu' }
];
const canEdit = computed(() => ['ADMIN', 'RECEPTIONIST'].includes(authStore.role));
const canCreateVisit = computed(() => ['ADMIN', 'RECEPTIONIST', 'ASSISTANT'].includes(authStore.role));
const canWriteRecords = computed(() => ['ADMIN', 'RECEPTIONIST', 'ASSISTANT'].includes(authStore.role));
const alertRefreshKey = ref(0);
const successMessage = ref('');
const visitError = ref('');
const creatingVisit = ref(false);
const openVisits = ref<VisitDetails[]>([]);
const activeVisit = computed(() => hasVisitLink.value
  ? openVisits.value.find(visit => visit.visitId === linkedVisitId.value) ?? null
  : openVisits.value[0] ?? null);
const activeVisitLoading = ref(false);
const openVisitError = ref('');
const clinicalContextError = computed(() => {
  if (openVisitError.value || !canWriteRecords.value || activeVisitLoading.value || !hasVisitLink.value || activeVisit.value) {
    return openVisitError.value;
  }
  return 'Lần khám được liên kết đã đóng hoặc không thuộc hồ sơ này.';
});
const timeline = ref<PatientTimelineItem[]>([]);
const timelinePage = ref<PagedResult<PatientTimelineItem>>(emptyPage());
const timelineLoading = ref(false);
const timelineError = ref('');
const latestHistory = ref<MedicalHistoryRecord | null>(null);
const historyLoading = ref(false);
const historyError = ref('');
const historyRecords = ref<MedicalHistoryRecord[]>([]);
const historyArchivePage = ref<PagedResult<MedicalHistoryRecord>>(emptyPage());
const historyArchiveLoading = ref(false);
const historyArchiveError = ref('');
const vitalSigns = ref<VitalSignRecord[]>([]);
const vitalSignsPage = ref<PagedResult<VitalSignRecord>>(emptyPage());
const vitalSignsLoading = ref(false);
const vitalSignsError = ref('');
const medicalHistoryFormVisible = ref(false);
const savingMedicalHistory = ref(false);
const medicalHistoryFormError = ref('');
const medicalHistoryForm = reactive<{ items: MedicalHistoryFormItem[]; note: string }>({ items: [], note: '' });
const vitalFormVisible = ref(false);
const savingVitalSigns = ref(false);
const vitalFormError = ref('');
const vitalForm = reactive<VitalForm>({ systolicBp: '', diastolicBp: '', pulseBpm: '', temperatureC: '', note: '' });
const editVisible = ref(false);
const editError = ref('');
const saving = ref(false);
const editForm = reactive<EditForm>({ fullName: '', dateOfBirth: '', gender: '', phone: '', email: '', address: '' });
const duplicateVisible = ref(false);
const duplicateError = ref('');
const duplicates = ref<PatientDuplicateInfo[]>([]);
const pendingPayload = ref<PatientPayload | null>(null);
let nextMedicalHistoryRowId = 0;

watch([requestedTab, () => route.query.visitId], ([tab]) => {
  activeTab.value = tab;
  medicalHistoryFormVisible.value = false;
  vitalFormVisible.value = false;
});

function selectTab(tabId: TabId) {
  activeTab.value = tabId;
  const currentTab = Array.isArray(route.query.tab) ? route.query.tab[0] : route.query.tab;
  if (currentTab !== tabId) {
    void router.replace({ query: { ...route.query, tab: tabId } });
  }
}

const postTreatmentNotesMap = ref<Record<number, PostTreatmentNote[]>>({});
const postTreatmentLoadingMap = ref<Record<number, boolean>>({});
const postTreatmentErrorMap = ref<Record<number, string>>({});
const postTreatmentExpandedMap = ref<Record<number, boolean>>({});
const addendumDraftMap = ref<Record<number, string>>({});
const savingAddendumMap = ref<Record<number, boolean>>({});
const addendumErrorMap = ref<Record<number, string>>({});
const addendumSuccessMap = ref<Record<number, string>>({});
const addendumRequests = new Map<number, { requestId: string; note: string }>();
let addendumLife = 0;
onUnmounted(() => {
  addendumLife++; addendumRequests.clear();
  postTreatmentNotesMap.value = {}; addendumDraftMap.value = {}; addendumErrorMap.value = {};
  addendumSuccessMap.value = {}; postTreatmentExpandedMap.value = {};
});

function canAddPostTreatmentNote(visit: PatientTimelineItem): boolean {
  if (visit.status !== 'Completed') return false;
  if (authStore.role === 'ADMIN') return true;
  if (authStore.role === 'DENTIST') {
    return visit.dentistId != null && visit.dentistId === authStore.user?.userId;
  }
  return false;
}

async function togglePostTreatmentNotes(visitId: number) {
  const isExpanded = !postTreatmentExpandedMap.value[visitId];
  postTreatmentExpandedMap.value[visitId] = isExpanded;
  if (isExpanded && !postTreatmentNotesMap.value[visitId]) {
    await loadPostTreatmentNotes(visitId);
  }
}

async function loadPostTreatmentNotes(visitId: number) {
  if (savingAddendumMap.value[visitId] || postTreatmentLoadingMap.value[visitId]) return;
  const ticket = addendumLife, actor = authStore.user?.userId, role = authStore.role;
  postTreatmentLoadingMap.value[visitId] = true;
  postTreatmentErrorMap.value[visitId] = '';
  try {
    const notes = await visitsService.getPostTreatmentNotes(visitId);
    if (ticket !== addendumLife || actor !== authStore.user?.userId || role !== authStore.role) return;
    postTreatmentNotesMap.value[visitId] = notes;
    const pending = addendumRequests.get(visitId);
    if (pending && notes.some(n => n.requestId === pending.requestId && n.createdByUserId === authStore.user?.userId && n.note === pending.note)) {
      addendumRequests.delete(visitId);
      if (addendumDraftMap.value[visitId]?.trim() === pending.note) addendumDraftMap.value[visitId] = '';
    }
  } catch (error: unknown) {
    if (ticket === addendumLife) postTreatmentErrorMap.value[visitId] = apiError(error, 'Không tải được ghi chú hậu điều trị.');
  } finally {
    if (ticket === addendumLife) postTreatmentLoadingMap.value[visitId] = false;
  }
}

async function submitAddendum(visitId: number) {
  const visit = timeline.value.find(v => v.visitId === visitId);
  if (!visit || !canAddPostTreatmentNote(visit) || savingAddendumMap.value[visitId] || postTreatmentLoadingMap.value[visitId]) return;
  const noteText = (addendumDraftMap.value[visitId] || '').trim();
  if (!noteText) {
    addendumErrorMap.value[visitId] = 'Nội dung ghi chú không được để trống.';
    return;
  }
  if (noteText.length > 1000) {
    addendumErrorMap.value[visitId] = 'Nội dung ghi chú không được vượt quá 1000 ký tự.';
    return;
  }
  let pending = addendumRequests.get(visitId);
  if (pending && pending.note !== noteText) {
    addendumErrorMap.value[visitId] = 'Kết quả lần gửi trước chưa rõ. Tải lại ghi chú hoặc gửi lại nguyên nội dung trước để đối chiếu.';
    return;
  }
  if (!pending) {
    if (typeof crypto === 'undefined' || !crypto.randomUUID) { addendumErrorMap.value[visitId] = 'Trình duyệt chưa hỗ trợ mã yêu cầu an toàn. Mở bằng localhost hoặc HTTPS.'; return; }
    pending = { requestId: crypto.randomUUID(), note: noteText }; addendumRequests.set(visitId, pending);
  }
  const ticket = addendumLife, actor = authStore.user?.userId, role = authStore.role;
  savingAddendumMap.value[visitId] = true;
  addendumErrorMap.value[visitId] = '';
  addendumSuccessMap.value[visitId] = '';
  try {
    const requestId = pending.requestId;
    const created = await visitsService.addPostTreatmentNote(visitId, {
      note: noteText,
      requestId
    });
    if (ticket !== addendumLife || actor !== authStore.user?.userId || role !== authStore.role) return;
    if (created.visitId !== visitId || created.createdByUserId !== actor || created.requestId !== requestId || created.note !== noteText || !Number.isInteger(created.id) || created.id <= 0)
      throw new Error('Invalid addendum response');
    if (!postTreatmentNotesMap.value[visitId]) {
      postTreatmentNotesMap.value[visitId] = [];
    }
    if (!postTreatmentNotesMap.value[visitId].some(n => n.id === created.id)) postTreatmentNotesMap.value[visitId].push(created);
    addendumRequests.delete(visitId);
    addendumDraftMap.value[visitId] = '';
    addendumSuccessMap.value[visitId] = 'Đã thêm ghi chú hậu điều trị thành công.';
  } catch (error: unknown) {
    if (ticket === addendumLife) addendumErrorMap.value[visitId] = apiError(error, 'Chưa xác minh kết quả ghi chú. Gửi lại nguyên nội dung để đối chiếu, hoặc tải lại ghi chú.');
  } finally {
    if (ticket === addendumLife) savingAddendumMap.value[visitId] = false;
  }
}

onMounted(() => void loadPatient());

function emptyPage<T>(): PagedResult<T> { return { items: [], totalCount: 0, page: 1, pageSize: 10, totalPages: 0, hasNextPage: false, hasPreviousPage: false }; }

async function loadPatient() {
  if (!Number.isInteger(patientId) || patientId < 1) {
    notFound.value = true;
    pageError.value = 'Mã hồ sơ không hợp lệ.';
    loadingPatient.value = false;
    return;
  }
  loadingPatient.value = true;
  pageError.value = '';
  notFound.value = false;
  try {
    patient.value = await patientsService.getById(patientId);
    await Promise.all([
      loadTimeline(true), loadLatestHistory(), loadHistoryArchive(true),
      loadVitalSigns(true), loadOpenVisits()
    ]);
  } catch (error: unknown) {
    if (axios.isAxiosError(error) && error.response?.status === 404) {
      notFound.value = true;
      pageError.value = 'Hồ sơ bệnh nhân này không tồn tại hoặc không còn khả dụng.';
    } else {
      pageError.value = 'Đã xảy ra lỗi mạng khi tải hồ sơ. Vui lòng thử lại.';
    }
  } finally {
    loadingPatient.value = false;
  }
}

async function loadTimeline(reset: boolean) {
  if (reset) { timeline.value = []; timelinePage.value = emptyPage(); }
  timelineLoading.value = true;
  timelineError.value = '';
  try {
    const nextPage = reset ? 1 : timelinePage.value.page + 1;
    const result = await patientsService.getTimeline(patientId, nextPage, 10);
    timeline.value = reset ? result.items : [...timeline.value, ...result.items];
    timelinePage.value = result;
  } catch (error: unknown) {
    timelineError.value = apiError(error, 'Không tải được lịch sử khám. Vui lòng thử lại.');
  } finally {
    timelineLoading.value = false;
  }
}

function loadMoreTimeline() { if (!timelineLoading.value) void loadTimeline(false); }

async function loadLatestHistory() {
  historyLoading.value = true;
  historyError.value = '';
  try {
    latestHistory.value = await patientsService.getLatestMedicalHistory(patientId);
  } catch (error: unknown) {
    if (axios.isAxiosError(error) && error.response?.status === 404) latestHistory.value = null;
    else historyError.value = apiError(error, 'Không tải được tiền sử bệnh/dị ứng. Vui lòng thử lại.');
  } finally { historyLoading.value = false; }
}

async function loadVitalSigns(reset: boolean) {
  if (reset) { vitalSigns.value = []; vitalSignsPage.value = emptyPage(); }
  vitalSignsLoading.value = true;
  vitalSignsError.value = '';
  try {
    const nextPage = reset ? 1 : vitalSignsPage.value.page + 1;
    const result = await patientsService.getVitalSigns(patientId, nextPage, 10);
    vitalSigns.value = reset ? result.items : [...vitalSigns.value, ...result.items];
    vitalSignsPage.value = result;
  } catch (error: unknown) {
    vitalSignsError.value = apiError(error, 'Không tải được sinh hiệu. Vui lòng thử lại.');
  } finally { vitalSignsLoading.value = false; }
}

function loadMoreVitalSigns() { if (!vitalSignsLoading.value) void loadVitalSigns(false); }

async function loadHistoryArchive(reset: boolean) {
  if (reset) { historyRecords.value = []; historyArchivePage.value = emptyPage(); }
  historyArchiveLoading.value = true;
  historyArchiveError.value = '';
  try {
    const nextPage = reset ? 1 : historyArchivePage.value.page + 1;
    const result = await patientsService.getMedicalHistory(patientId, nextPage, 10);
    historyRecords.value = reset ? result.items : [...historyRecords.value, ...result.items];
    historyArchivePage.value = result;
  } catch (error: unknown) {
    historyArchiveError.value = apiError(error, 'Không tải được lịch sử các lần ghi nhận. Vui lòng thử lại.');
  } finally { historyArchiveLoading.value = false; }
}

function loadMoreHistory() { if (!historyArchiveLoading.value) void loadHistoryArchive(false); }

async function loadOpenVisits() {
  if (!canCreateVisit.value && !canWriteRecords.value) { openVisits.value = []; openVisitError.value = ''; return; }
  activeVisitLoading.value = true;
  openVisitError.value = '';
  try {
    const result = await patientsService.getVisits(patientId, 1, 100);
    openVisits.value = result.items.filter(visit => !visit.isLocked && (visit.status === 'Created' || visit.status === 'InProgress'));
  } catch (error: unknown) {
    openVisitError.value = apiError(error, 'Không tải được trạng thái lần khám đang mở. Vui lòng thử lại.');
  } finally { activeVisitLoading.value = false; }
}

async function createVisit() {
  if (creatingVisit.value || hasVisitLink.value) return;
  creatingVisit.value = true;
  visitError.value = '';
  successMessage.value = '';
  try {
    const visit = await patientsService.createVisit(patientId);
    openVisits.value = [visit];
    openVisitError.value = '';
    successMessage.value = `Đã tạo lần khám #${visit.visitId}.`;
    selectTab('timeline');
    await loadTimeline(true);
  } catch (error: unknown) {
    visitError.value = apiError(error, 'Không tạo được lần khám. Vui lòng thử lại.');
    void loadOpenVisits();
  } finally { creatingVisit.value = false; }
}

function newMedicalHistoryItem(): MedicalHistoryFormItem {
  nextMedicalHistoryRowId += 1;
  return { rowId: nextMedicalHistoryRowId, type: 'Allergy', name: '', detail: '', isCritical: false };
}

function openMedicalHistoryForm() {
  if (!activeVisit.value) {
    medicalHistoryFormError.value = 'Cần tạo lần khám đang mở trước khi ghi tiền sử.';
    return;
  }
  medicalHistoryForm.items = latestHistory.value?.items.map(item => ({
    ...newMedicalHistoryItem(),
    type: item.type === 'Condition' ? 'Condition' : 'Allergy',
    name: item.name,
    detail: item.detail ?? '',
    isCritical: item.isCritical
  })) ?? [newMedicalHistoryItem()];
  medicalHistoryForm.note = latestHistory.value?.note ?? '';
  medicalHistoryFormError.value = '';
  medicalHistoryFormVisible.value = true;
}

function addMedicalHistoryItem() {
  if (medicalHistoryForm.items.length < 50) medicalHistoryForm.items.push(newMedicalHistoryItem());
}

function removeMedicalHistoryItem(index: number) {
  medicalHistoryForm.items.splice(index, 1);
}

function validateMedicalHistoryForm(): string | null {
  if (!activeVisit.value) return 'Cần tạo lần khám đang mở trước khi ghi tiền sử.';
  if (medicalHistoryForm.items.length > 50) return 'Mỗi bản chụp chỉ được có tối đa 50 mục.';
  if (medicalHistoryForm.note.length > 2000) return 'Ghi chú không được vượt quá 2000 ký tự.';
  const names = medicalHistoryForm.items.map(item => item.name.trim());
  if (names.some(name => !name)) return 'Tên mục tiền sử không được để trống.';
  if (names.some(name => name.length > 200)) return 'Tên mục tiền sử không được vượt quá 200 ký tự.';
  if (new Set(names.map(name => name.toLocaleLowerCase('vi-VN'))).size !== names.length) {
    return 'Tên mục không được trùng trong cùng một bản chụp.';
  }
  return null;
}

async function saveMedicalHistory() {
  medicalHistoryFormError.value = '';
  const validationError = validateMedicalHistoryForm();
  if (validationError) { medicalHistoryFormError.value = validationError; return; }
  const visitId = activeVisit.value?.visitId;
  if (!visitId) return;
  const payload: MedicalHistoryPayload = {
    note: medicalHistoryForm.note.trim() || null,
    items: medicalHistoryForm.items.map(item => ({
      type: item.type,
      name: item.name.trim(),
      isCritical: item.isCritical,
      detail: item.detail.trim() || null
    }))
  };
  savingMedicalHistory.value = true;
  try {
    await patientsService.recordMedicalHistory(visitId, payload);
    medicalHistoryFormVisible.value = false;
    alertRefreshKey.value += 1;
    successMessage.value = 'Đã ghi nhận bản chụp tiền sử mới.';
    await Promise.all([loadLatestHistory(), loadHistoryArchive(true), loadTimeline(true)]);
  } catch (error: unknown) {
    medicalHistoryFormError.value = apiError(error, 'Không lưu được tiền sử. Vui lòng thử lại.');
  } finally { savingMedicalHistory.value = false; }
}

function openVitalForm() {
  vitalForm.systolicBp = '';
  vitalForm.diastolicBp = '';
  vitalForm.pulseBpm = '';
  vitalForm.temperatureC = '';
  vitalForm.note = '';
  vitalFormError.value = '';
  vitalFormVisible.value = true;
}

function validateVitalForm(): string | null {
  if (!activeVisit.value) return 'Cần tạo lần khám đang mở trước khi ghi sinh hiệu.';
  const systolic = parseOptionalNumber(vitalForm.systolicBp);
  const diastolic = parseOptionalNumber(vitalForm.diastolicBp);
  const pulse = parseOptionalNumber(vitalForm.pulseBpm);
  const temperature = parseOptionalNumber(vitalForm.temperatureC);
  if ([systolic, diastolic, pulse, temperature].some(value => value !== null && !Number.isFinite(value))) return 'Các chỉ số sinh hiệu phải là số hợp lệ.';
  if ([systolic, diastolic, pulse, temperature].every(value => value === null)) return 'Cần nhập ít nhất một chỉ số sinh hiệu.';
  if (systolic !== null && (!Number.isInteger(systolic) || systolic < 50 || systolic > 260)) return 'Huyết áp tâm thu phải là số nguyên từ 50 đến 260 mmHg.';
  if (diastolic !== null && (!Number.isInteger(diastolic) || diastolic < 30 || diastolic > 160)) return 'Huyết áp tâm trương phải là số nguyên từ 30 đến 160 mmHg.';
  if (systolic !== null && diastolic !== null && systolic <= diastolic) return 'Huyết áp tâm thu phải lớn hơn huyết áp tâm trương.';
  if (pulse !== null && (!Number.isInteger(pulse) || pulse < 20 || pulse > 220)) return 'Mạch phải là số nguyên từ 20 đến 220 lần/phút.';
  if (temperature !== null && (temperature < 30 || temperature > 43)) return 'Thân nhiệt phải từ 30 đến 43 °C.';
  if (vitalForm.note.length > 2000) return 'Ghi chú không được vượt quá 2000 ký tự.';
  return null;
}

function parseOptionalNumber(value: string | number): number | null {
  if (typeof value === 'string' && !value.trim()) return null;
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : Number.NaN;
}

async function saveVitalSigns() {
  vitalFormError.value = '';
  const validationError = validateVitalForm();
  if (validationError) { vitalFormError.value = validationError; return; }
  const visitId = activeVisit.value?.visitId;
  if (!visitId) return;
  savingVitalSigns.value = true;
  try {
    await patientsService.recordVitalSigns(visitId, {
      systolicBp: parseOptionalNumber(vitalForm.systolicBp),
      diastolicBp: parseOptionalNumber(vitalForm.diastolicBp),
      pulseBpm: parseOptionalNumber(vitalForm.pulseBpm),
      temperatureC: parseOptionalNumber(vitalForm.temperatureC),
      note: vitalForm.note.trim() || null
    });
    vitalFormVisible.value = false;
    successMessage.value = 'Đã ghi sinh hiệu thành công.';
    await Promise.all([loadVitalSigns(true), loadTimeline(true)]);
  } catch (error: unknown) {
    vitalFormError.value = apiError(error, 'Không lưu được sinh hiệu. Vui lòng thử lại.');
  } finally { savingVitalSigns.value = false; }
}

function openEditForm() {
  if (!patient.value) return;
  Object.assign(editForm, {
    fullName: patient.value.fullName,
    dateOfBirth: patient.value.dateOfBirth.slice(0, 10),
    gender: patientGenderValue(patient.value.gender),
    phone: patient.value.phone,
    email: patient.value.email ?? '',
    address: patientDisplayAddress(patient.value.fullName, patient.value.address)
  });
  editError.value = '';
  editVisible.value = true;
}

function closeEditForm() { if (!saving.value) { editVisible.value = false; editError.value = ''; } }

function validateEdit(): string | null {
  if (!editForm.fullName.trim()) return 'Họ tên không được để trống.';
  if (editForm.fullName.trim().length > 100) return 'Họ tên không được vượt quá 100 ký tự.';
  if (!editForm.dateOfBirth) return 'Ngày sinh không được để trống.';
  const birth = new Date(`${editForm.dateOfBirth}T00:00:00`);
  const todayStr = new Date().toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' });
  const today = new Date(`${todayStr}T00:00:00`);
  const earliest = new Date(today); earliest.setFullYear(earliest.getFullYear() - 120);
  if (Number.isNaN(birth.getTime()) || birth > today || birth < earliest) return 'Ngày sinh không hợp lệ (từ 0 đến 120 tuổi).';
  if (!/^0\d{9}$/.test(editForm.phone.trim())) return 'Số điện thoại không hợp lệ (định dạng: 0xxxxxxxxx).';
  if (editForm.email.trim() && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(editForm.email.trim())) return 'Email không đúng định dạng.';
  if (editForm.email.trim().length > 100) return 'Email không được vượt quá 100 ký tự.';
  if (editForm.address.trim().length > 500) return 'Địa chỉ không được vượt quá 500 ký tự.';
  return null;
}

function toEditPayload(confirmNotDuplicate = false): PatientPayload {
  return {
    fullName: editForm.fullName.trim(), dateOfBirth: editForm.dateOfBirth, gender: editForm.gender || null,
    phone: editForm.phone.trim(), email: editForm.email.trim() || null, address: editForm.address.trim() || null,
    confirmNotDuplicate
  };
}

async function saveEdit() {
  editError.value = '';
  const validationError = validateEdit();
  if (validationError) { editError.value = validationError; return; }
  pendingPayload.value = toEditPayload();
  await submitEdit(pendingPayload.value);
}

async function submitEdit(payload: PatientPayload) {
  if (!patient.value) return;
  saving.value = true;
  try {
    patient.value = await patientsService.update(patient.value.patientId, payload);
    editVisible.value = false;
    duplicateVisible.value = false;
    duplicates.value = [];
    pendingPayload.value = null;
    successMessage.value = 'Đã cập nhật hồ sơ bệnh nhân thành công.';
  } catch (error: unknown) {
    const problem = getProblem(error);
    if (problem?.code === 'PATIENT_POSSIBLE_DUPLICATE') {
      duplicates.value = problem.duplicates ?? [];
      duplicateVisible.value = true;
      duplicateError.value = '';
    } else if (duplicateVisible.value) duplicateError.value = apiError(error, 'Không cập nhật được hồ sơ bệnh nhân. Vui lòng thử lại.');
    else editError.value = apiError(error, 'Không cập nhật được hồ sơ bệnh nhân. Vui lòng thử lại.');
  } finally { saving.value = false; }
}

async function confirmDuplicate() {
  if (!pendingPayload.value) return;
  duplicateError.value = '';
  await submitEdit({ ...pendingPayload.value, confirmNotDuplicate: true });
}

function cancelDuplicate() { if (!saving.value) { duplicateVisible.value = false; duplicates.value = []; pendingPayload.value = null; duplicateError.value = ''; } }

function getProblem(error: unknown): PatientApiProblem | null {
  return axios.isAxiosError<PatientApiProblem>(error) ? error.response?.data ?? null : null;
}

function apiError(error: unknown, fallback: string): string {
  const problem = getProblem(error);
  const validationMessages = problem?.errors?.map(item => item.message).filter((message): message is string => Boolean(message));
  return validationMessages?.length ? validationMessages.join(' ') : problem?.message || fallback;
}

function calculateAge(dateOfBirth: string): number | string {
  const birth = new Date(`${dateOfBirth.slice(0, 10)}T00:00:00`);
  if (Number.isNaN(birth.getTime())) return '—';
  const todayStr = new Date().toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' });
  const today = new Date(`${todayStr}T00:00:00`);
  let age = today.getFullYear() - birth.getFullYear();
  if (today.getMonth() < birth.getMonth() || (today.getMonth() === birth.getMonth() && today.getDate() < birth.getDate())) age -= 1;
  return age;
}

function formatDate(value: string): string {
  return formatIsoDateDdMmYyyy(value, '—');
}

function formatDateTime(value: string): string {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? '—' : new Intl.DateTimeFormat('vi-VN', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Asia/Ho_Chi_Minh' }).format(date);
}
</script>

<style scoped>
.detail-page { container-type: inline-size; width: 100%; max-width: none; margin: 0; display: grid; gap: 1rem; color: #26394c; }
.back-row a { color: #267da8; font-weight: 700; text-decoration: none; }
.panel { padding: 1.35rem; border: 1px solid #dce7f0; border-radius: 16px; background: #fff; box-shadow: 0 10px 28px rgba(16, 46, 86, 0.05); }
.profile-header, .section-heading { display: flex; justify-content: space-between; align-items: center; gap: 1rem; flex-wrap: wrap; }
.profile-header h1 { margin: 0 0 0.7rem; color: #102e56; font-size: clamp(1.5rem, 3vw, 2rem); }
.eyebrow { margin: 0 0 0.3rem; color: #1857b6; font-size: 0.72rem; font-weight: 800; letter-spacing: 0.09em; }
.quick-facts { display: flex; flex-wrap: wrap; gap: 0.55rem; }
.quick-facts span, .visit-flags span { border-radius: 99px; padding: 0.3rem 0.7rem; background: #eef5fb; color: #365268; font-size: 0.82rem; font-weight: 600; }
.quick-facts .fact-child { background: #dbeafe; color: #1e40af; font-weight: 700; }
.quick-facts .fact-missing { background: #fef3c7; border: 1px solid #f59e0b; color: #92400e; font-weight: 700; }
.quick-facts .fact-linked { background: #dcfce7; color: #166534; font-weight: 700; }
.button { border: 1px solid #cbdbe4; border-radius: 10px; padding: 0.58rem 0.95rem; font-weight: 700; cursor: pointer; transition: all 0.15s ease; }
.button-primary { border-color: #1857b6; background: #1857b6; color: #fff; }
.button-primary:hover:not(:disabled) { background: #134898; border-color: #134898; }
.button-quiet { background: #f8fbff; color: #18354c; border-color: #cde2f5; }
.button-quiet:hover:not(:disabled) { background: #e8f4fd; border-color: #397bcc; color: #102e56; }
.button:disabled { opacity: 0.62; cursor: wait; }
.notice { margin: 0 0 0.85rem; border-radius: 10px; padding: 0.75rem 0.95rem; font-size: 0.9rem; }
.success { background: #e8f8f0; color: #176541; border: 1px solid #bbf7d0; }
.error { background: #fff0ee; color: #9e332b; border: 1px solid #fecaca; }
.tabs { display: flex; flex-wrap: wrap; gap: 0.45rem; padding: 0.35rem; background: #f4faff; border: 1px solid #dce7f3; border-radius: 12px; }
.tabs button { border: 0; border-radius: 9px; padding: 0.65rem 1rem; background: transparent; color: #4a6479; font-weight: 700; font-size: 0.9rem; cursor: pointer; transition: all 0.15s ease; }
.tabs button:hover:not(.active) { background: #e8f4fd; color: #102e56; }
.tabs button.active { background: #1857b6; color: #ffffff; box-shadow: 0 2px 8px rgba(24, 87, 182, 0.22); transform: translateY(-1px); }
.detail-tab-fade-enter-active, .detail-tab-fade-leave-active { transition: opacity 0.2s ease, transform 0.22s cubic-bezier(0.22, 1, 0.36, 1); }
.detail-tab-fade-enter-from { opacity: 0; transform: translateY(8px); }
.detail-tab-fade-leave-to { opacity: 0; transform: translateY(-6px); }
@media (prefers-reduced-motion: reduce) { .tabs button, .detail-tab-fade-enter-active, .detail-tab-fade-leave-active { transition: none; } }
.content-panel { min-height: 240px; padding: 1.5rem; display: flex; flex-direction: column; gap: 1.15rem; }
.section-heading { margin-bottom: 0; padding-bottom: 0.85rem; border-bottom: 1px solid #ebf1f6; }
.section-heading h2 { margin: 0; font-size: 1.25rem; font-weight: 800; color: #102e56; }
.profile-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 0.85rem; margin: 0; }
.vital-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.85rem; margin: 0; }
@container (min-width: 1120px) { .profile-grid, .vital-grid { grid-template-columns: repeat(4, minmax(0, 1fr)); } }
@container (max-width: 820px) { .profile-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
@media (min-width: 1360px) { .profile-grid, .vital-grid { grid-template-columns: repeat(4, minmax(0, 1fr)); } }
@media (max-width: 960px) { .profile-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.profile-grid > div, .vital-grid > div { padding: 0.85rem 1rem; border-radius: 12px; background: #f8fbff; border: 1px solid #e4eef7; transition: border-color 0.15s ease; }
.profile-grid > div:hover, .vital-grid > div:hover { border-color: #c5dcf0; }
.profile-grid .wide { grid-column: 1 / -1; }
dt { color: #5f7588; font-size: 0.78rem; font-weight: 700; text-transform: uppercase; letter-spacing: 0.04em; }
dd { margin: 0.3rem 0 0; color: #102e56; font-size: 0.98rem; font-weight: 700; white-space: pre-wrap; }
.state-panel { padding: 2rem; }
.state-panel h1 { margin: 0 0 0.5rem; }
.empty-state { margin: 0; padding: 1.25rem; border-radius: 12px; background: #f8fbff; border: 1px dashed #cbdbe8; color: #5f7588; text-align: center; font-size: 0.9rem; }
.timeline-count-badge { display: inline-flex; align-items: center; padding: 0.32rem 0.8rem; border-radius: 99px; background: #eef5fd; border: 1px solid #cde2f5; color: #1857b6; font-size: 0.82rem; font-weight: 700; }
.timeline-list { position: relative; display: grid; gap: 1.05rem; margin: 0; padding: 0 0 0 1.75rem; list-style: none; }
.timeline-list::before { position: absolute; top: 1rem; bottom: 1rem; left: 0.5rem; width: 2px; background: linear-gradient(180deg, #bfdbfe 0%, #dbe7f2 100%); content: ''; }
.timeline-item { position: relative; padding-left: 0.65rem; }
.timeline-dot { position: absolute; top: 1.25rem; left: calc(-1.25rem - 6px); width: 14px; height: 14px; border: 3px solid #fff; border-radius: 50%; background: #1857b6; box-shadow: 0 0 0 2px #cde2f5; }
.timeline-dot.dot-completed { background: #16a34a; box-shadow: 0 0 0 2px #bbf7d0; }
.timeline-dot.dot-inprogress { background: #0284c7; box-shadow: 0 0 0 2px #bae6fd; }
.timeline-dot.dot-cancelled { background: #dc2626; box-shadow: 0 0 0 2px #fecaca; }
.timeline-dot.dot-correcting { background: #d97706; box-shadow: 0 0 0 2px #fde68a; }
.timeline-card { display: flex; flex-direction: column; overflow: hidden; border: 1px solid #dbe7f2; border-radius: 14px; background: #ffffff; box-shadow: 0 2px 10px rgba(16, 46, 86, 0.04); transition: border-color 0.16s ease, box-shadow 0.16s ease; }
.timeline-card:hover { border-color: #9bc2e6; box-shadow: 0 8px 22px rgba(16, 46, 86, 0.08); }
.timeline-top { display: flex; justify-content: space-between; align-items: center; gap: 0.75rem; flex-wrap: wrap; padding: 0.9rem 1.25rem; background: linear-gradient(180deg, #fafdff 0%, #ffffff 100%); border-bottom: 1px solid #edf3f8; }
.timeline-title-group { display: flex; align-items: center; flex-wrap: wrap; gap: 0.5rem 0.85rem; }
.timeline-visit-title { color: #102e56; font-size: 1.02rem; font-weight: 800; letter-spacing: -0.01em; }
.timeline-time-inline { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.84rem; font-weight: 600; color: #526a7c; }
.timeline-body { display: flex; flex-direction: column; gap: 0.65rem; padding: 0.9rem 1.25rem; }
.timeline-meta { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 0.5rem 0.75rem; }
.timeline-meta-chip { display: inline-flex; align-items: center; gap: 0.38rem; padding: 0.32rem 0.72rem; border-radius: 8px; background: #f8fbff; border: 1px solid #e4eef7; color: #3b556a; font-size: 0.85rem; line-height: 1.35; }
.timeline-meta-chip strong { color: #102e56; font-weight: 700; }
.meta-chip-icon { font-size: 0.9rem; line-height: 1; }
.timeline-footer { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 0.65rem 1rem; padding: 0.75rem 1.25rem; background: #f8fbff; border-top: 1px solid #e8f0f7; }
.status-pill { border-radius: 99px; padding: 0.28rem 0.72rem; background: #edf3f6; color: #334155; font-size: 0.76rem; font-weight: 700; letter-spacing: 0.01em; }
.status-created { background: #eef2ff; color: #3730a3; }
.status-inprogress { background: #e0f2fe; color: #0369a1; }
.status-completed { background: #dcfce7; color: #166534; }
.status-cancelled { background: #fee2e2; color: #991b1b; }
.status-correcting { background: #fef3c7; color: #b45309; }
.visit-flags { display: flex; flex-wrap: wrap; gap: 0.45rem; }
.visit-flags span { font-size: 0.76rem; }
.load-more { display: block; margin: 0.5rem auto 0; }
.record-meta { margin: 0; color: #5f7588; font-size: 0.85rem; font-weight: 600; }
.history-note { margin: 0; border-left: 4px solid #397bcc; padding: 0.75rem 0.95rem; border-radius: 0 10px 10px 0; background: #f4faff; color: #18354c; white-space: pre-wrap; }
.history-list, .duplicate-list { display: grid; gap: 0.75rem; margin: 0; padding: 0; list-style: none; }
.history-list li, .duplicate-list li { padding: 0.9rem 1rem; border: 1px solid #dce7f0; border-left: 4px solid #397bcc; border-radius: 11px; background: #f8fbff; }
.history-list li > div { display: flex; flex-wrap: wrap; align-items: center; gap: 0.55rem; }
.history-archive, .vital-history { display: grid; gap: 0.75rem; margin-top: 0.5rem; padding-top: 1rem; border-top: 1px solid #ebf1f6; }
.history-archive h3 { margin: 0; color: #102e56; font-size: 1rem; font-weight: 800; }
.archive-card { padding: 0.95rem 1.05rem; border: 1px solid #e2ebef; border-radius: 11px; background: #fbfdff; }
.archive-card header { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 0.4rem; color: #102e56; }
.archive-card header span { color: #64748b; font-size: 0.84rem; font-weight: 600; }
.archive-card p { margin: 0.45rem 0 0; white-space: pre-wrap; }
.archive-card ul { margin: 0.45rem 0 0; padding-left: 1.2rem; }
.archive-card li span { color: #9a6312; font-size: 0.85rem; }
.record-form { display: grid; gap: 0.8rem; margin: 0.8rem 0 1.2rem; padding: 1rem; border: 1px solid #d9e7ed; border-radius: 12px; background: #f7fbfd; }
.form-context { margin: 0; color: #597181; font-size: 0.88rem; }
.editable-record-row { display: grid; grid-template-columns: 0.85fr 1.3fr 1.3fr auto auto; align-items: end; gap: 0.65rem; padding: 0.8rem; border: 1px solid #e0e9ee; border-radius: 10px; background: #fff; }
.editable-record-row label, .vital-form > label, .field-label { display: grid; gap: 0.35rem; color: #496374; font-size: 0.84rem; font-weight: 650; }
.record-form input:not([type='checkbox']), .record-form select, .record-form textarea { width: 100%; border: 1px solid #cddbe3; border-radius: 8px; padding: 0.58rem; color: #26394c; font: inherit; }
.record-form input[type='checkbox'] { width: 1rem; height: 1rem; accent-color: #277da6; }
.critical-check { display: flex !important; align-items: center; gap: 0.35rem !important; white-space: nowrap; }
.remove-row { border: 0; padding: 0.55rem 0.2rem; background: transparent; color: #a44640; cursor: pointer; }
.remove-row:disabled { opacity: 0.5; cursor: not-allowed; }
.vital-form { grid-template-columns: repeat(2, minmax(0, 1fr)); }
.vital-form .form-context, .vital-form .field-label, .vital-form .notice, .vital-form .modal-actions { grid-column: 1 / -1; }
.info { background: #eef7fb; color: #36586c; }
.history-kind { padding: 0.14rem 0.5rem; border-radius: 6px; background: #e0f2fe; color: #0369a1; font-size: 0.76rem; font-weight: 800; }
.critical-tag { border-radius: 99px; padding: 0.2rem 0.55rem; background: #fee2e2; color: #b91c1c; font-size: 0.72rem; font-weight: 800; }
.history-list li p { margin: 0.5rem 0 0; color: #334155; white-space: pre-wrap; }
.history-list li.history-critical { border-color: #fecaca; border-left-color: #dc2626; background: #fff5f5; }
.visit-diagnosis { margin: 0; color: #1e293b; background: #f4f9ff; padding: 0.6rem 0.85rem; border-radius: 9px; border: 1px solid #dceaf8; border-left: 3px solid #1857b6; font-size: 0.9rem; line-height: 1.48; }
.visit-links { display: flex; flex-wrap: wrap; gap: 0.55rem; }
.visit-link-btn { display: inline-flex; align-items: center; gap: 0.42rem; min-height: 38px; border: 1px solid #cde2f5; border-radius: 10px; padding: 0.45rem 0.88rem; background: #f4faff; color: #1857b6; font-size: 0.85rem; font-weight: 700; text-decoration: none; transition: background-color 0.15s ease, border-color 0.15s ease, color 0.15s ease, transform 0.12s ease, box-shadow 0.15s ease; }
.visit-link-btn:hover { background: #1857b6; border-color: #1857b6; color: #ffffff; transform: translateY(-1px); box-shadow: 0 4px 12px rgba(24, 87, 182, 0.2); text-decoration: none; }
.visit-link-btn--invoice { background: #f0fdf4; border-color: #bbf7d0; color: #15803d; }
.visit-link-btn--invoice:hover { background: #15803d; border-color: #15803d; color: #ffffff; box-shadow: 0 4px 12px rgba(21, 128, 61, 0.2); }
.visit-link-icon { font-size: 0.92rem; line-height: 1; }
.visit-link-arrow { font-size: 0.85rem; opacity: 0.72; transition: transform 0.15s ease, opacity 0.15s ease; }
.visit-link-btn:hover .visit-link-arrow { opacity: 1; transform: translateX(2px); }
.vital-history { display: grid; gap: 0.8rem; }
.vital-history .vital-grid { grid-template-columns: repeat(3, minmax(0, 1fr)); margin: 0.65rem 0 0; }
.vital-history .vital-grid > div { padding: 0.65rem; border-radius: 10px; background: #f4faff; border: 1px solid #dcebf7; text-align: center; }
.vital-history .vital-grid dd { font-weight: 800; font-size: 1.05rem; color: #102e56; }
.history-list li > div { overflow-wrap: anywhere; }
.vital-grid { margin: 0 0 0.5rem; }
.modal-backdrop { position: fixed; z-index: 20; inset: 0; display: grid; place-items: center; overflow-y: auto; padding: 1rem; background: #152b3a88; }
.modal-card { width: min(100%, 600px); padding: 1.2rem; border-radius: 16px; background: #fff; box-shadow: 0 25px 75px #0c243755; }
.close-button { border: 0; background: transparent; color: #587284; font-size: 1.6rem; cursor: pointer; }
.edit-form { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.8rem; }
.edit-form label { display: grid; gap: 0.35rem; color: #496374; font-size: 0.86rem; font-weight: 650; }
.edit-form input, .edit-form select, .edit-form textarea { width: 100%; border: 1px solid #cddbe3; border-radius: 8px; padding: 0.6rem; color: #26394c; font: inherit; }
.edit-form label:nth-of-type(6), .edit-form .notice, .modal-actions { grid-column: 1 / -1; }
.modal-actions { display: flex; justify-content: flex-end; gap: 0.6rem; padding-top: 0.5rem; }
.duplicate-list li { display: grid; gap: 0.3rem; }
.duplicate-list span { color: #6e808a; font-size: 0.84rem; }
.post-treatment-section { padding: 0 1.25rem 1rem; background: #f8fbff; }
.post-treatment-toolbar { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
.post-treatment-toggle { font-size: 0.82rem; padding: 0.42rem 0.82rem; border-radius: 9px; background: #ffffff; }
.post-treatment-panel { padding: 0.85rem; border-radius: 10px; background: #ffffff; border: 1px solid #dce7f0; display: grid; gap: 0.6rem; }
.post-treatment-list { display: grid; gap: 0.45rem; margin: 0; padding: 0; list-style: none; }
.post-treatment-item { padding: 0.5rem 0.7rem; border-radius: 6px; background: #fff; border: 1px solid #e2eaee; font-size: 0.88rem; }
.note-author { color: #1c5d80; font-size: 0.82rem; display: block; margin-bottom: 0.2rem; }
.note-content { color: #2c4253; white-space: pre-wrap; word-break: break-word; }
.addendum-form { display: grid; gap: 0.45rem; margin-top: 0.5rem; padding-top: 0.5rem; border-top: 1px solid #eef3f6; }
.addendum-form label { font-size: 0.82rem; font-weight: 650; color: #41596b; }
.addendum-form textarea { width: 100%; border: 1px solid #cbdbe4; border-radius: 7px; padding: 0.5rem; font: inherit; font-size: 0.88rem; box-sizing: border-box; }
.addendum-actions { display: flex; justify-content: space-between; align-items: center; }
@container (max-width: 760px) { .editable-record-row { grid-template-columns: 1fr 1fr; } .editable-record-row label:nth-child(3) { grid-column: 1 / -1; } }
@container (max-width: 640px) { .vital-history .vital-grid { grid-template-columns: 1fr; } .timeline-list { padding-left: 1.3rem; } .timeline-list::before { left: 0.35rem; } .timeline-item { padding-left: 0.45rem; } .timeline-dot { left: calc(-0.95rem - 6px); } .timeline-top, .timeline-body, .timeline-footer { padding-inline: 0.95rem; } .post-treatment-section { padding: 0 0.95rem 0.9rem; } .timeline-footer { flex-direction: column; align-items: stretch; } .visit-links { display: grid; grid-template-columns: 1fr; } .visit-link-btn { justify-content: space-between; } .post-treatment-toolbar { width: 100%; } .post-treatment-toggle { flex: 1 1 auto; text-align: center; } .profile-header { align-items: flex-start; flex-direction: column; } .profile-grid, .vital-grid, .edit-form, .vital-form { grid-template-columns: 1fr; } .edit-form label:nth-of-type(6), .edit-form .notice, .modal-actions, .vital-form .form-context, .vital-form .field-label, .vital-form .notice { grid-column: auto; } .editable-record-row { grid-template-columns: 1fr; } .editable-record-row label:nth-child(3) { grid-column: auto; } .tabs { overflow-x: auto; flex-wrap: nowrap; } .tabs button { white-space: nowrap; } }
@media (max-width: 760px) { .editable-record-row { grid-template-columns: 1fr 1fr; } .editable-record-row label:nth-child(3) { grid-column: 1 / -1; } }
@media (max-width: 640px) { .vital-history .vital-grid { grid-template-columns: 1fr; } .timeline-list { padding-left: 1.3rem; } .timeline-list::before { left: 0.35rem; } .timeline-item { padding-left: 0.45rem; } .timeline-dot { left: calc(-0.95rem - 6px); } .timeline-top, .timeline-body, .timeline-footer { padding-inline: 0.95rem; } .post-treatment-section { padding: 0 0.95rem 0.9rem; } .timeline-footer { flex-direction: column; align-items: stretch; } .visit-links { display: grid; grid-template-columns: 1fr; } .visit-link-btn { justify-content: space-between; } .post-treatment-toolbar { width: 100%; } .post-treatment-toggle { flex: 1 1 auto; text-align: center; } }
@media (prefers-reduced-motion: reduce) { .visit-link-btn, .visit-link-arrow, .timeline-card { transition: none; } .visit-link-btn:hover { transform: none; } }
@media (max-width: 640px) { .profile-header { align-items: flex-start; flex-direction: column; } .profile-grid, .vital-grid, .edit-form, .vital-form { grid-template-columns: 1fr; } .edit-form label:nth-of-type(6), .edit-form .notice, .modal-actions, .vital-form .form-context, .vital-form .field-label, .vital-form .notice { grid-column: auto; } .editable-record-row { grid-template-columns: 1fr; } .editable-record-row label:nth-child(3) { grid-column: auto; } .tabs { overflow-x: auto; flex-wrap: nowrap; } .tabs button { white-space: nowrap; } }
</style>
