# Phòng Khám Nha Khoa Hoàng Gia — Hệ thống quản lý vận hành và hồ sơ lâm sàng nha khoa

> **Phòng Khám Nha Khoa Hoàng Gia (PK_NK_HG)** là ứng dụng web full-stack quản lý vận hành và hồ sơ lâm sàng cho phòng khám nha khoa đơn lẻ theo quy trình khép kín: **Đặt lịch → Tiếp đón và hàng đợi → Khám và sơ đồ răng FDI 2D/3D → Kê đơn → Thanh toán → Phát thuốc**.

---

## Mục lục

- [Tổng quan](#tổng-quan)
- [Điểm nổi bật](#điểm-nổi-bật)
- [Chức năng chính](#chức-năng-chính)
- [Sơ đồ răng điện tử FDI](#sơ-đồ-răng-điện-tử-fdi)
- [Công nghệ sử dụng](#công-nghệ-sử-dụng)
- [Kiến trúc hệ thống](#kiến-trúc-hệ-thống)
- [Cấu trúc thư mục](#cấu-trúc-thư-mục)
- [Yêu cầu môi trường](#yêu-cầu-môi-trường)
- [Cấu hình môi trường](#cấu-hình-môi-trường)
- [Hướng dẫn chạy local](#hướng-dẫn-chạy-local)
- [Quy trình migration database](#quy-trình-migration-database)
- [Gọi số phòng chờ TV và Thanh toán VNPAY](#gọi-số-phòng-chờ-tv-và-thanh-toán-vnpay)
- [API và Swagger](#api-và-swagger)
- [Tài khoản demo](#tài-khoản-demo)
- [Checklist trước khi demo](#checklist-trước-khi-demo)
- [Hướng phát triển tiếp theo](#hướng-phát-triển-tiếp-theo)
- [Mục tiêu dự án](#mục-tiêu-dự-án)
- [Tác giả](#tác-giả)

---

## Tổng quan

**Phòng Khám Nha Khoa Hoàng Gia (PK_NK_HG)** được xây dựng nhằm thay thế sổ sách rời rạc, chuẩn hóa quy trình phối hợp giữa các bộ phận trong phòng khám nha khoa đơn lẻ và giảm thiểu sai sót chuyên môn khi điều trị.

Hệ thống gồm **12 phân hệ / 52 chức năng** liên kết chặt chẽ với nhau theo luồng nghiệp vụ khép kín:

- **Cổng đặt lịch & Portal bệnh nhân** để khách đặt lịch công khai, theo dõi lịch sử khám, đơn thuốc, hóa đơn và hồ sơ trẻ em đã liên kết giám hộ.
- **Tiếp đón & hàng đợi phòng chờ** để đối soát CCCD/QR, cấp số thứ tự, điều phối sang Nha sĩ/X-quang và gọi số lên màn hình TV.
- **Hồ sơ bệnh án & cảnh báo an toàn** để ghi nhận tiền sử dị ứng, bệnh nền, sinh hiệu và tự động cảnh báo trước thủ thuật.
- **Sơ đồ răng điện tử FDI 2D/3D & đối chiếu X-quang** để lưu bệnh lý theo từng răng/mặt răng qua từng đợt khám và so sánh song song với phim X-quang.
- **Đơn thuốc điện tử A5 & phát thuốc** để kê đơn có kiểm tra tồn, in mẫu ký tay kèm QR tra cứu và kiểm soát bàn giao thuốc theo trạng thái thanh toán.
- **Thanh toán & biên lai K80** để thu tiền mặt, đối soát chuyển khoản hoặc thanh toán/trả góp qua VNPAY.
- **Kho vật tư/thuốc & báo cáo doanh thu** để quản lý phiếu nhập, xác nhận tiêu hao vật tư thực tế theo ca khám và thống kê tài chính.

---

## Điểm nổi bật

### Về sản phẩm

- Phân tách không gian làm việc và phân quyền rõ ràng cho **5 vai trò**: Quản trị viên (`ADMIN`), Lễ tân / Thu ngân (`RECEPTIONIST`), Nha sĩ (`DENTIST`), Phụ tá (`ASSISTANT`) và Bệnh nhân (`PATIENT`).
- Hỗ trợ khách đặt lịch công khai không cần đăng nhập hoặc OTP, đi thẳng vào **Lịch Hẹn Chờ Đến** (tự động hủy quá 7 ngày nếu không đến khám).
- Hỗ trợ tiếp đón quét QR CCCD/hộ chiếu tại quầy và luồng quản lý riêng cho trẻ em `< 14` tuổi gắn người giám hộ đã xác minh.
- Tự động hiển thị banner cảnh báo dị ứng thuốc, bệnh nền (tim mạch, tiểu đường, rối loạn đông máu) và sinh hiệu trước khi Nha sĩ bắt đầu khám.
- Tích hợp **Sơ đồ răng điện tử FDI** cả dạng **2D SVG** lẫn **3D (Three.js)** và chế độ đối chiếu song song 1:1 với phim X-quang.
- Màn hình phòng chờ TV (`/queue/display`) hiển thị lời mời 15 giây kèm giọng đọc AI tự động.
- Thu tiền mặt/VNPAY (QR PAY & Installment Sandbox), in đơn thuốc mẫu A5 kèm mã QR và biên lai nhiệt K80.
- Kiểm soát xuất nhập kho chặt chẽ: xác nhận tiêu hao vật tư thực tế theo ca khám và chỉ bàn giao thuốc khi hóa đơn đủ điều kiện thanh toán.

### Về kỹ thuật

- Frontend sử dụng **Vue 3 + Vite + TypeScript + Pinia + Three.js**.
- Backend sử dụng **ASP.NET Core Web API (.NET 10)**.
- Áp dụng kiến trúc tách lớp **Clean Architecture**:
  - `Dental.Api`
  - `Dental.Application`
  - `Dental.Domain`
  - `Dental.Infrastructure`
- Sử dụng **Entity Framework Core 10 + PostgreSQL 16** với **14 migrations** (28 bảng nghiệp vụ), tự động migrate và seed dữ liệu mẫu khi khởi chạy ở môi trường `Development`.
- Sử dụng **JWT Bearer + RBAC Policy** để xác thực và kiểm soát quyền chi tiết trên từng API endpoint, có thu hồi phiên khi đăng xuất hoặc đổi số điện thoại.
- Bảo mật dữ liệu nhạy cảm: mật khẩu băm bằng **BCrypt**, số định danh CCCD/hộ chiếu băm bằng **Keyed HMAC-SHA256**.
- Tích hợp **Viettel AI TTS**, **Twilio SMS OTP** và cổng thanh toán **VNPAY (QR PAY & Installment Sandbox)**.
- Có **Swagger/OpenAPI** trong môi trường `Development`.

---

## Chức năng chính

### 1. Xác thực, tài khoản và phân quyền (`MOD_AUTH`)

- Kích hoạt tài khoản lần đầu qua OTP (bệnh nhân và nhân viên mới).
- Đăng nhập bằng SĐT / CCCD kèm kiểm soát khóa tạm thời khi nhập sai nhiều lần.
- Cấp JWT access token và kiểm tra `TokenVersion` trên từng yêu cầu.
- Đăng xuất có thu hồi phiên JWT ở máy chủ.
- Khôi phục mật khẩu qua OTP (SMS Twilio hoặc OTP demo loopback ở Development).
- Xem/cập nhật hồ sơ cá nhân, đổi mật khẩu và tra cứu nhật ký thao tác (Audit Log).

---

### 2. Đặt lịch khám trực tuyến và tại quầy (`MOD_APP`)

- Đặt lịch trực tuyến công khai trên trang chủ (chỉ chọn ngày và buổi Sáng/Chiều, không yêu cầu đăng nhập hay OTP).
- Bệnh nhân đã đăng nhập đặt lịch trực tiếp từ Portal (tự điền hồ sơ cá nhân hoặc trẻ em đã liên kết giám hộ).
- Lễ tân đặt lịch tại quầy cho khách đến trực tiếp (tự động cấp lượt chờ ngay trong cùng giao dịch nếu lịch hẹn là buổi hiện tại trong ngày).
- Tự động hủy lịch hẹn trực tuyến quá hạn 7 ngày chưa đến khám.

---

### 3. Tiếp đón, hàng đợi và điều phối phòng điều trị (`MOD_CHK`, `MOD_ASS`)

- Màn hình **Lịch Hẹn Chờ Đến** phân loại rõ khách **Đã có tài khoản** và **Chưa có tài khoản**, kèm nhắc công nợ.
- Tiếp đón tại quầy hỗ trợ nhập tay hoặc quét QR CCCD; tự động tạo hồ sơ + tài khoản `PATIENT` cho khách người lớn mới trong một giao dịch.
- Nha sĩ chọn phòng điều trị trong ngày; Phụ tá chọn Nha sĩ hỗ trợ hoặc làm việc độc lập.
- Hàng đợi chung tự động đóng lượt cũ và chuyển ngày lúc `00:00` giờ Việt Nam.
- Điều phối chuyển chụp X-quang theo chỉ định và trả lượt về hàng đợi sau khi chụp.
- Gọi số mời khám, tạm dừng bàn giao ca giữa các Nha sĩ, bắt đầu/hoàn tất hoặc hủy khám có lý do.

---

### 4. Hồ sơ bệnh nhân, sinh hiệu và cảnh báo an toàn (`MOD_PAT`)

- Tạo, tìm kiếm nhanh và kiểm tra trùng hồ sơ bệnh nhân.
- Quản lý tiền sử bệnh lý, dị ứng thuốc và đo sinh hiệu (huyết áp, mạch, nhiệt độ...) theo từng lần khám (`Visit`).
- Hiển thị banner cảnh báo an toàn lâm sàng tự động khi mở hồ sơ khám.
- Theo dõi dòng thời gian điều trị (`Timeline`) qua nhiều đợt khám.
- Khóa/chốt hồ sơ sau khi kết thúc khám (hỗ trợ đính chính có kiểm soát theo quyền).

---

### 5. Sơ đồ răng điện tử FDI 2D/3D (`MOD_FDI`)

- Hiển thị bộ răng người lớn (**32 răng**) hoặc răng sữa trẻ em (**20 răng**) theo chuẩn ký hiệu FDI.
- Chọn từng răng và **5 mặt răng** (`M`, `D`, `B`, `L`, `O`).
- Gán tình trạng bệnh lý từ danh mục, ghi chú lâm sàng và chỉ định dịch vụ theo răng (lưu snapshot đơn giá).
- Chuyển đổi trực tiếp giữa sơ đồ **2D SVG** và mô hình cung răng **3D** xoay 360 độ.
- Xem lịch sử thay đổi trạng thái của từng răng qua các đợt khám và chặn chỉnh sửa trên ca đã khóa.

---

### 6. Hình ảnh lâm sàng và đối chiếu phim X-quang (`MOD_IMG`)

- Tải lên ảnh X-quang (toàn cảnh, cận chóp, cắn cánh, sọ nghiêng) và ảnh chụp trong miệng gắn theo ca khám và số răng FDI.
- Kiểm tra quyền truy cập tệp ảnh qua API có xác thực (chỉ xem được hồ sơ hợp lệ).
- Xem, thu phóng (`50%–500%`), xoay `90°` và so sánh Trước/Sau.
- Đối chiếu song song **1:1** giữa mô hình răng 3D và phim X-quang; hỗ trợ Nha sĩ/Admin thêm nhanh phim X-quang ngay trong khung so sánh.

---

### 7. Kê đơn thuốc điện tử và bàn giao thuốc (`MOD_RX`)

- Kê đơn thuốc điện tử theo ca khám đang mở kèm kiểm tra và cảnh báo tồn kho theo thời gian thực.
- Hỗ trợ hủy và kê đơn thay thế khi bàn giao ca (nếu đơn cũ chưa thu tiền và chưa phát thuốc).
- In đơn thuốc mẫu **A5** có vùng ký tay và mã QR tra cứu đơn thuốc công khai (đối chiếu CCCD chủ đơn).
- Phân hệ **Phát thuốc** cho quầy: kiểm tra hóa đơn đã thanh toán đủ và trừ tồn kho thuốc trong cùng giao dịch.

---

### 8. Hóa đơn, thanh toán và biên lai K80 (`MOD_BIL`)

- Tự động tạo và đồng bộ hóa đơn nháp từ dịch vụ chỉ định và đơn thuốc khi kết thúc khám.
- Áp dụng giảm giá/khuyến mãi (kiểm soát không để tổng tiền âm).
- Thu toàn bộ số còn nợ qua **Tiền mặt**, xác nhận **Chuyển khoản thủ công**, **VNPAY QR PAY** và thử nghiệm **Trả góp qua thẻ (Sandbox)**.
- In biên lai nhiệt khổ **K80** thể hiện chi tiết nhóm dịch vụ, thuốc, giảm giá và phương thức thanh toán.

---

### 9. Kho vật tư và kiểm soát tồn kho (`MOD_INV`)

- Lập và xác nhận phiếu nhập vật tư, thuốc kèm cảnh báo ngưỡng tồn tối thiểu.
- Ghi nhận và xác nhận tiêu hao vật tư thực tế theo từng ca khám đã hoàn tất (không tự trừ kho khi chưa có người xác nhận).

---

### 10. Danh mục hệ thống và báo cáo doanh thu (`MOD_MST`, `MOD_RPT`)

- Quản lý danh mục dịch vụ & bảng giá, bệnh lý/triệu chứng, Thuốc & Tồn kho, vật tư y tế, phòng điều trị, thông số phòng khám và tài khoản nhân viên.
- Báo cáo doanh thu, thực thu, hoàn tiền và công nợ theo kỳ hoặc theo phương thức thanh toán.

---

## Sơ đồ răng điện tử FDI

**Sơ đồ răng điện tử FDI** là điểm nhấn chuyên môn trung tâm của hệ thống giúp chuẩn hóa ghi nhận lâm sàng và giải thích trực quan cho bệnh nhân:

- **Tự động nhận diện bộ răng theo độ tuổi:**
  - Người lớn: **32 răng vĩnh viễn** (`11–18`, `21–28`, `31–38`, `41–48`).
  - Trẻ em: **20 răng sữa** (`51–55`, `61–65`, `71–75`, `81–85`).
- **Chi tiết tới 5 mặt răng:** `M` (Mặt gần), `D` (Mặt xa), `B` (Mặt ngoài/má), `L` (Mặt trong/lưỡi), `O` (Mặt nhai/rìa cắn).
- **Trực quan hóa 2D SVG và 3D Three.js:**
  - Tô màu thân răng và đúng vùng giải phẫu của từng mặt có bệnh lý trên mô hình 3D.
  - Có thanh chọn nhanh các răng đang có ghi nhận bệnh lý.
- **So sánh song song 1:1 với phim X-quang:** đặt mô hình cung răng 3D cạnh phim X-quang có thể thu phóng/xoay trên hai khung kích thước bằng nhau để Nha sĩ đối chiếu và tư vấn trực tiếp.

---

## Công nghệ sử dụng

### Frontend

- Vue 3 (`3.5.47`)
- TypeScript (`5.7`)
- Vite (`6.4`)
- Vue Router
- Pinia
- Axios
- Three.js (mô hình cung răng 3D)
- `jsqr` & `qrcode` (quét/tạo mã QR CCCD và đơn thuốc)
- SVG 2D & CSS tùy biến responsive

### Backend

- .NET 10 (`net10.0`)
- ASP.NET Core Web API
- Entity Framework Core 10 (`Npgsql.EntityFrameworkCore.PostgreSQL`)
- PostgreSQL 16
- JWT Bearer Authentication & Policy-based RBAC
- BCrypt.Net-Next & Keyed HMAC-SHA256
- FluentValidation
- Swagger / OpenAPI (`Swashbuckle.AspNetCore`)
- Clean Architecture (4 project)
- Viettel AI TTS (HTTP client)
- Twilio SMS (HTTP client)
- VNPAY Payment & Installment Sandbox

### Hạ tầng

- PostgreSQL 16 (`16.16-alpine`)
- Docker / Docker Compose
- Swagger UI
- Git / GitHub

---

## Kiến trúc hệ thống

```mermaid
flowchart LR
    A[Vue 3 + Vite Client] -->|REST API + JWT| B[Dental.Api]
    B --> C[Dental.Application]
    C --> D[Dental.Domain]
    C --> E[Dental.Infrastructure]
    E --> F[(PostgreSQL 16)]
    E --> G[Viettel AI TTS]
    E --> H[Twilio SMS]
    E --> I[VNPAY Gateway]
```

### Luồng tổng quát

1. Client đăng nhập (`POST /api/auth/login`) và nhận JWT gắn `TokenVersion` cùng vai trò.
2. Trong lúc phát triển local, Vite dev server tự proxy mọi request `/api/*` sang `http://localhost:5000`.
3. `Dental.Api` xác thực JWT, kiểm tra Policy RBAC và chuyển tiếp sang tầng `Dental.Application`.
4. `Dental.Application` xử lý nghiệp vụ theo từng phân hệ `MOD_*` dựa trên entity, enum và quy tắc từ `Dental.Domain`.
5. `Dental.Infrastructure` thao tác PostgreSQL qua EF Core, lưu ảnh lâm sàng và gọi các dịch vụ ngoài (Viettel AI TTS, Twilio SMS, VNPAY) khi được cấu hình.
6. Backend tự động áp dụng migrations và nạp dữ liệu danh mục/mẫu (khi `Development`) ngay lúc khởi động.

---

## Cấu trúc thư mục

```text
PK_NK_HG/
├── backend/
│   ├── DentalClinic.sln                  # Solution .NET 10 (4 project Clean Architecture)
│   ├── Dockerfile                        # Image build/run Backend khi triển khai container
│   └── src/
│       ├── Dental.Api/                   # Controllers, Middleware, Policies, Swagger, appsettings.Development.example.json
│       ├── Dental.Application/           # Nghiệp vụ theo các phân hệ MOD_*, DTOs, Validators, Interfaces
│       ├── Dental.Domain/                # Entities, Enums, Constants
│       └── Dental.Infrastructure/        # EF Core DbContext, Repositories, Migrations, Seeders, Integrations
├── frontend/
│   ├── src/
│   │   ├── assets/                       # Giao diện CSS chung và ảnh dự phòng
│   │   ├── components/                   # Thành phần dùng chung (FDI 2D/3D, ảnh lâm sàng, cảnh báo an toàn...)
│   │   ├── composables/                  # Logic tái sử dụng theo tính năng
│   │   ├── router/                       # Vue Router & navigation guard theo vai trò
│   │   ├── services/                     # Axios API client theo từng module
│   │   ├── stores/                       # Pinia state management (auth, thông báo, cấu hình)
│   │   ├── types/                        # Kiểu dữ liệu TypeScript
│   │   ├── utils/                        # Tiện ích định dạng, kiểm tra hợp lệ
│   │   └── views/                        # Màn hình theo 5 vai trò và màn hình TV công khai
│   ├── public/                           # Logo SVG và favicon tĩnh
│   ├── .env.example                      # Mẫu biến VITE_API_BASE_URL (tùy chọn)
│   ├── package.json
│   └── vite.config.ts                    # Cấu hình cổng 5173 và proxy /api -> http://localhost:5000
└── docker-compose.yml                    # Container PostgreSQL 16 (dental_db, cổng 5432)
```

---

## Yêu cầu môi trường

### Bắt buộc

- Node.js `24 LTS` và npm
- .NET SDK `10.x` (khuyến nghị `10.0.404+`)
- PostgreSQL `16` (chạy qua Docker Compose hoặc cài trực tiếp trên máy)
- Git `>= 2.30`

> Đảm bảo các cổng `5432` (PostgreSQL), `5000` (Backend API) và `5173` (Frontend Vite) còn trống trước khi chạy.

### Khuyến nghị

- Docker Desktop để bật nhanh container PostgreSQL (`dental_db`).
- Visual Studio 2022/2026 hoặc VS Code.
- Postman/Insomnia hoặc Swagger UI để test API.
- pgAdmin hoặc DBeaver để kiểm tra database.

---

## Cấu hình môi trường

### Frontend

Khi chạy local tại `http://localhost:5173`, [frontend/vite.config.ts](frontend/vite.config.ts) đã cấu hình sẵn proxy `/api/*` sang `http://localhost:5000`, nên bạn **không bắt buộc tạo file `.env`** (xem mẫu tại [frontend/.env.example](frontend/.env.example)).

Nếu muốn trỏ Frontend sang Backend ở cổng hoặc địa chỉ khác, tạo file `frontend/.env.local`:

```env
VITE_API_BASE_URL=http://localhost:5000
```

---

### Backend

Sao chép file mẫu [appsettings.Development.example.json](backend/src/Dental.Api/appsettings.Development.example.json) thành `backend/src/Dental.Api/appsettings.Development.json` *(tệp này đã nằm trong `.gitignore` nên không bị đẩy lên Git)*:

```bash
cp backend/src/Dental.Api/appsettings.Development.example.json backend/src/Dental.Api/appsettings.Development.json
```

*(Trên Windows PowerShell: `Copy-Item backend/src/Dental.Api/appsettings.Development.example.json backend/src/Dental.Api/appsettings.Development.json`.)*

Ví dụ nội dung `backend/src/Dental.Api/appsettings.Development.json` (điền tối thiểu `Jwt:Secret` và `IdentitySecurity:HmacKey` dài ít nhất **32 byte**):

```json
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=dental_clinic;Username=postgres;Password=postgres"
  },

  "Jwt": {
    "Secret": "thay-bang-chuoi-khoa-bi-mat-jwt-toi-thieu-32-ky-tu",
    "Issuer": "DentalClinic",
    "Audience": "DentalClinicClient"
  },

  "IdentitySecurity": {
    "HmacKey": "thay-bang-chuoi-khoa-hmac-cccd-toi-thieu-32-ky-tu",
    "CurrentVersion": "1"
  },

  "Seed": {
    "AdminPhone": "0900000001",
    "AdminPassword": "AdminPassword@123",
    "DemoUsers": true,
    "DemoPassword": "DemoPassword@123",
    "PatientTestFixtures": true
  },

  "DevelopmentOtp": {
    "Enabled": true
  },

  "PasswordRecovery": {
    "Sms": {
      "Enabled": false,
      "AccountSid": "",
      "AuthToken": "",
      "From": ""
    }
  },

  "PatientActivation": {
    "Sms": {
      "Enabled": false,
      "AccountSid": "",
      "AuthToken": "",
      "From": ""
    }
  },

  "ViettelTts": {
    "Token": "",
    "Voice": "hn-quynhanh",
    "Speed": 0.95
  },

  "VnpaySandbox": {
    "Enabled": false,
    "TerminalCode": "",
    "HashSecret": "",
    "PaymentUrl": "https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html",
    "ReturnUrl": "http://localhost:5173/management/invoices/vnpay-result"
  }
}
```

> Có thể bật thêm `ViettelTts:Token` để đọc giọng AI gọi số trên màn hình TV, hoặc điền `VnpaySandbox` / `Sms` nếu cần test thanh toán VNPAY Sandbox và SMS Twilio.

---

## Hướng dẫn chạy local

### 1. Clone source

```bash
git clone https://github.com/NNVHG/PK_NK_HG.git
cd PK_NK_HG
```

---

### 2. Bật PostgreSQL

Từ thư mục gốc dự án, khởi chạy container PostgreSQL theo [docker-compose.yml](docker-compose.yml):

```bash
docker compose up -d postgres
```

Kiểm tra PostgreSQL đã sẵn sàng:

```bash
docker ps
docker exec dental_db pg_isready -U postgres -d dental_clinic
```

*(Nếu dùng PostgreSQL 16 cài trực tiếp trên máy thay cho Docker, bật dịch vụ ở cổng `5432` và tạo database trống tên `dental_clinic`.)*

---

### 3. Cài và chạy backend

Từ thư mục gốc dự án:

```bash
dotnet restore backend/DentalClinic.sln
dotnet run --project backend/src/Dental.Api
```

Backend sẽ chạy ở môi trường `Development` tại `http://localhost:5000` (theo [launchSettings.json](backend/src/Dental.Api/Properties/launchSettings.json)), đồng thời tự động chạy migration và tạo dữ liệu mẫu ở lần chạy đầu tiên.

---

### 4. Cài và chạy frontend

Mở một terminal khác từ thư mục gốc dự án:

```bash
cd frontend
npm install
npm run dev
```

Frontend sẽ chạy tại:

```text
http://localhost:5173
```

---

## Quy trình migration database

Dự án đã có sẵn **14 EF Core migrations** (mới nhất [AddVnpayPaymentAttempts](backend/src/Dental.Infrastructure/Migrations/20261206113147_AddVnpayPaymentAttempts.cs), ánh xạ **28 bảng nghiệp vụ**). Khi chạy Backend, `Program.cs` tự động kiểm tra và cập nhật database mới nhất.

Khi có nhu cầu phát triển thêm bảng hoặc cột mới, chạy lệnh từ thư mục gốc dự án:

```bash
dotnet ef migrations add <TenMigration> --context DentalDbContext --project backend/src/Dental.Infrastructure --startup-project backend/src/Dental.Api
```

Cập nhật thủ công vào database:

```bash
dotnet ef database update --context DentalDbContext --project backend/src/Dental.Infrastructure --startup-project backend/src/Dental.Api
```

---

## Gọi số phòng chờ TV và Thanh toán VNPAY

- **Màn hình phòng chờ TV** công khai tại:

```text
http://localhost:5173/queue/display
```

  - Hiển thị lời mời khám hiệu lực trong 15 giây khi Nha sĩ hoặc Phụ tá bấm gọi số.
  - Nếu có `ViettelTts:Token` trong `appsettings.Development.json`, hệ thống tự tổng hợp giọng đọc AI phát âm thanh qua API công khai; nếu bỏ trống vẫn hiển thị số và phát chuông báo mặc định.

- **Thanh toán VNPAY** tại màn hình thu ngân (`/management/invoices`):
  - Hỗ trợ thu toàn bộ số còn nợ qua **Tiền mặt**, **Chuyển khoản thủ công**, **VNPAY QR PAY** và thử **Trả góp qua thẻ (Installment Sandbox)** khi bật cấu hình Sandbox tương ứng.

---

## API và Swagger

Trong môi trường `Development`, Swagger UI được bật tự động để tra cứu và test API.

Sau khi chạy backend, mở trình duyệt tại:

```text
http://localhost:5000/swagger
```

Nhấn **Authorize** và nhập `Bearer {jwt_token}` lấy từ `/api/auth/login` để gọi các endpoint yêu cầu phân quyền RBAC.

---

## Tài khoản demo

Khi chạy ở môi trường `Development` với `Seed:DemoUsers = true`, đăng nhập tại `http://localhost:5173/login` bằng các tài khoản mẫu sau:

| Vai trò | Mã vai trò | Tài khoản (SĐT / CCCD) | Mật khẩu mặc định |
|---|---|---|---|
| **Quản trị viên** | `ADMIN` | `0900000001` | `AdminPassword@123` |
| **Lễ tân / Thu ngân** | `RECEPTIONIST` | `0900000002` | `DemoPassword@123` |
| **Nha sĩ** | `DENTIST` | `0900000003` | `DemoPassword@123` |
| **Phụ tá** | `ASSISTANT` | `0900000004` | `DemoPassword@123` |
| **Bệnh nhân** | `PATIENT` | `074088001234` | `DemoPassword@123` |
| **Người giám hộ** | `PATIENT` | `074088005678` | `DemoPassword@123` |

*(Ngoài ra còn có Lễ tân 2 `0900000012`, Nha sĩ 2 `0900000013`, Phụ tá 2 `0900000014` và Bệnh nhân 3 `074082009012` dùng chung mật khẩu `DemoPassword@123`.)*

---

## Checklist trước khi demo

Trước khi báo cáo/demo, kiểm tra nhanh PostgreSQL đang chạy:

```bash
docker ps
```

Chạy backend ở terminal 1:

```bash
dotnet run --project backend/src/Dental.Api
```

Chạy frontend ở terminal 2:

```bash
cd frontend
npm run dev
```

Checklist:

- PostgreSQL đã bật ở cổng `5432`.
- Backend chạy không lỗi tại `http://localhost:5000`.
- Frontend chạy không lỗi tại `http://localhost:5173`.
- Đã bật `"DevelopmentOtp": { "Enabled": true }` nếu demo OTP kích hoạt/quên mật khẩu không có SMS Twilio.
- Đã điền `ViettelTts:Token` nếu demo giọng đọc AI trên màn hình TV.
- Test nhanh chuỗi luồng chính:
  - đặt lịch trực tuyến và tiếp đón đối soát CCCD tại quầy,
  - Nha sĩ chọn phòng và gọi số lên màn hình TV (`/queue/display`),
  - xem cảnh báo dị ứng/sinh hiệu và bắt đầu khám,
  - cập nhật sơ đồ răng FDI 2D/3D và đối chiếu phim X-quang,
  - kê đơn thuốc điện tử và in mẫu A5,
  - thu tiền hóa đơn và in biên lai K80,
  - phát thuốc theo hóa đơn đã thanh toán,
  - xác nhận tiêu hao vật tư theo ca và xem báo cáo doanh thu.

---

## Hướng phát triển tiếp theo

Một số hướng có thể mở rộng thêm sau đồ án:

- Quản lý chuỗi nhiều chi nhánh phòng khám trên cùng hệ thống.
- Tích hợp đối soát Bảo hiểm Y tế (BHYT) và phát hành hóa đơn điện tử.
- Hỗ trợ chuẩn ảnh chẩn đoán nha khoa DICOM chuyên sâu.
- Bổ sung phân hệ xếp lịch trực và quản lý ca làm việc nhân sự.
- Tích hợp tra soát giao dịch (`QUERYDR`) và hoàn tiền trực tuyến qua VNPAY.
- Xây dựng ứng dụng di động nhắc lịch hẹn tái khám cho bệnh nhân.
- Thiết lập pipeline CI/CD tự động kiểm thử, build container ([backend/Dockerfile](backend/Dockerfile)) và triển khai.

---

## Mục tiêu dự án

Dự án được thực hiện nhằm xây dựng một hệ thống quản lý vận hành và hồ sơ lâm sàng nha khoa hoàn chỉnh, áp dụng các kiến thức:

- phát triển ứng dụng web SPA với Vue 3, TypeScript và Three.js,
- xây dựng RESTful API trên ASP.NET Core 10 theo Clean Architecture,
- thiết kế cơ sở dữ liệu quan hệ PostgreSQL và Entity Framework Core,
- xác thực JWT, phân quyền RBAC và bảo mật dữ liệu định danh với Keyed HMAC,
- xử lý nghiệp vụ y tế theo từng phân hệ chuyên môn,
- tích hợp các dịch vụ thực tế (VNPAY, SMS OTP, AI Text-to-Speech),
- tối ưu trải nghiệm người dùng trên máy tính và thiết bị di động,
- kiểm thử và hoàn thiện sản phẩm để demo bảo vệ đồ án.

---

## Tác giả

**Nguyễn Ngô Vũ Hoàng Gia** — MSSV: `2224802010628` — Lớp: `D22CNTT02`

Trường Đại học Thủ Dầu Một – Viện Công nghệ số (Giảng viên hướng dẫn: ThS. Ngô Thị Ngọc Dịu).

Dự án phục vụ mục đích học tập, nghiên cứu khoa học và báo cáo đồ án tốt nghiệp.
