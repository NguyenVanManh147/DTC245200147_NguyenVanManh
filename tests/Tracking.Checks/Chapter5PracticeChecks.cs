using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Grpc.Core;
using Tracking.Contracts;
using Tracking.Grpc;

internal static class Chapter5PracticeChecks
{
    public static async Task Run(HttpClient http, TrackingData.TrackingDataClient grpc, string dataAddress,
        string root, string configuration, string artifacts, string benchmarkCode, Action<bool, string> check)
    {
        var created = await grpc.CreateShipmentAsync(new CreateRequest { Sender = "Live gRPC", Recipient = "Người nhận", Location = "Hà Nội" });
        var code = created.Shipment.TrackingCode;
        await ExpectStreamError(grpc, new WatchRequest { TrackingCode = "UNKNOWN" }, StatusCode.NotFound, "WatchShipment từ chối mã không tồn tại", check);
        await ExpectStreamError(grpc, new WatchRequest { TrackingCode = code, AfterVersion = -1 }, StatusCode.InvalidArgument, "WatchShipment từ chối cursor âm", check);
        await ExpectStreamError(grpc, new WatchRequest { TrackingCode = code, AfterVersion = 999 }, StatusCode.InvalidArgument, "WatchShipment từ chối cursor vượt version đã lưu", check);

        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using (var live = grpc.WatchShipment(new WatchRequest { TrackingCode = code }, cancellationToken: cancel.Token))
        {
            check(await live.ResponseStream.MoveNext() && live.ResponseStream.Current.EventId == created.Event.EventId,
                "WatchShipment phát lại Created trước khi chờ cập nhật mới");
            var next = live.ResponseStream.MoveNext();
            var other = await grpc.CreateShipmentAsync(new CreateRequest { Sender = "Mã khác", Recipient = "Người nhận", Location = "Huế" });
            await grpc.AddEventAsync(new EventRequest { TrackingCode = other.Shipment.TrackingCode, Status = ShipmentState.InTransit, Location = "Huế" });
            await Task.Delay(350);
            check(!next.IsCompleted, "Luồng live chờ và không nhận sự kiện của mã khác");

            async Task PostUpdate()
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, $"/shipments/{code}/events")
                { Content = JsonContent.Create(new AddShipmentEvent(ShipmentStatus.InTransit, "Huế"), options: WireJson.Options) };
                request.Headers.Add("Idempotency-Key", "live-watch-update");
                using var response = await http.SendAsync(request);
                if (response.StatusCode != HttpStatusCode.Created) throw new InvalidOperationException("Cập nhật live thất bại: " + await response.Content.ReadAsStringAsync());
            }
            await PostUpdate();
            check(await next.WaitAsync(TimeSpan.FromSeconds(5)) && live.ResponseStream.Current.Version == 2 && live.ResponseStream.Current.Location == "Huế",
                "gRPC đang mở nhận cập nhật mới tạo sau khi đăng ký qua REST");
            var following = live.ResponseStream.MoveNext();
            await PostUpdate();
            await grpc.AddEventAsync(new EventRequest { TrackingCode = code, Status = ShipmentState.InTransit, Location = "Đà Nẵng" });
            check(await following.WaitAsync(TimeSpan.FromSeconds(5)) && live.ResponseStream.Current.Version == 3 && live.ResponseStream.Current.Location == "Đà Nẵng",
                "Live stream giữ đúng version, không lặp sự kiện khi POST replay");
            var waiting = live.ResponseStream.MoveNext();
            cancel.Cancel();
            try { await waiting; throw new InvalidOperationException("Live stream không phản hồi cancellation."); }
            catch (RpcException ex) { check(ex.StatusCode == StatusCode.Cancelled, "Hủy live stream kết thúc lời gọi gRPC đang chờ"); }
        }

        using (var resumed = grpc.WatchShipment(new WatchRequest { TrackingCode = code, AfterVersion = 2 }, deadline: DateTime.UtcNow.AddSeconds(15)))
        {
            check(await resumed.ResponseStream.MoveNext() && resumed.ResponseStream.Current.Version == 3,
                "Live stream nối lại từ cursor chỉ đọc sự kiện chưa nhận");
            await using var cli = new ClientProcess(root, configuration, "Tracking.PracticeClient", http.BaseAddress!.ToString(),
                "watch", "--code", code, "--grpc", dataAddress, "--after-version", "3");
            await cli.WaitFor("Đang theo dõi gRPC");
            await grpc.AddEventAsync(new EventRequest { TrackingCode = code, Status = ShipmentState.Delivered, Location = "Người nhận" });
            check(await resumed.ResponseStream.MoveNext() && resumed.ResponseStream.Current.Version == 4 && resumed.ResponseStream.Current.Status == ShipmentState.Delivered &&
                !await resumed.ResponseStream.MoveNext(), "Live stream gửi Delivered rồi đóng bình thường");
            check(await cli.Exit() == 0 && cli.Count("[gRPC] " + code) == 1 && cli.Has("v4 Delivered"),
                "PracticeClient nhận và in cập nhật gRPC, tự kết thúc khi Delivered");
        }
        var file = Path.Combine(artifacts, "benchmarks.json");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
        {
            Path.Combine(root, "tools/Tracking.PracticeClient/bin", configuration, "net10.0/Tracking.PracticeClient.dll"),
            "benchmark", "--code", benchmarkCode, "--api", http.BaseAddress!.ToString(), "--grpc", dataAddress, "--output", file
        }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Không chạy được benchmark client.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(45)); }
        finally { if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); } }
        var text = await output;
        var errorText = await error;
        check(process.ExitCode == 0 && File.Exists(file), "Benchmark client chạy thật và xuất báo cáo JSON: " + errorText);
        using var report = JsonDocument.Parse(await File.ReadAllTextAsync(file));
        var profiles = report.RootElement.GetProperty("profiles").EnumerateArray().ToArray();
        check(profiles.Length == 4 && profiles.Select(x => x.GetProperty("calls").GetInt32()).SequenceEqual(new[] { 10, 10, 100, 100 }) &&
            profiles.All(x => x.GetProperty("totalMilliseconds").GetDouble() > 0 && x.GetProperty("responseBodyBytes").GetInt64() > 0),
            "Benchmark đo đủ 10 lượt REST/GraphQL và 100 lượt REST/gRPC với thời gian, payload thực");
        check(profiles[1].GetProperty("meanResponseBodyBytes").GetDouble() < profiles[0].GetProperty("meanResponseBodyBytes").GetDouble() &&
            profiles[3].GetProperty("meanResponseBodyBytes").GetDouble() < profiles[2].GetProperty("meanResponseBodyBytes").GetDouble(),
            "Dữ liệu thử: chọn field GraphQL và protobuf giảm payload so với JSON Shipment đầy đủ");
        Console.WriteLine(text.TrimEnd());
    }

    private static async Task ExpectStreamError(TrackingData.TrackingDataClient grpc, WatchRequest request, StatusCode expected, string label, Action<bool, string> check)
    {
        using var call = grpc.WatchShipment(request, deadline: DateTime.UtcNow.AddSeconds(5));
        try { await call.ResponseStream.MoveNext(); throw new InvalidOperationException("Thiếu lỗi: " + label); }
        catch (RpcException ex) { check(ex.StatusCode == expected, label); }
    }
}
