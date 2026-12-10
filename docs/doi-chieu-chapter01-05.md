# Đề 08 — Đối chiếu theo tuần, hoàn thành đến Chapter 05

Yêu cầu: hoàn thiện đề 08 dựa trên giáo trình, mỗi tuần một chapter; hiện hoàn thành đến chapter 5. Đề gốc xác định nghiệp vụ bưu gửi; từng chapter xác định phần kiến thức áp dụng tại mốc tương ứng. Cùng một solution phát triển qua các tuần, không nhân bản thành năm dự án riêng và không tạo ngày commit giả để mô phỏng lịch học.

## Tiến độ từng tuần

| Tuần | Chapter | Sản phẩm áp dụng vào đề 08 |
| --- | --- | --- |
| 1 | Client/server, MEP | Minimal API và Console trao đổi HTTP/JSON; giải thích request/response và lỗi kết nối |
| 2 | RESTful API | DTO, bốn endpoint bưu gửi, status 201/400/404/409; client xử lý lỗi và dữ liệu mới |
| 3 | SignalR | Watch/Unwatch theo mã, cảnh báo Failed, nhiều mã, retry ban đầu và reconnect + history |
| 4 | REST và GraphQL | Chọn field, thêm version trong query, history lồng, benchmark 10 lượt và thiết kế SDL bảng tổng hợp |
| 5 | gRPC giữa dịch vụ | .proto/stub, API → DataService, unary history, stream snapshot/live, benchmark 100 lượt và thiết kế hợp đồng thông báo |

Nguồn: chapter01.pdf đến chapter05 (1).pdf trong `D:\2_Phát triển ứng dụng phần mềm\Đề cương`. Đề 08 và HUONG-DAN-CHUNG.md.pdf hiện ở `D:\2_Phát triển ứng dụng phần mềm\1_Tài liệu cuối năm`.

## Tuần 1–3: bài thực hành đã chuyển nghiệp vụ

| Chapter | Bài trong giáo trình | Áp dụng bưu gửi / bằng chứng |
| --- | --- | --- |
| 1 | Chạy API/client, thêm dữ liệu mẫu, API chưa chạy, thiếu trường bắt buộc | Operator tạo bưu gửi mới; client nhận mã/JSON; retry hoặc báo lỗi; người gửi/nhận/vị trí rỗng trả 400 |
| 2 | Client REST, dữ liệu mới, đọc chi tiết, mã không tồn tại | Create/get/update/history, cùng client đọc mã mới; HTTP 404 được xử lý trước khi giải mã dữ liệu thành công |
| 3 | REST + push, trạng thái failed, hai mã, kết nối đầu thất bại | Cảnh báo Failed, theo dõi nhiều mã đúng nhóm, REST khôi phục, retry ban đầu tách khỏi automatic reconnect |

Các ví dụ Assignment/Submission được chuyển sang Shipment/ShipmentEvent. Không thêm tài nguyên bài tập sinh viên hoặc repository URL vào nghiệp vụ bưu gửi chỉ để sao chép ví dụ. Kiểm thử 01–73 chạy các tiến trình thực và hai menu Console.

## Tuần 4: bốn bài thực hành cuối chapter

| Bài | Nội dung áp dụng | Tệp / cách kiểm chứng |
| --- | --- | --- |
| 1 | Mở rộng tập field được chọn: trackingCode/status → thêm version | TrackingQuery suy ra field từ Shipment; query version trong requests/graphql.http và kiểm thử |
| 2 | Quan hệ lồng | Shipment.history, resolver chỉ đọc history khi được chọn; kiểm tra alias/fragment/variables |
| 3 | So sánh REST/GraphQL 10 lượt | Tracking.PracticeClient benchmark; JSON kết quả và báo cáo số đo thật |
| 4 | Thiết kế SDL cho bảng điều khiển | docs/designs/dashboard.graphql, dashboard-query.graphql và phần giải thích chuyển nghiệp vụ |

Thư viện Hot Chocolate thay parser giản lược để thực thi GraphQL đúng cú pháp. Bài 4 yêu cầu SDL và giải thích, không yêu cầu cài resolver hay dựng giao diện; các tệp thiết kế không được mô tả là endpoint đã chạy.

## Tuần 5: bốn bài thực hành cuối chapter

| Bài | Nội dung áp dụng | Tệp / cách kiểm chứng |
| --- | --- | --- |
| 1 | RPC trả lịch sử hành trình | GetHistory, mapper và kiểm thử client đọc dữ liệu thật |
| 2 | Server streaming trực tiếp | WatchShipment: lịch sử sau cursor, chờ sự kiện mới, chỉ đúng mã, dừng khi Delivered/cancel; CLI watch in ra màn hình |
| 3 | So sánh REST/gRPC 100 lượt | PracticeClient benchmark cùng thao tác đọc Shipment, JSON kết quả và giải thích số hop/payload |
| 4 | Thiết kế hợp đồng notification | docs/designs/notification.proto: SendNotification unary và WatchNotifications server streaming; chưa chạy Notification Service |

StreamHistory vẫn là snapshot hữu hạn; WatchShipment mới là luồng cập nhật theo thời gian. Backend kiểm tra SQLite theo version mỗi 250 ms rồi đẩy event qua gRPC; client không gọi GET định kỳ. Đây là lựa chọn đơn giản cho mốc trước RabbitMQ. Không tuyên bố stream có cơ chế broker hoặc lưu bền riêng.

Benchmark được chuyển từ thao tác chấm bài sang đọc thông tin bưu gửi, dùng cùng nguồn dữ liệu và không thay đổi trạng thái. REST có thêm hop API → gRPC; phép đo minh họa kiến trúc hiện có, không cô lập được riêng hiệu năng giao thức. Không kết luận giao thức nào luôn nhanh hơn.

## Cách nghiệm thu

```powershell
dotnet build ParcelTracking.sln -c Release
dotnet run --project tests/Tracking.Checks -c Release --no-build --no-restore
```

Bộ kiểm thử tự chạy cả hai dịch vụ với database riêng, không cần dừng các dịch vụ người dùng đang mở. Cách chạy ứng dụng, client thực hành và lệnh benchmark/watch có trong README. Số kiểm tra và số đo cuối cùng được ghi trong kiem-thu-chuong01-05.md và benchmark-chuong04-05.md.

Khi trình bày, cần giải thích được ranh giới tiến trình, HTTP/DTO/status, SignalR groups/reconnect, schema/query/resolver, protobuf/stub, unary/live streaming và deadline/cancellation. Kiểm thử chạy đạt hỗ trợ phần trình diễn; không thay việc hiểu mã nguồn và cơ chế giao tiếp.

## Điểm dừng hiện tại

Hoàn thiện chức năng và thực hành phù hợp đến chapter 5. Client hiện là Console, được hướng dẫn chung chấp nhận; giao diện web không phải sản phẩm của bài tập SDL. RabbitMQ, Notification Service chạy độc lập và Docker/Compose vẫn là yêu cầu cuối kì chưa triển khai ở mốc này. Bài thiết kế notification.proto không thay thế việc triển khai chúng ở giai đoạn sau.
