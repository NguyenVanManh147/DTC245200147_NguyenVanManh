# Kết quả kiểm thử đến Chapter 05

Ngày nghiệm thu: **10/12/2026**. Môi trường Windows, .NET SDK **10.0.405**, target net10.0.

## Build và phụ thuộc

```powershell
dotnet restore ParcelTracking.sln
dotnet build ParcelTracking.sln --no-restore --nologo --disable-build-servers -m:1
```

Kết quả: **thành công, 0 warning, 0 error** trên toàn bộ 7 project. NuGet audit bật; restore thành công sau khi dùng Hot Chocolate 15.1.14 đã vá parser. Không bỏ qua cảnh báo bảo mật để build.

Các gói bổ sung chính: HotChocolate.AspNetCore 15.1.14; Grpc.Core.Api, Grpc.Tools, Grpc.Net.Client và Grpc.AspNetCore.Server 2.85.0; Google.Protobuf 3.36.2. Grpc.Tools là phụ thuộc build riêng, không cần protoc cài toàn máy.

## Kiểm thử tích hợp toàn hệ thống

```powershell
dotnet run --project tests/Tracking.Checks --no-build --no-restore
```

Kết quả thực tế: **113/113 kiểm tra đạt**. Gồm 73 trường hợp mốc trước chạy lại trên kiến trúc mới, và 40 trường hợp chapter 4–5. DataService và API chạy ở hai cổng loopback trống, SQLite riêng; SignalR WebSocket và gRPC HTTP/2 thật. Hai Console chạy dưới tiến trình riêng, điều khiển qua stdin/stdout.

| Nhóm | Số kiểm tra | Đã xác nhận |
| --- | --- | --- |
| Chapter 01–03 | 01–73 | REST, nghiệp vụ, SQLite, đồng thời, idempotency, SignalR groups/unwatch/reconnect, menu, CLI, retry ban đầu, tiếng Việt |
| Unary gRPC và protobuf | 74–83 | Tạo/đọc/cập nhật, UTC, null note, CorrelationId/EventId, idempotency; lỗi NotFound/InvalidArgument/FailedPrecondition; enum lạ bị chặn |
| Server streaming | 84–86 | Snapshot history giống unary, đúng thứ tự; mã không tồn tại; lỗi không làm thay đổi lịch sử |
| GraphQL | 87–96 | Chọn field, variables, history lồng, alias/fragment/directive, null khi không có mã, lỗi cú pháp/field/kiểu biến, operationName, introspection |
| Customer GraphQL | 97–98 | Menu mục 6 và CLI --graphql chạy đúng; xử lý mã không tồn tại |
| Backend dừng và restart | 99–107 | API live 200, ready/REST 503, GraphQL UNAVAILABLE; không phát push giả; channel phục hồi, SQLite còn nguyên, khách đang nối nhận push mới |
| Deadline và cancellation | 108–113 | DeadlineExceeded, chủ động hủy, server nhận CancellationToken, REST 504, GraphQL DEADLINEEXCEEDED, phục hồi readiness |

Nhóm timeout dùng server gRPC chậm riêng nằm trong tests. Đây là kiểm tra truyền tải thật, không phải mock và không có cờ giả lập trong production code. Tình huống restart đợi readiness trong thời hạn hữu hạn để phản ánh backoff của channel; không retry lệnh ghi để che lỗi.

Lần chạy toàn bộ hoàn tất với dòng `THÀNH CÔNG: 113 kiểm tra`. Bằng chứng cục bộ:

- Output: `artifacts/checks-chapter01-05.txt`.
- Log API/DataService: `artifacts/checks-1bef832eb3414d9fb0ace0c3afefea20/api.log`.
- Database kiểm thử ở cùng thư mục lần chạy. artifacts được gitignore; không đưa dữ liệu/log lên Git.

Chỉ chạy nhóm mới:

```powershell
dotnet run --project tests/Tracking.Checks --no-build --no-restore -- --chapter45
```

Nhóm này chạy độc lập đạt **40/40** trước lần nghiệm thu toàn bộ. Kịch bản scripts/demo.ps1 đã được kiểm tra cú pháp PowerShell; các hành vi REST/GraphQL bên dưới đã được xác nhận bằng kiểm thử tích hợp. Chưa thực hiện demo tương tác bằng tay trong lần nghiệm thu này.

## Giới hạn của kết quả

Chưa benchmark hiệu năng, tải nhiều instance, triển khai mạng thật/TLS hoặc kiểm thử RabbitMQ/Docker vì chưa triển khai các phần đó. Không tuyên bố SignalR lưu bền hoặc gRPC cancellation luôn rollback SQL. Mất API sau commit có thể làm lỡ push; REST history giúp khách đồng bộ. Khi timeout lệnh ghi, cần tra cứu hoặc dùng lại cùng Idempotency-Key.

Đây là nghiệm thu mốc chapter 1–5, chưa phải nghiệm thu đầy đủ bài cuối kì đề 08.
