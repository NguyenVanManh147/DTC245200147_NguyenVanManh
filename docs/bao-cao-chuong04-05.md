# Báo cáo bổ sung đề 08 — Chapter 04–05

**Sinh viên:** Nguyễn Văn Mạnh — **MSSV:** DTC245200147.

Phạm vi tiếp tục đến hết chapter 5, kế thừa chapter 1–3. Đối chiếu chapter04.pdf và chapter05 (1).pdf trong `D:\2_Phát triển ứng dụng phần mềm\Đề cương`; đề gốc/hướng dẫn chung trong `D:\2_Phát triển ứng dụng phần mềm\1_Tài liệu cuối năm`.

## Lựa chọn áp dụng

Chapter 4 học REST/GraphQL, chapter 5 học giao tiếp nội bộ gRPC. GraphQL và Tracking.DataService là lựa chọn triển khai cho hai chương. Giữ bốn REST endpoint bắt buộc, DTO JSON, nghiệp vụ, menu hai Console và SignalR groups.

GraphQL phục vụ màn hình cần chọn field và kết hợp hiện trạng/history. Hot Chocolate 15.1.14 xử lý cú pháp/kiểu/thực thi, đã vá parser và không tắt NuGet audit. Tracking.DataService chạy riêng, sở hữu nghiệp vụ/SQLite; Tracking.Api phục vụ client và gọi gRPC. Không thêm database thứ hai; mặc định tiếp tục dùng file dữ liệu cũ.

## Kết quả

| Chương | Nội dung |
| --- | --- |
| 04 | /graphql, schema, shipment/history, quan hệ lồng, field selection, variables, aliases, fragments, operationName, introspection |
| 04 | Customer mục 6, CLI --graphql, kiểm tra errors và mã không tồn tại |
| 05 | .proto, sinh hai stub, mapper, unary và server streaming snapshot history |
| 05 | Giao tiếp HTTP/2 thật giữa API và backend, deadline, cancellation, status mapping |
| 05 | Backend restart, channel phục hồi sau backoff, SQLite và SignalR tiếp tục hoạt động |

StreamHistory là snapshot hữu hạn, không thay live push SignalR. GraphQL chỉ có query; ghi dữ liệu bằng REST. Không tuyên bố đã thực hiện tất cả bài tập mở rộng của giáo trình như benchmark đầy đủ, client/bidirectional streaming hoặc GraphQL mutation.

Giải thích và trình diễn: [chapter 4](chapters/chapter04.md), [chapter 5](chapters/chapter05.md). Build/chạy/cấu hình: [README](../README.md). Bằng chứng thực nghiệm: [kiểm thử chapter 1–5](kiem-thu-chuong01-05.md). Bộ kiểm thử giữ 73 trường hợp cũ, thêm nhóm mới với các tiến trình/Console và kết nối HTTP/2 thật. Server chậm trong tests xác nhận deadline/hủy mà không thêm chế độ giả lập vào dịch vụ thật.

Nghiệm thu ngày 10/12/2026: build 0 warning/0 error, toàn bộ **113/113 kiểm tra đạt** (73 trường hợp trước và 40 trường hợp mới). Nhóm chapter 4–5 cũng chạy độc lập đạt 40/40.

## Giới hạn và điểm dừng

Còn RabbitMQ, Notification Service độc lập, Dockerfile/Compose và quyển báo cáo cuối kì đầy đủ. DataService không thay Notification Service. Một API và một backend; chưa xác thực/phân quyền. Ghi SQLite và SignalR chưa có giao dịch xuyên service; timeout không chứng minh rollback, history khôi phục khi lỡ push.

Dừng hết chapter 5, chưa triển khai chapter 6. Tài liệu chapter 1–3 lưu làm hồ sơ mốc cũ; xem README để chạy kiến trúc hiện tại.
