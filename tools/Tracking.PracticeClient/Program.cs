using System.Diagnostics;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Grpc.Core;
using Grpc.Net.Client;
using Tracking.Contracts;
using Tracking.Grpc;

Console.OutputEncoding = Encoding.UTF8;
if (args.Length == 0 || args.Contains("--help"))
{
    Console.WriteLine("""
        Thực hành chapter 4–5 (chạy tại thư mục solution):
          dotnet run --project tools/Tracking.PracticeClient -- benchmark --code MA_BUU_GUI
          dotnet run --project tools/Tracking.PracticeClient -- watch --code MA_BUU_GUI --after-version 0
        Tùy chọn: --api http://localhost:5080 --grpc http://localhost:5101
        Benchmark: --output artifacts/benchmarks.json (mặc định).
        Watch: đẩy lịch sử sau version đã nhận, chờ cập nhật mới; dừng khi Delivered,
        Ctrl+C hoặc hết 5 phút. Không thay đổi dữ liệu; không cập nhật mã khi đang đo.
        """);
    return;
}

using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
try
{
    if (args[0] is not ("benchmark" or "watch") || args.Length % 2 != 1)
        throw new ArgumentException("Dùng --help để xem cú pháp benchmark/watch.");
    var options = new Dictionary<string, string>(StringComparer.Ordinal);
    var allowed = args[0] == "watch"
        ? new[] { "--code", "--grpc", "--after-version" }
        : new[] { "--code", "--api", "--grpc", "--output" };
    for (var index = 1; index < args.Length; index += 2)
        if (!allowed.Contains(args[index]) || !options.TryAdd(args[index], args[index + 1]))
            throw new ArgumentException("Tham số không hợp lệ hoặc bị lặp: " + args[index]);
    if (!options.TryGetValue("--code", out var rawCode) || string.IsNullOrWhiteSpace(rawCode))
        throw new ArgumentException("Cần --code MA_BUU_GUI (mã thật đã tạo tại Operator).");
    var code = rawCode.Trim().ToUpperInvariant();
    var grpcAddress = options.GetValueOrDefault("--grpc", "http://localhost:5101");
    using var channel = GrpcChannel.ForAddress(grpcAddress);
    var grpc = new TrackingData.TrackingDataClient(channel);
    var request = new TrackingRequest { TrackingCode = code };

    if (args[0] == "watch")
    {
        if (!long.TryParse(options.GetValueOrDefault("--after-version", "0"), out var afterVersion) || afterVersion < 0)
            throw new ArgumentException("--after-version phải là số nguyên không âm.");
        using var call = grpc.WatchShipment(new WatchRequest { TrackingCode = code, AfterVersion = afterVersion },
            deadline: DateTime.UtcNow.AddMinutes(5), cancellationToken: stop.Token);
        Console.WriteLine($"Đang theo dõi gRPC {code} sau v{afterVersion}; Ctrl+C để dừng (tối đa 5 phút).");
        await foreach (var evt in call.ResponseStream.ReadAllAsync(stop.Token))
            Console.WriteLine($"[gRPC] {evt.TrackingCode} v{evt.Version} {evt.Status} @ {evt.Location} — {evt.OccurredAt.ToDateTimeOffset().ToLocalTime():dd/MM/yyyy HH:mm:ss}");
        Console.WriteLine("Đã kết thúc luồng (bưu gửi Delivered).");
        return;
    }

    var apiAddress = options.GetValueOrDefault("--api", "http://localhost:5080");
    using var http = new HttpClient { BaseAddress = new Uri(apiAddress), Timeout = TimeSpan.FromSeconds(10) };
    var path = "/shipments/" + Uri.EscapeDataString(code);
    var expected = (await grpc.GetShipmentAsync(request, deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: stop.Token)).ToModel();

    async Task<int> ReadRest()
    {
        using var response = await http.GetAsync(path, stop.Token);
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(stop.Token);
        if (JsonSerializer.Deserialize<Shipment>(bytes, WireJson.Options) != expected)
            throw new InvalidOperationException("Dữ liệu thay đổi trong khi đo hoặc REST/gRPC không khớp; hãy đo lại khi mã không được cập nhật.");
        return bytes.Length;
    }

    async Task<int> ReadGraphql()
    {
        using var response = await http.PostAsJsonAsync("/graphql", new
        {
            query = "query Compact($code: String!) { shipment(trackingCode: $code) { trackingCode status } }",
            variables = new { code }
        }, stop.Token);
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(stop.Token);
        using var json = JsonDocument.Parse(bytes);
        if (json.RootElement.TryGetProperty("errors", out _)) throw new InvalidOperationException("GraphQL trả errors: " + json.RootElement);
        var item = json.RootElement.GetProperty("data").GetProperty("shipment");
        if (item.ValueKind == JsonValueKind.Null || item.GetProperty("trackingCode").GetString() != code || item.EnumerateObject().Count() != 2)
            throw new InvalidOperationException("GraphQL không trả đúng trường đã chọn.");
        return bytes.Length;
    }

    async Task<int> ReadGrpc()
    {
        var reply = await grpc.GetShipmentAsync(request, deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: stop.Token);
        if (reply.ToModel() != expected) throw new InvalidOperationException("Dữ liệu thay đổi trong khi đo; hãy đo lại khi mã không được cập nhật.");
        return reply.CalculateSize();
    }

    // Warm each path before counting the requested 10 / 100 iterations.
    await ReadRest();
    await ReadGraphql();
    await ReadGrpc();
    var profiles = new List<Measurement>();
    foreach (var profile in new (string Name, int Calls, Func<Task<int>> Read)[]
    {
        ("chapter04-rest", 10, ReadRest), ("chapter04-graphql", 10, ReadGraphql),
        ("chapter05-rest", 100, ReadRest), ("chapter05-grpc", 100, ReadGrpc)
    })
    {
        long bytes = 0;
        var timer = Stopwatch.StartNew();
        for (var iteration = 0; iteration < profile.Calls; iteration++) bytes += await profile.Read();
        timer.Stop();
        profiles.Add(new Measurement(profile.Name, profile.Calls, timer.Elapsed.TotalMilliseconds, bytes));
    }
    var report = new
    {
        measuredAtUtc = DateTimeOffset.UtcNow, runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
        buildConfiguration = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration,
        apiAddress, grpcAddress, trackingCode = code, version = expected.Version,
        notes = new[]
        {
            "Read-only GetShipment workload; one warmup per path is excluded. Timings include client parsing/validation.",
            "REST returns the complete Shipment; GraphQL selects trackingCode/status including the GraphQL response envelope.",
            "REST goes through API then gRPC; direct gRPC uses one hop. This is an architecture comparison, not an isolated protocol benchmark.",
            "Bytes count response JSON bodies or serialized protobuf messages only; exclude headers, gRPC framing and TLS."
        },
        profiles
    };
    var output = Path.GetFullPath(options.GetValueOrDefault("--output", "artifacts/benchmarks.json"));
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    await File.WriteAllTextAsync(output, JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }), stop.Token);
    foreach (var result in profiles)
        Console.WriteLine($"{result.Name}: {result.Calls} calls, {result.TotalMilliseconds:F2} ms, {result.ResponseBodyBytes} bytes");
    Console.WriteLine("Kết quả: " + output);
}
catch (OperationCanceledException) when (stop.IsCancellationRequested) { Console.WriteLine("Đã dừng thao tác."); }
catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled && stop.IsCancellationRequested) { Console.WriteLine("Đã dừng thao tác."); }
catch (Exception ex) when (ex is RpcException or HttpRequestException or ArgumentException or InvalidOperationException or IOException or JsonException)
{ Console.Error.WriteLine(ex.Message); Environment.ExitCode = 1; }

internal sealed record Measurement(string Name, int Calls, double TotalMilliseconds, long ResponseBodyBytes)
{
    public double MeanMilliseconds => TotalMilliseconds / Calls;
    public double MeanResponseBodyBytes => (double)ResponseBodyBytes / Calls;
}
