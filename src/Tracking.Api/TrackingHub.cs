using System.Text.RegularExpressions;
using Microsoft.AspNetCore.SignalR;
using Grpc.Core;

namespace Tracking.Api;

// Chapter 03: REST ghi dữ liệu; hub chỉ đăng ký và đẩy thông báo.
public sealed partial class TrackingHub(TrackingGateway gateway) : Hub
{
    [GeneratedRegex("^BG[A-F0-9]{32}$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();

    public async Task Watch(string trackingCode)
    {
        if (trackingCode is null || !CodePattern().IsMatch(trackingCode))
            throw new HubException("Không tìm thấy mã bưu gửi hợp lệ.");
        try
        {
            if (await gateway.Get(trackingCode, Context.ConnectionAborted) is null)
                throw new HubException("Không tìm thấy mã bưu gửi hợp lệ.");
        }
        catch (RpcException ex) { throw new HubException(RpcErrors.Detail(ex)); }
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(trackingCode));
    }

    public Task Unwatch(string trackingCode) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(trackingCode));

    public static string GroupName(string trackingCode) => "shipment:" + trackingCode;
}
