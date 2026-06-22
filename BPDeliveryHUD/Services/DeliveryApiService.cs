using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BPDeliveryHUD.Models;

namespace BPDeliveryHUD.Services;

public sealed class DeliveryApiService : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly AppSettings _settings;
    private readonly TimeZoneInfo _pharmacyTimeZone;

    public DeliveryApiService(AppSettings settings)
    {
        _settings = settings;
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(20)
        };

        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            _httpClient.DefaultRequestHeaders.Add("X-Api-Key", settings.ApiKey);
        }

        if (!string.IsNullOrWhiteSpace(settings.EmployeeId))
        {
            _httpClient.DefaultRequestHeaders.Add("X-Employee-Id", settings.EmployeeId);
        }

        _httpClient.DefaultRequestHeaders.Add("X-Device-Name", Environment.MachineName);
        _httpClient.DefaultRequestHeaders.Add("X-Platform", "windows");
        _httpClient.DefaultRequestHeaders.Add("X-App-Version", "1.0.0");
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        _pharmacyTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
    }

    public async Task<DeliverySummary> FetchTodaySummaryAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            return OfflineSummary("Set ApiKey in appsettings.json to load live delivery data.");
        }

        try
        {
            var (begin, end) = GetTodayRange();
            var payload = new
            {
                saleCompletedOnBegin = begin,
                saleCompletedOnEnd = end
            };

            using var content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json");

            using var response = await _httpClient.PostAsync(
                $"{_settings.ApiBaseUrl.TrimEnd('/')}/v1/sales/search",
                content,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return OfflineSummary($"API returned {(int)response.StatusCode} {response.ReasonPhrase}");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var searchResult = await JsonSerializer.DeserializeAsync<SalesSearchResponse>(stream, JsonOptions, cancellationToken);
            var sales = searchResult?.Sales ?? [];

            var items = new List<DeliveryItem>(sales.Count);
            foreach (var sale in sales.Take(12))
            {
                var displayName = await ResolveDisplayNameAsync(sale, cancellationToken);
                items.Add(new DeliveryItem
                {
                    DisplayName = displayName,
                    StatusLabel = MapStatusLabel(sale.DeliveryStatusTypeText),
                    ReceiptNumber = sale.SaleReceiptNumber?.ToString() ?? sale.ReceiptBarCode
                });
            }

            var outCount = sales.Count(s => IsOutForDelivery(s.DeliveryStatusTypeText));
            var readyCount = sales.Count(s => IsReady(s.DeliveryStatusTypeText));
            var pendingCount = sales.Count(s => IsPending(s.DeliveryStatusTypeText));

            return new DeliverySummary
            {
                TotalCount = sales.Count,
                OutForDeliveryCount = outCount,
                ReadyCount = readyCount,
                PendingCount = pendingCount,
                Items = items,
                FetchedAt = DateTimeOffset.Now
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return OfflineSummary(ex.Message);
        }
    }

    private async Task<string> ResolveDisplayNameAsync(SaleRecord sale, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sale.SaleTransactionId))
        {
            return sale.ReceiptBarCode ?? "Unknown";
        }

        try
        {
            using var response = await _httpClient.GetAsync(
                $"{_settings.ApiBaseUrl.TrimEnd('/')}/v1/sales/{sale.SaleTransactionId}/address",
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return FormatReceiptFallback(sale);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var addressResult = await JsonSerializer.DeserializeAsync<AddressResponse>(stream, JsonOptions, cancellationToken);
            var name = addressResult?.Address?.PatientFullNameFirstThenLast;
            return string.IsNullOrWhiteSpace(name) ? FormatReceiptFallback(sale) : name;
        }
        catch
        {
            return FormatReceiptFallback(sale);
        }
    }

    private static string FormatReceiptFallback(SaleRecord sale)
    {
        if (sale.SaleReceiptNumber.HasValue)
        {
            return $"Receipt #{sale.SaleReceiptNumber.Value}";
        }

        return sale.ReceiptBarCode ?? "Unknown delivery";
    }

    private (string begin, string end) GetTodayRange()
    {
        var now = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, _pharmacyTimeZone);
        var start = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset);
        var end = new DateTimeOffset(now.Year, now.Month, now.Day, 23, 59, 59, 999, now.Offset);
        return (start.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz"), end.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz"));
    }

    private static DeliverySummary OfflineSummary(string message) =>
        new()
        {
            IsOffline = true,
            ErrorMessage = message,
            FetchedAt = DateTimeOffset.Now
        };

    private static string MapStatusLabel(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return "Unknown";
        }

        if (IsOutForDelivery(status))
        {
            return "Out for delivery";
        }

        if (IsReady(status))
        {
            return "Ready for pickup";
        }

        if (IsPending(status))
        {
            return "Pending";
        }

        return status;
    }

    private static bool IsOutForDelivery(string? status) =>
        !string.IsNullOrWhiteSpace(status) && (
            status.Contains("out", StringComparison.OrdinalIgnoreCase) ||
            status.Contains("transit", StringComparison.OrdinalIgnoreCase));

    private static bool IsReady(string? status) =>
        !string.IsNullOrWhiteSpace(status) &&
        status.Contains("ready", StringComparison.OrdinalIgnoreCase);

    private static bool IsPending(string? status) =>
        !string.IsNullOrWhiteSpace(status) &&
        status.Contains("pending", StringComparison.OrdinalIgnoreCase);

    public void Dispose() => _httpClient.Dispose();

    private sealed class SalesSearchResponse
    {
        public List<SaleRecord> Sales { get; set; } = [];
    }

    private sealed class SaleRecord
    {
        public string? SaleTransactionId { get; set; }
        public int? SaleReceiptNumber { get; set; }
        public string? ReceiptBarCode { get; set; }
        public string? DeliveryStatusTypeText { get; set; }
    }

    private sealed class AddressResponse
    {
        public AddressRecord? Address { get; set; }
    }

    private sealed class AddressRecord
    {
        public string? PatientFullNameFirstThenLast { get; set; }
    }
}
