namespace BPDeliveryHUD.Models;

public sealed class DeliverySummary
{
    public int TotalCount { get; init; }
    public int OutForDeliveryCount { get; init; }
    public int ReadyCount { get; init; }
    public int PendingCount { get; init; }
    public IReadOnlyList<DeliveryItem> Items { get; init; } = Array.Empty<DeliveryItem>();
    public bool IsOffline { get; init; }
    public string? ErrorMessage { get; init; }
    public DateTimeOffset FetchedAt { get; init; } = DateTimeOffset.Now;

    public string CompactLine
    {
        get
        {
            if (IsOffline)
            {
                return "Delivery data unavailable";
            }

            if (TotalCount == 0)
            {
                return "No active deliveries today";
            }

            return $"🚚 {TotalCount} · {OutForDeliveryCount} out · {ReadyCount} ready · {PendingCount} pending";
        }
    }
}

public sealed class DeliveryItem
{
    public required string DisplayName { get; init; }
    public required string StatusLabel { get; init; }
    public string? ReceiptNumber { get; init; }
}
