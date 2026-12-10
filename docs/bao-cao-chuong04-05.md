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
| 04 | Customer mục 6, CLI --graphql, kiểm tra errors; benchmark 10 lượt; SDL bảng tổng hợp |
| 05 | .proto, sinh hai stub, mapper, unary, snapshot và WatchShipment trực tiếp |
| 05 | Giao tiếp HTTP/2 thật giữa API và backend, deadline, cancellation, status mapping |
| 05 | Backend restart, channel phục hồi sau backoff, SQLite và SignalR tiếp tục hoạt động |

StreamHistory là snapshot hữu hạn; WatchShipment phát lại sau cursor rồi nhận cập nhật mới đến khi Delivered hoặc hủy. PracticeClient có chế độ watch và benchmark, đo đủ 10 lượt REST/GraphQL và 100 lượt REST/gRPC. SDL bảng tổng hợp và notification.proto được bàn giao dưới dạng thiết kế theo bài tập, không mô tả là endpoint đã triển khai. GraphQL chỉ có query; ghi dữ liệu bằng REST. Client/bidirectional streaming và mutation không phải bài thực hành bắt buộc phải thêm trong mốc này.

Mỗi tuần một chapter được đối chiếu riêng tại [bảng theo tuần](doi-chieu-chapter01-05.md), gồm cách chuyển từng bài thực hành EduSubmit sang đề 08. Số đo thật, phương pháp và giới hạn tại [benchmark](benchmark-chuong04-05.md).

Giải thích và trình diễn: [chapter 4](chapters/chapter04.md), [chapter 5](chapters/chapter05.md). Build/chạy/cấu hình: [README](../README.md). Bằng chứng thực nghiệm: [kiểm thử chapter 1–5](kiem-thu-chuong01-05.md). Bộ kiểm thử giữ 73 trường hợp cũ, thêm nhóm mới với các tiến trình/Console và kết nối HTTP/2 thật. Server chậm trong tests xác nhận deadline/hủy mà không thêm chế độ giả lập vào dịch vụ thật.

Nghiệm thu bổ sung ngày 10/12/2026: build Release 0 warning/0 error, toàn bộ **128/128 kiểm tra đạt** (73 trường hợp chapter 1–3 và 55 trường hợp chapter 4–5). Nhóm chapter 4–5 cũng chạy độc lập đạt 55/55. Bản trước lần bổ sung này có 113 kiểm tra.

## Giới hạn và điểm dừng

Còn RabbitMQ, Notification Service độc lập, Dockerfile/Compose và quyển báo cáo cuối kì đầy đủ. DataService không thay Notification Service. Một API và một backend; chưa xác thực/phân quyền. Ghi SQLite và SignalR chưa có giao dịch xuyên service; timeout không chứng minh rollback, history khôi phục khi lỡ push.

Dừng hết chapter 5, chưa triển khai chapter 6. Tài liệu chapter 1–3 lưu làm hồ sơ mốc cũ; xem README để chạy kiến trúc hiện tại.
