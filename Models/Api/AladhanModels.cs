using System.Text.Json;
using System.Text.Json.Serialization;

namespace RamadanCompanion.Models.Api
{
    // كلاسات تطابق شكل JSON الذي يرجعه Aladhan (انظر Services/ALADHAN.md)

    public class AladhanResponse<T>
    {
        [JsonPropertyName("code")]
        public int Code { get; set; }

        [JsonPropertyName("status")]
        public string Status { get; set; } = string.Empty;

        // عند الخطأ يرجع data نصاً بدل كائن، لذلك نقرؤه كـ JsonElement ثم نحوّله
        [JsonPropertyName("data")]
        public JsonElement Data { get; set; }
    }

    public class AladhanData
    {
        [JsonPropertyName("timings")]
        public Timings Timings { get; set; } = new();

        [JsonPropertyName("date")]
        public AladhanDate Date { get; set; } = new();

        [JsonPropertyName("meta")]
        public AladhanMeta? Meta { get; set; }
    }

    public class Timings
    {
        [JsonPropertyName("Imsak")] public string Imsak { get; set; } = string.Empty;
        [JsonPropertyName("Fajr")] public string Fajr { get; set; } = string.Empty;
        [JsonPropertyName("Sunrise")] public string Sunrise { get; set; } = string.Empty;
        [JsonPropertyName("Dhuhr")] public string Dhuhr { get; set; } = string.Empty;
        [JsonPropertyName("Asr")] public string Asr { get; set; } = string.Empty;
        [JsonPropertyName("Maghrib")] public string Maghrib { get; set; } = string.Empty;
        [JsonPropertyName("Isha")] public string Isha { get; set; } = string.Empty;
    }

    public class AladhanDate
    {
        [JsonPropertyName("readable")]
        public string Readable { get; set; } = string.Empty;

        [JsonPropertyName("gregorian")]
        public GregorianDate Gregorian { get; set; } = new();

        [JsonPropertyName("hijri")]
        public HijriDate Hijri { get; set; } = new();
    }

    public class GregorianDate
    {
        // بصيغة DD-MM-YYYY
        [JsonPropertyName("date")]
        public string Date { get; set; } = string.Empty;
    }

    public class HijriDate
    {
        [JsonPropertyName("date")]
        public string Date { get; set; } = string.Empty;

        [JsonPropertyName("day")]
        public string Day { get; set; } = string.Empty;

        [JsonPropertyName("month")]
        public HijriMonth Month { get; set; } = new();

        [JsonPropertyName("year")]
        public string Year { get; set; } = string.Empty;
    }

    public class HijriMonth
    {
        [JsonPropertyName("number")] public int Number { get; set; }
        [JsonPropertyName("en")] public string En { get; set; } = string.Empty;
        [JsonPropertyName("ar")] public string Ar { get; set; } = string.Empty;
    }

    public class AladhanMeta
    {
        [JsonPropertyName("timezone")]
        public string Timezone { get; set; } = string.Empty;
    }
}
