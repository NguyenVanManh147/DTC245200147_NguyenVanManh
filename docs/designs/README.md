# Thiết kế theo bài tập Chapter 04–05

Các tệp tại đây là sản phẩm thiết kế của bài tập cuối chương. Chúng chưa được ánh xạ thành endpoint/dịch vụ chạy thật. API hiện tại có schema riêng sinh từ TrackingQuery; hợp đồng gRPC chạy thật ở src/Tracking.Grpc/Protos/tracking.proto.

## Chapter 04, bài 4 — SDL cho bảng tổng hợp

[dashboard.graphql](dashboard.graphql) và [dashboard-query.graphql](dashboard-query.graphql) chuyển bảng điều khiển giảng viên sang màn hình tổng hợp bưu gửi:

| Giáo trình EduSubmit | Áp dụng đề 08 |
| --- | --- |
| Bài tập và số lượt nộp | Bưu gửi và số mốc hành trình eventCount |
| Tỉ lệ đã chấm | Tỉ lệ đã giao deliveredRate |
| Danh sách sinh viên trễ hạn | Danh sách bưu gửi Failed cần xử lý |

Đề 08 chưa có hạn giao dự kiến nên không tự gán nhãn “trễ hạn”; Failed là một trạng thái đã có trong nghiệp vụ. Tỉ lệ tính trên các mã tồn tại trong tập khách yêu cầu: deliveredCount / totalShipments, từ 0 đến 1; tập rỗng trả 0. missingCodes liệt kê mã không tồn tại. Danh sách yêu cầu cần được chuẩn hóa, loại trùng và giới hạn tối đa 20 mã; recentEvents.first từ 1–20, sắp version mới nhất trước. occurredAt là chuỗi ISO 8601 UTC. Trong thiết kế này version dùng GraphQL Int nên có giới hạn 32 bit; khi triển khai dài hạn có thể chuyển scalar Long như runtime hiện tại.

Một query lấy đủ số lượng, tỉ lệ và danh sách cần xử lý. Chỉ muốn số tổng hợp thì bỏ shipments và failedShipments. Nếu triển khai resolver, cần gom đọc theo nhiều mã/batch RPC hoặc DataLoader thay vì N+1; chưa tuyên bố có tối ưu đó trong API hiện tại.

Đề bài này chỉ yêu cầu SDL và giải thích query, nên không thêm dữ liệu, RPC thống kê hay giao diện mới vào mốc chapter 5.

## Chapter 05, bài 4 — Thiết kế notification.proto

[notification.proto](notification.proto) dùng mã bưu gửi làm phạm vi theo dõi, phù hợp nhóm SignalR hiện có. SendNotification là unary vì bên gửi cần phản hồi chấp nhận một thông báo. WatchNotifications là server streaming vì một yêu cầu đăng ký nhận nhiều cập nhật theo thời gian.

notification_id và event_id giúp nhận diện/loại trùng; version xác định thứ tự trong một mã; after_version dùng khi kết nối lại. Hợp đồng cần xử lý InvalidArgument cho dữ liệu sai, NotFound cho mã không tồn tại, Cancelled/DeadlineExceeded khi ngừng hoặc quá hạn. accepted chỉ xác nhận tiếp nhận, không đảm bảo khách đã nhận hoặc thông báo đã lưu bền. Việc phát lại theo cursor khi triển khai sẽ cần nguồn lịch sử phù hợp; hợp đồng tự nó chưa tạo khả năng lưu bền.

Đây là thiết kế giao tiếp để học gRPC, không thay kiến trúc RabbitMQ → Notification Service của đề cuối kì. Chưa chạy service thông báo riêng, broker hoặc Docker ở mốc này.
