# Hệ Thống Quản Lý Phòng Khám Nha Khoa Hoàng Gia (PK_NK_HG)

Ứng dụng web quản lý vận hành và hồ sơ lâm sàng cho phòng khám nha khoa đơn lẻ theo quy trình khép kín: **Đặt lịch → Tiếp đón và hàng đợi → Khám và sơ đồ răng FDI → Kê đơn → Thanh toán → Phát thuốc khi có đơn**. Kho vật tư và báo cáo doanh thu phục vụ vận hành phòng khám.

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)
![EF Core](https://img.shields.io/badge/EF_Core-10.0.15-512BD4)
![Vue.js](https://img.shields.io/badge/Vue.js-3.5.47-4FC08D?logo=vuedotjs)
![TypeScript](https://img.shields.io/badge/TypeScript-5.7-3178C6?logo=typescript)
![Vite](https://img.shields.io/badge/Vite-6.4.6-646CFF?logo=vite)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16.16-4169E1?logo=postgresql)

## Mục lục

1. [Giới thiệu dự án](#1-giới-thiệu-dự-án)
2. [Kiến trúc và cấu trúc mã nguồn](#2-kiến-trúc-và-cấu-trúc-mã-nguồn)
3. [Yêu cầu môi trường](#3-yêu-cầu-môi-trường)
4. [Cấu hình môi trường](#4-cấu-hình-môi-trường)
5. [Hướng dẫn chạy local](#5-hướng-dẫn-chạy-local)
6. [Tài khoản thử nghiệm và checklist trước khi demo](#6-tài-khoản-thử-nghiệm-và-checklist-trước-khi-demo)
7. [Kiểm tra biên dịch, xử lý sự cố và triển khai Production](#7-kiểm-tra-biên-dịch-xử-lý-sự-cố-và-triển-khai-production)
8. [Thông tin đồ án và giấy phép](#8-thông-tin-đồ-án-và-giấy-phép)

---

## 1. Giới thiệu dự án

### 1.1. Bài toán và 4 mục tiêu trọng tâm

Hệ thống được xây dựng cho **Phòng khám Nha khoa Hoàng Gia** nhằm chuẩn hóa phối hợp giữa các bộ phận, thay thế sổ sách rời rạc và giảm sai sót chuyên môn:

1. **Phối hợp nhân sự theo vai trò:** Phân tách không gian làm việc và phân quyền RBAC trên API cho 5 vai trò: Quản trị viên (`ADMIN`), Lễ tân / Thu ngân (`RECEPTIONIST`), Nha sĩ (`DENTIST`), Phụ tá (`ASSISTANT`) và Bệnh nhân (`PATIENT`).
2. **Sơ đồ răng điện tử chuẩn FDI:** Hỗ trợ bộ răng người lớn (32 răng: `11–18`, `21–28`, `31–38`, `41–48`) và răng sữa trẻ em (20 răng: `51–55`, `61–65`, `71–75`, `81–85`) kèm 5 mặt răng (`M`, `D`, `B`, `L`, `O`), mô hình xem 3D, đối chiếu phim X-quang và lưu lịch sử bệnh lý/dịch vụ qua từng đợt khám.
3. **An toàn trong điều trị lâm sàng:** Tự động hiển thị cảnh báo dị ứng thuốc, tiền sử bệnh nền (tim mạch, tiểu đường, rối loạn đông máu) và sinh hiệu ngay khi mở tiền khám/khám; hỗ trợ khóa/chốt hồ sơ sau khi kết thúc khám.
4. **Minh bạch tài chính và kho vật tư:** Tạo hóa đơn nháp từ dịch vụ và đơn thuốc, thu toàn bộ số còn nợ bằng tiền mặt hoặc VNPAY (QR PAY và thử trả góp qua thẻ tín dụng Sandbox), cảnh báo tồn thuốc khi kê đơn và xác nhận tiêu hao vật tư thực tế theo ca khám.

### 1.2. Danh mục 12 phân hệ và 52 chức năng

| Mã phân hệ | Tên phân hệ | Số CN | Các chức năng chính |
|---|---|:---:|---|
| `MOD_AUTH` | Xác thực & phân quyền | 6 | Kích hoạt tài khoản qua OTP, đăng nhập JWT + RBAC, hồ sơ cá nhân & đổi mật khẩu, khôi phục mật khẩu (OTP), quản lý quyền vai trò, nhật ký thao tác (Audit Log). |
| `MOD_PAT` | Bệnh nhân & hồ sơ | 9 | Tạo hồ sơ (đối soát/quét QR CCCD và hộ chiếu, hỗ trợ trẻ `< 14` tuổi gắn giám hộ), tìm kiếm nhanh, kiểm tra trùng, tiền sử & dị ứng, sinh hiệu, cảnh báo an toàn, dòng thời gian điều trị, khóa hồ sơ, tạo đợt khám (`Visit`). |
| `MOD_APP` | Đặt lịch bệnh nhân | 2 | Đặt lịch trực tuyến công khai/portal vào thẳng Lịch Hẹn Chờ Đến (tự hủy quá 7 ngày chưa đến) và đặt lịch tại quầy (Lễ tân đặt hộ). |
| `MOD_CHK` | Tiếp đón & hàng đợi | 6 | Tiếp đón phân loại Đã có / Chưa có tài khoản (nhắc công nợ), hàng đợi chung tự chuyển ngày lúc `00:00`, gọi số & tự động gọi lại trên TV, bắt đầu/kết thúc hoặc hủy khám, lịch sử trạng thái, điều phối Nha sĩ/X-quang. |
| `MOD_FDI` | Sơ đồ răng FDI | 7 | Hiển thị sơ đồ 2D 32/20 răng và mô hình xem 3D, chọn răng/5 mặt răng, gán bệnh lý, chỉ định dịch vụ theo răng, cập nhật sau điều trị, lịch sử răng, ghi chú lâm sàng. |
| `MOD_IMG` | Hình ảnh hồ sơ | 2 | Tải ảnh X-quang/chụp trong miệng gắn với ca khám và răng; xem/thu phóng và so sánh song song 1:1 với mô hình 3D qua API kiểm tra quyền truy cập. |
| `MOD_RX` | Đơn thuốc | 4 | Kê đơn điện tử, kiểm tra và cảnh báo tồn thuốc, in đơn mẫu A5 ký tay kèm QR tra cứu, lịch sử đơn thuốc và phát thuốc theo điều kiện thanh toán. |
| `MOD_BIL` | Thanh toán & hóa đơn | 5 | Tạo hóa đơn từ dịch vụ và thuốc, giảm giá, thu toàn bộ số còn nợ bằng tiền mặt hoặc VNPAY PAY, đối soát chuyển khoản, thử trả góp thẻ qua VNPAY Installment Sandbox và in biên lai K80. |
| `MOD_INV` | Kho & vật tư | 2 | Lập và xác nhận phiếu nhập vật tư/thuốc kèm cảnh báo tồn tối thiểu, xác nhận trừ kho vật tư thực tế theo ca khám. |
| `MOD_ASS` | Nghiệp vụ phụ tá | 1 | Trạng thái phòng điều trị (`ClinicRooms`) và phân công nhóm Nha sĩ–Phụ tá theo ngày. |
| `MOD_MST` | Danh mục hệ thống | 7 | Dịch vụ & bảng giá, bệnh lý/triệu chứng, Thuốc & Tồn kho gộp, vật tư & ngưỡng tồn, phòng điều trị, cấu hình hệ thống, tài khoản nhân viên. |
| `MOD_RPT` | Báo cáo & thống kê | 1 | Báo cáo doanh thu, khoản thu, hoàn tiền và công nợ theo kỳ hoặc phương thức. |

### 1.3. Phạm vi hệ thống và lược đồ dữ liệu

- **Phạm vi loại trừ:** Chuỗi nhiều chi nhánh, Bảo hiểm Y tế (BHYT), chuẩn DICOM / AI phân tích ảnh, xếp ca trực nhân sự (`MOD_ROS`), nghiệp vụ cấp cứu/chen lịch ưu tiên.
- **Tích hợp bên ngoài:** SMS OTP (Twilio), Viettel AI Text-to-Speech và webhook ngân hàng phụ thuộc cấu hình môi trường. VNPAY Sandbox dùng cho môi trường `Development`; nhánh VNPAY Production tắt mặc định để tránh cấu hình nhầm môi trường thật.
- **Lược đồ cơ sở dữ liệu:** **14 migration** EF Core (mới nhất [AddVnpayPaymentAttempts](backend/src/Dental.Infrastructure/Migrations/20261206113147_AddVnpayPaymentAttempts.cs)), ánh xạ **28 bảng nghiệp vụ** (tổng **29 bảng** khi tính cả `__EFMigrationsHistory`).

---

## 2. Kiến trúc và cấu trúc mã nguồn

### 2.1. Sơ đồ kiến trúc tổng quan

```mermaid
flowchart LR
    Client["Vue 3 + TypeScript + Vite SPA\n(http://localhost:5173)"] -->|"REST API + JWT Bearer\n(Proxy /api -> :5000)"| Api["Dental.Api\nControllers, Middleware, RBAC"]
    Api --> App["Dental.Application\nFeatures MOD_*, Services, Validators"]
    App --> Domain["Dental.Domain\nEntities, Enums, Constants"]
    App --> Infra["Dental.Infrastructure\nEF Core 10, Repositories, Migrations, Seed"]
    Infra --> Db[("PostgreSQL 16\n(dental_clinic :5432)")]
    Infra -.->|"Tùy chọn"| Tts["Viettel AI TTS\n(Gọi số TV)"]
    Infra -.->|"Tùy chọn"| Sms["Twilio SMS\n(OTP)"]
    Infra -.->|"Tùy chọn"| Vnpay["VNPAY Gateway\n(QR PAY & Trả góp)"]
```

### 2.2. Cấu trúc thư mục chính

```text
PK_NK_HG/
├── backend/
│   ├── DentalClinic.sln                  # Solution .NET 10 (4 project Clean Architecture)
│   ├── Dockerfile                        # Image build/run Backend khi triển khai container
│   └── src/
│       ├── Dental.Api/                   # Web API, JWT/RBAC, Swagger (/swagger) và mẫu appsettings.Development.example.json
│       ├── Dental.Application/           # Nghiệp vụ theo từng phân hệ MOD_*
│       ├── Dental.Domain/                # Entities, Enums, Constants
│       └── Dental.Infrastructure/        # EF Core DbContext, migrations, seeder, tích hợp ngoài
├── frontend/
│   ├── src/                              # Mã nguồn Vue 3 (views, components, stores, services, router)
│   ├── public/                           # Tài nguyên tĩnh (favicon, logo SVG)
│   ├── .env.example                      # Mẫu biến VITE_API_BASE_URL cho Frontend
│   ├── package.json                      # Thư viện & npm scripts (dev, build, preview)
│   └── vite.config.ts                    # Cấu hình cổng 5173 và proxy /api -> cổng 5000
└── docker-compose.yml                    # Container PostgreSQL 16 (container dental_db, cổng 5432)
```

---

## 3. Yêu cầu môi trường

### Bắt buộc

| Công cụ | Phiên bản yêu cầu | Lệnh kiểm tra | Ghi chú |
|---|---|---|---|
| **Git** | `>= 2.30` | `git --version` | Clone và cập nhật mã nguồn. |
| **.NET SDK** | **10.x** (khuyến nghị `10.0.404+`) | `dotnet --version` | Cần bản SDK (không chỉ Runtime) vì dự án nhắm `net10.0`. |
| **Node.js & npm** | **Node.js 24 LTS** | `node -v` và `npm -v` | Trên Windows PowerShell có thể dùng `npm.cmd -v`. |
| **PostgreSQL** | **16.16** (Docker Desktop hoặc cài trực tiếp) | `docker compose version` | Nếu dùng Docker, mở Docker Desktop và chờ *Engine running*. |

> Đảm bảo các cổng `5432` (PostgreSQL), `5000` (Backend API) và `5173` (Frontend Vite) còn trống trước khi khởi chạy.

---

## 4. Cấu hình môi trường

### 4.1. Cấu hình Backend

Backend đọc cấu hình gốc từ [appsettings.json](backend/src/Dental.Api/appsettings.json) và tự động nạp tệp `backend/src/Dental.Api/appsettings.Development.json` khi chạy ở môi trường `Development` (đã đặt mặc định trong [launchSettings.json](backend/src/Dental.Api/Properties/launchSettings.json)). Tệp `appsettings.Development.json` đã được `.gitignore` loại trừ để không đưa thông tin nhạy cảm lên Git.

Sao chép từ mẫu [appsettings.Development.example.json](backend/src/Dental.Api/appsettings.Development.example.json) để tạo tệp `backend/src/Dental.Api/appsettings.Development.json`:

```bash
cp backend/src/Dental.Api/appsettings.Development.example.json backend/src/Dental.Api/appsettings.Development.json
```

*(Trên Windows PowerShell: `Copy-Item backend/src/Dental.Api/appsettings.Development.example.json backend/src/Dental.Api/appsettings.Development.json`.)*

Sau đó điền tối thiểu `Jwt:Secret`, `IdentitySecurity:HmacKey` (và các tích hợp tùy chọn như `ViettelTts:Token`, `VnpaySandbox`) theo cấu trúc dưới đây:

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

#### Giải thích các nhóm cấu hình chính

| Nhóm / Khóa cấu hình | Bắt buộc | Mô tả |
|---|---|---|
| `ConnectionStrings:Default` | Có | Chuỗi kết nối PostgreSQL cục bộ (dùng `Database=dental_clinic` khi chạy cùng `docker-compose.yml`). API tự động chạy migration khi khởi động nên chỉ trỏ tới database Development. |
| `Jwt:Secret` | Có | Khóa ký JWT Bearer tối thiểu **32 byte**. |
| `IdentitySecurity:HmacKey` | Có | Khóa HMAC tối thiểu **32 byte** để băm/đối soát CCCD và Hộ chiếu (hỗ trợ xoay khóa qua `IdentitySecurity:Keys` và `CurrentVersion`). |
| `Seed:*` | Tùy chọn | Khi `ASPNETCORE_ENVIRONMENT=Development` và `DemoUsers=true`, API tự tạo tài khoản mẫu và dữ liệu danh mục ở lần chạy đầu trên CSDL trống. |
| `DevelopmentOtp:Enabled` | Mặc định `false` | Chỉ bật trong môi trường Development cục bộ (loopback) để hiển thị mã OTP demo 6 số khi chưa cấu hình SMS Twilio. |
| `PasswordRecovery:Sms`, `PatientActivation:Sms` | Tùy chọn | Cấu hình Twilio SMS (`Enabled`, `AccountSid`, `AuthToken`, `From`) cho OTP khôi phục mật khẩu và kích hoạt tài khoản. |
| `ViettelTts:*` | Tùy chọn | Đọc tên và số thứ tự gọi khám trên màn hình TV (`/queue/display`) bằng Viettel AI TTS (nếu bỏ trống `Token`, màn hình TV vẫn phát chuông và hiển thị số). |
| `VnpaySandbox:*`, `VnpayPayment:*`, `VnpayInstallment*` | Tùy chọn | Cấu hình cổng thanh toán VNPAY QR PAY và trả góp thẻ Sandbox/Production. |
| `Payment:WebhookSecretKey` | Tùy chọn | Khóa API webhook ngân hàng (`>= 32` ký tự); thao tác xác nhận chuyển khoản thủ công tại quầy vẫn hoạt động độc lập. |

> Có thể tạo nhanh chuỗi ngẫu nhiên 48 byte cho `Jwt:Secret` và `IdentitySecurity:HmacKey` bằng `openssl rand -base64 48` (hoặc trên PowerShell: `$b = New-Object byte[] 48; $r = [Security.Cryptography.RandomNumberGenerator]::Create(); try { $r.GetBytes($b) } finally { $r.Dispose() }; [Convert]::ToBase64String($b)`).

### 4.2. Cấu hình Frontend

Khi chạy local ở `http://localhost:5173`, [frontend/vite.config.ts](frontend/vite.config.ts) đã tự động proxy toàn bộ yêu cầu `/api/*` sang `http://localhost:5000`, nên bạn **không cần tạo thêm `.env`** (xem mẫu tại [frontend/.env.example](frontend/.env.example)).

Chỉ tạo tệp `frontend/.env.local` *(đã nằm trong `.gitignore`)* khi muốn trỏ Frontend sang Backend ở máy/cổng khác:

```env
VITE_API_BASE_URL=http://<host>:<port>
```

---

## 5. Hướng dẫn chạy local

Hệ thống chạy tách rời **3 thành phần** theo thứ tự: **1. PostgreSQL** → **2. Backend API** → **3. Frontend Web**.

### 5.1. Tải mã nguồn

```bash
git clone https://github.com/NNVHG/PK_NK_HG.git
cd PK_NK_HG
```

### 5.2. Bước 1 — Khởi chạy PostgreSQL 16 (cổng `5432`)

Chọn **một trong hai** cách:

- **Cách A: Dùng Docker Compose ([docker-compose.yml](docker-compose.yml))** *(mặc định `POSTGRES_USER=postgres`, `POSTGRES_PASSWORD=postgres`, `POSTGRES_DB=dental_clinic`)*:

```bash
docker compose up -d postgres
docker exec dental_db pg_isready -U postgres -d dental_clinic
```

*(Nếu cần đổi mật khẩu khác mặc định, đặt biến môi trường `POSTGRES_PASSWORD` trước khi chạy `docker compose up -d postgres` và điền khớp vào `ConnectionStrings:Default`. Khi không dùng nữa, dừng container bằng `docker compose stop postgres`.)*

- **Cách B: Dùng PostgreSQL 16 cài trực tiếp trên máy:** khởi động dịch vụ PostgreSQL ở cổng `5432` và tạo database trống tên `dental_clinic`:

```sql
CREATE DATABASE dental_clinic;
```

### 5.3. Bước 2 — Khởi chạy Backend Web API (.NET 10, cổng `5000`)

Mở cửa sổ terminal tại thư mục gốc `PK_NK_HG` (đảm bảo đã tạo `backend/src/Dental.Api/appsettings.Development.json` ở [Mục 4.1](#41-cấu-hình-backend)):

```bash
dotnet restore backend/DentalClinic.sln
dotnet run --project backend/src/Dental.Api
```

Khi khởi chạy thành công, Backend sẽ:
1. Tự động áp dụng toàn bộ **14 EF Core migrations** vào cơ sở dữ liệu.
2. Tự động nạp dữ liệu danh mục và tài khoản mẫu (khi `ASPNETCORE_ENVIRONMENT=Development` và `Seed:DemoUsers = true`).
3. Lắng nghe tại `http://localhost:5000`.

Kiểm tra nhanh API:
- **Swagger UI** *(chỉ bật ở `Development`)*: `http://localhost:5000/swagger`
- **API màn hình hàng đợi công khai:** `http://localhost:5000/api/queue/display`

*(Ghi chú dành cho phát triển CSDL: khi cần cập nhật migration thủ công qua EF Core CLI, chạy lệnh sau từ gốc dự án:)*
```bash
dotnet ef database update --context DentalDbContext --project backend/src/Dental.Infrastructure --startup-project backend/src/Dental.Api
```

### 5.4. Bước 3 — Khởi chạy Frontend Web SPA (Vue 3 + Vite, cổng `5173`)

Mở một cửa sổ terminal **mới** tại thư mục gốc `PK_NK_HG`:

```bash
cd frontend
npm install
npm run dev
```

*(Trên Windows PowerShell có thể chạy `npm.cmd --prefix frontend ci` và `npm.cmd --prefix frontend run dev -- --strictPort` ngay từ thư mục gốc để cài đúng theo lockfile và khóa cổng `5173`.)*

Truy cập ứng dụng tại **`http://localhost:5173`** (màn hình TV phòng chờ tại **`http://localhost:5173/queue/display`**).

---

## 6. Tài khoản thử nghiệm và checklist trước khi demo

### 6.1. Tài khoản demo mặc định (`Development` + `Seed:DemoUsers = true`)

Mở `http://localhost:5173/login`, giữ tùy chọn mặc định **`SĐT / CCCD`**:

| Vai trò | Mã vai trò | Tài khoản đăng nhập (SĐT / CCCD) | Mật khẩu mặc định | Chức năng trải nghiệm chính |
|---|---|---|---|---|
| **Quản trị viên** | `ADMIN` | `0900000001` | `AdminPassword@123` | Quản lý danh mục, nhân sự, cấu hình phòng, kho, doanh thu và Audit Log. |
| **Lễ tân / Thu ngân** | `RECEPTIONIST` | `0900000002` | `DemoPassword@123` | Tiếp đón từ Lịch Hẹn Chờ Đến, đặt lịch tại quầy, quét QR CCCD, hàng đợi, thu tiền và phát thuốc. |
| **Nha sĩ** | `DENTIST` | `0900000003` | `DemoPassword@123` | Chọn phòng, gọi số/vào khám, xem cảnh báo an toàn, cập nhật sơ đồ răng FDI 2D/3D, kê đơn và chốt hồ sơ. |
| **Phụ tá** | `ASSISTANT` | `0900000004` | `DemoPassword@123` | Chọn Nha sĩ hỗ trợ, gọi số, đo sinh hiệu, tải ảnh, xác nhận nhập kho và tiêu hao vật tư theo ca. |
| **Bệnh nhân** | `PATIENT` | `074088001234` *(CCCD mẫu)* | `DemoPassword@123` | Xem Tổng quan (`/patient/dashboard`), lịch sử khám, chi tiết/in A5 đơn thuốc, ảnh Trước/Sau, hóa đơn và đặt lịch. |
| **Bệnh nhân là người giám hộ** | `PATIENT` | `074088005678` *(CCCD mẫu)* | `DemoPassword@123` | Đặt lịch và xem hồ sơ trẻ em đã liên kết giám hộ hợp lệ. |

Tài khoản mẫu bổ sung: Lễ tân 2 `0900000012`, Nha sĩ 2 `0900000013`, Phụ tá 2 `0900000014` và Bệnh nhân 3 `074082009012` (dùng cùng mật khẩu demo hoặc `Seed:DemoPassword`). Chỉ dùng dữ liệu CCCD/QR mẫu tổng hợp; không đưa dữ liệu định danh thật lên Git hoặc log.

### 6.2. Luồng vận hành cơ bản

1. **Đặt lịch & tiếp đón:** Khách công khai hoặc `PATIENT` đặt lịch theo **Buổi sáng** (`08:00–12:00`) / **Buổi chiều** (`13:30–20:00`) → lịch vào thẳng **Lịch Hẹn Chờ Đến** (tự hủy quá 7 ngày chưa đến). Lễ tân đối soát CCCD/hộ chiếu hoặc quét QR để cấp số chờ (trẻ dưới 14 tuổi không nhập CCCD trẻ và liên kết giám hộ sau xác minh tại quầy).
2. **Khám lâm sàng & gọi số TV:** Nha sĩ chọn phòng điều trị trong ngày (Phụ tá chọn Nha sĩ hỗ trợ hoặc làm việc độc lập). Khi Nha sĩ nhấn **Gọi số** hoặc **Vào khám ngay →** trên lượt đang mời lúc đồng hồ TV hết đếm ngược, hệ thống gọi lên màn hình TV (`/queue/display`). Trong ca khám có thể cập nhật FDI 2D/3D, tải ảnh X-quang đối chiếu, kê đơn, hoàn tất khám hoặc **Hủy khám** kèm lý do.
3. **Thanh toán & phát thuốc:** Tại `/management/invoices`, thu ngân thu toàn bộ số còn nợ qua Tiền mặt hoặc VNPAY PAY. Mục **Trả góp qua thẻ** mở phương án do VNPAY cung cấp khi cấu hình Sandbox đã sẵn sàng. Bàn giao thuốc tại `/management/medicine-dispensing` sau khi hóa đơn đã thanh toán đủ.
4. **OTP demo cục bộ:** Với CSDL mẫu, đặt `"DevelopmentOtp": { "Enabled": true }` trong `appsettings.Development.json` rồi khởi động lại Backend. Khi chưa cấu hình SMS, **Quên mật khẩu** và **Kích hoạt tài khoản** hiển thị mã demo 6 chữ số (khi không đủ điều kiện loopback Development, yêu cầu OTP trả `503`).

### 6.3. Checklist trước khi demo

- PostgreSQL (`dental_db` hoặc dịch vụ local) đang chạy ở cổng `5432` và chấp nhận kết nối (`pg_isready`).
- Backend đang chạy tại `http://localhost:5000` và truy cập được `http://localhost:5000/swagger`.
- Frontend đang chạy tại `http://localhost:5173` và trang đặt lịch công khai tải được danh mục buổi khám.
- Đã điền `ViettelTts:Token` trong `appsettings.Development.json` nếu muốn demo giọng đọc AI gọi số trên màn hình TV (`/queue/display`).
- Kiểm tra nhanh chuỗi nghiệp vụ chính: Đặt lịch → Tiếp đón đối soát/quét QR CCCD → Nha sĩ chọn phòng & gọi số TV → Khám lâm sàng & cập nhật sơ đồ răng FDI 2D/3D (đối chiếu phim X-quang) → Kê đơn thuốc A5 → Thu ngân thanh toán & in biên lai K80 → Phát thuốc.

---

## 7. Kiểm tra biên dịch, xử lý sự cố và triển khai Production

### 7.1. Lệnh kiểm tra biên dịch

Chạy tại thư mục gốc `PK_NK_HG`:

```bash
# Kiểm tra biên dịch 4 project Backend (.NET 10)
dotnet build backend/DentalClinic.sln -c Debug

# Kiểm tra kiểu TypeScript và đóng gói Frontend (Vite)
npm --prefix frontend run build
```

*(Nếu Backend đang chạy ở chế độ `Debug` làm khóa tệp DLL trong `bin/Debug`, dùng `dotnet build backend/src/Dental.Api/Dental.Api.csproj -c Release`.)*

### 7.2. Xử lý sự cố thường gặp

| Triệu chứng / Lỗi | Nguyên nhân | Cách khắc phục |
|---|---|---|
| Backend báo thiếu `ConnectionStrings:Default`, `Jwt:Secret` hoặc `IdentitySecurity:HmacKey` | Chưa tạo `appsettings.Development.json` (hoặc khóa ngắn hơn 32 byte). | Kiểm tra lại cấu hình ở [Mục 4.1](#41-cấu-hình-backend) và khởi động lại API. |
| Lỗi đăng nhập PostgreSQL (`28P01`) | Mật khẩu trong `ConnectionStrings:Default` khác mật khẩu đã khởi tạo trước đó trong volume Docker `pgdata` hoặc đụng PostgreSQL cài cục bộ trên cùng cổng `5432`. | Đặt đúng mật khẩu đã tạo hoặc tắt bớt một dịch vụ PostgreSQL đang chiếm cổng `5432`. |
| `docker compose up -d` báo `dockerDesktopLinuxEngine` | **Docker Desktop** chưa mở hoặc chưa khởi động xong. | Mở Docker Desktop, chờ *Engine running* rồi chạy lại. |
| Lỗi `Address already in use` ở cổng `5000`, `5173` hoặc `5432` | Tiến trình cũ đang chiếm cổng. | Đóng tiến trình đang chạy hoặc kiểm tra PID đang giữ cổng (trên PowerShell: `Get-NetTCPConnection -LocalPort 5000,5173,5432`). |
| Frontend mở được nhưng không tải được dữ liệu | Backend chưa chạy ở cổng `5000` hoặc `VITE_API_BASE_URL` sai. | Kiểm tra `http://localhost:5000/swagger` hoặc `/api/queue/display`; đảm bảo `VITE_API_BASE_URL` trống khi dùng proxy dev `localhost:5173`. |
| Quên mật khẩu / Kích hoạt báo `503` khi demo không có SMS | API đang chạy `Production` hoặc chưa bật `DevelopmentOtp:Enabled`. | Đảm bảo `ASPNETCORE_ENVIRONMENT=Development` và đặt `"DevelopmentOtp": { "Enabled": true }` trong `appsettings.Development.json`. |

### 7.3. Triển khai Cloud và Production

- Để đóng gói container Backend, sử dụng [backend/Dockerfile](backend/Dockerfile); phía Frontend cấu hình `VITE_API_BASE_URL` trỏ tới origin Backend.
- Khi vận hành **Production thực tế cho phòng khám**:
  1. Cấp toàn bộ khóa (`ConnectionStrings__Default`, `Jwt__Secret`, `IdentitySecurity__HmacKey`, Twilio/VNPAY/Viettel AI) qua Environment Variables hoặc Secret Manager của máy chủ.
  2. Đặt `ASPNETCORE_ENVIRONMENT=Production` và `Seed__DemoUsers=false`.
  3. Bật HTTPS, cấu hình `Cors__AllowedOrigins` và `ReverseProxy__TrustForwardedHeaders` đúng tên miền, sao lưu PostgreSQL (`pg_dump`) và thư mục ảnh định kỳ.
  4. Chỉ bật `VnpayPayment__Enabled=true` khi đã có thông tin merchant và endpoint IPN HTTPS hợp lệ.

---

## 8. Thông tin đồ án và giấy phép

- **Đề tài:** Xây dựng Hệ thống quản lý phòng khám nha khoa Hoàng Gia
- **Trường / Đơn vị:** Trường Đại học Thủ Dầu Một – Viện Công nghệ số
- **Ngành:** Công nghệ thông tin
- **Sinh viên thực hiện:** Nguyễn Ngô Vũ Hoàng Gia
- **MSSV:** `2224802010628` – **Lớp:** `D22CNTT02` – **Khóa:** `2022–2027`
- **Giảng viên hướng dẫn:** ThS. Ngô Thị Ngọc Dịu
- **Giấy phép:** Dự án phục vụ mục đích học tập và nghiên cứu khoa học.
