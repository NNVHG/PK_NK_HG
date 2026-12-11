# Tích hợp VNPAY Sandbox

## Phạm vi demo

VNPAY Sandbox nằm trong **Tra cứu & thu hóa đơn điều trị → Thu tiền và biên lai**. Admin và Lễ tân/Thu ngân bấm **Thanh toán QR VNPAY** để mở cổng thử và chọn **App Ngân hàng và Ví điện tử (VNPAYQR)** trên cổng. Máy chủ đối chiếu hóa đơn và dùng số còn phải thu sau chiết khấu, tính bằng VND. Theo cập nhật DL-392 ngày 12/12/2026 phục vụ demo đồ án trên `localhost` (nơi máy chủ VNPAY không gọi được IPN công khai), khi `ReturnUrl` (đúng thu ngân tạo phiên) hoặc `IPN` trả về kết quả `00/00` kèm chữ ký HMAC-SHA512 hợp lệ, máy chủ lưu phiên vào `VnpayPaymentAttempts`, ghi một `PaymentTransaction` (`VNPAY`) và tất toán hóa đơn (cùng chống ghi trùng). Các khoản thu thực tế khác tiếp tục thực hiện qua tiền mặt hoặc chuyển khoản.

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
2. Xác nhận hóa đơn, nhấn **Thanh toán**, rồi bấm **Thanh toán QR VNPAY** để chuyển ngay đến cổng thử.
3. Trên trang VNPAY có nhãn **Test**, chọn **App Ngân hàng và Ví điện tử (VNPAYQR)** và kiểm tra mã QR cùng số tiền. Để hoàn tất giao dịch thử, dùng ứng dụng hoặc công cụ thanh toán QR Sandbox do VNPAY cấp cho merchant.
4. Trang kết quả tại đồ án hiển thị trạng thái trả về đã kiểm chữ ký và trạng thái thông báo IPN. Nếu chưa nhận IPN, có thể dùng **Kiểm tra lại**.
5. Để thử IPN từ VNPAY, cung cấp URL HTTPS công khai của API Sandbox có đường dẫn `/api/vnpay/sandbox/ipn` cho VNPAY hoặc cấu hình trong trang quản trị Sandbox theo tài khoản. VNPAY cần truy cập được URL từ máy chủ của họ. Với cấu hình localhost, có thể kiểm thử đường quay về trình duyệt và xem trạng thái IPN đang chờ.

Phiên thử kéo dài 15 phút trên cổng VNPAY. API giữ phiên và trạng thái IPN trong bộ nhớ của tiến trình Development tối đa 2 giờ. Khởi động lại API sẽ làm mất các phiên thử còn mở.

Cổng thử của merchant này trả “Ngân hàng thanh toán không được hỗ trợ” khi truyền sẵn `vnp_BankCode=VNPAYQR`. Sandbox để khách chọn QR trên cổng. Tham số chọn QR vẫn được gửi trong môi trường Production. [Đặc tả PAY 2.1.0](https://sandbox.vnpayment.vn/apis/docs/thanh-toan-pay/pay.html)

Lượt kiểm tra 11/12/2026 dùng hóa đơn cô lập còn nợ **690.000 đồng**. Mã QR VNPAY hiển thị và giải mã được. Hủy trên cổng trả mã `24` về màn kết quả. Thử riêng với thẻ NCB Sandbox thành công, trả mã `00` về đồ án và IPN hiển thị đang chờ. Số dư và lịch sử thu của hóa đơn giữ nguyên sau cả hai ca. Chưa hoàn tất ca thanh toán qua quét QR bằng ứng dụng Sandbox của đối tác.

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
