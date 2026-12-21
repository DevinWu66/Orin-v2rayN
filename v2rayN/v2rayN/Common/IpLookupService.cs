using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace v2rayN.Common;

internal sealed record IpLookupSnapshot(
    string IpAddress,
    string CountryCode,
    string Country,
    string Region,
    string City,
    decimal? TrustScore,
    int? ProxyPort)
{
    public string ScoreText => IpLookupService.FormatScore(TrustScore);
    public string TierText => IpLookupService.GetTier(TrustScore);
    public string LocationText => IpLookupService.FormatLocation(CountryCode, Country, Region, City);
}

/// <summary>
/// Read-only client for the public data used by https://ip.net.coffee/.
/// The dashboard reads the exit IP observed by the site, then asks the same lookup API
/// that powers /ip/ for location and trust_score. Score wording follows the site's tierOf().
/// </summary>
internal static class IpLookupService
{
    private const string BaseUrl = "https://ip.net.coffee";

    private static readonly Dictionary<string, string> CityNamesZh = new(StringComparer.OrdinalIgnoreCase)
    {
        ["taipei"] = "台北", ["newtaipei"] = "新北", ["new taipei"] = "新北", ["taoyuan"] = "桃园",
        ["taichung"] = "台中", ["tainan"] = "台南", ["kaohsiung"] = "高雄", ["keelung"] = "基隆",
        ["hsinchu"] = "新竹", ["chiayi"] = "嘉义", ["changhua"] = "彰化", ["hualien"] = "花莲",
        ["dongguan"] = "东莞", ["guangzhou"] = "广州", ["shenzhen"] = "深圳", ["shanghai"] = "上海",
        ["beijing"] = "北京", ["hangzhou"] = "杭州", ["chengdu"] = "成都", ["chongqing"] = "重庆",
        ["wuhan"] = "武汉", ["nanjing"] = "南京", ["tianjin"] = "天津", ["suzhou"] = "苏州",
        ["foshan"] = "佛山", ["huizhou"] = "惠州", ["zhuhai"] = "珠海", ["xiamen"] = "厦门",
        ["changsha"] = "长沙", ["guiyang"] = "贵阳", ["nanning"] = "南宁", ["kunming"] = "昆明",
        ["fuzhou"] = "福州", ["quanzhou"] = "泉州", ["qingdao"] = "青岛", ["dalian"] = "大连",
        ["shenyang"] = "沈阳", ["jinan"] = "济南", ["zhengzhou"] = "郑州", ["hefei"] = "合肥",
        ["hongkong"] = "香港", ["hong kong"] = "香港", ["macau"] = "澳门", ["macao"] = "澳门",
        ["tokyo"] = "东京", ["osaka"] = "大阪", ["seoul"] = "首尔", ["singapore"] = "新加坡",
        ["bangkok"] = "曼谷", ["kualalumpur"] = "吉隆坡", ["jakarta"] = "雅加达", ["manila"] = "马尼拉",
        ["sydney"] = "悉尼", ["melbourne"] = "墨尔本", ["brisbane"] = "布里斯班", ["auckland"] = "奥克兰",
        ["london"] = "伦敦", ["manchester"] = "曼彻斯特", ["paris"] = "巴黎", ["frankfurt"] = "法兰克福",
        ["berlin"] = "柏林", ["amsterdam"] = "阿姆斯特丹", ["zurich"] = "苏黎世", ["stockholm"] = "斯德哥尔摩",
        ["newyork"] = "纽约", ["new york"] = "纽约", ["losangeles"] = "洛杉矶", ["los angeles"] = "洛杉矶",
        ["sanfrancisco"] = "旧金山", ["san francisco"] = "旧金山", ["seattle"] = "西雅图", ["dallas"] = "达拉斯",
        ["chicago"] = "芝加哥", ["miami"] = "迈阿密", ["toronto"] = "多伦多", ["vancouver"] = "温哥华",
        ["dubai"] = "迪拜", ["mumbai"] = "孟买", ["moscow"] = "莫斯科"
    };

    private static readonly Dictionary<string, string> CountryNamesZh = new(StringComparer.OrdinalIgnoreCase)
    {
        ["us"] = "美国", ["jp"] = "日本", ["kr"] = "韩国", ["sg"] = "新加坡", ["gb"] = "英国", ["uk"] = "英国",
        ["de"] = "德国", ["fr"] = "法国", ["ca"] = "加拿大", ["au"] = "澳大利亚", ["nl"] = "荷兰", ["ru"] = "俄罗斯",
        ["in"] = "印度", ["br"] = "巴西", ["it"] = "意大利", ["es"] = "西班牙", ["ch"] = "瑞士", ["se"] = "瑞典",
        ["fi"] = "芬兰", ["ie"] = "爱尔兰", ["nz"] = "新西兰", ["my"] = "马来西亚", ["th"] = "泰国", ["vn"] = "越南",
        ["ph"] = "菲律宾", ["id"] = "印度尼西亚", ["tr"] = "土耳其", ["ae"] = "阿联酋", ["sa"] = "沙特阿拉伯",
        ["il"] = "以色列", ["mx"] = "墨西哥", ["ar"] = "阿根廷", ["cl"] = "智利", ["za"] = "南非", ["eg"] = "埃及",
        ["ng"] = "尼日利亚", ["ke"] = "肯尼亚", ["ua"] = "乌克兰", ["pl"] = "波兰", ["cz"] = "捷克", ["at"] = "奥地利",
        ["be"] = "比利时", ["dk"] = "丹麦", ["no"] = "挪威", ["pt"] = "葡萄牙", ["gr"] = "希腊", ["ro"] = "罗马尼亚",
        ["hu"] = "匈牙利", ["cn"] = "中国", ["tw"] = "中国台湾", ["hk"] = "中国香港", ["mo"] = "中国澳门"
    };

    private static HttpClient CreateClient(int? proxyPort)
    {
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };
        if (proxyPort.HasValue)
        {
            var port = proxyPort.Value;
            // Build the CONNECT tunnel ourselves on v2rayN's mixed loopback inbound.
            // This is faster and more deterministic than relying on OS/WinHTTP proxy discovery.
            handler.ConnectCallback = async (context, ct) =>
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(new IPEndPoint(IPAddress.Loopback, port), ct).ConfigureAwait(false);
                    var stream = new NetworkStream(socket, ownsSocket: true);
                    var host = context.DnsEndPoint.Host;
                    var authority = (host.Contains(':') ? "[" + host + "]" : host) + ":" + context.DnsEndPoint.Port.ToString(CultureInfo.InvariantCulture);
                    var request = Encoding.ASCII.GetBytes("CONNECT " + authority + " HTTP/1.1\r\nHost: " + authority + "\r\nProxy-Connection: Keep-Alive\r\n\r\n");
                    await stream.WriteAsync(request, ct).ConfigureAwait(false);

                    var header = new List<byte>(128);
                    var one = new byte[1];
                    while (header.Count < 16384)
                    {
                        var read = await stream.ReadAsync(one.AsMemory(0, 1), ct).ConfigureAwait(false);
                        if (read == 0) throw new IOException("代理在建立隧道时关闭了连接");
                        header.Add(one[0]);
                        var n = header.Count;
                        if (n >= 4 && header[n - 4] == (byte)'\r' && header[n - 3] == (byte)'\n' && header[n - 2] == (byte)'\r' && header[n - 1] == (byte)'\n') break;
                    }
                    var reply = Encoding.ASCII.GetString(header.ToArray());
                    var statusLine = reply.Split(new[] { "\r\n" }, StringSplitOptions.None)[0];
                    if (!statusLine.StartsWith("HTTP/1.1 200", StringComparison.OrdinalIgnoreCase) && !statusLine.StartsWith("HTTP/1.0 200", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new IOException("本地代理没有建立隧道：" + statusLine);
                    }
                    return stream;
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            };
        }
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
    }

    public static async Task<IpLookupSnapshot> LookupAsync(int? proxyPort, CancellationToken ct)
    {
        using var client = CreateClient(proxyPort);

        var traceUri = BaseUrl + "/cdn-cgi/trace?t=" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        using var traceRequest = new HttpRequestMessage(HttpMethod.Get, traceUri);
        traceRequest.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };
        using var traceResponse = await client.SendAsync(traceRequest, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        traceResponse.EnsureSuccessStatusCode();
        var trace = (await traceResponse.Content.ReadAsStringAsync(ct).ConfigureAwait(false)).Replace("\r", "");
        var ipLine = trace.Split('\n').FirstOrDefault(line => line.StartsWith("ip=", StringComparison.Ordinal));
        var ip = ipLine?[3..].Trim();
        if (string.IsNullOrWhiteSpace(ip) || !IPAddress.TryParse(ip, out _))
        {
            throw new InvalidDataException("网站没有返回可识别的 IP 地址");
        }

        using var lookupResponse = await client.GetAsync(BaseUrl + "/api/ip/lookup/" + Uri.EscapeDataString(ip), HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        lookupResponse.EnsureSuccessStatusCode();
        using var stream = await lookupResponse.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("网站返回的 IP 数据格式异常");
        }

        decimal? score = null;
        if (root.TryGetProperty("trust_score", out var scoreElement))
        {
            if (scoreElement.ValueKind == JsonValueKind.Number && scoreElement.TryGetDecimal(out var numericScore))
            {
                score = numericScore;
            }
            else if (scoreElement.ValueKind == JsonValueKind.String && decimal.TryParse(scoreElement.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedScore))
            {
                score = parsedScore;
            }
        }

        string Read(string name)
        {
            return root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
        }

        var observedIp = Read("ip");
        if (string.IsNullOrWhiteSpace(observedIp)) observedIp = ip!;

        return new IpLookupSnapshot(
            observedIp,
            Read("countryCode").Trim().ToLowerInvariant(),
            Read("country"),
            Read("region"),
            Read("city"),
            score,
            proxyPort);
    }

    public static async Task<byte[]?> GetFlagAsync(string countryCode, int? proxyPort, CancellationToken ct)
    {
        var cc = (countryCode ?? string.Empty).Trim().ToLowerInvariant();
        if (cc.Length != 2 || !cc.All(char.IsAsciiLetterLower))
        {
            return null;
        }
        try
        {
            using var client = CreateClient(proxyPort);
            var path = cc == "cn" ? "/favicons/cn.png" : "/favicons/flags/" + cc + ".png";
            using var response = await client.GetAsync(BaseUrl + path, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            var bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            return bytes.Length is > 0 and < 512 * 1024 ? bytes : null;
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            return null;
        }
    }

    public static string FormatScore(decimal? score)
    {
        if (!score.HasValue) return "--";
        var value = score.Value;
        return value == decimal.Truncate(value)
            ? decimal.Truncate(value).ToString("0", CultureInfo.InvariantCulture)
            : value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    // Mirrors tierOf(score) in the site's /ip/ip-page-v2.js.
    public static string GetTier(decimal? score)
    {
        if (!score.HasValue) return "暂无评分";
        var value = score.Value;
        if (value >= 95) return "极度纯净";
        if (value >= 80) return "纯净";
        if (value >= 50) return "良好";
        if (value >= 25) return "中性";
        return "可疑";
    }

    public static string FormatLocation(string? countryCode, string? country, string? region, string? city)
    {
        var cc = (countryCode ?? string.Empty).Trim().ToLowerInvariant();
        var reg = (region ?? string.Empty).Trim();
        var cty = (city ?? string.Empty).Trim();
        var zhCity = ZhCity(cty);
        if (zhCity.Length == 0) zhCity = ZhCity(reg);

        if (cc == "tw") return zhCity.Length > 0 ? "中国" + zhCity : "中国台湾";
        if (cc == "hk") return "中国香港";
        if (cc == "mo") return "中国澳门";
        if (cc == "cn") return zhCity.Length > 0 ? "中国" + zhCity : "中国";

        var countryZh = CountryNamesZh.TryGetValue(cc, out var known) ? known : (country ?? string.Empty).Trim();
        if (countryZh.Length == 0) countryZh = cc.ToUpperInvariant();
        if (zhCity.Length > 0) return countryZh + " · " + zhCity;
        var fallbackCity = cty.Length > 0 ? cty : reg;
        return fallbackCity.Length > 0 ? countryZh + " · " + fallbackCity : countryZh;
    }

    private static string ZhCity(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var key = value.Trim();
        if (key.EndsWith(" City", StringComparison.OrdinalIgnoreCase)) key = key[..^5].Trim();
        var compact = key.Replace(" ", "").Replace("-", "");
        if (CityNamesZh.TryGetValue(compact, out var zh)) return zh;
        if (CityNamesZh.TryGetValue(key, out zh)) return zh;
        return string.Empty;
    }
}
