# Tích hợp VNPAY Sandbox

## Phạm vi demo

VNPAY Sandbox nằm trong **Tra cứu & thu hóa đơn điều trị → Thu tiền và biên lai**. Admin và Lễ tân/Thu ngân chọn **Qua VNPAY** trong phần **Thanh toán** của hóa đơn còn tiền phải thu. Máy chủ đối chiếu hóa đơn và dùng số còn phải thu sau chiết khấu, tính bằng VND. Giao dịch thử có kết quả riêng. Các khoản thu thực tế tiếp tục được ghi nhận theo luồng thu tiền mặt và chuyển khoản của phòng khám.

## Thiết lập cục bộ

Bật `VnpaySandbox__Enabled` trong `secrets.json` cục bộ và điền hai giá trị từ email VNPAY. `start-dev.ps1` nạp các trường dưới đây khi khởi động API. Mẫu chia sẻ nằm trong [secrets.example.json](secrets.example.json).

| Biến | Giá trị |
|---|---|
| `VnpaySandbox__Enabled` | `true` để bật trong Development |
| `VnpaySandbox__TerminalCode` | Mã Website (`vnp_TmnCode`) từ email |
| `VnpaySandbox__HashSecret` | Khóa ký (`vnp_HashSecret`) từ email |
| `VnpaySandbox__PaymentUrl` | URL trang thanh toán TEST trong email |
| `VnpaySandbox__ReturnUrl` | `http://localhost:5173/management/invoices/vnpay-result` khi chạy cục bộ |

Khởi động lại API sau khi sửa cấu hình. Giữ khóa ký và thông tin thẻ thử trong nguồn cấu hình riêng. Tài liệu báo cáo chỉ cần mô tả các trường và dẫn nguồn.

## Luồng kiểm thử

1. Đăng nhập Lễ tân/Thu ngân hoặc Admin và mở hóa đơn đang chờ thu trong dữ liệu demo.
2. Xác nhận hóa đơn, nhấn **Thanh toán**, chọn **Qua VNPAY** và bấm **Thanh toán thử VNPAY** ở phần bên dưới.
3. Trên trang VNPAY có nhãn **Test**, mở **Thẻ nội địa và tài khoản ngân hàng**, chọn **NCB** và dùng thông tin thẻ thử nghiệm trong email.
4. Trang kết quả tại đồ án hiển thị trạng thái trả về đã kiểm chữ ký và trạng thái thông báo IPN. Nếu chưa nhận IPN, có thể dùng **Kiểm tra lại**.
5. Để thử IPN từ VNPAY, cung cấp URL HTTPS công khai của API Sandbox có đường dẫn `/api/vnpay/sandbox/ipn` cho VNPAY hoặc cấu hình trong trang quản trị Sandbox theo tài khoản. VNPAY cần truy cập được URL từ máy chủ của họ. Với cấu hình localhost, có thể kiểm thử đường quay về trình duyệt và xem trạng thái IPN đang chờ.

Phiên thử kéo dài 15 phút trên cổng VNPAY. API giữ phiên và trạng thái IPN trong bộ nhớ của tiến trình Development tối đa 2 giờ. Khởi động lại API sẽ làm mất các phiên thử còn mở.

## Mô tả kỹ thuật cho báo cáo

```mermaid
sequenceDiagram
  actor User as Lễ tân hoặc Admin
  participant App as Đồ án nha khoa
  participant Gateway as VNPAY Sandbox
  User->>App: Mở thanh toán thử trên hóa đơn
  App->>App: Tính số còn phải thu và ký HMAC-SHA512
  App-->>User: URL giao dịch Sandbox
  User->>Gateway: Thao tác thanh toán thử
  Gateway-->>User: ReturnUrl có kết quả đã ký
  User->>App: Yêu cầu kiểm tra kết quả
  Gateway->>App: IPN, nếu đã cấu hình
  App->>App: Kiểm chữ ký, mã Website, mã phiên và số tiền
  App-->>Gateway: RspCode và Message
  App-->>User: Kết quả thử và trạng thái IPN
```

Yêu cầu PAY 2.1.0 dùng mã tham chiếu ngẫu nhiên, thời gian Việt Nam và số tiền nhân 100 theo hợp đồng VNPAY. Trình duyệt chỉ hiển thị kết quả sau khi máy chủ kiểm chữ ký và đối chiếu phiên của tài khoản. IPN ghi trạng thái thử đúng một lần. API xử lý lại thông báo lặp bằng mã xác nhận đã nhận. Dữ liệu thử được giữ riêng trong bộ nhớ, độc lập với giao dịch thu tiền, công nợ và doanh thu.

## Tài liệu tham khảo

- Email cấp môi trường Test của VNPAY do nhóm đồ án tiếp nhận, dùng để đối chiếu cấu hình riêng và thông tin thẻ thử.
- [VNPAY Sandbox – Giới thiệu, quy trình tích hợp và môi trường thử](https://sandbox.vnpaytest.vn/apis/docs/gioi-thieu/).
- [VNPAY – Đặc tả PAY 2.1.0, URL thanh toán, IPN và ReturnUrl](https://sandbox.vnpaytest.vn/apis/docs/thanh-toan-pay/pay.html).
- [VNPAY Sandbox – Trang demo thanh toán của nhà cung cấp](https://sandbox.vnpaytest.vn/apis/vnpay-demo/).
