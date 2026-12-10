# Hệ Thống Quản Lý Phòng Khám Nha Khoa Hoàng Gia (PK_NK_HG)

Ứng dụng web quản lý vận hành và hồ sơ lâm sàng cho phòng khám nha khoa đơn lẻ theo quy trình khép kín: **Đặt lịch → Tiếp đón và hàng đợi → Khám và sơ đồ răng FDI → Kê đơn → Thanh toán → Phát thuốc khi có đơn**. Kho và báo cáo phục vụ vận hành phòng khám.

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)
![EF Core](https://img.shields.io/badge/EF_Core-10.0.15-512BD4)
![Vue.js](https://img.shields.io/badge/Vue.js-3.5.47-4FC08D?logo=vuedotjs)
![TypeScript](https://img.shields.io/badge/TypeScript-5.7.3-3178C6?logo=typescript)
![Vite](https://img.shields.io/badge/Vite-6.4.6-646CFF?logo=vite)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16.16-4169E1?logo=postgresql)

## Mục lục

1. [Giới thiệu dự án](#1-giới-thiệu-dự-án)
2. [Kiến trúc và công nghệ](#2-kiến-trúc-và-công-nghệ)
3. [Yêu cầu chuẩn bị trước khi chạy](#3-yêu-cầu-chuẩn-bị-trước-khi-chạy)
4. [Chạy nhanh trên Windows](#4-chạy-nhanh-trên-windows)
5. [Cơ sở dữ liệu demo và tài khoản thử nghiệm](#5-cơ-sở-dữ-liệu-demo-và-tài-khoản-thử-nghiệm)
6. [Chạy thủ công từng bước và cấu hình tùy chọn](#6-chạy-thủ-công-từng-bước-và-cấu-hình-tùy-chọn)
7. [Kiểm tra biên dịch và xử lý sự cố](#7-kiểm-tra-biên-dịch-và-xử-lý-sự-cố)
8. [Lưu ý triển khai thực tế (Production)](#8-lưu-ý-triển-khai-thực-tế-production)
9. [Thông tin đồ án và giấy phép](#9-thông-tin-đồ-án-và-giấy-phép)

---

## 1. Giới thiệu dự án

### 1.1. Bài toán và mục tiêu
Hệ thống được xây dựng cho **Phòng khám Nha khoa Hoàng Gia** nhằm chuẩn hóa quy trình phối hợp giữa các bộ phận trong phòng khám, thay thế sổ sách rời rạc và giảm sai sót trong điều trị nha khoa thông qua 4 mục tiêu trọng tâm:

1. **Phối hợp nhân sự theo vai trò:** Phân tách không gian làm việc rõ ràng cho 5 vai trò với cơ chế RBAC (Role-Based Access Control – phân quyền dựa trên vai trò): Quản trị viên (`ADMIN`), Lễ tân/Thu ngân (`RECEPTIONIST`), Nha sĩ (`DENTIST`), Phụ tá (`ASSISTANT`) và Bệnh nhân (`PATIENT`).
2. **Sơ đồ răng điện tử chuẩn FDI (Fédération Dentaire Internationale – Liên đoàn Nha khoa Thế giới):** Hỗ trợ bộ răng người lớn (32 răng: `11–18`, `21–28`, `31–38`, `41–48`) và bộ răng sữa trẻ em (20 răng: `51–55`, `61–65`, `71–75`, `81–85`) cùng 5 mặt răng (`M`, `D`, `B`, `L`, `O`), lưu vết lịch sử tình trạng bệnh lý và thủ thuật qua từng đợt khám.
3. **An toàn trong điều trị lâm sàng:** Tự động hiển thị biểu ngữ cảnh báo dị ứng thuốc, bệnh nền (tim mạch, tiểu đường, rối loạn đông máu) và chỉ số sinh hiệu (huyết áp, mạch) ngay khi Nha sĩ mở ca khám; cơ chế khóa/chốt hồ sơ sau khi hoàn tất khám.
4. **Minh bạch tài chính và kho vật tư:** Tạo hóa đơn nháp từ các dịch vụ đã thực hiện, hỗ trợ thanh toán một lần hoặc trả góp nhiều đợt theo tiến độ điều trị, theo dõi công nợ, cảnh báo tồn thuốc khi kê đơn và xác nhận tiêu hao vật tư theo ca khám.

### 1.2. Danh mục 12 phân hệ và 52 chức năng

| Mã phân hệ | Tên phân hệ | Số CN | Các chức năng chính |
|---|---|:---:|---|
| `MOD_AUTH` | Xác thực & phân quyền | 6 | Kích hoạt tài khoản bệnh nhân, đăng nhập JWT + RBAC, hồ sơ cá nhân & đổi mật khẩu, khôi phục mật khẩu (OTP), quản lý vai trò, nhật ký thao tác (Audit Log). |
| `MOD_PAT` | Bệnh nhân & hồ sơ | 9 | Tạo hồ sơ (kèm đối soát/quét QR CCCD), tìm kiếm nhanh, kiểm tra trùng, tiền sử & dị ứng, sinh hiệu, cảnh báo an toàn, dòng thời gian điều trị, khóa hồ sơ, tạo đợt khám (Visit). |
| `MOD_APP` | Đặt lịch bệnh nhân | 2 | Đặt lịch trực tuyến công khai/portal đi thẳng vào Lịch Hẹn Chờ Đến (tự hủy nếu quá 7 ngày chưa đến khám) và đặt lịch tại quầy (Lễ tân đặt hộ). |
| `MOD_CHK` | Tiếp đón & hàng đợi | 6 | Tiếp đón phân loại khách đã có / chưa có tài khoản (kèm đối soát/quét QR CCCD và nhắc công nợ), hàng đợi chung tự chuyển ngày lúc `00:00`, gọi số & dẫn bệnh nhân, bắt đầu/kết thúc khám, lịch sử trạng thái, điều phối Nha sĩ/X-quang. |
| `MOD_FDI` | Sơ đồ răng FDI | 7 | Hiển thị sơ đồ 2D 32/20 răng và mô hình xem 3D, chọn răng/5 mặt răng trên 2D, gán bệnh lý, chỉ định dịch vụ theo răng (lưu giá tại thời điểm chỉ định), cập nhật sau điều trị, lịch sử răng, ghi chú lâm sàng. |
| `MOD_IMG` | Hình ảnh hồ sơ | 2 | Tải ảnh X-quang/ảnh chụp trong miệng gắn với ca khám và răng; xem/thu phóng và so sánh Trước/Sau qua API có kiểm tra quyền truy cập. |
| `MOD_RX` | Đơn thuốc | 4 | Kê đơn thuốc điện tử, kiểm tra và cảnh báo tồn thuốc, in/xuất đơn thuốc (mẫu A5 ký tay kèm mã QR tra cứu), lịch sử, xem đơn điện tử và phát thuốc theo điều kiện thanh toán. |
| `MOD_BIL` | Thanh toán & hóa đơn | 5 | Tạo hóa đơn từ dịch vụ và thuốc, giảm giá, thu một hoặc nhiều đợt, thanh toán VNPAY, in biên lai K80 và điều chỉnh theo quyền. |
| `MOD_INV` | Kho & vật tư | 2 | Lập và xác nhận nhập kho vật tư, thuốc, theo dõi ngưỡng tồn và xác nhận tiêu hao vật tư thực tế theo ca khám. |
| `MOD_ASS` | Nghiệp vụ phụ tá | 1 | Quản lý trạng thái phòng điều trị (`ClinicRooms`) và phân công nhóm Nha sĩ–Phụ tá theo ngày. |
| `MOD_MST` | Danh mục hệ thống | 7 | Quản lý dịch vụ & bảng giá, bệnh lý/triệu chứng, gộp Thuốc & Tồn kho, vật tư & ngưỡng tồn, phòng điều trị, cấu hình hệ thống, tài khoản nhân viên. |
| `MOD_RPT` | Báo cáo & thống kê | 1 | Tổng hợp khoản thu, hoàn tiền và công nợ theo kỳ hoặc phương thức. Dữ liệu mô phỏng chuyển khoản chỉ dùng trong CSDL demo. |

### 1.3. Phạm vi và giới hạn của hệ thống
- **Mô hình áp dụng:** Một phòng khám nha khoa đơn lẻ (không bao gồm mô hình chuỗi nhiều chi nhánh).
- **Không bao gồm trong phạm vi:** Tích hợp Bảo hiểm Y tế (BHYT), chuẩn ảnh y tế DICOM hoặc phân tích ảnh bằng AI, xếp lịch trực ca nhân sự (`MOD_ROS`), nghiệp vụ cấp cứu/chen lịch ưu tiên.
- **Thanh toán tại quầy.** Hóa đơn còn nợ cho chọn **Tiền mặt** hoặc **Qua VNPAY**. API cũng hỗ trợ xác nhận chuyển khoản thủ công. Hệ thống theo dõi từng lần thu và dư nợ điều trị.
- **Tích hợp bên ngoài.** SMS OTP, Viettel AI TTS và webhook ngân hàng tùy thuộc cấu hình. VNPAY Sandbox dùng trong Development. VNPAY Production chỉ ghi thanh toán khi nhận IPN hợp lệ và đang tắt mặc định. Chuyển đổi trả góp qua thẻ ở mức nghiên cứu. [Tài liệu VNPAY](VNPAY_THANH_TOAN_TRA_GOP.md)

### 1.4. Hiện trạng kiểm chứng ngày 07/12/2026

Mốc nghiệp vụ đã tích hợp là `main` tại `7c80370`. Phạm vi gồm **52 chức năng, 12 phân hệ và 5 vai trò**. Kết quả đã ghi tại mốc này gồm build API và Vue, xUnit **2.343 ca đạt**, Node **1.324 ca đạt, 4 ca bỏ qua** và PostgreSQL cô lập **22/22 ca VNPAY**. Các số liệu phản ánh kiểm thử tự động. Nghiệm thu VNPAY Production với merchant và IPN thật còn mở.

Snapshot EF Core ánh xạ **28 bảng nghiệp vụ**, trong đó có `VnpayPaymentAttempts`. Sau khi áp dụng đủ **14 migration**, lược đồ dự kiến có **29 bảng** khi tính cả `__EFMigrationsHistory`. Kiểm lịch sử migration của CSDL đang dùng để xác định lược đồ tại môi trường đó. [Migration thêm phiên VNPAY](backend/src/Dental.Infrastructure/Migrations/20261206113147_AddVnpayPaymentAttempts.cs)

---

## 2. Kiến trúc và công nghệ

### 2.1. Sơ đồ kiến trúc tổng quan

```text
[ Trình duyệt Web (Máy tính / Điện thoại) ]
                   │
                   ▼  HTTP (http://localhost:5173)
┌──────────────────────────────────────────────────────────┐
│ Frontend SPA: Vue 3.5 + TypeScript + Vite + Pinia        │
│ (Tự động chuyển tiếp /api/* sang http://localhost:5000)  │
└──────────────────────────────────────────────────────────┘
                   │
                   ▼  REST API + JWT Bearer (http://localhost:5000)
┌──────────────────────────────────────────────────────────┐
│ Backend Web API: ASP.NET Core 10.0 (Clean Architecture)  │
│  ├─ Dental.Api            (Controllers, Middleware, RBAC)│
│  ├─ Dental.Application    (Services, DTOs, Validators)   │
│  ├─ Dental.Infrastructure (EF Core 10, Repositories,Seed)│
│  └─ Dental.Domain         (Entities, Enums, Constants)   │
└──────────────────────────────────────────────────────────┘
                   │
                   ▼  TCP Port 5432 (Database: dental_clinic)
┌──────────────────────────────────────────────────────────┐
│ Cơ sở dữ liệu: PostgreSQL (Docker hoặc cài trực tiếp)    │
└──────────────────────────────────────────────────────────┘
```

### 2.2. Cấu trúc thư mục dự án

```text
PK_NK_HG/
├── backend/
│   ├── DentalClinic.sln                  # Solution .NET 10 gồm 4 tầng kiến trúc
│   └── src/
│       ├── Dental.Api/                   # Tầng giao tiếp API, cấu hình JWT/RBAC, Swagger
│       ├── Dental.Application/           # Tầng nghiệp vụ (Features theo từng phân hệ MOD_*)
│       ├── Dental.Domain/                # Thực thể (Entities), hằng số và kiểu liệt kê
│       └── Dental.Infrastructure/        # EF Core DbContext, migrations và dữ liệu Development
├── frontend/
│   ├── src/                              # Mã nguồn Vue 3 (views, components, stores, services, router)
│   ├── package.json                      # Khai báo thư viện Frontend
│   └── vite.config.ts                    # Cấu hình cổng 5173 và proxy /api -> cổng 5000
├── docker-compose.yml                    # Cấu hình container PostgreSQL 16 (dental_db, cổng 5432)
├── secrets.example.json                  # Mẫu cấu hình trống có thể đưa lên Git
└── start-dev.ps1                         # Kịch bản khởi chạy tự động toàn hệ thống trên Windows
```

---

## 3. Yêu cầu chuẩn bị trước khi chạy

Các phần mềm nền tảng dưới đây cần được cài trước; `start-dev.ps1` không tự cài đặt chúng. Hướng dẫn khởi chạy tự động dành cho **Windows 10/11 64-bit**:

| Phần mềm cần chuẩn bị | Phiên bản yêu cầu | Lệnh kiểm tra trên PowerShell | Ghi chú / Nguồn tải chính thức |
|---|---|---|---|
| **1. Git** | `>= 2.30` | `git --version` | Dùng để tải kho mã nguồn: [git-scm.com](https://git-scm.com/). |
| **2. .NET SDK** | SDK **10.x**, khuyến nghị **`10.0.404`** trở lên | `dotnet --version` | Cần SDK (không chỉ Runtime) vì dự án nhắm tới `net10.0`: [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/10.0). |
| **3. Node.js và npm** | **Node.js 24 LTS** | `node -v` và `npm.cmd -v` | Cài bản LTS từ [nodejs.org](https://nodejs.org/). npm đi kèm Node.js. |
| **4. PostgreSQL** | **16.16** qua Docker Compose, hoặc PostgreSQL 16 cục bộ | `docker compose version` nếu dùng Docker | Với Docker, mở Docker Desktop và đợi Engine sẵn sàng. |
| **5. PowerShell** | Windows PowerShell `5.1+` hoặc PowerShell `7+` | `$PSVersionTable.PSVersion` | `start-dev.ps1` dành cho Windows. |

> Cổng `5000` (API) và `5173` (web) cần còn trống. Cổng `5432` được PostgreSQL local hoặc Docker sử dụng. Lần chạy đầu cần Internet để .NET restore package và npm tải package theo lock file.

---

## 4. Chạy nhanh trên Windows

Sau khi chuẩn bị các công cụ ở mục 3, mở **PowerShell**. Mở Docker Desktop nếu dùng Docker Compose, hoặc khởi động dịch vụ PostgreSQL nếu cài trực tiếp.

### Bước 1: Clone mã nguồn từ GitHub
Mở PowerShell tại thư mục bạn muốn lưu đồ án (không cần tạo thư mục `PK_NK_HG` trước), rồi chạy:
```powershell
git clone https://github.com/NNVHG/PK_NK_HG.git
Set-Location PK_NK_HG
```

Nếu đã clone trước đó, vào thư mục repo và cập nhật mã nguồn trước khi chạy:
```powershell
Set-Location <đường-dẫn-tới-thư-mục-PK_NK_HG>
git pull
```

Giữ nguyên cấu trúc thư mục của repo. Git bỏ qua `secrets.json`, cấu hình Development riêng và thư mục tải ảnh.

### Bước 2: Tạo cấu hình cục bộ

Chỉ [secrets.example.json](secrets.example.json) được đưa lên Git. Các ô trong file mẫu để trống. Từ thư mục gốc, tạo bản riêng rồi mở để điền:

```powershell
if (-not (Test-Path -LiteralPath .\secrets.json)) {
    Copy-Item -LiteralPath .\secrets.example.json -Destination .\secrets.json
}
notepad .\secrets.json
```

Điền chuỗi kết nối, khóa JWT và khóa HMAC theo [mục 6.1](#61-tệp-bí-mật-cục-bộ). Kiểm tra tên máy chủ, cổng và tên CSDL trong chuỗi kết nối trước khi khởi động. Với CSDL có dữ liệu định danh, giữ phiên bản khóa HMAC đã dùng để đối soát dữ liệu cũ.

### Bước 3: Khởi động hệ thống

Chạy ở thư mục gốc `PK_NK_HG`. Với PostgreSQL 16 qua Docker Compose:
```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\start-dev.ps1
```

Với PostgreSQL cài trực tiếp đang chạy tại `localhost:5432`, dùng:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\start-dev.ps1 -SkipDocker
```

Script đọc `secrets.json`, chờ PostgreSQL sẵn sàng, cài frontend bằng `npm ci` ở lần chạy đầu hoặc khi lock file thay đổi rồi khởi động API và web. Khi khởi động, API áp dụng các migration EF Core còn thiếu trên CSDL trong chuỗi kết nối và nạp dữ liệu theo cấu hình. Trước khi cập nhật một bản đang chạy, hãy đóng cửa sổ API và frontend để Windows nhả các tệp build và package. Nếu CSDL đã có dữ liệu, sao lưu trước theo [mục 5.3](#53-nâng-cấp-và-tạo-csdl-demo-riêng). Giữ volume PostgreSQL khi chạy lại script.

Đóng cửa sổ API và web để dừng ứng dụng. Dịch vụ PostgreSQL tiếp tục chạy.

Lần chạy đầu cần Internet để Git clone, tải NuGet package và npm package. Nếu Windows báo chặn script, dùng đúng lệnh PowerShell ở trên; không cần đổi Execution Policy toàn máy.

Luồng demo chính: khách đặt lịch công khai hoặc `PATIENT` đặt lịch trong portal → lịch vào thẳng **Lịch Hẹn Chờ Đến** (phân loại **Đã có tài khoản** vs **Chưa có tài khoản**; tự hủy nếu quá 7 ngày chưa đến khám) → Lễ tân đối chiếu CCCD (hoặc thu nhận CCCD và tạo hồ sơ + tài khoản nguyên tử cho khách mới) để cấp số vào hàng đợi chung → Nha sĩ chọn phòng, xem cảnh báo an toàn, khám và cập nhật FDI 2D → kê đơn/kết thúc khám → thu ngân xử lý hóa đơn → mở **Phát thuốc** nếu có đơn và hóa đơn đã thu đủ. Sau đăng nhập, Nha sĩ chọn phòng và Phụ tá chọn nha sĩ hỗ trợ hoặc xác nhận làm việc độc lập; khi Nha sĩ đăng xuất, máy chủ tự tạm dừng ca đang khám, nhả phòng và ngắt nhóm Phụ tá (kèm thông báo 15 giây). Đặt lịch công khai không tạo tài khoản hoặc lượt chờ; gọi số không tự bắt đầu khám. Với trẻ dưới 14 tuổi không nhập CCCD trẻ; liên kết người giám hộ chỉ sau khi nhân viên xác minh trực tiếp. Menu không thay thế phân quyền backend.

Khi đặt hoặc đổi lịch, chọn ngày khám và **Buổi sáng** hoặc **Buổi chiều**. Máy chủ kiểm tra giờ làm việc và công suất. Từ **Phát thuốc** (`/management/medicine-dispensing`), thu ngân có thể lọc theo ngày lập hóa đơn, mở đơn điện tử hoặc quét QR đơn thuốc để đối chiếu trước khi giao.

### Bước 4: Mở trình duyệt và trải nghiệm
- **Giao diện ứng dụng (Frontend):** `http://localhost:5173`
- **Tài liệu API (Swagger UI):** `http://localhost:5000/swagger`

Nếu cửa sổ API báo lỗi khởi động, hãy xử lý lỗi ở cửa sổ đó trước; giao diện web có thể mở được nhưng các chức năng cần API sẽ chưa hoạt động.

---

## 5. Cơ sở dữ liệu demo và tài khoản thử nghiệm

DL-380 hợp nhất lược đồ cũ. DL-393 bổ sung `VnpayPaymentAttempts` để giữ mã tham chiếu, số tiền và trạng thái phiên trả qua VNPAY. Số bảng và migration hiện hành ghi ở mục 1.4. Các bảng chính gồm:

- `Appointments` lưu cả lịch đặt trực tuyến (`Source = 'Online'`, `Status = 'Scheduled'` vào thẳng Lịch Hẹn Chờ Đến) và lịch tại quầy. Lịch trực tuyến của khách chưa đăng nhập giữ `PatientId = NULL` và thông tin khách (`Guest*`) cho đến khi tiếp đón tại quầy.
- `DentalServices` lưu giá hiện hành và lịch sử giá. Một số lịch sử nghiệp vụ được lưu dưới dạng `jsonb` trên bảng cha, chẳng hạn lịch sử hàng đợi trong `QueueEntries`.
- `Medicines` và `MedicalSupplies` lưu số tồn. Hai bảng `InventoryTransactions` và `InventoryTransactionLines` lưu chứng từ nhập xuất của cả hai nhóm.
- `InvoiceRefunds` lưu đề xuất, trạng thái và chi tiết hoàn tiền. `SystemConfigs` lưu cấu hình phòng khám và mẫu giảm giá.

`dental_clinic` là tên CSDL mặc định. `dental_fixture_demo_20261119` là tên một CSDL thử riêng trên máy phát triển. Khi clone repo trên máy khác, bạn có thể tạo CSDL demo riêng bằng seeder theo mục 5.3. Ở checkout có tài liệu nội bộ, xem tệp kiểm kê `docs/testing/CHI_TIET_DATABASE_HIEN_TAI.md` để tra cứu mã hồ sơ, dịch vụ, phiếu nhập và ảnh mẫu. Ảnh demo của hồ sơ `BN000001` nằm trong tab **Ảnh hồ sơ**.

Trên CSDL demo trống, chạy ở môi trường `Development` và đặt `Seed__DemoUsers` là `true` để nạp các tài khoản bên dưới cùng kịch bản lâm sàng mẫu. Có thể đặt `Seed__AdminPhone`, `Seed__AdminPassword` và `Seed__DemoPassword` để dùng giá trị riêng khi tạo tài khoản. Tài khoản đã tồn tại tiếp tục dùng mật khẩu đã lưu. Để nạp thêm bộ hồ sơ kiểm thử, điền `Seed__DemoPassword` và bật `Seed__PatientTestFixtures` trên CSDL demo riêng.

Khi khởi tạo CSDL Production trống, cấp `Seed__AdminPhone` và `Seed__AdminPassword` qua cấu hình riêng trước khi chạy seeder. Mật khẩu mặc định bên dưới chỉ áp dụng khi bật dữ liệu demo trong Development.

### 5.1. Bảng tài khoản thử nghiệm 5 vai trò
> Các định danh và mật khẩu dưới đây dành cho dữ liệu tổng hợp trong môi trường Development.

Tại màn hình đăng nhập (`http://localhost:5173/login`), giữ tùy chọn mặc định **`SĐT / CCCD`** và đăng nhập bằng một trong các tài khoản sau:

| Vai trò | Mã vai trò | Tài khoản đăng nhập (SĐT / CCCD) | Mật khẩu thử nghiệm | Chức năng trải nghiệm chính |
|---|---|---|---|---|
| **Quản trị viên (Admin)** | `ADMIN` | `0900000001` | `AdminPassword@123` | Quản lý danh mục, nhân sự, cấu hình, kho, doanh thu và nhật ký thao tác. |
| **Lễ tân / Thu ngân** | `RECEPTIONIST` | `0900000002` | `DemoPassword@123` | Tiếp đón phân loại tài khoản từ Lịch Hẹn Chờ Đến, đặt lịch tại quầy, quét QR CCCD, hàng đợi và thu tiền. |
| **Nha sĩ** | `DENTIST` | `0900000003` | `DemoPassword@123` | Chọn phòng, mở ca khám, xem cảnh báo an toàn, cập nhật FDI, kê đơn và chốt hồ sơ. |
| **Phụ tá** | `ASSISTANT` | `0900000004` | `DemoPassword@123` | Chọn Nha sĩ hỗ trợ, gọi số, đo sinh hiệu, tải ảnh, xác nhận nhập thuốc/vật tư và tiêu hao vật tư theo ca. |
| **Bệnh nhân** | `PATIENT` | `074088001234` *(CCCD mẫu)* | `DemoPassword@123` | Tổng quan `/patient/dashboard`, xem lịch sử khám, popup chi tiết đơn thuốc & in A5, so sánh ảnh Trước/Sau, hóa đơn và đặt lịch. |
| **Bệnh nhân là người giám hộ** | `PATIENT` | `074088005678` *(CCCD mẫu của người lớn)* | `DemoPassword@123` | Đặt lịch và xem hồ sơ của trẻ có liên kết giám hộ đang hiệu lực. |

Tài khoản mẫu bổ sung khi seed gồm Lễ tân 2 `0900000012`, Nha sĩ 2 `0900000013`, Phụ tá 2 `0900000014` và Bệnh nhân 3 `074082009012` (CCCD mẫu). Các tài khoản này dùng cùng mật khẩu demo hoặc giá trị `Seed__DemoPassword` nếu đã cấu hình.

### 5.2. Dữ liệu QR CCCD
Chỉ dùng QR/CCCD tổng hợp dành cho demo hoặc dữ liệu do bạn tự tạo. Không đưa CCCD thật vào README, issue, log, URL hoặc commit. Khi đối soát, dữ liệu QR được gửi trong request body đến backend; không đặt CCCD trên URL.

### 5.3. Nâng cấp và tạo CSDL demo riêng

- **Nâng cấp CSDL có dữ liệu.** Dừng API, xác nhận đúng máy chủ và tên CSDL, rồi sao lưu bằng `pg_dump` hoặc pgAdmin. Kiểm tra bản sao lưu trước khi khởi động lại API để áp dụng migration. Với lỗi ở migration hợp nhất, hãy giữ bản sao lưu để phục hồi vào CSDL riêng. Thao tác quay lui migration 13 đã gặp lỗi với yêu cầu đặt lịch trực tuyến chưa gắn bệnh nhân.
- **Chạy demo từ đầu.** Tạo một CSDL trống riêng, ví dụ `dental_demo_local`, trên máy chủ PostgreSQL đã chọn. Đổi trường `Database` trong `ConnectionStrings__Default` của `secrets.json`, bật dữ liệu mẫu rồi khởi động lại. API áp dụng migration và seed vào CSDL mới. Đổi lại trường `Database` và khởi động lại API khi cần quay về CSDL làm việc.

---

## 6. Chạy thủ công từng bước và cấu hình tùy chọn

### 6.1. Tệp bí mật cục bộ

Điền vào `secrets.json` ở thư mục gốc. Các tên có dấu `__` là tên biến môi trường của ASP.NET Core.

| Trường | Giá trị cần điền |
|---|---|
| `ConnectionStrings__Default` | Chuỗi kết nối PostgreSQL cục bộ. Ví dụ cấu trúc `Host=localhost;Port=5432;Database=dental_clinic;Username=postgres;Password=<mật khẩu cục bộ>`. |
| `POSTGRES_PASSWORD` | Khi dùng Docker Compose, điền mật khẩu của cơ sở dữ liệu Docker và dùng cùng giá trị trong chuỗi kết nối. Với volume có sẵn, dùng mật khẩu đã tạo trước đó. |
| `Jwt__Secret`, `IdentitySecurity__HmacKey` | Hai khóa độc lập có ít nhất 32 byte. Với bộ khóa HMAC theo phiên bản, thêm `IdentitySecurity__Keys__1`, `IdentitySecurity__Keys__2` theo phiên bản cần giữ và đặt `IdentitySecurity__CurrentVersion`. |
| `Seed__AdminPhone`, `Seed__AdminPassword`, `Seed__DemoUsers`, `Seed__DemoPassword`, `Seed__PatientTestFixtures` | Cấu hình Admin ban đầu và bộ dữ liệu Development. Xem [mục 5](#5-cơ-sở-dữ-liệu-demo-và-tài-khoản-thử-nghiệm) để chọn bộ dữ liệu phù hợp cho CSDL thử. |
| `PasswordRecovery__Sms__*`, `PatientActivation__Sms__*`, `GuestBooking__Sms__*` | Cấu hình SMS nếu dùng. Chỉ đặt `Enabled` thành `true` khi có thông tin gửi hợp lệ. Đặt lịch công khai theo luồng hiện hành không yêu cầu OTP. |
| `Payment__WebhookSecretKey`, `Payment__WebhookActorUserId` | Tùy chọn khi dùng webhook ngân hàng. Có thể để trống khi xác nhận chuyển khoản thủ công. |
| `VnpayPayment__*` | Thanh toán VNPAY chính thức cho Admin/Lễ tân trong Production. Mặc định tắt. Xem [tích hợp VNPAY và nghiên cứu trả góp qua thẻ](VNPAY_THANH_TOAN_TRA_GOP.md). |
| `VnpaySandbox__*` | Thanh toán thử cho Admin/Lễ tân trong Development. Xem [cách thiết lập và tài liệu tham khảo VNPAY Sandbox](VNPAY_SANDBOX.md). |
| `ViettelTts__Token`, `ViettelTts__Voice`, `ViettelTts__Speed` | Cấu hình backend cho Viettel AI Text to Speech. Giọng mặc định `hcm-diemmy`, tốc độ `0.95`. Token lưu trong `secrets.json` cục bộ hoặc hệ thống bí mật của máy chủ. `start-dev.ps1` cũng nhận các tên `VIETTEL_TTS_*` cũ trong `secrets.json`. |

Mở `/queue/display` và bật âm thanh để nhận lời mời từ Nha sĩ phụ trách hoặc Phụ tá đang hỗ trợ đúng nhóm. Backend gửi câu đọc tên công khai tới Viettel AI và trả MP3 khi lời mời còn hiệu lực. Nếu token hết hạn, hết hạn mức hoặc dịch vụ gặp lỗi, TV phát tiếng **Bing Bong** và vẫn hiện số, tên và phòng. **Nghe thử chuông** phát tại thiết bị. Quản lý dịch vụ và token trong tài khoản Viettel AI. [Trang quản lý Viettel AI Text to Speech](https://viettelai.vn/dashboard/service/tts?tab=4) · [Tài liệu API Viettel AI](https://viettelai.vn/en/tai-lieu)

Nếu đang chuyển từ `backend/src/Dental.Api/appsettings.Development.json` và `frontend/.env.local`, chép các giá trị đang dùng sang `secrets.json`. Những ô có giá trị trong tệp trung tâm ghi đè cấu hình cùng tên. Ô trống không ghi đè cấu hình cũ. Để tắt SMS đang bật trong cấu hình cũ, điền rõ `Enabled` là `false`. Đóng và chạy lại API/Vite sau khi đổi cấu hình.

Nếu cài mới và chưa có khóa, đoạn lệnh sau chỉ sinh các khóa còn trống và ghi thẳng vào tệp riêng:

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

Kiểm tra trước khi đưa mã lên Git:

```powershell
git check-ignore -v -- secrets.json
git diff --cached --name-only
```

Tệp được chia sẻ là `secrets.example.json` với các ô trống. Giữ `secrets.json` và bản sao lưu ở nơi riêng.

### 6.2. Chạy từng dịch vụ

Chạy lệnh nạp cấu hình trong **cùng cửa sổ PowerShell** với lệnh dịch vụ sau đó, từ thư mục gốc. Nếu PowerShell chặn chạy script, bật cho phiên đó bằng `Set-ExecutionPolicy -Scope Process Bypass`.

**PostgreSQL trong Docker**:

```powershell
.\start-dev.ps1 -LoadSecretsOnly Docker
docker compose up -d postgres
docker exec dental_db pg_isready -U postgres -d dental_clinic
```

Nếu dùng PostgreSQL cài trực tiếp, bỏ qua nhóm lệnh Docker ở trên. Tạo CSDL bằng pgAdmin hoặc `psql` nếu cần, rồi cập nhật chuỗi kết nối. Có thể dùng `.\start-dev.ps1 -SkipDocker` với PostgreSQL ở `localhost:5432` hoặc chạy riêng API và frontend như dưới đây.

**API**, trong một cửa sổ mới:

```powershell
.\start-dev.ps1 -LoadSecretsOnly Backend
dotnet run --project backend/src/Dental.Api
```

**Frontend**, trong một cửa sổ mới:

```powershell
npm.cmd --prefix frontend ci
npm.cmd --prefix frontend run dev -- --strictPort
```

Để xem bản build, chạy `npm.cmd --prefix frontend run build` rồi `npm.cmd --prefix frontend run preview`. Với luồng khôi phục mật khẩu và kích hoạt qua SMS, điền cấu hình gửi hợp lệ ở mục 6.1. Xác nhận chuyển khoản thủ công qua API hoạt động độc lập với webhook.

---

## 7. Kiểm tra biên dịch và xử lý sự cố

### 7.1. Kiểm tra biên dịch Backend và Frontend
Chạy các lệnh sau từ thư mục gốc `PK_NK_HG` để kiểm tra đóng gói mã nguồn:

```powershell
# 1. Kiểm tra biên dịch toàn bộ 4 tầng Backend (.NET 10)
dotnet build backend/DentalClinic.sln -c Debug

# 2. Kiểm tra kiểu TypeScript và đóng gói giao diện Frontend (Vite build)
npm.cmd --prefix frontend run build
```

Nếu API Development đang chạy và giữ DLL trong `bin/Debug`, dùng `dotnet build backend/src/Dental.Api/Dental.Api.csproj -c Release` để kiểm tra biên dịch trong thư mục đầu ra Release.

### 7.2. Bảng xử lý sự cố thường gặp (Troubleshooting)

| Triệu chứng / Thông báo lỗi | Nguyên nhân | Cách khắc phục |
|---|---|---|
| PowerShell báo `...cannot be loaded because running scripts is disabled on this system` | Chính sách `ExecutionPolicy` mặc định của Windows chặn chạy file `.ps1`. | Chạy bằng lệnh: `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\start-dev.ps1`. |
| Backend báo thiếu khóa JWT/HMAC hoặc lỗi đăng nhập PostgreSQL | Thiếu trường trong `secrets.json` hoặc dùng sai mật khẩu cơ sở dữ liệu. | Kiểm tra các trường bắt buộc ở mục 6.1. Đối với volume hiện có, xác nhận chuỗi kết nối dùng mật khẩu đã tạo cho volume đó. Khởi động lại dịch vụ sau khi cập nhật. |
| Lỗi `error during connect... dockerDesktopLinuxEngine` khi chạy `docker compose up -d` | Ứng dụng **Docker Desktop** chưa được mở hoặc chưa khởi động xong. | Mở ứng dụng Docker Desktop trên Windows, đợi biểu tượng góc dưới bên trái báo *Engine running* rồi chạy lại. |
| Lỗi báo cổng `5000`, `5173` hoặc `5432` đã được sử dụng (`Address already in use`) | Đã có một cửa sổ Backend/Frontend hoặc dịch vụ PostgreSQL khác đang chiếm cổng. | Đóng cửa sổ PowerShell đang chạy phiên cũ, hoặc kiểm tra tiến trình chiếm cổng bằng `Get-NetTCPConnection -LocalPort 5000,5173,5432`. |
| Cần bộ dữ liệu demo mới | CSDL hiện tại giữ dữ liệu từ các lần chạy trước. | Tạo một CSDL trống riêng và đổi chuỗi kết nối theo [mục 5.3](#53-nâng-cấp-và-tạo-csdl-demo-riêng). Docker volume có thể chứa nhiều CSDL cùng lúc. |

---

## 8. Lưu ý triển khai thực tế (Production)

Quy trình dưới đây dành cho môi trường triển khai của phòng khám. Để đưa bản **Demo đồ án lên mạng miễn phí** qua **Vercel (Frontend) + Render Docker .NET 10 (Backend) + Neon PostgreSQL 16**, xem hướng dẫn chi tiết tại [DEPLOY_CLOUD.md](DEPLOY_CLOUD.md).

1. **Cấp bí mật riêng cho môi trường triển khai:** Dùng biến môi trường hoặc trình quản lý bí mật cho JWT, HMAC, PostgreSQL và các nhà cung cấp. `secrets.json` và `start-dev.ps1` dành cho máy phát triển. Với dữ liệu định danh đã tồn tại, giữ các phiên bản HMAC cần dùng để đối soát.
2. **Tắt nạp dữ liệu thử nghiệm:** Đặt `ASPNETCORE_ENVIRONMENT=Production` và `Seed:DemoUsers=false`.
3. **Bật HTTPS và sao lưu.** Sao lưu định kỳ PostgreSQL và kho tệp ảnh, kiểm tra phục hồi trước khi nâng cấp.
4. **Kích hoạt VNPAY theo thông tin merchant.** Áp dụng migration, cấu hình riêng `VnpayPayment__*` trên máy chủ và đăng ký IPN HTTPS. Kiểm đối chiếu giao dịch, biên lai, doanh thu và ca IPN đến trễ trước khi thu thật. Tra soát QUERYDR và hoàn tiền VNPAY trong ứng dụng còn tồn đọng. [Hướng dẫn Production và nghiên cứu trả góp](VNPAY_THANH_TOAN_TRA_GOP.md)

---

## 9. Thông tin đồ án và giấy phép

- **Đề tài:** Xây dựng Hệ thống quản lý phòng khám nha khoa Hoàng Gia
- **Trường / Đơn vị:** Trường Đại học Thủ Dầu Một – Viện Công nghệ số
- **Ngành:** Công nghệ thông tin
- **Sinh viên thực hiện:** Nguyễn Ngô Vũ Hoàng Gia
- **MSSV:** `2224802010628` – **Lớp:** `D22CNTT02` – **Khóa:** `2022–2027`
- **Giảng viên hướng dẫn:** ThS. Ngô Thị Ngọc Dịu
- **Giấy phép:** Dự án phục vụ mục đích học tập và nghiên cứu khoa học.
