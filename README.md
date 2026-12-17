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
3. [Yêu cầu phần mềm và tải mã nguồn](#3-yêu-cầu-phần-mềm-và-tải-mã-nguồn)
4. [Hướng dẫn cài đặt và khởi chạy từng thành phần](#4-hướng-dẫn-cài-đặt-và-khởi-chạy-từng-thành-phần)
5. [Tài khoản thử nghiệm và luồng sử dụng chính](#5-tài-khoản-thử-nghiệm-và-luồng-sử-dụng-chính)
6. [Kiểm tra biên dịch và xử lý sự cố](#6-kiểm-tra-biên-dịch-và-xử-lý-sự-cố)
7. [Triển khai Cloud và Production](#7-triển-khai-cloud-và-production)
8. [Thông tin đồ án và giấy phép](#8-thông-tin-đồ-án-và-giấy-phép)

---

## 1. Giới thiệu dự án

### 1.1. Bài toán và 4 mục tiêu trọng tâm

Hệ thống được xây dựng cho **Phòng khám Nha khoa Hoàng Gia** nhằm chuẩn hóa phối hợp giữa các bộ phận, thay thế sổ sách rời rạc và giảm sai sót chuyên môn:

1. **Phối hợp nhân sự theo vai trò:** Phân tách không gian làm việc và phân quyền RBAC trên API cho 5 vai trò: Quản trị viên (`ADMIN`), Lễ tân / Thu ngân (`RECEPTIONIST`), Nha sĩ (`DENTIST`), Phụ tá (`ASSISTANT`) và Bệnh nhân (`PATIENT`).
2. **Sơ đồ răng điện tử chuẩn FDI:** Hỗ trợ bộ răng người lớn (32 răng: `11–18`, `21–28`, `31–38`, `41–48`) và răng sữa trẻ em (20 răng: `51–55`, `61–65`, `71–75`, `81–85`) kèm 5 mặt răng (`M`, `D`, `B`, `L`, `O`), mô hình xem 3D và lưu lịch sử bệnh lý/dịch vụ qua từng đợt khám.
3. **An toàn trong điều trị lâm sàng:** Tự động hiển thị cảnh báo dị ứng thuốc, tiền sử bệnh nền (tim mạch, tiểu đường, rối loạn đông máu) và sinh hiệu ngay khi mở tiền khám/khám; hỗ trợ khóa/chốt hồ sơ sau khi kết thúc khám.
4. **Minh bạch tài chính và kho vật tư:** Tạo hóa đơn nháp từ dịch vụ và đơn thuốc, thu toàn bộ số còn nợ hoặc thử trả góp qua thẻ tín dụng VNPAY, cảnh báo tồn thuốc khi kê đơn và xác nhận tiêu hao vật tư thực tế theo ca khám.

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
| `MOD_BIL` | Thanh toán & hóa đơn | 5 | Tạo hóa đơn từ dịch vụ và thuốc, giảm giá, thu toàn bộ số còn nợ bằng tiền mặt hoặc VNPAY PAY, đối soát chuyển khoản, thử trả góp thẻ qua VNPAY Installment Sandbox và in biên lai K80. |
| `MOD_INV` | Kho & vật tư | 2 | Lập và xác nhận phiếu nhập vật tư/thuốc kèm cảnh báo tồn tối thiểu, xác nhận trừ kho vật tư thực tế theo ca khám. |
| `MOD_ASS` | Nghiệp vụ phụ tá | 1 | Trạng thái phòng điều trị (`ClinicRooms`) và phân công nhóm Nha sĩ–Phụ tá theo ngày. |
| `MOD_MST` | Danh mục hệ thống | 7 | Dịch vụ & bảng giá, bệnh lý/triệu chứng, Thuốc & Tồn kho gộp, vật tư & ngưỡng tồn, phòng điều trị, cấu hình hệ thống, tài khoản nhân viên. |
| `MOD_RPT` | Báo cáo & thống kê | 1 | Báo cáo doanh thu, khoản thu, hoàn tiền và công nợ theo kỳ hoặc phương thức. |

### 1.3. Phạm vi hệ thống và lược đồ dữ liệu

- **Phạm vi loại trừ:** Chuỗi nhiều chi nhánh, Bảo hiểm Y tế (BHYT), chuẩn DICOM / AI phân tích ảnh, xếp ca trực nhân sự (`MOD_ROS`), nghiệp vụ cấp cứu/chen lịch ưu tiên.
- **Tích hợp bên ngoài:** SMS OTP (Twilio), Viettel AI Text-to-Speech và webhook ngân hàng phụ thuộc cấu hình môi trường. VNPAY Sandbox dùng cho `Development`; VNPAY Production tắt mặc định ([VNPAY_SANDBOX.md](VNPAY_SANDBOX.md), [VNPAY_THANH_TOAN_TRA_GOP.md](VNPAY_THANH_TOAN_TRA_GOP.md)).
- **Lược đồ cơ sở dữ liệu:** **14 migration** EF Core (mới nhất [AddVnpayPaymentAttempts](backend/src/Dental.Infrastructure/Migrations/20261206113147_AddVnpayPaymentAttempts.cs)), ánh xạ **28 bảng nghiệp vụ** (tổng **29 bảng** khi tính cả `__EFMigrationsHistory`).

---

## 2. Kiến trúc và cấu trúc mã nguồn

### 2.1. Sơ đồ giao tiếp giữa các thành phần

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
│ Cơ sở dữ liệu: PostgreSQL 16 (Docker hoặc cài trực tiếp)   │
└────────────────────────────────────────────────────────────┘
```

### 2.2. Cấu trúc thư mục chính

```text
PK_NK_HG/
├── backend/
│   ├── DentalClinic.sln                  # Solution .NET 10 (4 project Clean Architecture)
│   ├── Dockerfile                        # Image build/run Backend khi triển khai container
│   └── src/
│       ├── Dental.Api/                   # Web API, JWT/RBAC, Swagger (/swagger)
│       ├── Dental.Application/           # Nghiệp vụ theo từng phân hệ MOD_*
│       ├── Dental.Domain/                # Entities, Enums, Constants
│       └── Dental.Infrastructure/        # EF Core DbContext, migrations, seeder, services
├── frontend/
│   ├── src/                              # Mã nguồn Vue 3 (views, components, stores, services, router)
│   ├── public/                           # Tài nguyên tĩnh (favicon, logo SVG)
│   ├── .env.example                      # Mẫu biến VITE_API_BASE_URL cho Frontend
│   ├── package.json                      # Thư viện & npm scripts (dev, build, preview)
│   └── vite.config.ts                    # Cấu hình cổng 5173 và proxy /api -> cổng 5000
├── docker-compose.yml                    # Container PostgreSQL 16 (container dental_db, cổng 5432)
├── render.yaml                           # Blueprint mẫu triển khai Backend trên Render
├── DEPLOY_CLOUD.md                       # Hướng dẫn triển khai demo trên Vercel + Render + Neon
├── VNPAY_SANDBOX.md                      # Hướng dẫn cấu hình VNPAY Sandbox (Development)
└── VNPAY_THANH_TOAN_TRA_GOP.md           # Hướng dẫn VNPAY Production & nghiên cứu trả góp
```

---

## 3. Yêu cầu phần mềm và tải mã nguồn

### 3.1. Công cụ cần cài trước

| Công cụ | Phiên bản yêu cầu | Lệnh kiểm tra | Ghi chú |
|---|---|---|---|
| **Git** | `>= 2.30` | `git --version` | Clone và cập nhật mã nguồn. |
| **.NET SDK** | **10.x** (khuyến nghị `10.0.404+`) | `dotnet --version` | Cần bản SDK (không chỉ Runtime) vì dự án nhắm `net10.0`. |
| **Node.js & npm** | **Node.js 24 LTS** | `node -v` và `npm -v` | Trên PowerShell Windows có thể dùng `npm.cmd -v`. |
| **PostgreSQL** | **16.16** (Docker Compose hoặc cài trực tiếp) | `docker compose version` | Nếu dùng Docker, mở Docker Desktop và chờ *Engine running*. |

> Đảm bảo các cổng `5432` (PostgreSQL), `5000` (Backend API) và `5173` (Frontend Vite) còn trống trước khi khởi chạy.

### 3.2. Tải mã nguồn về máy

```bash
git clone https://github.com/NNVHG/PK_NK_HG.git
cd PK_NK_HG
```

*(Nếu dùng Windows PowerShell, lệnh chuyển thư mục là `Set-Location PK_NK_HG`. Để cập nhật bản mới nhất sau này, chạy `git pull` tại thư mục dự án.)*

---

## 4. Hướng dẫn cài đặt và khởi chạy từng thành phần

Hệ thống gồm **3 thành phần cài đặt và chạy trong 3 cửa sổ terminal riêng**, theo đúng thứ tự: **1. PostgreSQL** → **2. Backend API** → **3. Frontend Web**. Các bước dưới đây không cần script khởi chạy gộp.

#### Chuẩn bị cấu hình cục bộ

Từ thư mục gốc, tạo `secrets.json` lần đầu nếu chưa có rồi điền cấu hình theo mẫu. `secrets.json` bị `.gitignore` bỏ qua; không đưa file này lên Git.

```powershell
if (-not (Test-Path .\secrets.json)) { Copy-Item .\secrets.example.json .\secrets.json }
notepad .\secrets.json
```

Điền `ConnectionStrings__Default`, `Jwt__Secret` và `IdentitySecurity__HmacKey`; hai khóa cần tối thiểu 32 byte. Với database mới do Compose tạo, dùng database `dental_clinic`. Nếu dùng database mẫu đã có, đặt connection string tới đúng database đó. API tự áp dụng EF migrations khi khởi động, vì vậy chỉ trỏ tới database Development.

### 4.1. Bước 1: Cài đặt và chạy Cơ sở dữ liệu PostgreSQL (cổng `5432`)

Chọn **một trong hai** cách dưới đây:

#### Cách A: Dùng Docker Compose ([docker-compose.yml](docker-compose.yml))

Từ thư mục gốc `PK_NK_HG`, nạp riêng mật khẩu Docker từ `secrets.json` vào phiên PowerShell này rồi khởi chạy PostgreSQL:

- **Trên Windows PowerShell:**
```powershell
$config = Get-Content .\secrets.json -Raw | ConvertFrom-Json
if ([string]::IsNullOrWhiteSpace($config.POSTGRES_PASSWORD)) { throw 'Thiếu POSTGRES_PASSWORD trong secrets.json' }
$env:POSTGRES_PASSWORD = [string]$config.POSTGRES_PASSWORD
docker compose up -d postgres
Remove-Item Env:POSTGRES_PASSWORD
Remove-Variable config
docker exec dental_db pg_isready -U postgres -d dental_clinic
```

Giữ mật khẩu Docker trùng với mật khẩu của PostgreSQL đã khởi tạo trong volume. Lệnh `pg_isready` kiểm tra database mặc định của container; connection string của Backend vẫn phải trỏ tới một database đang tồn tại trong cùng PostgreSQL.

- **Trên Linux / macOS (Bash):**
```bash
export POSTGRES_PASSWORD="<mat-khau-postgres>"
docker compose up -d postgres
docker exec dental_db pg_isready -U postgres -d dental_clinic
```

Dừng container khi không sử dụng (dữ liệu được giữ lại trong volume `pgdata`):

```bash
docker compose stop postgres
```

#### Cách B: Dùng PostgreSQL 16 cài trực tiếp trên máy

1. Khởi động dịch vụ PostgreSQL ở cổng `5432`.
2. Tạo database trống tên `dental_clinic` bằng pgAdmin hoặc `psql`:
   ```sql
   CREATE DATABASE dental_clinic;
   ```

---

### 4.2. Bước 2: Cài đặt và chạy Backend Web API (.NET 10, cổng `5000`)

#### 1. Chuẩn bị biến môi trường cấu hình

Backend đọc cấu hình từ [appsettings.json](backend/src/Dental.Api/appsettings.json), tệp `backend/src/Dental.Api/appsettings.Development.json` *(tùy chọn tự tạo trên máy, đã nằm trong `.gitignore`)* hoặc từ biến môi trường. Trên Windows, có thể nạp các giá trị không rỗng từ `secrets.json` vào đúng cửa sổ Backend như lệnh bên dưới.

| Biến môi trường | Bắt buộc | Mô tả |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | Có | Đặt `Development` khi cài thử/demo (bật Swagger và OTP Demo khi chưa cấu hình SMS); đặt `Production` khi vận hành thật. |
| `ConnectionStrings__Default` | Có | Chuỗi kết nối PostgreSQL, ví dụ `Host=localhost;Port=5432;Database=dental_clinic;Username=postgres;Password=<mat-khau-postgres>`. |
| `Jwt__Secret` | Có | Chuỗi khóa ký JWT độc lập tối thiểu **32 byte**. |
| `IdentitySecurity__HmacKey` | Có | Chuỗi khóa HMAC tối thiểu **32 byte** để băm/đối soát CCCD và Hộ chiếu (có thể dùng thêm `IdentitySecurity__Keys__1` + `IdentitySecurity__CurrentVersion`). |
| `Seed__DemoUsers` | Tùy chọn | Đặt `true` trong `Development` để API tự tạo tài khoản mẫu và dữ liệu demo ở lần chạy đầu trên CSDL trống. |
| `Seed__AdminPhone`, `Seed__AdminPassword`, `Seed__DemoPassword` | Tùy chọn | Ghi đè SĐT/mật khẩu Admin ban đầu và mật khẩu nhóm tài khoản demo khi khởi tạo CSDL mới. |
| `PasswordRecovery__Sms__*`, `PatientActivation__Sms__*` | Tùy chọn | Cấu hình Twilio SMS (`Enabled`, `AccountSid`, `AuthToken`, `From`). |
| `DevelopmentOtp__Enabled` | Mặc định `false` | Chỉ bật trong `secrets.json` cục bộ để demo OTP trên dữ liệu mẫu, khi API chạy Development qua loopback và chưa cấu hình SMS cho luồng đang thử. |
| `VnpaySandbox__*`, `VnpayPayment__*` | Tùy chọn | Cấu hình VNPAY Sandbox / Production ([VNPAY_SANDBOX.md](VNPAY_SANDBOX.md), [VNPAY_THANH_TOAN_TRA_GOP.md](VNPAY_THANH_TOAN_TRA_GOP.md)). |
| `VnpayInstallment__Enabled` | Mặc định `false` | Bật đối soát giao dịch QR trả góp tại quầy sau khi Merchant View của phòng khám được cấp quyền. [Quy trình trả góp](VNPAY_THANH_TOAN_TRA_GOP.md#trả-góp-qua-thẻ-tại-quầy). |
| `VnpayInstallmentSandbox__Enabled` | Mặc định `false` | Bật thử nghiệm API Installment trực tiếp trong Development với bộ thông tin riêng do VNPAY cấp. [Cấu hình Installment Sandbox](VNPAY_THANH_TOAN_TRA_GOP.md#tích-hợp-api-installment-sandbox). |
| `Payment__WebhookSecretKey`, `Payment__WebhookActorUserId` | Tùy chọn | Cấu hình webhook ngân hàng (xác nhận chuyển khoản thủ công qua API hoạt động độc lập). |
| `ViettelTts__Token`, `ViettelTts__Voice`, `ViettelTts__Speed` | Tùy chọn | Đọc tên gọi số trên màn hình TV (`/queue/display`) bằng Viettel AI TTS (nếu bỏ trống vẫn phát chuông và hiển thị số). |

> Có thể tạo nhanh chuỗi ngẫu nhiên 48 byte cho `Jwt__Secret` và `IdentitySecurity__HmacKey` bằng `openssl rand -base64 48` (hoặc trên PowerShell: `$b = New-Object byte[] 48; $r = [Security.Cryptography.RandomNumberGenerator]::Create(); try { $r.GetBytes($b) } finally { $r.Dispose() }; [Convert]::ToBase64String($b)`). Tuyệt đối không đưa các khóa này lên Git.

#### 2. Khôi phục gói NuGet và khởi chạy API

Mở cửa sổ terminal riêng tại thư mục gốc `PK_NK_HG`:

- **Trên Windows PowerShell:**
```powershell
$config = Get-Content .\secrets.json -Raw | ConvertFrom-Json
$config.PSObject.Properties |
  Where-Object { $_.Name -ne 'POSTGRES_PASSWORD' -and $null -ne $_.Value -and -not [string]::IsNullOrWhiteSpace([string]$_.Value) } |
  ForEach-Object { [Environment]::SetEnvironmentVariable($_.Name, [string]$_.Value, 'Process') }
Remove-Variable config
$env:ASPNETCORE_ENVIRONMENT = "Development"

dotnet restore backend/DentalClinic.sln
dotnet run --project backend/src/Dental.Api
```

Các biến chỉ được đặt trong cửa sổ Backend hiện tại; `POSTGRES_PASSWORD` không được nạp vào tiến trình API. Đóng cửa sổ này sau khi dừng API để xóa cấu hình khỏi phiên PowerShell.

- **Trên Linux / macOS (Bash):**
```bash
export ASPNETCORE_ENVIRONMENT="Development"
export ConnectionStrings__Default="Host=localhost;Port=5432;Database=dental_clinic;Username=postgres;Password=<mat-khau-postgres>"
export Jwt__Secret="<khoa-jwt-toi-thieu-32-byte>"
export IdentitySecurity__HmacKey="<khoa-hmac-toi-thieu-32-byte>"
export Seed__DemoUsers="true"

dotnet restore backend/DentalClinic.sln
dotnet run --project backend/src/Dental.Api
```

Khi khởi chạy thành công, Backend sẽ:
1. Tự động áp dụng toàn bộ EF Core migrations vào database `dental_clinic`.
2. Tự động nạp dữ liệu danh mục và dữ liệu mẫu (khi `ASPNETCORE_ENVIRONMENT=Development` và `Seed__DemoUsers=true`).
3. Lắng nghe tại `http://localhost:5000` (theo [launchSettings.json](backend/src/Dental.Api/Properties/launchSettings.json)).

Kiểm tra nhanh API:
- **Swagger UI** *(chỉ bật ở `Development`)*: `http://localhost:5000/swagger`
- **API hàng đợi công khai:** `http://localhost:5000/api/queue/display`

---

### 4.3. Bước 3: Cài đặt và chạy Frontend Web SPA (Vue 3 + Vite, cổng `5173`)

Mở một cửa sổ terminal **mới** tại thư mục gốc `PK_NK_HG`:

1. **Cài đặt thư viện Frontend theo lock file:**
```bash
npm --prefix frontend ci
```
*(Trên Windows PowerShell có thể chạy `npm.cmd --prefix frontend ci`.)*

2. **Kiểm tra cấu hình kết nối Backend:**
- Khi chạy cùng Backend ở `http://localhost:5000`, để trống `VITE_API_BASE_URL` (xem [frontend/.env.example](frontend/.env.example)); [frontend/vite.config.ts](frontend/vite.config.ts) tự động proxy `/api/*` sang `http://localhost:5000`.
- Nếu cần trỏ sang Backend ở địa chỉ khác, tạo tệp `frontend/.env.local` *(tự động bỏ qua bởi `.gitignore`)* và điền `VITE_API_BASE_URL=http://<host>:<port>`.

3. **Khởi chạy máy chủ phát triển Vite:**
```bash
npm --prefix frontend run dev -- --strictPort
```
*(Trên Windows PowerShell: `npm.cmd --prefix frontend run dev -- --strictPort`.)*

Truy cập ứng dụng tại **`http://localhost:5173`**.

*(Tùy chọn đóng gói và xem thử bản build tĩnh)*:
```bash
npm --prefix frontend run build
npm --prefix frontend run preview
```

---

## 5. Tài khoản thử nghiệm và luồng sử dụng chính

### 5.1. Tài khoản demo mặc định (`Development` + `Seed__DemoUsers=true`)

Mở `http://localhost:5173/login`, giữ tùy chọn mặc định **`SĐT / CCCD`**:

| Vai trò | Mã vai trò | Tài khoản đăng nhập (SĐT / CCCD) | Mật khẩu mặc định | Chức năng trải nghiệm chính |
|---|---|---|---|---|
| **Quản trị viên** | `ADMIN` | `0900000001` | `AdminPassword@123` | Quản lý danh mục, nhân sự, cấu hình phòng, kho, doanh thu và Audit Log. |
| **Lễ tân / Thu ngân** | `RECEPTIONIST` | `0900000002` | `DemoPassword@123` | Tiếp đón từ Lịch Hẹn Chờ Đến, đặt lịch tại quầy, quét QR CCCD, hàng đợi, thu tiền và phát thuốc. |
| **Nha sĩ** | `DENTIST` | `0900000003` | `DemoPassword@123` | Chọn phòng, gọi số/vào khám, xem cảnh báo an toàn, cập nhật sơ đồ răng FDI, kê đơn và chốt hồ sơ. |
| **Phụ tá** | `ASSISTANT` | `0900000004` | `DemoPassword@123` | Chọn Nha sĩ hỗ trợ, gọi số, đo sinh hiệu, tải ảnh, xác nhận nhập kho và tiêu hao vật tư theo ca. |
| **Bệnh nhân** | `PATIENT` | `074088001234` *(CCCD mẫu)* | `DemoPassword@123` | Xem Tổng quan (`/patient/dashboard`), lịch sử khám, chi tiết/in A5 đơn thuốc, ảnh Trước/Sau, hóa đơn và đặt lịch. |
| **Bệnh nhân là người giám hộ** | `PATIENT` | `074088005678` *(CCCD mẫu)* | `DemoPassword@123` | Đặt lịch và xem hồ sơ trẻ em đã liên kết giám hộ hợp lệ. |

Tài khoản mẫu bổ sung: Lễ tân 2 `0900000012`, Nha sĩ 2 `0900000013`, Phụ tá 2 `0900000014` và Bệnh nhân 3 `074082009012` (dùng cùng mật khẩu demo hoặc `Seed__DemoPassword`). Chỉ dùng dữ liệu CCCD/QR mẫu tổng hợp; không đưa dữ liệu định danh thật lên Git hoặc log.

### 5.2. Luồng vận hành cơ bản

1. **Đặt lịch & tiếp đón:** Khách công khai hoặc `PATIENT` đặt lịch theo **Buổi sáng** (`08:00–12:00`) / **Buổi chiều** (`13:30–20:00`) → lịch vào thẳng **Lịch Hẹn Chờ Đến** (tự hủy quá 7 ngày chưa đến). Lễ tân đối soát CCCD/hộ chiếu hoặc quét QR để cấp số chờ (trẻ dưới 14 tuổi không nhập CCCD trẻ và liên kết giám hộ sau xác minh tại quầy).
2. **Khám lâm sàng & gọi số TV:** Nha sĩ chọn phòng điều trị trong ngày (Phụ tá chọn Nha sĩ hỗ trợ hoặc làm việc độc lập). Khi Nha sĩ nhấn **Gọi số** hoặc **Vào khám ngay →** trên lượt đang mời lúc đồng hồ TV hết đếm ngược, hệ thống gọi lên màn hình TV (`/queue/display`). Trong ca khám có thể cập nhật FDI 2D, tải ảnh, kê đơn, hoàn tất khám hoặc **Hủy khám** kèm lý do.
3. **Thanh toán & phát thuốc:** Tại `/management/invoices`, thu ngân thu toàn bộ số còn nợ qua Tiền mặt hoặc VNPAY PAY. Mục **Trả góp qua thẻ** mở phương án do VNPAY cung cấp khi cấu hình Sandbox đã sẵn sàng. Bàn giao thuốc tại `/management/medicine-dispensing` sau khi hóa đơn đã thanh toán đủ.
4. **OTP demo cục bộ:** Với CSDL mẫu, đặt `DevelopmentOtp__Enabled` thành `true` trong `secrets.json`, nạp lại cấu hình trong cửa sổ Backend theo mục 4.2 rồi khởi động lại API. Mở web qua `http://localhost:5173`. Khi thiếu SMS, **Quên mật khẩu** và **Kích hoạt tài khoản** hiển thị mã demo 6 chữ số. Khi không đủ điều kiện demo và chưa cấu hình SMS, yêu cầu OTP trả `503`.

---

## 6. Kiểm tra biên dịch và xử lý sự cố

### 6.1. Lệnh kiểm tra biên dịch

Chạy tại thư mục gốc `PK_NK_HG`:

```bash
# Kiểm tra biên dịch 4 project Backend (.NET 10)
dotnet build backend/DentalClinic.sln -c Debug

# Kiểm tra kiểu TypeScript và đóng gói Frontend (Vite)
npm --prefix frontend run build
```

*(Nếu Backend đang chạy ở chế độ `Debug` làm khóa tệp DLL trong `bin/Debug`, dùng `dotnet build backend/src/Dental.Api/Dental.Api.csproj -c Release`.)*

### 6.2. Xử lý sự cố thường gặp

| Triệu chứng / Lỗi | Nguyên nhân | Cách khắc phục |
|---|---|---|
| Backend báo thiếu `ConnectionStrings__Default`, `Jwt__Secret` hoặc `IdentitySecurity__HmacKey` | Chưa thiết lập biến môi trường trong terminal đang chạy API (hoặc đặt khóa ngắn hơn 32 byte). | Đặt đủ các biến môi trường ở [mục 4.2](#42-bước-2-cài-đặt-và-chạy-backend-web-api-net-10-cổng-5000) trong chính cửa sổ chạy `dotnet run`. |
| Lỗi đăng nhập PostgreSQL (`28P01`) | Mật khẩu trong `ConnectionStrings__Default` khác mật khẩu đã khởi tạo trước đó trong volume Docker `pgdata`. | Đặt đúng mật khẩu đã tạo hoặc tạo database/volume mới trước khi khởi chạy API. |
| `docker compose up -d` báo `dockerDesktopLinuxEngine` | **Docker Desktop** chưa mở hoặc chưa khởi động xong. | Mở Docker Desktop, chờ *Engine running* rồi chạy lại. |
| Lỗi `Address already in use` ở cổng `5000`, `5173` hoặc `5432` | Tiến trình cũ đang chiếm cổng. | Đóng tiến trình đang chạy hoặc kiểm tra PID đang giữ cổng (trên PowerShell: `Get-NetTCPConnection -LocalPort 5000,5173,5432`). |
| Frontend mở được nhưng không tải được dữ liệu | Backend chưa chạy ở cổng `5000` hoặc `VITE_API_BASE_URL` sai. | Kiểm tra `http://localhost:5000/swagger` hoặc `/api/queue/display`; đảm bảo `VITE_API_BASE_URL` trống khi dùng proxy dev `localhost:5173`. |
| Quên mật khẩu / Kích hoạt báo `503` khi demo không có SMS | API đang đặt `ASPNETCORE_ENVIRONMENT=Production`. | Đổi sang `ASPNETCORE_ENVIRONMENT=Development` nếu cần chạy demo không có Twilio. |

---

## 7. Triển khai Cloud và Production

- Để triển khai bản **Demo đồ án lên Cloud miễn phí** qua **Vercel (Frontend) + Render Docker ([backend/Dockerfile](backend/Dockerfile) / [render.yaml](render.yaml)) + Neon PostgreSQL 16**, xem hướng dẫn chi tiết tại [DEPLOY_CLOUD.md](DEPLOY_CLOUD.md).
- Khi vận hành **Production thực tế cho phòng khám**:
  1. Cấp toàn bộ khóa (`ConnectionStrings__Default`, `Jwt__Secret`, `IdentitySecurity__HmacKey`, Twilio/VNPAY/Viettel AI) qua Environment Variables hoặc Secret Manager của máy chủ.
  2. Đặt `ASPNETCORE_ENVIRONMENT=Production` và `Seed:DemoUsers=false`.
  3. Bật HTTPS, cấu hình `Cors__AllowedOrigins` và `ReverseProxy__TrustForwardedHeaders` đúng tên miền, sao lưu PostgreSQL (`pg_dump`) và thư mục ảnh định kỳ.
  4. Chỉ bật `VnpayPayment__*` khi đã có thông tin merchant và endpoint IPN HTTPS hợp lệ ([VNPAY_THANH_TOAN_TRA_GOP.md](VNPAY_THANH_TOAN_TRA_GOP.md)).

---

## 8. Thông tin đồ án và giấy phép

- **Đề tài:** Xây dựng Hệ thống quản lý phòng khám nha khoa Hoàng Gia
- **Trường / Đơn vị:** Trường Đại học Thủ Dầu Một – Viện Công nghệ số
- **Ngành:** Công nghệ thông tin
- **Sinh viên thực hiện:** Nguyễn Ngô Vũ Hoàng Gia
- **MSSV:** `2224802010628` – **Lớp:** `D22CNTT02` – **Khóa:** `2022–2027`
- **Giảng viên hướng dẫn:** ThS. Ngô Thị Ngọc Dịu
- **Giấy phép:** Dự án phục vụ mục đích học tập và nghiên cứu khoa học.
