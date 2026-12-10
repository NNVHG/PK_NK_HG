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
2. [Kiến trúc và cấu trúc dự án](#2-kiến-trúc-và-cấu-trúc-dự-án)
3. [Yêu cầu môi trường và cấu hình ban đầu](#3-yêu-cầu-môi-trường-và-cấu-hình-ban-đầu)
4. [Hướng dẫn vận hành tách riêng từng thành phần](#4-hướng-dẫn-vận-hành-tách-riêng-từng-thành-phần)
5. [Chạy nhanh trên Windows Local bằng start-dev.ps1](#5-chạy-nhanh-trên-windows-local-bằng-start-devps1)
6. [Cơ sở dữ liệu demo, tài khoản thử nghiệm và luồng chính](#6-cơ-sở-dữ-liệu-demo-tài-khoản-thử-nghiệm-và-luồng-chính)
7. [Kiểm tra biên dịch, kiểm thử và xử lý sự cố](#7-kiểm-tra-biên-dịch-kiểm-thử-và-xử-lý-sự-cố)
8. [Triển khai Cloud và Production](#8-triển-khai-cloud-và-production)
9. [Thông tin đồ án và giấy phép](#9-thông-tin-đồ-án-và-giấy-phép)

---

## 1. Giới thiệu dự án

### 1.1. Bài toán và 4 mục tiêu trọng tâm

Hệ thống được xây dựng cho **Phòng khám Nha khoa Hoàng Gia** nhằm chuẩn hóa phối hợp giữa các bộ phận, thay thế sổ sách rời rạc và giảm sai sót chuyên môn:

1. **Phối hợp nhân sự theo vai trò:** Phân tách không gian làm việc và phân quyền RBAC trên API cho 5 vai trò: Quản trị viên (`ADMIN`), Lễ tân / Thu ngân (`RECEPTIONIST`), Nha sĩ (`DENTIST`), Phụ tá (`ASSISTANT`) và Bệnh nhân (`PATIENT`).
2. **Sơ đồ răng điện tử chuẩn FDI:** Hỗ trợ bộ răng người lớn (32 răng: `11–18`, `21–28`, `31–38`, `41–48`) và răng sữa trẻ em (20 răng: `51–55`, `61–65`, `71–75`, `81–85`) kèm 5 mặt răng (`M`, `D`, `B`, `L`, `O`), mô hình xem 3D và lưu lịch sử bệnh lý/dịch vụ qua từng đợt khám.
3. **An toàn trong điều trị lâm sàng:** Tự động hiển thị cảnh báo dị ứng thuốc, tiền sử bệnh nền (tim mạch, tiểu đường, rối loạn đông máu) và sinh hiệu ngay khi mở tiền khám/khám; hỗ trợ khóa/chốt hồ sơ sau khi kết thúc khám.
4. **Minh bạch tài chính và kho vật tư:** Tạo hóa đơn nháp từ dịch vụ và đơn thuốc, hỗ trợ thu một lần hoặc nhiều đợt theo tiến độ điều trị, cảnh báo tồn thuốc khi kê đơn và xác nhận tiêu hao vật tư thực tế theo ca khám.

### 1.2. Danh mục 12 phân hệ và 52 chức năng

| Mã phân hệ | Tên phân hệ | Số CN | Các chức năng chính |
|---|---|:---:|---|
| `MOD_AUTH` | Xác thực & phân quyền | 6 | Kích hoạt tài khoản qua OTP, đăng nhập JWT + RBAC, hồ sơ cá nhân & đổi mật khẩu, khôi phục mật khẩu (OTP), quản lý quyền vai trò, nhật ký thao tác (Audit Log). |
| `MOD_PAT` | Bệnh nhân & hồ sơ | 9 | Tạo hồ sơ (đối soát/quét QR CCCD và hộ chiếu, hỗ trợ trẻ `< 14` tuổi gắn giám hộ), tìm kiếm nhanh, kiểm tra trùng, tiền sử & dị ứng, sinh hiệu, cảnh báo an toàn, dòng thời gian điều trị, khóa hồ sơ, tạo đợt khám (`Visit`). |
| `MOD_APP` | Đặt lịch bệnh nhân | 2 | Đặt lịch trực tuyến công khai/portal vào thẳng Lịch Hẹn Chờ Đến (tự hủy quá 7 ngày chưa đến) và đặt lịch tại quầy (Lễ tân đặt hộ). |
| `MOD_CHK` | Tiếp đón & hàng đợi | 6 | Tiếp đón phân loại Đã có / Chưa có tài khoản (nhắc công nợ), hàng đợi chung tự chuyển ngày lúc `00:00`, gọi số & tự động gọi lại trên TV, bắt đầu/kết thúc hoặc hủy khám, lịch sử trạng thái, điều phối Nha sĩ/X-quang. |
| `MOD_FDI` | Sơ đồ răng FDI | 7 | Hiển thị sơ đồ 2D 32/20 răng và mô hình xem 3D, chọn răng/5 mặt răng, gán bệnh lý, chỉ định dịch vụ theo răng, cập nhật sau điều trị, lịch sử răng, ghi chú lâm sàng. |
| `MOD_IMG` | Hình ảnh hồ sơ | 2 | Tải ảnh X-quang/chụp trong miệng gắn với ca khám và răng; xem/thu phóng và so sánh Trước/Sau qua API kiểm tra quyền truy cập. |
| `MOD_RX` | Đơn thuốc | 4 | Kê đơn điện tử, kiểm tra và cảnh báo tồn thuốc, in đơn mẫu A5 ký tay kèm QR tra cứu, lịch sử đơn thuốc và phát thuốc theo điều kiện thanh toán. |
| `MOD_BIL` | Thanh toán & hóa đơn | 5 | Tạo hóa đơn từ dịch vụ và thuốc, giảm giá, thu một hoặc nhiều đợt (tiền mặt, VNPAY Sandbox/Production, chuyển khoản thủ công), in biên lai K80, điều chỉnh theo quyền. |
| `MOD_INV` | Kho & vật tư | 2 | Lập và xác nhận phiếu nhập vật tư/thuốc kèm cảnh báo tồn tối thiểu, xác nhận trừ kho vật tư thực tế theo ca khám. |
| `MOD_ASS` | Nghiệp vụ phụ tá | 1 | Trạng thái phòng điều trị (`ClinicRooms`) và phân công nhóm Nha sĩ–Phụ tá theo ngày. |
| `MOD_MST` | Danh mục hệ thống | 7 | Dịch vụ & bảng giá, bệnh lý/triệu chứng, Thuốc & Tồn kho gộp, vật tư & ngưỡng tồn, phòng điều trị, cấu hình hệ thống, tài khoản nhân viên. |
| `MOD_RPT` | Báo cáo & thống kê | 1 | Báo cáo doanh thu, khoản thu, hoàn tiền và công nợ theo kỳ hoặc phương thức. |

### 1.3. Phạm vi và hiện trạng kiểm chứng (`11/12/2026`)

- **Phạm vi loại trừ:** Chuỗi nhiều chi nhánh, Bảo hiểm Y tế (BHYT), chuẩn DICOM / AI phân tích ảnh, xếp ca trực nhân sự (`MOD_ROS`), nghiệp vụ cấp cứu/chen lịch ưu tiên.
- **Tích hợp bên ngoài:** SMS OTP (Twilio), Viettel AI Text-to-Speech và webhook ngân hàng phụ thuộc cấu hình môi trường. VNPAY Sandbox dùng cho `Development`; VNPAY Production tắt mặc định ([VNPAY_SANDBOX.md](VNPAY_SANDBOX.md), [VNPAY_THANH_TOAN_TRA_GOP.md](VNPAY_THANH_TOAN_TRA_GOP.md)).
- **Lược đồ cơ sở dữ liệu:** **14 migration** EF Core (mới nhất [AddVnpayPaymentAttempts](backend/src/Dental.Infrastructure/Migrations/20261206113147_AddVnpayPaymentAttempts.cs)), ánh xạ **28 bảng nghiệp vụ** (tổng **29 bảng** khi tính cả `__EFMigrationsHistory`).
- **Mốc kiểm chứng gần nhất (`main` tại `bf60d33`):**
  - Backend xUnit (`Dental.Tests`, `-c Release`): **2.461/2.461 đạt** (`0` lỗi, `0` bỏ qua).
  - Frontend build (`vue-tsc && vite build`): **516 modules**, `0` lỗi TypeScript/Vite.
  - Frontend Node test (`node --test`): **1.321/1.325 đạt** (`0` lỗi, `4` bỏ qua có sẵn).
  - Nghiệm thu VNPAY Production với merchant/IPN thật và kiểm thử trực tiếp trên hạ tầng Cloud tùy cấu hình từng môi trường triển khai.

---

## 2. Kiến trúc và cấu trúc dự án

### 2.1. Sơ đồ luồng chạy cục bộ

```text
[ Trình duyệt Web (Máy tính / Điện thoại) ]
                   │
                   ▼  HTTP (http://localhost:5173)
┌────────────────────────────────────────────────────────────┐
│ Frontend SPA: Vue 3.5 + TypeScript + Vite + Pinia          │
│ (Vite dev server tự proxy /api/* -> http://localhost:5000) │
└────────────────────────────────────────────────────────────┘
                   │
                   ▼  REST API + JWT Bearer (http://localhost:5000)
┌────────────────────────────────────────────────────────────┐
│ Backend Web API: ASP.NET Core 10.0 (Clean Architecture)    │
│  ├─ Dental.Api            (Controllers, Middleware, RBAC)  │
│  ├─ Dental.Application    (Features MOD_*, Validators)     │
│  ├─ Dental.Infrastructure (EF Core 10, Migrations, Seed)   │
│  └─ Dental.Domain         (Entities, Enums, Constants)     │
└────────────────────────────────────────────────────────────┘
                   │
                   ▼  TCP Port 5432 (Database: dental_clinic)
┌────────────────────────────────────────────────────────────┐
│ PostgreSQL 16 (Docker Compose hoặc cài trực tiếp local)    │
└────────────────────────────────────────────────────────────┘
```

### 2.2. Cấu trúc thư mục chính

```text
PK_NK_HG/
├── backend/
│   ├── DentalClinic.sln                  # Solution .NET 10 (4 project kiến trúc sạch)
│   ├── Dockerfile                        # Image chạy Backend khi triển khai container
│   └── src/
│       ├── Dental.Api/                   # Web API, JWT/RBAC, Swagger (/swagger)
│       ├── Dental.Application/           # Nghiệp vụ theo từng phân hệ MOD_*
│       ├── Dental.Domain/                # Entities, Enums, Constants
│       └── Dental.Infrastructure/        # EF Core DbContext, migrations, seeder, services
├── frontend/
│   ├── src/                              # Mã nguồn Vue 3 (views, components, stores, services, router)
│   ├── .env.example                      # Mẫu biến VITE_API_BASE_URL cho Frontend
│   ├── package.json                      # Thư viện & npm scripts (dev, build, preview, test)
│   └── vite.config.ts                    # Cấu hình cổng 5173 và proxy /api -> cổng 5000
├── docker-compose.yml                    # Container PostgreSQL 16 (container dental_db, cổng 5432)
├── render.yaml                           # Blueprint mẫu triển khai Backend trên Render
├── secrets.example.json                  # File mẫu cấu hình cục bộ (giá trị trống, an toàn trên Git)
├── start-dev.ps1                         # Script tiện ích chạy gộp toàn bộ trên Windows local
├── DEPLOY_CLOUD.md                       # Hướng dẫn triển khai demo trên Vercel + Render + Neon
├── VNPAY_SANDBOX.md                      # Hướng dẫn cấu hình VNPAY Sandbox (Development)
└── VNPAY_THANH_TOAN_TRA_GOP.md           # Hướng dẫn VNPAY Production & nghiên cứu trả góp
```

---

## 3. Yêu cầu môi trường và cấu hình ban đầu

### 3.1. Công cụ cần cài trước

| Công cụ | Phiên bản yêu cầu | Lệnh kiểm tra (PowerShell) | Ghi chú |
|---|---|---|---|
| **Git** | `>= 2.30` | `git --version` | Clone và cập nhật mã nguồn. |
| **.NET SDK** | **10.x** (khuyến nghị `10.0.404+`) | `dotnet --version` | Cần bản SDK (không chỉ Runtime) vì solution nhắm `net10.0`. |
| **Node.js & npm** | **Node.js 24 LTS** | `node -v` và `npm.cmd -v` | Cài từ [nodejs.org](https://nodejs.org/) (npm đi kèm). |
| **PostgreSQL** | **16.16** (Docker Compose hoặc cài trực tiếp) | `docker compose version` (nếu dùng Docker) | Với Docker, mở Docker Desktop và chờ *Engine running*. |
| **PowerShell** | `5.1+` hoặc `7+` *(chỉ cần khi dùng `.ps1`)* | `$PSVersionTable.PSVersion` | Dùng cho các lệnh PowerShell và script local. |

> Đảm bảo các cổng `5432` (PostgreSQL), `5000` (Backend API) và `5173` (Frontend Vite) còn trống trước khi khởi chạy.

### 3.2. Tải mã nguồn

```powershell
git clone https://github.com/NNVHG/PK_NK_HG.git
Set-Location PK_NK_HG
```

Nếu đã clone trước đó, cập nhật mã nguồn từ thư mục dự án:

```powershell
git pull
```

### 3.3. Cấu hình bí mật cục bộ (tùy chọn lưu chung trong `secrets.json`)

Khi chạy trên máy local, Git tự động bỏ qua `secrets.json`, `.env*` (trừ [frontend/.env.example](frontend/.env.example)), `appsettings.Development.json`, `appsettings.Local.json` và các tệp khóa `*.key`, `*.pem`, `*.pfx`. Tuyệt đối không đưa khóa thật, token hoặc mật khẩu lên Git.

Nếu muốn quản lý cấu hình local tập trung trong `secrets.json` (từ [secrets.example.json](secrets.example.json)):

```powershell
if (-not (Test-Path -LiteralPath .\secrets.json)) {
    Copy-Item -LiteralPath .\secrets.example.json -Destination .\secrets.json
}
notepad .\secrets.json
```

Bảng các trường cấu hình quan trọng:

| Trường (`secrets.json` / Biến môi trường) | Mục đích |
|---|---|
| `ConnectionStrings__Default` *(bắt buộc Backend)* | Chuỗi kết nối PostgreSQL, ví dụ `Host=localhost;Port=5432;Database=dental_clinic;Username=postgres;Password=<mat-khau-cuc-bo>`. |
| `POSTGRES_PASSWORD` *(khi dùng Docker)* | Mật khẩu container `dental_db`, phải khớp mật khẩu trong `ConnectionStrings__Default`. |
| `Jwt__Secret` *(bắt buộc Backend)* | Khóa ký JWT độc lập tối thiểu **32 byte**. |
| `IdentitySecurity__HmacKey` *(bắt buộc Backend)* | Khóa HMAC tối thiểu **32 byte** để băm/đối soát định danh CCCD/Hộ chiếu. Có thể thêm `IdentitySecurity__Keys__1`, `IdentitySecurity__Keys__2` và `IdentitySecurity__CurrentVersion` khi xoay khóa. |
| `Seed__DemoUsers`, `Seed__AdminPhone`, `Seed__AdminPassword`, `Seed__DemoPassword`, `Seed__PatientTestFixtures` | Cấu hình nạp dữ liệu mẫu và tài khoản thử nghiệm trên CSDL `Development`. |
| `PasswordRecovery__Sms__*`, `PatientActivation__Sms__*` | Tùy chọn Twilio SMS OTP. Khi chạy `Development` và chưa bật SMS, hệ thống tự hiển thị mã OTP 6 số trong popup demo. |
| `Payment__WebhookSecretKey`, `Payment__WebhookActorUserId` | Tùy chọn webhook ngân hàng (xác nhận chuyển khoản thủ công vẫn chạy độc lập). |
| `VnpaySandbox__*`, `VnpayPayment__*` | Tùy chọn VNPAY Sandbox (`Development`) hoặc Production ([VNPAY_SANDBOX.md](VNPAY_SANDBOX.md)). |
| `ViettelTts__Token`, `ViettelTts__Voice`, `ViettelTts__Speed` | Tùy chọn đọc tên gọi số trên màn hình TV (`/queue/display`) bằng Viettel AI TTS (nếu trống/lỗi vẫn phát chuông **Bing Bong** và hiển thị số). |

Lệnh PowerShell sinh nhanh `Jwt__Secret` và `IdentitySecurity__HmacKey` vào `secrets.json` (chỉ điền các khóa đang trống):

```powershell
$local = Get-Content -LiteralPath .\secrets.json -Raw -Encoding UTF8 | ConvertFrom-Json
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
try {
    foreach ($name in @('Jwt__Secret', 'IdentitySecurity__HmacKey')) {
        if ([string]::IsNullOrWhiteSpace($local.$name)) {
            $bytes = New-Object byte[] 48
            $rng.GetBytes($bytes)
            $local.$name = [Convert]::ToBase64String($bytes)
        }
    }
}
finally { $rng.Dispose() }
$local | ConvertTo-Json | Set-Content -LiteralPath .\secrets.json -Encoding UTF8
```

Kiểm tra tệp nhạy cảm không bị Git theo dõi trước khi commit:

```powershell
git check-ignore -v -- secrets.json
git diff --cached --name-only
```

---

## 4. Hướng dẫn vận hành tách riêng từng thành phần

Hệ thống gồm **3 thành phần chạy độc lập**: **Cơ sở dữ liệu PostgreSQL** → **Backend Web API** → **Frontend SPA**. Bạn có thể khởi chạy và kiểm soát từng thành phần riêng rẽ theo đúng thứ tự bên dưới.

### 4.1. Chạy Cơ sở dữ liệu PostgreSQL (cổng `5432`)

Chọn **một trong hai** cách sau:

#### Cách A: Dùng Docker Compose ([docker-compose.yml](docker-compose.yml))

1. Mở **Docker Desktop** và chờ trạng thái *Engine running*.
2. Từ thư mục gốc `PK_NK_HG`, đặt mật khẩu container (hoặc nạp từ `secrets.json`) rồi khởi động PostgreSQL:

```powershell
# Đặt biến môi trường thủ công (trùng với mật khẩu trong ConnectionStrings__Default)
$env:POSTGRES_PASSWORD = "<mat-khau-cuc-bo>"

# Khởi động container postgres (tên container: dental_db)
docker compose up -d postgres

# Kiểm tra PostgreSQL đã sẵn sàng nhận kết nối
docker exec dental_db pg_isready -U postgres -d dental_clinic
```

*(Nếu muốn lấy `POSTGRES_PASSWORD` từ `secrets.json` ở máy local, có thể chạy `.\start-dev.ps1 -LoadSecretsOnly Docker` trước lệnh `docker compose up -d postgres`.)*

Dừng container khi không sử dụng (giữ nguyên dữ liệu trong volume `pgdata`):

```powershell
docker compose stop postgres
```

#### Cách B: Dùng PostgreSQL 16 cài trực tiếp trên máy

1. Khởi động dịch vụ PostgreSQL cục bộ ở cổng `5432`.
2. Dùng `psql` hoặc pgAdmin tạo database trống tên `dental_clinic` (`CREATE DATABASE dental_clinic;`).
3. Điền đúng `Username`, `Password`, `Port` vào `ConnectionStrings__Default`.

---

### 4.2. Chạy Backend Web API (ASP.NET Core 10, cổng `5000`)

Mở một cửa sổ PowerShell riêng tại thư mục gốc `PK_NK_HG`:

**Bước 1 — Thiết lập biến môi trường cho Backend trong cửa sổ hiện tại:**

- *Cách chuẩn (không dùng script):*

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ConnectionStrings__Default = "Host=localhost;Port=5432;Database=dental_clinic;Username=postgres;Password=<mat-khau-cuc-bo>"
$env:Jwt__Secret = "<chuoi-bi-mat-toi-thieu-32-byte>"
$env:IdentitySecurity__HmacKey = "<chuoi-hmac-toi-thieu-32-byte>"
$env:Seed__DemoUsers = "true"
```

- *Hoặc nạp từ `secrets.json` (chỉ áp dụng máy local Windows):*

```powershell
# Nếu bị chặn chạy script trong phiên hiện tại, chạy trước: Set-ExecutionPolicy -Scope Process Bypass
.\start-dev.ps1 -LoadSecretsOnly Backend
```

**Bước 2 — Khôi phục gói NuGet và khởi chạy API:**

```powershell
dotnet restore backend/DentalClinic.sln
dotnet run --project backend/src/Dental.Api
```

Khi API khởi động sẽ tự động:
- Áp dụng toàn bộ EF Core migrations vào database đang kết nối.
- Nạp dữ liệu danh mục nền tảng và dữ liệu demo (nếu `ASPNETCORE_ENVIRONMENT=Development` và `Seed__DemoUsers=true`).
- Lắng nghe tại `http://localhost:5000` (theo `launchSettings.json`).

Kiểm tra API hoạt động:
- **Swagger UI** (chỉ bật ở `Development`): `http://localhost:5000/swagger`
- **Endpoint kiểm tra nhanh hàng đợi công khai:** `http://localhost:5000/api/queue/display`

Nhấn `Ctrl + C` tại cửa sổ API khi muốn dừng Backend.

---

### 4.3. Chạy Frontend SPA (Vue 3 + Vite, cổng `5173`)

Mở một cửa sổ PowerShell **khác** tại thư mục gốc `PK_NK_HG`:

**Bước 1 — Cài đặt package đúng phiên bản theo `package-lock.json`:**

```powershell
npm.cmd --prefix frontend ci
```

*(Các lần sau chỉ cần chạy lại `npm.cmd --prefix frontend ci` khi `frontend/package-lock.json` có thay đổi hoặc chưa có thư mục `frontend/node_modules`.)*

**Bước 2 — Kiểm tra địa chỉ Backend cho Frontend:**
- Khi chạy cùng Backend local ở `http://localhost:5000`, giữ `VITE_API_BASE_URL` trống (xem [frontend/.env.example](frontend/.env.example)); [frontend/vite.config.ts](frontend/vite.config.ts) sẽ tự chuyển tiếp mọi yêu cầu `/api/*` sang `http://localhost:5000`.
- Nếu cần trỏ sang một Backend URL khác, tạo tệp `frontend/.env.local` (Git tự bỏ qua) với nội dung `VITE_API_BASE_URL=http://<host>:<port>`.

**Bước 3 — Khởi chạy máy chủ phát triển Vite:**

```powershell
npm.cmd --prefix frontend run dev -- --strictPort
```

Truy cập giao diện web tại `http://localhost:5173`. Nhấn `Ctrl + C` để dừng Frontend.

*(Tùy chọn xem thử bản đóng gói production trên máy cục bộ)*:

```powershell
npm.cmd --prefix frontend run build
npm.cmd --prefix frontend run preview
```

---

## 5. Chạy nhanh trên Windows Local bằng `start-dev.ps1`

> **Phạm vi sử dụng:** Script [start-dev.ps1](start-dev.ps1) và tệp `secrets.json` **chỉ dùng cho môi trường phát triển cục bộ (local) trên Windows 10/11**. Không dùng script này cho môi trường Cloud hoặc Production.

Sau khi đã tạo và điền đầy đủ `secrets.json` (theo [mục 3.3](#33-cấu-hình-bí-mật-cục-bộ-tùy-chọn-lưu-chung-trong-secretsjson)), chạy tại thư mục gốc `PK_NK_HG`:

- **Chạy kèm Docker Desktop (tự khởi động container PostgreSQL `dental_db`, Backend và Frontend):**

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\start-dev.ps1
```

- **Chạy với PostgreSQL 16 đã cài và chạy sẵn ở `localhost:5432` (bỏ qua Docker):**

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\start-dev.ps1 -SkipDocker
```

- **Chỉ nạp biến môi trường từ `secrets.json` vào phiên PowerShell hiện tại (không tự mở dịch vụ):**

```powershell
.\start-dev.ps1 -LoadSecretsOnly Docker    # hoặc Backend | Frontend
```

**Script tự động thực hiện:**
1. Kiểm tra `.NET SDK 10.x` và `Node.js 24+` + `npm`.
2. Khôi phục gói NuGet cho `backend/DentalClinic.sln`.
3. Kiểm tra các trường bắt buộc trong `secrets.json` (`ConnectionStrings__Default`, `Jwt__Secret`, `IdentitySecurity__HmacKey`).
4. Khởi động `docker compose up -d postgres` và chờ `pg_isready` (hoặc kiểm tra TCP cổng `5432` nếu dùng `-SkipDocker`).
5. Đồng bộ `npm ci` trong `frontend` nếu `package-lock.json` chưa cài hoặc có thay đổi.
6. Mở hai cửa sổ PowerShell riêng cho Backend (`http://localhost:5000`) và Frontend (`http://localhost:5173`), chờ Swagger và Vite sẵn sàng.

Để dừng ứng dụng, đóng hai cửa sổ Backend và Frontend vừa mở (PostgreSQL tiếp tục chạy nền cho lần dùng sau).

---

## 6. Cơ sở dữ liệu demo, tài khoản thử nghiệm và luồng chính

### 6.1. Dữ liệu nền và quản lý CSDL

- Tên CSDL mặc định là `dental_clinic`. Khi chạy ở `Development` với `Seed__DemoUsers=true` trên CSDL trống, API tự nạp dữ liệu danh mục và các tài khoản mẫu dưới đây. Có thể tùy biến bằng `Seed__AdminPhone`, `Seed__AdminPassword`, `Seed__DemoPassword` và `Seed__PatientTestFixtures`.
- **Nâng cấp CSDL đang có dữ liệu:** dừng API, sao lưu bằng `pg_dump` hoặc pgAdmin trước khi khởi động lại API để chạy migration.
- **Tạo CSDL demo sạch riêng:** tạo database trống mới trên PostgreSQL (ví dụ `dental_demo_local`), đổi `Database=...` trong `ConnectionStrings__Default` rồi khởi động lại API.

### 6.2. Bảng tài khoản thử nghiệm 5 vai trò (`Development`)

Đăng nhập tại `http://localhost:5173/login` với tùy chọn mặc định **`SĐT / CCCD`**:

| Vai trò | Mã vai trò | Tài khoản đăng nhập (SĐT / CCCD) | Mật khẩu mặc định | Chức năng trải nghiệm chính |
|---|---|---|---|---|
| **Quản trị viên** | `ADMIN` | `0900000001` | `AdminPassword@123` | Quản lý danh mục, nhân sự, cấu hình phòng, kho, doanh thu và Audit Log. |
| **Lễ tân / Thu ngân** | `RECEPTIONIST` | `0900000002` | `DemoPassword@123` | Tiếp đón từ Lịch Hẹn Chờ Đến, đặt lịch tại quầy, quét QR CCCD, hàng đợi, thu tiền và phát thuốc. |
| **Nha sĩ** | `DENTIST` | `0900000003` | `DemoPassword@123` | Chọn phòng, gọi số/vào khám, xem cảnh báo an toàn, cập nhật sơ đồ răng FDI, kê đơn và chốt hồ sơ. |
| **Phụ tá** | `ASSISTANT` | `0900000004` | `DemoPassword@123` | Chọn Nha sĩ hỗ trợ, gọi số, đo sinh hiệu, tải ảnh, xác nhận nhập kho và tiêu hao vật tư theo ca. |
| **Bệnh nhân** | `PATIENT` | `074088001234` *(CCCD mẫu)* | `DemoPassword@123` | Xem Tổng quan (`/patient/dashboard`), lịch sử khám, chi tiết/in A5 đơn thuốc, ảnh Trước/Sau, hóa đơn và đặt lịch. |
| **Bệnh nhân là người giám hộ** | `PATIENT` | `074088005678` *(CCCD mẫu)* | `DemoPassword@123` | Đặt lịch và xem hồ sơ trẻ em đã liên kết giám hộ hợp lệ. |

Tài khoản mẫu bổ sung: Lễ tân 2 `0900000012`, Nha sĩ 2 `0900000013`, Phụ tá 2 `0900000014` và Bệnh nhân 3 `074082009012` (dùng cùng mật khẩu demo hoặc `Seed__DemoPassword`). Không sử dụng hoặc commit CCCD thật của cá nhân vào mã nguồn, URL hay log.

### 6.3. Luồng demo chính và OTP Demo

1. **Đặt lịch & tiếp đón:** Khách công khai hoặc `PATIENT` đặt lịch theo **Buổi sáng** (`08:00–12:00`) / **Buổi chiều** (`13:30–20:00`) → vào thẳng **Lịch Hẹn Chờ Đến** (tự hủy sau 7 ngày nếu không đến). Lễ tân đối soát CCCD/hộ chiếu hoặc quét QR để cấp số chờ (trẻ dưới 14 tuổi không nhập CCCD trẻ và liên kết giám hộ sau xác minh tại quầy).
2. **Khám lâm sàng & TV hàng đợi:** Nha sĩ chọn phòng điều trị hôm nay (Phụ tá chọn Nha sĩ hỗ trợ hoặc làm việc độc lập). Khi Nha sĩ nhấn **Gọi số** hoặc nhấn **Vào khám ngay →** ở lượt đang mời (`Calling`) lúc đồng hồ TV hết đếm ngược, hệ thống gọi lên màn hình TV (`/queue/display`). Trong lúc khám có thể cập nhật FDI 2D, tải ảnh, kê đơn, hoàn tất khám hoặc **Hủy khám** có lý do.
3. **Thanh toán & phát thuốc:** Thu ngân thu 1 lần hoặc nhiều đợt bằng Tiền mặt hoặc VNPAY tại `/management/invoices`, sau đó bàn giao đơn thuốc tại `/management/medicine-dispensing`.
4. **OTP Demo (`Development`):** Khi chưa cấu hình Twilio SMS, thao tác **Quên mật khẩu** (`/forgot-password`) và **Kích hoạt tài khoản** (`/activate-account`) trả kèm `developmentCode` để popup **`Chưa thể gửi mã OTP`** hiển thị mã 6 chữ số cho người dùng nhập tay demo. Trên `Production` chưa cấu hình SMS sẽ chặn `503`.

---

## 7. Kiểm tra biên dịch, kiểm thử và xử lý sự cố

### 7.1. Kiểm tra biên dịch (chạy tại thư mục gốc `PK_NK_HG`)

```powershell
# Kiểm tra biên dịch 4 project Backend (.NET 10)
dotnet build backend/DentalClinic.sln -c Debug

# Kiểm tra kiểu TypeScript và đóng gói Frontend (Vite build)
npm.cmd --prefix frontend run build
```

*(Nếu Backend đang chạy ở chế độ `Debug` và giữ khóa DLL trong `bin/Debug`, dùng `dotnet build backend/src/Dental.Api/Dental.Api.csproj -c Release` để kiểm tra biên dịch.)*

Nếu checkout local của bạn có sẵn các thư mục kiểm thử nội bộ (`backend/tests` và `frontend/tests`), chạy:

```powershell
# Backend unit tests
dotnet test backend/tests/Dental.Tests/Dental.Tests.csproj -c Release -m:1 -nr:false --verbosity minimal

# Frontend Node tests
npm.cmd --prefix frontend test
```

### 7.2. Xử lý sự cố thường gặp

| Triệu chứng / Lỗi | Nguyên nhân | Cách khắc phục |
|---|---|---|
| PowerShell báo `running scripts is disabled on this system` | Chính sách `ExecutionPolicy` mặc định của Windows chặn `.ps1`. | Chạy bằng `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\start-dev.ps1` hoặc chạy `Set-ExecutionPolicy -Scope Process Bypass` trước khi gọi `-LoadSecretsOnly`. |
| API báo thiếu `Jwt__Secret`, `IdentitySecurity__HmacKey` hoặc lỗi xác thực PostgreSQL | Chưa nạp biến môi trường / thiếu trường trong `secrets.json`, hoặc mật khẩu không khớp với volume `pgdata` cũ. | Kiểm tra đủ các trường ở [mục 3.3](#33-cấu-hình-bí-mật-cục-bộ-tùy-chọn-lưu-chung-trong-secretsjson) và khởi động lại cửa sổ API. |
| `docker compose up -d` báo `dockerDesktopLinuxEngine` | **Docker Desktop** chưa mở hoặc chưa khởi động xong. | Mở Docker Desktop, chờ trạng thái *Engine running* rồi chạy lại. |
| Lỗi `Address already in use` ở cổng `5000`, `5173` hoặc `5432` | Tiến trình cũ đang chiếm cổng. | Đóng cửa sổ dịch vụ cũ hoặc kiểm tra PID bằng `Get-NetTCPConnection -LocalPort 5000,5173,5432`. |
| Giao diện mở được nhưng API không phản hồi | Backend chưa chạy ở `http://localhost:5000` hoặc `VITE_API_BASE_URL` sai. | Kiểm tra cửa sổ API và mở `http://localhost:5000/swagger`; đảm bảo `VITE_API_BASE_URL` trống khi chạy proxy dev local. |
| Quên mật khẩu / Kích hoạt báo `503` khi demo không có Twilio | API đang chạy `ASPNETCORE_ENVIRONMENT=Production`. | Trên môi trường demo không có SMS thật, đặt `ASPNETCORE_ENVIRONMENT=Development` để popup OTP Demo hiển thị mã 6 số. |

---

## 8. Triển khai Cloud và Production

- Để triển khai bản **Demo đồ án lên Cloud miễn phí** với **Vercel (Frontend) + Render Docker ([backend/Dockerfile](backend/Dockerfile) / [render.yaml](render.yaml)) + Neon PostgreSQL 16**, xem chi tiết tại [DEPLOY_CLOUD.md](DEPLOY_CLOUD.md).
- Khi vận hành **Production thực tế cho phòng khám**:
  1. Không sử dụng `secrets.json` và `start-dev.ps1`; cấp toàn bộ khóa (`ConnectionStrings__Default`, `Jwt__Secret`, `IdentitySecurity__HmacKey`, khóa Twilio/VNPAY/Viettel AI) qua Environment Variables hoặc Secret Manager của hạ tầng triển khai.
  2. Đặt `ASPNETCORE_ENVIRONMENT=Production` và `Seed:DemoUsers=false`.
  3. Bật HTTPS, cấu hình CORS và `ReverseProxy__TrustForwardedHeaders` đúng tên miền triển khai, sao lưu PostgreSQL (`pg_dump`) và thư mục ảnh định kỳ.
  4. Chỉ bật `VnpayPayment__*` khi đã có thông tin merchant và endpoint IPN HTTPS hợp lệ ([VNPAY_THANH_TOAN_TRA_GOP.md](VNPAY_THANH_TOAN_TRA_GOP.md)).

---

## 9. Thông tin đồ án và giấy phép

- **Đề tài:** Xây dựng Hệ thống quản lý phòng khám nha khoa Hoàng Gia
- **Trường / Đơn vị:** Trường Đại học Thủ Dầu Một – Viện Công nghệ số
- **Ngành:** Công nghệ thông tin
- **Sinh viên thực hiện:** Nguyễn Ngô Vũ Hoàng Gia
- **MSSV:** `2224802010628` – **Lớp:** `D22CNTT02` – **Khóa:** `2022–2027`
- **Giảng viên hướng dẫn:** ThS. Ngô Thị Ngọc Dịu
- **Giấy phép:** Dự án phục vụ mục đích học tập và nghiên cứu khoa học.
