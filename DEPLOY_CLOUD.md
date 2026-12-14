# Hướng Dẫn Triển Khai Web Demo Miễn Phí (Vercel + Render + Neon)

Tài liệu này hướng dẫn đưa toàn bộ hệ thống **Phòng khám Nha khoa Hoàng Gia (`PK_NK_HG`)** lên Internet với chi phí **0đ/tháng**, dùng tên miền miễn phí do nền tảng cấp để giảng viên hướng dẫn và hội đồng truy cập trực tiếp qua trình duyệt.

## 1. Kiến trúc triển khai

```text
[ Trình duyệt / Điện thoại ]
            │  HTTPS (https://<ten-du-an>.vercel.app)
            ▼
┌───────────────────────────────────────────────┐
│ Vercel (Frontend SPA: Vue 3 + Vite)           │
│ - Thư mục gốc: frontend/                      │
│ - Cấu hình SPA fallback: frontend/vercel.json │
│ - Biến môi trường: VITE_API_BASE_URL          │
└───────────────────────────────────────────────┘
            │  HTTPS REST API (/api/*) + JWT
            ▼
┌───────────────────────────────────────────────┐
│ Render Free Web Service (Docker .NET 10)      │
│ - Thư mục gốc: backend/                       │
│ - Dockerfile: backend/Dockerfile              │
│ - Health Check: GET /api/queue/display        │
└───────────────────────────────────────────────┘
            │  TLS (SslMode=Require)
            ▼
┌───────────────────────────────────────────────┐
│ Neon Free PostgreSQL 16                       │
│ - Region khuyến nghị: Singapore (ap-southeast-1)
│ - Tự áp dụng 14 migration EF Core khi API chạy│
└───────────────────────────────────────────────┘
```

Các tệp cấu hình đã chuẩn bị sẵn trong repository:
- [backend/Dockerfile](backend/Dockerfile) và [backend/.dockerignore](backend/.dockerignore): đóng gói API `.NET 10` trên ảnh Debian chính thức (đủ `ICU`/`tzdata` cho múi giờ Việt Nam).
- [render.yaml](render.yaml): Blueprint tạo nhanh Web Service trên Render.
- [frontend/vercel.json](frontend/vercel.json): cấu hình build Vite và rewrite mọi route Vue Router về `/index.html` để bấm F5 không bị lỗi 404.
- [frontend/.env.example](frontend/.env.example): mẫu biến `VITE_API_BASE_URL` cho Vercel.

---

## 2. Bước 1 — Tạo cơ sở dữ liệu PostgreSQL 16 trên Neon (0đ)

1. Đăng ký / đăng nhập tại [https://neon.tech](https://neon.tech) (có thể dùng tài khoản GitHub).
2. Tạo Project mới:
   - **Project name:** `pk-nk-hg-demo`
   - **Postgres version:** `16`
   - **Region:** chọn **AWS Asia Pacific (Singapore)** (`ap-southeast-1`) để gần người dùng tại Việt Nam.
3. Trong màn hình **Connect**, chọn nhánh mặc định và bật **Connection pooling** (khuyến nghị) hoặc lấy chuỗi **Direct connection** dạng:
   `postgresql://<user>:<password>@<host>/<db>?sslmode=require`
4. Lưu lại chuỗi kết nối này để dán vào biến `ConnectionStrings__Default` trên Render ở bước sau.
   > Backend đã hỗ trợ tự động chuyển chuỗi `postgresql://...` (kèm `sslmode`, `channel_binding`) sang định dạng `Npgsql`. Không cần sửa tay thành `Host=...;Port=...`.

---

## 3. Bước 2 — Triển khai Backend API lên Render Free (Docker)

### Cách A — Tạo nhanh bằng Blueprint (`render.yaml`)
1. Đăng nhập [https://dashboard.render.com](https://dashboard.render.com) bằng GitHub.
2. Chọn **New +** → **Blueprint**, kết nối tới repo `NNVHG/PK_NK_HG` (nhánh `main`).
3. Render đọc [render.yaml](render.yaml) và tự điền sẵn cấu hình Docker, vùng Singapore và sinh tự động khóa `Jwt__Secret`, `IdentitySecurity__HmacKey`.
4. Nhập giá trị còn thiếu:
   - `ConnectionStrings__Default`: dán chuỗi `postgresql://...` từ Neon.
   - `Cors__AllowedOrigins`: tạm điền `http://localhost:5173`, sau khi deploy Vercel xong ở Bước 3 sẽ quay lại cập nhật thành `https://<ten-du-an>.vercel.app`.

### Cách B — Tạo Web Service thủ công
1. Chọn **New +** → **Web Service** → chọn repo `NNVHG/PK_NK_HG`.
2. Điền các thông số cơ bản:
   - **Language / Runtime:** `Docker`
   - **Branch:** `main`
   - **Region:** `Singapore`
   - **Root Directory:** `backend`
   - **Dockerfile Path:** `./Dockerfile`
   - **Instance Type:** `Free`
   - **Health Check Path:** `/api/queue/display`
3. Thêm các biến môi trường (**Environment Variables**) dưới đây cho bản **Web Demo 5 vai trò**:

| Khóa biến môi trường | Giá trị khuyến nghị cho Demo | Ghi chú |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Development` | Cho phép nạp dữ liệu demo và mở Swagger UI. Luồng SMS OTP cần cấu hình gửi hợp lệ. |
| `ReverseProxy__TrustForwardedHeaders` | `true` | Tin cậy `X-Forwarded-For` / `X-Forwarded-Proto` từ proxy Render để rate limit nhận đúng IP. |
| `Seed__DemoUsers` | `true` | Tự động nạp 5 vai trò mẫu và kịch bản lâm sàng ở lần khởi động đầu. |
| `ConnectionStrings__Default` | `postgresql://...` | Chuỗi kết nối lấy từ Neon ở Bước 1. |
| `Jwt__Secret` | *(tự sinh chuỗi ngẫu nhiên ≥ 48 ký tự)* | Khóa ký JWT; tuyệt đối không dùng chuỗi ngắn hoặc đưa lên Git. |
| `IdentitySecurity__HmacKey` | *(tự sinh chuỗi ngẫu nhiên ≥ 48 ký tự khác với `Jwt__Secret`)* | Khóa băm HMAC định danh CCCD/Hộ chiếu. Không thay đổi khóa này khi đã có dữ liệu bệnh nhân. |
| `Cors__AllowedOrigins` | `https://<ten-du-an>.vercel.app` | Có thể nhập nhiều domain cách nhau bởi dấu phẩy `,`. |

Chỉ dùng một biến kết nối. Nếu nền tảng cấp `DATABASE_URL`, ứng dụng ưu tiên biến này khi có giá trị. Nếu để trống, ứng dụng đọc `ConnectionStrings__Default`.

Để gửi OTP thật qua Twilio, cấu hình `Enabled=true`, `AccountSid`, `AuthToken` và `From` cho cả hai nhóm `PatientActivation__Sms__*` và `PasswordRecovery__Sms__*` trong **Environment** của API Render. Ví dụ, khóa bật SMS kích hoạt là `PatientActivation__Sms__Enabled`. Với số nhận tại Việt Nam, dùng đúng Sender ID đã đăng ký trong `From` và đăng ký các mẫu SMS có tiền tố `[Sender ID]` tương ứng với nội dung trong mã nguồn. [Hướng dẫn SMS tại Việt Nam của Twilio](https://www.twilio.com/en-us/guidelines/vn/sms)

Trên Render, giữ `DevelopmentOtp__Enabled` ở giá trị mặc định `false` và dùng SMS Twilio cho Khôi phục mật khẩu và Kích hoạt tài khoản. Khi thiếu cấu hình SMS, API trả HTTP 503 và giao diện hướng dẫn thử lại hoặc liên hệ phòng khám. Mã OTP demo dành cho máy cục bộ và CSDL mẫu theo [README](README.md).

Khi kết nối một bản sao của CSDL đã có hồ sơ bệnh nhân, dùng khóa HMAC đã tạo các mã băm trong bản sao đó. Với bản demo dùng khóa đơn phiên bản 1, khôi phục giá trị gốc trong `IdentitySecurity__HmacKey`. Nếu có `IdentitySecurity__Keys__1`, giá trị này được ưu tiên hơn khóa đơn. Chỉ tạo khóa mới khi khởi tạo CSDL trống. Sau khi khởi động API, thử lại đăng nhập Bệnh nhân và người giám hộ. Nhập khóa trong Render **Environment** và giữ giá trị ngoài Git và nhật ký.

4. Bấm **Create Web Service** và chờ Render build Docker + khởi động (lần đầu thường mất khoảng 3–5 phút).
5. Khi trạng thái chuyển sang **Live**, kiểm tra nhanh bằng trình duyệt:
   - `https://<ten-service>.onrender.com/api/queue/display` → trả JSON hàng đợi công khai (HTTP 200).
   - `https://<ten-service>.onrender.com/swagger` → hiển thị Swagger UI (khi `ASPNETCORE_ENVIRONMENT=Development`).

---

## 4. Bước 3 — Triển khai Frontend Vue 3

### Vercel

1. Đăng nhập [https://vercel.com](https://vercel.com) bằng GitHub.
2. Chọn **Add New...** → **Project** → Import repository `NNVHG/PK_NK_HG`.
3. Cấu hình dự án:
   - **Framework Preset:** `Vite` (Vercel tự nhận từ [frontend/vercel.json](frontend/vercel.json)).
   - **Root Directory:** bấm **Edit** và chọn `frontend`.
4. Mở mục **Environment Variables**, thêm biến:
   - **Name:** `VITE_API_BASE_URL`
   - **Value:** `https://<ten-service>.onrender.com` *(origin của Backend trên Render, không thêm `/api` hoặc dấu `/` ở cuối)*.
   > **Lưu ý quan trọng về CSP trên Vercel:** `frontend/vercel.json` hiện đang cố định origin API trong `connect-src 'self' https://pk-nk-hg.onrender.com`. Nếu bạn thay đổi `VITE_API_BASE_URL` sang origin khác, **bắt buộc phải cập nhật đồng thời `connect-src` trong `frontend/vercel.json`**. Do trình duyệt áp dụng **đồng thời tất cả chính sách CSP** (cả HTTP header `Content-Security-Policy` từ `vercel.json` lẫn thẻ `<meta http-equiv="Content-Security-Policy">` do bản build Vite sinh ra — [MDN Multiple Content Security Policies](https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/Content-Security-Policy#multiple_content_security_policies)), nếu chỉ cập nhật `VITE_API_BASE_URL` lúc build mà quên sửa HTTP header thì yêu cầu API vẫn bị trình duyệt chặn.
5. Bấm **Deploy** và đợi khoảng 1–2 phút để nhận URL miễn phí dạng `https://<ten-du-an>.vercel.app`.

### Render Static Site

1. Chọn repo và nhánh triển khai. Đặt **Root Directory** là `frontend`, **Build Command** là `npm ci && npm run build` và **Publish Directory** là `dist`.
2. Trong **Environment**, đặt `VITE_API_BASE_URL` là origin của Web Service API như ở cấu hình trên.
3. Trong **Redirects/Rewrites**, thêm **Rewrite** với **Source** `/*` và **Destination** `/index.html`. Lưu quy tắc và mở trực tiếp `/login`, `/book-appointment` và `/queue/display`, sau đó thử tải lại. [Hướng dẫn Rewrite của Render](https://render.com/docs/redirects-rewrites)
4. Trong **Headers** của Static Site, thêm 5 HTTP security headers (áp dụng cho đường dẫn `/*`) để đồng bộ với bản dựng Vite và `vercel.json`:
   - `Content-Security-Policy`: `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https://img.vietqr.io; font-src 'self' data:; media-src 'self' blob:; connect-src 'self' https://pk-nk-hg.onrender.com; object-src 'none'; base-uri 'self'; form-action 'self' https://sandbox.vnpayment.vn/isp-svc/payment/pay https://sandbox.vnpaytest.vn/isp-svc/payment/pay; frame-ancestors 'none'` (nếu dùng hoặc đổi `VITE_API_BASE_URL` sang origin API khác ngoài `https://pk-nk-hg.onrender.com`, cần cập nhật đồng thời origin đó vào HTTP header trên Render Dashboard vì trình duyệt áp dụng đồng thời cả HTTP header và thẻ `<meta>` CSP).
   - `X-Content-Type-Options`: `nosniff`
   - `X-Frame-Options`: `DENY`
   - `Referrer-Policy`: `strict-origin-when-cross-origin`
   - `Permissions-Policy`: `camera=(self), microphone=(), geolocation=()`

---

## 5. Bước 4 — Gắn CORS và kiểm thử sau khi lên mạng

1. Trong **Environment** của Web Service API trên Render, đặt `Cors__AllowedOrigins` thành origin đã triển khai của frontend rồi lưu cấu hình.
2. Mở frontend đã triển khai và kiểm tra các điểm sau:
   - Trang chủ công khai tải nhanh, đặt lịch trực tuyến hoạt động bình thường.
   - Bấm **F5** trên các đường dẫn con như `/login` hoặc `/patient/dashboard` không bị lỗi 404.
   - Đăng nhập thử 5 vai trò theo bảng tài khoản mẫu trong mục 5.1 của [README.md](README.md), với CSDL demo chỉ chứa dữ liệu tổng hợp.

---

## 6. Lưu ý quan trọng khi vận hành bản Demo miễn phí

1. **Giấc ngủ 15 phút trên Render Free (Cold start):**
   - Gói Render Free tự đưa container vào trạng thái ngủ nếu không có truy cập trong 15 phút; lượt truy cập đầu tiên sau khi ngủ cần khoảng **30–50 giây** để thức dậy.
   - **Mẹo khi bảo vệ đồ án / gửi giảng viên chấm:** tạo một tài khoản miễn phí trên [UptimeRobot](https://uptimerobot.com) hoặc Cron-job.org, đặt HTTP monitor ping `GET https://<ten-service>.onrender.com/api/queue/display` mỗi **10 phút** trong ngày bảo vệ để Backend luôn ấm.
2. **Lưu trữ ảnh X-quang / ảnh chụp trong miệng (`uploads/images`):**
   - Backend hiện lưu tệp ảnh trực tiếp trên đĩa của container (`/app/uploads/images`). Trên gói Render Free không có ổ đĩa bền vững (Persistent Disk), dữ liệu trong PostgreSQL Neon được giữ lâu dài nhưng các tệp ảnh mới upload trong phiên chạy sẽ bị xóa khi Render khởi động lại hoặc rebuild container.
3. **Thanh toán VNPAY (phương thức chính thức của đồ án) & Viettel TTS (tùy chọn):**
   - **VNPAY** (QR PAY tại quầy và trả góp qua thẻ tín dụng, `F_BIL_03`) là phương thức thanh toán chính thức của đồ án. Trên bản demo online (chế độ `Development` dùng CSDL demo tổng hợp), cấu hình trên Render Web Service API bộ biến Sandbox: `VnpaySandbox__Enabled=true`, `VnpaySandbox__TerminalCode`, `VnpaySandbox__HashSecret` và đặt `VnpaySandbox__ReturnUrl` theo đúng origin frontend đã triển khai (ví dụ `https://<ten-frontend>.onrender.com/management/invoices/vnpay-result` hoặc `https://<ten-du-an>.vercel.app/management/invoices/vnpay-result`); có thể bổ sung `VnpayInstallmentSandbox__*` để thử luồng trả góp qua cổng VNPAY và xem chi tiết cấu hình Production/Sandbox tại [VNPAY_THANH_TOAN_TRA_GOP.md](VNPAY_THANH_TOAN_TRA_GOP.md).
   - Nếu dùng giọng đọc TV tiếng Việt, thêm biến `ViettelTts__Token` trên Render (nếu bỏ trống hoặc hết hạn mức, TV vẫn tự phát chuông *Bing Bong* và hiển thị số bình thường).
4. **Chuyển sang môi trường Production thật (khi triển khai cho phòng khám):**
   - Tạo CSDL riêng cho Production. Chỉ dùng dữ liệu tổng hợp trong CSDL demo công khai, vì các tài khoản demo có thông tin đăng nhập được công bố.
   - Đổi `ASPNETCORE_ENVIRONMENT=Production` và `Seed__DemoUsers=false`.
   - Cấp sẵn `Seed__AdminPhone` và `Seed__AdminPassword` mạnh để khởi tạo 1 tài khoản Admin duy nhất.
   - Bổ sung ổ đĩa bền vững (Persistent Disk) gắn vào `/app/uploads` hoặc chuyển dịch vụ lưu ảnh sang kho đối tượng đám mây, đồng thời cấu hình SMS OTP thật và VNPAY Production theo mục 8 của [README.md](README.md).
