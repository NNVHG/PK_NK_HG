# Thanh toán VNPAY và chuyển đổi trả góp qua thẻ

Cập nhật ngày 06/12/2026 · PK_NK_HG · F_BIL_03

## Thanh toán tại quầy

Tại **Tra cứu & thu hóa đơn điều trị → Thanh toán**, Admin hoặc Lễ tân/Thu ngân chọn **Tiền mặt** hoặc **Qua VNPAY**. Cổng VNPAY thu toàn bộ số tiền còn phải trả trên hóa đơn tại thời điểm tạo phiên. Nếu trước đó đã có một lần thu hợp lệ, số tiền gửi VNPAY là phần còn nợ. Phiên dùng số nguyên VND, quy đổi sang đơn vị API bằng cách nhân 100 và hết hạn sau 15 phút. Mức tối thiểu đang dùng là 5.000 đồng theo FAQ của cổng PAY. Cấu hình cụ thể cần đối chiếu hợp đồng. [Đặc tả PAY 2.1.0](https://sandbox.vnpayment.vn/apis/docs/thanh-toan-pay/pay.html) · [FAQ VNPAY](https://sandbox.vnpayment.vn/apis/docs/faqs/)

| Bước | Xử lý |
|---|---|
| Tạo phiên | API kiểm tra vai trò, tài khoản, ca khám đã hoàn tất, công nợ và phiên đang mở. Bản ghi PostgreSQL giữ mã tham chiếu, hóa đơn, người tạo, số tiền, thời gian và trạng thái. URL được ký HMAC-SHA512 ở máy chủ. |
| Khách thanh toán | Trình duyệt chuyển sang cổng VNPAY. Đồ án lưu mã giao dịch để đối soát và giao việc nhập thông tin thẻ cho cổng thanh toán. |
| Trở về | Backend xác minh chữ ký, mã tham chiếu, số tiền và thu ngân tạo giao dịch. Trang kết quả đọc trạng thái đã lưu. Khi IPN chưa đến, hiển thị chờ xác nhận. |
| IPN | Backend xác minh chữ ký, Terminal Code, mã giao dịch, số tiền và kết quả. IPN thành công ghi khoản thu VNPAY, cập nhật công nợ và ghi audit trong một giao dịch DB. IPN gửi lại nhận phản hồi theo giao thức và chỉ có một khoản thu. |
| Biên lai và báo cáo | Lịch sử thu, biên lai K80, hóa đơn ở Cổng Bệnh nhân và báo cáo doanh thu hiện phương thức VNPAY. Ngày thu lấy theo thời điểm thanh toán VNPAY đã ký. Sandbox tách riêng trong Development và chỉ ghi trạng thái thử. |
| Đối soát ngoại lệ | Trong thời gian phiên đang mở, chặn thu tiền mặt, xác nhận chuyển khoản thủ công và thay đổi hóa đơn có thể làm lệch số phải thu. Khi IPN thành công đến trễ mà hóa đơn đã tất toán hoặc thay đổi, lưu trạng thái cần đối soát và audit, giữ nguyên sổ thu của hóa đơn. Thu ngân đối chiếu lịch sử VNPAY trước khi thu lại nếu khách đã thực hiện thanh toán ở phiên hết hạn. |

## Cấu hình và nghiệm thu Production

Chỉ bật sau khi VNPAY cấp Terminal Code, khóa ký, URL thanh toán cho tài khoản Production và xác nhận địa chỉ IPN của đơn vị bán hàng. Hạn mức, phí, đối soát và hoàn tiền theo điều khoản áp dụng cho phòng khám. [Điều khoản VNPAY đối với đơn vị bán hàng](https://vnpay.vn/chinh-sach/dieu-khoan-dieu-kien-sddv-vnpay-bsddv.html)

| Nội dung | Thiết lập |
|---|---|
| Migration | Áp dụng `AddVnpayPaymentAttempts` trước khi đưa API mới vào sử dụng. Chạy trên PostgreSQL cô lập để kiểm migration trước khi áp dụng vào DB triển khai. |
| Môi trường | `ASPNETCORE_ENVIRONMENT=Production`. Bật `VnpayPayment__Enabled=true` khi đã hoàn tất cấu hình. |
| Thông tin ký | Nạp `VnpayPayment__TerminalCode` và `VnpayPayment__HashSecret` trong cấu hình bí mật của máy chủ. Dùng bộ giá trị Production VNPAY cấp riêng. |
| Cổng thanh toán | `VnpayPayment__PaymentUrl=https://pay.vnpay.vn/vpcpay.html`. Đối chiếu URL này với bộ thông tin VNPAY cấp trước khi bật. API và trình duyệt kiểm tra tên miền, HTTPS và đường dẫn cổng. |
| Trang quay về | `VnpayPayment__ReturnUrl=https://<web-phong-kham>/management/invoices/vnpay-result`. Hạ tầng frontend cần hỗ trợ chuyển thẳng vào đường dẫn Vue này. |
| IPN | Gửi VNPAY địa chỉ GET `https://<api-phong-kham>/api/vnpay/payment/ipn`. Cho phép VNPAY gọi qua HTTPS. Điểm nhận xác minh chữ ký VNPAY và trả JSON theo đặc tả. |
| Đối chiếu vận hành | Trước khi mở thu thật, chạy ca thành công, hủy, trì hoãn và gửi lại IPN trên môi trường nghiệm thu có IPN công khai, so số tiền, mã giao dịch, biên lai và báo cáo. Kiểm tra log hạ tầng để tránh lưu tham số ký từ URL và xác minh cấu hình IP thực qua proxy theo hạ tầng triển khai. |

**Giới hạn hiện tại:** Chưa có tài khoản Production được cấp và chưa nghiệm thu IPN từ hệ thống VNPAY thật. Chức năng đang tắt mặc định. API QUERYDR, hoàn tiền VNPAY và xử lý bút toán ngoại lệ từ giao diện chưa tích hợp. Luồng hoàn tiền mặt/chuyển khoản hiện chặn hóa đơn chứa khoản VNPAY khi thao tác có phát sinh chi hoàn. Khi đối soát phát hiện giao dịch thất lạc hoặc cần hoàn tiền, Admin kiểm tra cổng đối tác và xử lý theo quy trình đã thống nhất với VNPAY. Kết quả từ cổng đối tác chưa tự cập nhật sổ hóa đơn của đồ án. Giữ khả năng nhận IPN cho đến khi đối soát xong các giao dịch đang mở trước khi tắt cấu hình hoặc đổi thông tin ký. [Đặc tả QUERYDR và REFUND](https://sandbox.vnpayment.vn/apis/docs/truy-van-hoan-tien/querydr%26refund.html) · [Môi trường Sandbox](VNPAY_SANDBOX.md)

## Nghiên cứu chuyển đổi trả góp qua thẻ

| Phương án | Cách hoạt động | Mức phù hợp |
|---|---|---|
| QR Trả góp tại quầy | Thu ngân dùng VNPAY Merchant View/Merchant App để tạo QR trả góp. Khách thanh toán từ nguồn thẻ tín dụng đủ điều kiện trên ứng dụng ngân hàng và cung cấp mã chuẩn chi theo hướng dẫn. Trạng thái thanh toán và kết quả chuyển đổi trả góp cần được kiểm tra riêng. [Hướng dẫn Merchant View](https://doitac-download.vnpay.vn/merchant-view-file/hdsd-mv/pages/vi/6-tien-ich-vnpay-qr/qr-tra-gop/1-chuc-nang-tao-ma-qr-tra-gop-va-nhap-ma-chuan-chi.html) | Phù hợp thử nghiệm tại quầy khi VNPAY xác nhận dịch vụ trả góp trên tài khoản merchant. |
| Cổng Thanh toán Trả góp VNPAY | Website khởi tạo giao dịch theo đặc tả trả góp riêng của VNPAY. Khách chọn phương án đủ điều kiện và ngân hàng xử lý chuyển đổi. [Đặc tả tích hợp Installment](https://sandbox.vnpayment.vn/apis/docs/thanh-toan-installment/installment.html) | Phù hợp giai đoạn sau khi hợp đồng yêu cầu thao tác trực tiếp từ đồ án và có thông số tích hợp, môi trường nghiệm thu và quy trình hoàn trả riêng. |
| Thu nhiều đợt theo tiến độ điều trị | Thu ngân ghi từng khoản thực nhận theo tiến độ và hệ thống lưu dư nợ với phòng khám. Quy trình này đã thuộc F_BIL_03. | Phù hợp khi khách dùng tiền mặt hoặc khi chọn trả từng đợt trực tiếp cho phòng khám. |

Ngân hàng phát hành và hợp đồng merchant quyết định thẻ đủ điều kiện, số tiền tối thiểu, kỳ hạn, lãi suất, phí và quy trình đổi/hủy sau thanh toán. Khi chuyển đổi bị từ chối, giao dịch thẻ ban đầu có thể vẫn được ghi nợ theo điều khoản. Cần kiểm tra riêng kết quả thanh toán cho phòng khám và kết quả chuyển đổi của chủ thẻ trước khi thông báo cho khách. [QR Trả góp của VNPAY](https://vnpay.vn/giai-phap-qr-tra-gop-chot-don-hang-gia-tri-cao-0gxj1xky3xa) · [Điều kiện giao dịch trả góp](https://design.vnpay.vn/web/vnpay/cong-thanh-toan/static/pages/giao-dich-tra-gop/1-nhan-hoa-don.html)

**Phương án cho đồ án:** Thử quy trình QR Trả góp bằng Merchant View trước khi xây API riêng. Khi đã có xác nhận khoản thu cho phòng khám, đồ án cần ghi một giao dịch theo số tiền thực nhận cho hóa đơn. Lịch trả từng kỳ do ngân hàng theo dõi. Ví dụ minh họa, hóa đơn 12 triệu đồng có một khoản thu 12 triệu đồng sau khi VNPAY xác nhận. Nếu ngân hàng duyệt kỳ hạn 6 tháng thì nghĩa vụ theo kỳ nằm tại ngân hàng. Giao dịch QR tạo ngoài đồ án chỉ tự cập nhật khi VNPAY cung cấp kênh đối soát liên kết được với hóa đơn và tính năng đó đã được tích hợp.

Để chuyển từ nghiên cứu sang thí điểm, xác nhận với VNPAY tài khoản phòng khám có được cấp QR Trả góp hay API trả góp, danh sách ngân hàng/thẻ, hạn mức và phí, cách lấy mã giao dịch để ghép hóa đơn, kỳ đối soát, hoàn tiền và xử lý khi ngân hàng từ chối chuyển đổi. Tính năng trả góp qua thẻ hiện ở mức nghiên cứu.
