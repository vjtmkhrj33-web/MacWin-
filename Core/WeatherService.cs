using System.Net.Http;
using System.Text.Json;

namespace MacWin.Core;

public class WeatherSnapshot
{
    public string City { get; set; } = "Local Weather";
    public double TemperatureC { get; set; }
    public double HighC { get; set; }
    public double LowC { get; set; }
    public int Humidity { get; set; }
    public double WindKmh { get; set; }
    public string Condition { get; set; } = "Clear";
    public string Icon { get; set; } = "☀";
    public bool IsLoaded { get; set; }
}

public class WeatherService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };

    public async Task<WeatherSnapshot> FetchAsync(string citySetting)
    {
        var snap = new WeatherSnapshot();
        try
        {
            double lat = 28.6139, lon = 77.2090;
            string cityName = "New Delhi";

            if (!string.IsNullOrWhiteSpace(citySetting) &&
                !citySetting.Equals("Auto", StringComparison.OrdinalIgnoreCase))
            {
                string geoUrl = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(citySetting)}&count=1&language=en&format=json";
                var geoJson = await Http.GetStringAsync(geoUrl);
                using var geoDoc = JsonDocument.Parse(geoJson);
                if (geoDoc.RootElement.TryGetProperty("results", out var results) && results.GetArrayLength() > 0)
                {
                    var first = results[0];
                    lat = first.GetProperty("latitude").GetDouble();
                    lon = first.GetProperty("longitude").GetDouble();
                    cityName = first.GetProperty("name").GetString() ?? citySetting;
                }
            }
            else
            {
                var ipJson = await Http.GetStringAsync("https://ipapi.co/json/");
                using var ipDoc = JsonDocument.Parse(ipJson);
                if (ipDoc.RootElement.TryGetProperty("latitude", out var latEl) &&
                    ipDoc.RootElement.TryGetProperty("longitude", out var lonEl))
                {
                    lat = latEl.GetDouble();
                    lon = lonEl.GetDouble();
                    cityName = ipDoc.RootElement.TryGetProperty("city", out var c) ? (c.GetString() ?? "Local") : "Local";
                }
            }

            string wxUrl = $"https://api.open-meteo.com/v1/forecast?latitude={lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}&longitude={lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}&current=temperature_2m,relative_humidity_2m,weather_code,wind_speed_10m&daily=temperature_2m_max,temperature_2m_min&timezone=auto";
            var wxJson = await Http.GetStringAsync(wxUrl);
            using var wxDoc = JsonDocument.Parse(wxJson);

            var cur = wxDoc.RootElement.GetProperty("current");
            snap.City = cityName;
            snap.TemperatureC = cur.GetProperty("temperature_2m").GetDouble();
            snap.Humidity = cur.GetProperty("relative_humidity_2m").GetInt32();
            snap.WindKmh = cur.GetProperty("wind_speed_10m").GetDouble();
            int code = cur.GetProperty("weather_code").GetInt32();
            (snap.Condition, snap.Icon) = MapWmoCode(code);

            if (wxDoc.RootElement.TryGetProperty("daily", out var daily))
            {
                snap.HighC = daily.GetProperty("temperature_2m_max")[0].GetDouble();
                snap.LowC = daily.GetProperty("temperature_2m_min")[0].GetDouble();
            }

            snap.IsLoaded = true;
        }
        catch { }
        return snap;
    }

    private static (string Cond, string Icon) MapWmoCode(int code) => code switch
    {
        0 => ("Clear Sky", "☀️"),
        1 or 2 => ("Partly Cloudy", "⛅"),
        3 => ("Overcast", "☁️"),
        45 or 48 => ("Foggy", "🌫️"),
        51 or 53 or 55 => ("Drizzle", "🌦️"),
        61 or 63 or 65 => ("Rain", "🌧️"),
        71 or 73 or 75 => ("Snow", "❄️"),
        80 or 81 or 82 => ("Showers", "🌦️"),
        95 or 96 or 99 => ("Thunderstorm", "⛈️"),
        _ => ("Fair", "🌤️")
    };
}
