# Thanh toán VNPAY và chuyển đổi trả góp qua thẻ

Cập nhật ngày 06/12/2026 · PK_NK_HG · F_BIL_03

## Thanh toán tại quầy

Tại **Tra cứu & thu hóa đơn điều trị → Thanh toán**, Admin hoặc Lễ tân/Thu ngân bấm **Thanh toán QR VNPAY** để mở cổng VNPAY. Yêu cầu đã ký gửi `vnp_BankCode=VNPAYQR` ở Production. Với merchant Sandbox hiện tại, chọn phương thức **VNPAYQR** trên cổng thử để mở mã. Cổng VNPAY thu toàn bộ số tiền còn phải trả trên hóa đơn tại thời điểm tạo phiên. Nếu trước đó đã có một lần thu hợp lệ, số tiền gửi VNPAY là phần còn nợ. Phiên dùng số nguyên VND, quy đổi sang đơn vị API bằng cách nhân 100 và hết hạn sau 15 phút. Mức tối thiểu đang dùng là 5.000 đồng theo FAQ của cổng PAY. Cấu hình cụ thể cần đối chiếu hợp đồng. [Đặc tả PAY 2.1.0](https://sandbox.vnpayment.vn/apis/docs/thanh-toan-pay/pay.html) · [FAQ VNPAY](https://sandbox.vnpayment.vn/apis/docs/faqs/)

| Bước | Xử lý |
|---|---|
| Tạo phiên | API kiểm tra vai trò, tài khoản, ca khám đã hoàn tất, công nợ và phiên đang mở. Bản ghi PostgreSQL giữ mã tham chiếu, hóa đơn, người tạo, số tiền, thời gian và trạng thái. URL được ký HMAC-SHA512 ở máy chủ. |
| Khách thanh toán | Trình duyệt chuyển sang màn hình quét QR của VNPAY. Khách quét mã bằng ứng dụng hỗ trợ. Đồ án lưu mã giao dịch để đối soát. |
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

## Các luồng trả góp qua thẻ

| Phương án | Cách hoạt động | Mức phù hợp |
|---|---|---|
| QR Trả góp tại quầy | Thu ngân dùng VNPAY Merchant View/Merchant App để tạo QR trả góp. Khách thanh toán từ nguồn thẻ tín dụng đủ điều kiện trên ứng dụng ngân hàng và cung cấp mã chuẩn chi theo hướng dẫn. Trạng thái thanh toán và kết quả chuyển đổi trả góp cần được kiểm tra riêng. [Hướng dẫn Merchant View](https://doitac-download.vnpay.vn/merchant-view-file/hdsd-mv/pages/vi/6-tien-ich-vnpay-qr/qr-tra-gop/1-chuc-nang-tao-ma-qr-tra-gop-va-nhap-ma-chuan-chi.html) | Phù hợp thử nghiệm tại quầy khi VNPAY xác nhận dịch vụ trả góp trên tài khoản merchant. |
| Cổng Thanh toán Trả góp VNPAY | Thu ngân lấy ngân hàng và kỳ hạn theo số dư, sau đó mở cổng do VNPAY lưu trữ để khách thanh toán qua thẻ tín dụng. | Đã triển khai nhánh Sandbox theo đặc tả v2.1.1. Cần hồ sơ thử và xác nhận cấu hình từ VNPAY để nghiệm thu. |

Theo DL-396, khoản thu tiền mặt mới phải bằng toàn bộ số còn nợ. Hóa đơn đã thu một phần trước đây vẫn hiển thị lịch sử và cho phép xử lý số dư còn lại. Ngân hàng xử lý lịch trả góp theo kỳ. Đối soát chuyển khoản thực tế vẫn phản ánh đúng số tiền đã nhận.

Ngân hàng phát hành và hợp đồng merchant quyết định thẻ đủ điều kiện, số tiền tối thiểu, kỳ hạn, lãi suất, phí và quy trình đổi/hủy sau thanh toán. Khi chuyển đổi bị từ chối, giao dịch thẻ ban đầu có thể vẫn được ghi nợ theo điều khoản. Cần kiểm tra riêng kết quả thanh toán cho phòng khám và kết quả chuyển đổi của chủ thẻ trước khi thông báo cho khách. [QR Trả góp của VNPAY](https://vnpay.vn/giai-phap-qr-tra-gop-chot-don-hang-gia-tri-cao-0gxj1xky3xa) · [Điều kiện giao dịch trả góp](https://design.vnpay.vn/web/vnpay/cong-thanh-toan/static/pages/giao-dich-tra-gop/1-nhan-hoa-don.html)

## Trả góp qua thẻ tại quầy

Cần tài khoản Merchant View của phòng khám đã được VNPAY cấp quyền QR Trả góp. Biến cấu hình máy chủ `VnpayInstallment__Enabled=true` mở ghi nhận tại quầy và mặc định tắt. Môi trường chạy thử dùng cơ sở dữ liệu cô lập. [Tài khoản Merchant View](https://doitac.vnpay.vn/hdsd/pages/hdsd-merchant-omni/faq.html)

1. Trong **Tra cứu & thu hóa đơn điều trị → Thanh toán → Trả góp qua thẻ**, đối chiếu mã hóa đơn và số tiền còn phải thu.
2. Mở **VNPAY Merchant View** và tạo QR trả góp với đúng mã hóa đơn và số tiền gốc. Khách dùng nguồn thẻ tín dụng đủ điều kiện. Thao tác về thẻ và mã chuẩn chi thực hiện trong Merchant View hoặc ứng dụng ngân hàng. [Hướng dẫn QR trả góp](https://doitac-download.vnpay.vn/merchant-view-file/hdsd-mv/pages/vi/6-tien-ich-vnpay-qr/qr-tra-gop/1-chuc-nang-tao-ma-qr-tra-gop-va-nhap-ma-chuan-chi.html)
3. Khi Merchant View cho thấy giao dịch thanh toán thành công, nhập **mã giao dịch VNPAY**, **số tiền gốc** và **kết quả chuyển đổi đang hiển thị**, rồi xác nhận đối chiếu. Thanh toán thành công và quyết định chuyển đổi là hai trạng thái riêng. Khi ngân hàng đang xét hoặc từ chối chuyển đổi nhưng giao dịch thanh toán đã thành công, khoản thu vẫn được ghi một lần. Theo dõi kết quả chuyển đổi tiếp theo trên Merchant View. [Điều kiện giao dịch trả góp](https://design.vnpay.vn/web/vnpay/cong-thanh-toan/static/pages/giao-dich-tra-gop/qua-merchant/1-giao-dich-tra-gop-merchant.html)
4. Kiểm tra số dư, lịch sử và biên lai K80. Hệ thống ghi phương thức `VNPAY`, nguồn `VNPAY_INSTALLMENT`, mã giao dịch, người xác nhận và trạng thái chuyển đổi tại lúc ghi nhận. Số tiền gốc phải bằng công nợ hiện tại. Nếu đã thu một phần, chỉ mở QR theo phần còn nợ. Khi có phiên PAY đang xử lý hoặc cần đối soát, đối chiếu và giải quyết phiên đó trước khi ghi thêm.

Kỳ hạn, phí và lịch trả hàng tháng do ngân hàng quản lý. Biên lai phòng khám phản ánh một khoản thu cho hóa đơn. Báo cáo doanh thu tiếp tục gộp khoản này trong phương thức VNPAY.

### Phạm vi tích hợp và điều kiện nghiệm thu

Luồng tại quầy dùng đối soát thủ công. Đồ án không nhận thông tin thẻ hoặc mã chuẩn chi, không tự xác minh giao dịch từ Merchant View và không tự cập nhật trạng thái chuyển đổi sau khi đã ghi. Khi dữ liệu không khớp, giữ giao dịch thực tế để đối soát với đơn vị cung cấp dịch vụ trước khi thực hiện thêm khoản thu hoặc hoàn tiền.

## Tích hợp API Installment Sandbox

Trong **Tra cứu & thu hóa đơn điều trị → Thanh toán → Trả góp qua thẻ**, thu ngân lấy các phương án theo toàn bộ số còn phải thu, chọn ngân hàng, loại thẻ và kỳ hạn. Màn hình hiển thị số tiền gốc, số tiền mỗi kỳ và tổng trả góp. Máy chủ kiểm tra lại phương án và phí trước khi mở trang thanh toán do VNPAY lưu trữ. Khách nhập thông tin thẻ và OTP trên cổng VNPAY.

Nhánh trực tiếp chỉ chạy trong Development. Kết quả Return đọc trạng thái, còn IPN đã xác minh cập nhật phiên thử trong bộ nhớ tiến trình. Phiên hết hiệu lực sau hai giờ hoặc khi khởi động lại API. Giao dịch thử không tạo khoản thu, không cập nhật công nợ, không cấp biên lai và không mở phát thuốc.

### Thông tin cần xin VNPAY

1. Bật sản phẩm **Installment Sandbox** cho tài khoản merchant và cấp `tmnCode`, khóa HMAC, `clientId`, `username`, `password`, cùng `clientSecret` nếu hồ sơ merchant yêu cầu. Xin Sandbox base URL, phiên bản đặc tả và đường dẫn cho xác thực, tra kỳ hạn, khởi tạo, mở cổng. Bản PDF v2.1.1 và bản HTML v2.1.0 có khác biệt về đường dẫn tra kỳ hạn và chuỗi ký. [PDF v2.1.1](https://sandbox.vnpayment.vn/apis/files/VNPAY%20Installment%20Payment_Techspec%202.1.1-VN.pdf) · [HTML v2.1.0](https://sandbox.vnpayment.vn/apis/docs/thanh-toan-installment/installment.html)
2. Đăng ký URL IPN HTTPS công khai `https://<api-thu-nghiem>/api/vnpay/installment/sandbox/ipn`. Xác nhận URL Return và Cancel được chấp nhận, phương thức IPN, yêu cầu IP whitelist và quy tắc gửi lại IPN.
3. Xin mẫu phản hồi có chữ ký của tra kỳ hạn, khởi tạo, Return và IPN. Xác nhận cách mã hóa URL khi ký, thuật toán HMAC và `vnp_Amount` là tiền gốc hay tổng đã gồm phí. Nhánh này yêu cầu phản hồi khởi tạo có chữ ký hợp lệ.
4. Xin bộ ngân hàng, loại thẻ, kỳ hạn, hạn mức và phí được bật cho merchant, thẻ thử tương ứng, OTP thử, hồ sơ tổng hợp và kịch bản thành công, bị từ chối, khách hủy, IPN lặp hoặc đến chậm.

Gửi yêu cầu qua đầu mối đang cấp merchant hoặc hỗ trợ tích hợp VNPAY. Xin quy trình tra soát và hoàn tiền trước khi đánh giá thu thật. [Hỗ trợ kỹ thuật VNPAY](https://sandbox.vnpayment.vn/apis/contact/)

### Cấu hình máy chủ

| Biến môi trường | Giá trị |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Development`, API chạy với cơ sở dữ liệu thử riêng. |
| `VnpayInstallmentSandbox__Enabled` | `true` khi đủ cấu hình. Mặc định tắt. |
| `VnpayInstallmentSandbox__TerminalCode`, `__HashSecret`, `__ClientId`, `__Username`, `__Password`, `__ClientSecret` | Dùng bộ riêng cho Installment Sandbox. Các mục viết rút gọn đều có tiền tố `VnpayInstallmentSandbox`. Lưu bí mật ở máy chủ. |
| `VnpayInstallmentSandbox__BaseUrl` | Mặc định `https://sandbox.vnpayment.vn/isp-svc/`. Đối chiếu theo hồ sơ được cấp. |
| `VnpayInstallmentSandbox__ReturnUrl`, `VnpayInstallmentSandbox__CancelUrl` | URL web có đường dẫn lần lượt `/management/invoices/vnpay-installment-result` và `/management/invoices/vnpay-installment-cancel`. Dùng HTTPS khi đăng ký môi trường công khai. |
| `VnpayInstallmentSandbox__CallbackAmount` | `Principal` hoặc `Total` theo xác nhận từ VNPAY. |
| `VnpayInstallmentSandbox__TestCustomer__Forename`, `__Surname`, `__Mobile`, `__Email`, `__Address`, `__City`, `__Country` | Dùng hồ sơ thử tổng hợp. Các mục viết rút gọn đều có tiền tố `VnpayInstallmentSandbox__TestCustomer`. |

### Kiểm thử sau khi nhận cấu hình

1. Mở một hóa đơn thử còn nợ. Kiểm tra Tiền mặt hiển thị đúng toàn bộ số dư, kể cả khi hóa đơn có khoản đã thu trước đó.
2. Chọn **Trả góp qua thẻ**, lấy phương án và đối chiếu tiền gốc, khoản mỗi kỳ và tổng tiền với cổng VNPAY. Thử thanh toán thành công, bị từ chối và hủy bằng bộ thẻ do VNPAY cấp.
3. Kiểm Return lúc chưa có IPN và sau khi IPN đến. Đối chiếu các ca IPN sai chữ ký, sai số tiền, gửi lặp và gửi chậm. Xác nhận công nợ, sổ thu và khả năng phát thuốc giữ đúng trạng thái trước giao dịch thử.
