# Chapter 05 — Giao tiếp giữa dịch vụ với gRPC

Đối chiếu `D:\2_Phát triển ứng dụng phần mềm\Đề cương\chapter05 (1).pdf`. Áp dụng mô hình hybrid tương tự Submission.Api → Grading.GrpcService trong giáo trình, chuyển sang Tracking.Api → Tracking.DataService cho nghiệp vụ bưu gửi.

## Trách nhiệm và luồng dữ liệu

Tracking.Api phục vụ REST/GraphQL/SignalR. Tracking.DataService là tiến trình riêng, kiểm tra nghiệp vụ và sở hữu SQLite. Console không cần biết protobuf/địa chỉ backend. Tracking.Grpc là thư viện hợp đồng, không phải service.

```mermaid
sequenceDiagram
    participant C as Operator
    participant A as Tracking.Api
    participant S as Tracking.DataService
    participant D as SQLite
    participant K as Customer
    C->>A: POST events (JSON)
    A->>S: AddEvent (protobuf / HTTP2)
    S->>S: Kiểm tra trạng thái và vị trí
    S->>D: Transaction: shipment + event + idempotency
    D-->>S: Commit
    S-->>A: MutationReply: shipment + event
    A-->>K: SignalR đúng group
    A-->>C: 201 + Shipment JSON
```

Reply chứa cả shipment và event, API không cần RPC đọc event sau commit chỉ để phát SignalR. Idempotency trả EventId cũ; Customer loại push trùng theo EventId.

## Hợp đồng và stub

| Thành phần | File dưới src |
| --- | --- |
| IDL protobuf | Tracking.Grpc/Protos/tracking.proto |
| Sinh stub/message | Tracking.Grpc/Tracking.Grpc.csproj |
| DTO ↔ protobuf | Tracking.Grpc/Mapping.cs |
| Server | Tracking.DataService/TrackingDataService.cs |
| HTTP/2, DI | Tracking.DataService/Program.cs |
| Channel, deadline, client stub | Tracking.Api/TrackingGateway.cs và Program.cs |

RPC unary: Ready, CreateShipment, GetShipment, AddEvent, GetHistory. Một request nhận một reply. StreamHistory trả snapshot theo version rồi kết thúc. WatchShipment phát lịch sử sau after_version rồi tiếp tục nhận event mới đến khi Delivered hoặc hủy; đây là luồng trực tiếp của bài thực hành chapter 5. Hai Console nghiệp vụ tiếp tục dùng SignalR để nhận thông báo.

`.proto` mô tả service/message, không chứa SQL. Grpc.Tools sinh message, client và base server vào obj khi build. `GrpcServices="Both"` trong thư viện dùng chung sinh cả Server và Client, tương đương hai kiểu khai báo riêng của giáo trình. Server kế thừa TrackingDataBase; API gọi TrackingDataClient. Không sửa trực tiếp mã sinh.

Timestamp biểu diễn UTC, int64 giữ version, optional note phân biệt null/chuỗi rỗng. Enum có số cố định khớp DTO; số lạ bị kiểm tra trước khi hash/lưu. Không đổi hoặc tái sử dụng field number đã phát hành; nếu bỏ field phải reserved số/tên tương ứng.

Ví dụ client C# có tham chiếu Tracking.Grpc và Grpc.Net.Client; imports Grpc.Core, Grpc.Net.Client, Tracking.Grpc:

```csharp
using var channel = GrpcChannel.ForAddress("http://localhost:5101");
var client = new TrackingData.TrackingDataClient(channel);
using var call = client.StreamHistory(
    new TrackingRequest { TrackingCode = code },
    deadline: DateTime.UtcNow.AddSeconds(3), cancellationToken: stopToken);
await foreach (var evt in call.ResponseStream.ReadAllAsync(stopToken))
    Console.WriteLine($"v{evt.Version}: {evt.Status} @ {evt.Location}");
```

Bộ kiểm thử dùng mẫu này với HTTP/2 thật, đối chiếu từng event với unary history. Client streaming/bidirectional là kiến thức tổng quan, chưa cần endpoint mới cho nghiệp vụ hiện tại.

## Bài thực hành cuối chapter

1. GetHistory trả lịch sử thật, client stub đọc qua gRPC và đối chiếu DTO/REST.
2. WatchShipment nhận cập nhật mới trong lúc kết nối còn mở; test xác nhận đúng mã, không lặp version khi POST replay, nối lại bằng cursor và dừng khi Delivered/cancel. Thử bằng `dotnet run --project tools/Tracking.PracticeClient -c Release -- watch --code MA_BUU_GUI --after-version 0`; cập nhật tại Operator ở terminal khác. Cursor 0 đọc từ đầu; cursor vượt version hiện tại hoặc âm trả InvalidArgument. CLI in từng event và dừng tối đa sau 5 phút hoặc Ctrl+C.
3. `dotnet run --project tools/Tracking.PracticeClient -c Release -- benchmark --code MA_BUU_GUI` đo 100 lượt REST và 100 lượt gRPC cùng thao tác GetShipment; xem [số đo và giới hạn](../benchmark-chuong04-05.md).
4. [notification.proto](../designs/notification.proto) thiết kế SendNotification unary và WatchNotifications server streaming; [giải thích](../designs/README.md). Theo bài tập, chỉ thiết kế hợp đồng, chưa chạy Notification Service hoặc thêm RabbitMQ.

Backend của WatchShipment đọc SQLite theo version mỗi 250 ms, sau đó đẩy qua stream HTTP/2. Dữ liệu được lưu trước nên đăng ký muộn có thể đọc bù bằng cursor. Không giữ event trong bộ nhớ vô hạn; không tuyên bố không có độ trễ hoặc đã có broker. Gỡ lỗi streaming phải quan sát cả vòng lặp đọc nhiều phản hồi, thời điểm cancel và trạng thái cuối của call; unary chỉ có một reply.

## Lỗi, deadline và hủy

| Tình huống | gRPC | REST |
| --- | --- | --- |
| Dữ liệu/enum sai | InvalidArgument | 400 |
| Không có mã | NotFound | 404 |
| Trạng thái sai/khóa xung đột | FailedPrecondition | 409 |
| Backend dừng | Unavailable | 503 |
| Quá deadline | DeadlineExceeded | 504 |

API dùng lại channel, mặc định deadline 3 giây, cấu hình DataService__TimeoutSeconds. RequestAborted truyền tới RPC; server kiểm tra CancellationToken trước lệnh ghi và giữa các event trong stream. SQLite dùng lời gọi đồng bộ: không hứa cancellation dừng ngay SQL đang chạy. Không tự retry lệnh ghi.

Mất phản hồi sau commit/timeout có thể khiến kết quả ghi chưa rõ với client. Tra cứu hoặc gửi lại cùng Idempotency-Key và nội dung để phục hồi. Cancellation không tương đương rollback một giao dịch đã commit.

## Trình diễn và phục hồi

1. Chạy DataService cổng 5101 trước API 5080 theo README. Endpoint nội bộ là HTTP/2; HTTP/1 curl thông thường không phải gRPC client.
2. Tạo/cập nhật tại Operator; log hai service có cùng CorrelationId của lệnh ghi. Customer nhận SignalR và GraphQL đọc cùng dữ liệu.
3. Dừng DataService: API live vẫn 200, ready/REST trả 503, GraphQL có errors.
4. Chạy lại backend với cùng Storage__Path, đợi ready 200 (channel có backoff). API và khách đang nối không cần khởi động lại; cập nhật tiếp vẫn push.
5. Chạy `dotnet run --project tests/Tracking.Checks -- --chapter45` để kiểm tra unary, stream, restart, deadline và hủy chủ động.

Mặc định giữ database của chapter 3 theo README. Chỉ DataService mở file; không chạy API phiên bản cũ ghi song song vào cùng database.

## Giới hạn

DataService không phải Notification Service cuối kì. API dừng sau backend commit vẫn có thể làm lỡ push; history là nguồn khôi phục. gRPC HTTP/2 không TLS phục vụ chạy trên máy học tập; chưa có xác thực giữa các service, RabbitMQ, Docker hoặc nhiều instance.

Tham khảo: [Microsoft — xử lý sự cố gRPC trên .NET 10](https://learn.microsoft.com/en-us/aspnet/core/grpc/troubleshoot?view=aspnetcore-10.0). HTTP/2 không tự mã hóa; TLS là cấu hình riêng.
