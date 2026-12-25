using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using LTGDashboard.Models;
using UAParser;

namespace LTGDashboard.Services;

public interface IClientInfoService
{
    string GetDevice(string? userAgent);
    Task EnrichLoginHistoryAsync(List<LoginHistory> logs, int maxLookups = 100);
    Task EnrichOnlineUsersAsync(List<OnlineUser> users, int maxLookups = 100);
}

public class ClientInfoService : IClientInfoService
{
    private static readonly Parser UaParser = Parser.GetDefault();
    private static readonly ConcurrentDictionary<string, GeoCacheEntry> GeoCache = new();
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ClientInfoService> _logger;

    public ClientInfoService(
        IHttpClientFactory httpClientFactory,
        ILogger<ClientInfoService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public string GetDevice(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
            return "-";

        try
        {
            var info = UaParser.Parse(userAgent);
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(info.OS?.Family))
                parts.Add(info.OS.Family);

            if (!string.IsNullOrWhiteSpace(info.Device?.Family) &&
                !string.Equals(info.Device.Family, "Other", StringComparison.OrdinalIgnoreCase))
                parts.Add(info.Device.Family);

            if (!string.IsNullOrWhiteSpace(info.UA?.Family))
                parts.Add(info.UA.Family);

            var text = string.Join(" · ", parts.Distinct(StringComparer.OrdinalIgnoreCase));
            return string.IsNullOrWhiteSpace(text) ? "Unknown device" : text;
        }
        catch
        {
            return "Unknown device";
        }
    }

    public async Task EnrichLoginHistoryAsync(List<LoginHistory> logs, int maxLookups = 100)
    {
        if (logs.Count == 0) return;

        foreach (var log in logs)
        {
            log.Device = GetDevice(log.UserAgent);
            log.Location = DescribeNonPublic(log.IpAddress) ?? "-";
        }

        var publicIps = logs
            .Select(l => NormalizeIp(l.IpAddress))
            .Where(ip => ip != null && IsPublicIp(IPAddress.Parse(ip)))
            .Select(ip => ip!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maxLookups)
            .ToList();

        if (publicIps.Count == 0) return;

        var locations = await GetLocationsAsync(publicIps);

        foreach (var log in logs)
        {
            var ip = NormalizeIp(log.IpAddress);
            if (ip != null && locations.TryGetValue(ip, out var location))
                log.Location = location;
        }
    }

    public async Task EnrichOnlineUsersAsync(List<OnlineUser> users, int maxLookups = 100)
    {
        if (users.Count == 0) return;

        foreach (var u in users)
        {
            u.Device = GetDevice(u.UserAgent);
            u.Location = DescribeNonPublic(u.IpAddress) ?? "-";
        }

        var publicIps = users
            .Select(u => NormalizeIp(u.IpAddress))
            .Where(ip => ip != null && IsPublicIp(IPAddress.Parse(ip)))
            .Select(ip => ip!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maxLookups)
            .ToList();

        if (publicIps.Count == 0) return;

        var locations = await GetLocationsAsync(publicIps);

        foreach (var u in users)
        {
            var ip = NormalizeIp(u.IpAddress);
            if (ip != null && locations.TryGetValue(ip, out var location))
                u.Location = location;
        }
    }

    private async Task<Dictionary<string, string>> GetLocationsAsync(List<string> ips)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        var toLookup = new List<string>();

        foreach (var ip in ips)
        {
            if (GeoCache.TryGetValue(ip, out var entry) && entry.ExpiresUtc > now)
                result[ip] = entry.Location;
            else
                toLookup.Add(ip);
        }

        if (toLookup.Count == 0) return result;

        var client = _httpClientFactory.CreateClient("GeoIp");

        foreach (var chunk in toLookup.Chunk(100))
        {
            try
            {
                var response = await client.PostAsJsonAsync(
                    "http://ip-api.com/batch?fields=status,query,country,regionName,city",
                    chunk);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("GeoIP lookup failed: {Status}", response.StatusCode);
                    continue;
                }

                var items = await response.Content.ReadFromJsonAsync<List<GeoIpResult>>();
                if (items == null) continue;

                foreach (var item in items)
                {
                    if (string.IsNullOrWhiteSpace(item.Query)) continue;

                    var location = item.Status?.Equals("success", StringComparison.OrdinalIgnoreCase) == true
                        ? string.Join(", ", new[] { item.City, item.RegionName, item.Country }
                            .Where(s => !string.IsNullOrWhiteSpace(s)))
                        : "Unknown";

                    if (string.IsNullOrWhiteSpace(location)) location = "Unknown";

                    var key = NormalizeIp(item.Query) ?? item.Query;
                    result[key] = location;
                    GeoCache[key] = new GeoCacheEntry(location, now.Add(CacheDuration));
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "GeoIP lookup error");
            }
        }

        foreach (var ip in toLookup)
        {
            if (!result.ContainsKey(ip))
                result[ip] = "Unknown";
        }

        return result;
    }

    private static string? DescribeNonPublic(string? rawIp)
    {
        var normalized = NormalizeIp(rawIp);
        if (normalized == null) return "-";

        var ip = IPAddress.Parse(normalized);
        return IsPublicIp(ip) ? null : "Local / private";
    }

    private static string? NormalizeIp(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var value = raw.Trim();
        var percentIndex = value.IndexOf('%');
        if (percentIndex >= 0) value = value[..percentIndex];

        if (value.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase))
            value = value[7..];

        return IPAddress.TryParse(value, out var ip) ? ip.ToString() : null;
    }

    private static bool IsPublicIp(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();

        if (IPAddress.IsLoopback(ip)) return false;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            if (b[0] == 10) return false;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return false;
            if (b[0] == 192 && b[1] == 168) return false;
            if (b[0] == 169 && b[1] == 254) return false;
            if (b[0] == 127) return false;
            if (b[0] == 0) return false;
            return true;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast)
                return false;

            var s = ip.ToString();
            if (s.StartsWith("fc", StringComparison.OrdinalIgnoreCase) ||
                s.StartsWith("fd", StringComparison.OrdinalIgnoreCase))
                return false;

            return true;
        }

        return false;
    }

    private sealed class GeoIpResult
    {
        public string? Status { get; set; }
        public string? Query { get; set; }
        public string? Country { get; set; }
        public string? RegionName { get; set; }
        public string? City { get; set; }
    }

    private sealed record GeoCacheEntry(string Location, DateTime ExpiresUtc);
}