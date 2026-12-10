# Chapter 04 — REST và GraphQL phía máy khách

Đối chiếu `D:\2_Phát triển ứng dụng phần mềm\Đề cương\chapter04.pdf`. Chương này tập trung vào schema, query và resolver; mutation chưa thuộc ví dụ thực hành chính. Bài làm giữ REST để ghi, thêm GraphQL để tra cứu. Dùng Hot Chocolate thay parser giản lược trong ví dụ để hỗ trợ đúng variables, alias, fragment và kiểm tra kiểu.

## Bài toán trong đề 08

Màn hình gọn chỉ cần mã và trạng thái nhưng REST GET shipment trả cả người gửi/nhận, vị trí, thời gian: over-fetching. Màn hình chi tiết cần hiện trạng và lịch sử, phải gọi hai endpoint: under-fetching. GraphQL cho khách chọn tổ hợp field từ một schema thay vì thêm endpoint riêng cho từng màn hình.

## Mã nguồn

| File | Vai trò |
| --- | --- |
| `Tracking.Api/Program.cs` | Đăng ký schema, độ sâu tối đa 8, ánh xạ `/graphql` |
| `Tracking.Api/TrackingQuery.cs` | Resolver shipment/history, field lồng Shipment.history, ánh xạ lỗi |
| `Tracking.Api/TrackingGateway.cs` | Đọc dữ liệu thật qua gRPC |
| `Customer.Client/CustomerSession.cs` | Gửi query/variables, đọc data/errors |
| `requests/graphql.http` | Query mẫu để chạy trong IDE |

Đường dẫn các project nằm dưới src. Schema sinh từ C#; phần cốt lõi tương đương SDL dưới đây (đã lược bớt field):

```graphql
type TrackingQuery {
  shipment(trackingCode: String!): Shipment
  history(trackingCode: String!): [ShipmentEvent!]!
}
type Shipment {
  trackingCode: String!
  status: ShipmentStatus!
  location: String!
  history: [ShipmentEvent!]!
}
enum ShipmentStatus { CREATED IN_TRANSIT AT_HUB DELIVERED FAILED }
```

Các field sender, recipient, thời gian và version cũng có thể truy vấn. Dùng query `__type` trong file HTTP để xem schema thực. `!` nghĩa là không null; `[ShipmentEvent!]!` là danh sách không null, từng phần tử cũng không null. Shipment không tồn tại có thể trả null.

## Trình diễn

1. Chạy DataService và API theo README, tạo một bưu gửi bằng Operator.
2. Thay `@code` trong requests/graphql.http bằng mã thật.
3. Gửi Compact: chỉ nhận trackingCode/status; gửi Details: có cả history trong cùng phản hồi.
4. Yêu cầu field secret: có errors, không âm thầm trả toàn bộ DTO.
5. Customer mục `6`, hoặc CLI `dotnet run --project src/Customer.Client --no-build -- --graphql MA_BUU_GUI`.

```graphql
query Details($code: String!) {
  parcel: shipment(trackingCode: $code) {
    trackingCode status location
    history { version status location occurredAt }
  }
}
```

Variables: `{ "code": "MA_BUU_GUI" }`. parcel là alias trong JSON phản hồi. Resolver shipment gọi gRPC GetShipment; chọn history mới gọi thêm GetHistory. Một HTTP request vẫn có thể gây nhiều RPC nội bộ: GraphQL không tự giảm số truy vấn database.

## Lỗi, thư viện và giới hạn

Không có mã: `data.shipment = null`. Query sai: có errors, có thể HTTP 400. Lỗi resolver có thể HTTP 200 kèm errors, nên Customer kiểm tra body. Mất backend có code UNAVAILABLE; deadline có DEADLINEEXCEEDED. history gốc không nullable, nên mã không tồn tại gây errors với NOTFOUND.

Hot Chocolate 15.1.14 đã qua NuGet audit trong lần restore của mốc này. Parser có bản vá giới hạn lồng, query giới hạn độ sâu 8 và giữ cost analysis mặc định. Introspection bật để học và kiểm tra schema; chi tiết exception nội bộ không được đưa vào phản hồi.

Chưa có danh sách toàn bộ bưu gửi hoặc quan hệ ngược. Nếu sau này có danh sách N bưu gửi kèm history, resolver từng item có nguy cơ N+1; khi đó cần cân nhắc batch RPC/DataLoader và phân trang. Không tuyên bố đã giải quyết N+1 cho màn hình chưa triển khai.

REST phù hợp lệnh ghi, mã HTTP và cache theo URI. GraphQL phù hợp chọn field, gộp dữ liệu cho màn hình. Không mặc định GraphQL nhanh hơn REST; cần đo payload, số lượt gọi và độ trễ trên tình huống cụ thể.

## Bài thực hành cuối chapter

1. Mở rộng field selection bằng version ở cấp Shipment; file requests/graphql.http có query mẫu và kiểm thử đối chiếu version đã lưu.
2. Quan hệ history lồng đã triển khai bằng resolver thật.
3. Đo REST và GraphQL đúng 10 lượt mỗi loại bằng `dotnet run --project tools/Tracking.PracticeClient -c Release -- benchmark --code MA_BUU_GUI`. REST đọc toàn bộ Shipment; GraphQL chỉ lấy trackingCode/status. Công cụ làm nóng mỗi đường gọi trước, xuất thời gian/payload thực trong artifacts/benchmarks.json.
4. Thiết kế SDL bảng tổng hợp tại [dashboard.graphql](../designs/dashboard.graphql), query mẫu tại [dashboard-query.graphql](../designs/dashboard-query.graphql), giải thích ở [thiết kế](../designs/README.md). Đây là sản phẩm thiết kế theo yêu cầu bài 4, chưa ánh xạ thành endpoint runtime.

Số đo, phương pháp và giới hạn tại [báo cáo benchmark](../benchmark-chuong04-05.md). Đối chiếu từng tuần tại [chapter 1–5](../doi-chieu-chapter01-05.md).

Tham khảo thư viện: [Hot Chocolate](https://chillicream.com/docs/hotchocolate/). Giáo trình trên máy là căn cứ xác định phạm vi chương.
