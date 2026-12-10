# Kết quả kiểm thử đến Chapter 05

Ngày nghiệm thu: **10/12/2026**. Môi trường Windows, .NET SDK **10.0.405**, target net10.0.

## Build và phụ thuộc

```powershell
dotnet restore ParcelTracking.sln
dotnet build ParcelTracking.sln -c Release --no-restore --nologo --disable-build-servers -m:1
```

Kết quả: **thành công, 0 warning, 0 error** trên toàn bộ 8 project, cấu hình Release. NuGet audit bật; restore thành công sau khi dùng Hot Chocolate 15.1.14 đã vá parser. Không bỏ qua cảnh báo bảo mật để build.

Các gói bổ sung chính: HotChocolate.AspNetCore 15.1.14; Grpc.Core.Api, Grpc.Tools, Grpc.Net.Client và Grpc.AspNetCore.Server 2.85.0; Google.Protobuf 3.36.2. Grpc.Tools là phụ thuộc build riêng, không cần protoc cài toàn máy.

## Kiểm thử tích hợp toàn hệ thống

```powershell
dotnet run --project tests/Tracking.Checks -c Release --no-build --no-restore
```

Kết quả thực tế: **128/128 kiểm tra đạt**. Gồm 73 trường hợp chapter 1–3 và 55 trường hợp chapter 4–5. DataService và API chạy ở hai cổng loopback trống, SQLite riêng; SignalR WebSocket và gRPC HTTP/2 thật. Hai Console và PracticeClient chạy dưới tiến trình riêng, điều khiển qua stdin/stdout.

| Nhóm | Số kiểm tra | Đã xác nhận |
| --- | --- | --- |
| Chapter 01–03 | 01–73 | REST, nghiệp vụ, SQLite, đồng thời, idempotency, SignalR groups/unwatch/reconnect, menu, CLI, retry ban đầu, tiếng Việt |
| Unary gRPC và protobuf | 74–83 | Tạo/đọc/cập nhật, UTC, null note, CorrelationId/EventId, idempotency; lỗi NotFound/InvalidArgument/FailedPrecondition; enum lạ bị chặn |
| Server streaming | 84–86 | Snapshot history giống unary, đúng thứ tự; mã không tồn tại; lỗi không làm thay đổi lịch sử |
| GraphQL | 87–97 | Chọn field, mở rộng version, variables, history lồng, alias/fragment/directive, null khi không có mã, lỗi cú pháp/field/kiểu biến, operationName, introspection |
| Customer GraphQL | 98–99 | Menu mục 6 và CLI --graphql chạy đúng; xử lý mã không tồn tại |
| Live gRPC và CLI watch | 100–110 | Kiểm tra cursor/mã, replay và sự kiện mới sau đăng ký, đúng mã, không trùng, cancel, nối lại cursor, Delivered kết thúc, CLI in cập nhật |
| Benchmark client | 111–113 | Chạy client thật, 10 lượt REST/GraphQL và 100 lượt REST/gRPC, số thời gian/dung lượng thực và giảm payload trên fixture |
| Backend dừng và restart | 114–122 | API live 200, ready/REST 503, GraphQL UNAVAILABLE; không phát push giả; channel phục hồi, SQLite còn nguyên, khách đang nối nhận push mới |
| Deadline và cancellation | 123–128 | DeadlineExceeded, chủ động hủy, server nhận CancellationToken, REST 504, GraphQL DEADLINEEXCEEDED, phục hồi readiness |

Nhóm timeout dùng server gRPC chậm riêng nằm trong tests. Đây là kiểm tra truyền tải thật, không phải mock và không có cờ giả lập trong production code. Tình huống restart đợi readiness trong thời hạn hữu hạn để phản ánh backoff của channel; không retry lệnh ghi để che lỗi.

Lần chạy toàn bộ hoàn tất với dòng `THÀNH CÔNG: 128 kiểm tra`. Bằng chứng cục bộ:

- Output: `artifacts/checks-chapter01-05.txt`.
- Log API/DataService và benchmark JSON: `artifacts/checks-713f1869213b41ed8c4fe7ce21713475/`.
- Database kiểm thử ở cùng thư mục lần chạy. artifacts được gitignore; không đưa dữ liệu/log lên Git.

Chỉ chạy nhóm mới:

```powershell
dotnet run --project tests/Tracking.Checks -c Release --no-build --no-restore -- --chapter45
```

Nhóm này chạy độc lập đạt **55/55** trước lần nghiệm thu toàn bộ. Kịch bản scripts/demo.ps1 đã được kiểm tra cú pháp PowerShell; các hành vi REST/GraphQL bên dưới đã được xác nhận bằng kiểm thử tích hợp. Chưa thực hiện demo tương tác bằng tay trong lần nghiệm thu này.

Kiểm tra restart API giữ backend đang chạy; bài restart backend được kiểm tra riêng ở nhóm 114–122. Với máy khởi động chậm hơn thời gian retry của Console, test xác nhận thông báo hết lượt và đăng ký lại từ menu, không giả định mọi lần khởi động đều nằm trong cửa sổ automatic reconnect. Giới hạn retry sản phẩm giữ nguyên. Thiết kế notification.proto được protoc biên dịch thành descriptor thành công; thiết kế SDL được bàn giao riêng, không tuyên bố đã chạy resolver dashboard.

## Giới hạn của kết quả

Đã đo benchmark cục bộ theo số lượt của chapter 4–5; xem benchmark-chuong04-05.md. Chưa đo tải nhiều instance, mạng thật/TLS hoặc kiểm thử RabbitMQ/Docker vì chưa triển khai các phần đó. Không tuyên bố SignalR lưu bền hoặc gRPC cancellation luôn rollback SQL. Mất API sau commit có thể làm lỡ push; REST history giúp khách đồng bộ. Khi timeout lệnh ghi, cần tra cứu hoặc dùng lại cùng Idempotency-Key.

Đây là nghiệm thu mốc chapter 1–5, chưa phải nghiệm thu đầy đủ bài cuối kì đề 08.
