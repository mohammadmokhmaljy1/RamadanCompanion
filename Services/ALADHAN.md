# ملاحظات Aladhan API

التوثيق: https://aladhan.com/prayer-times-api — الـ API مجاني ولا يحتاج مفتاحاً (API Key).

## 1. مواقيت يوم واحد: Timings By City

```
GET https://api.aladhan.com/v1/timingsByCity?city=Damascus&country=Syria&method=4
GET https://api.aladhan.com/v1/timingsByCity/18-12-2026?city=Damascus&country=Syria&method=4
```

| Parameter | مثال | المعنى |
|---|---|---|
| `city` | `Damascus` | اسم المدينة بالإنكليزية |
| `country` | `Syria` | اسم البلد أو رمزه (`SY`) |
| `method` | `4` | طريقة الحساب (الجدول بالأسفل) |
| `school` | `0` | العصر: 0 = الجمهور (شافعي)، 1 = حنفي |
| `adjustment` | `-1` / `0` / `1` | تعديل التاريخ الهجري بالأيام (نستعمل `UserSettings.HijriAdjustment`) |
| التاريخ في المسار | `18-12-2026` | `DD-MM-YYYY`، وبدونه يرجع مواقيت اليوم |

## 2. مواقيت شهر كامل: Calendar By City

```
GET https://api.aladhan.com/v1/calendarByCity/2027/2?city=Damascus&country=Syria&method=4
```

يرجع مصفوفة فيها يوم لكل عنصر بنفس شكل `timingsByCity`. نستعمله لحفظ مواقيت الشهر على الجهاز (Cache) لتعمل الشاشة الرئيسية والتذكيرات بدون اتصال.

## 3. شكل الرد (Response)

```json
{
  "code": 200,
  "status": "OK",
  "data": {
    "timings": {
      "Fajr": "05:12", "Sunrise": "06:40", "Dhuhr": "11:58", "Asr": "14:39",
      "Sunset": "17:13", "Maghrib": "17:13", "Isha": "18:36", "Imsak": "05:02",
      "Midnight": "23:56"
    },
    "date": {
      "readable": "18 Dec 2026",
      "gregorian": { "date": "18-12-2026", "day": "18", "month": { "number": 12, "en": "December" }, "year": "2026" },
      "hijri": {
        "date": "08-07-1448", "day": "8",
        "weekday": { "en": "Al Juma'a", "ar": "الجمعة" },
        "month": { "number": 7, "en": "Rajab", "ar": "رَجَب" },
        "year": "1448"
      }
    },
    "meta": { "timezone": "Asia/Damascus", "method": { "id": 4, "name": "Umm Al-Qura University, Makkah" } }
  }
}
```

ملاحظات مهمة:

- في `calendarByCity` تأتي الأوقات مع المنطقة الزمنية، مثل `"05:12 (+03)"`، لذلك نأخذ أول 5 أحرف فقط قبل تحويلها إلى `TimeSpan`.
- `Imsak` هو وقت الإمساك (قبل الفجر بعشر دقائق) ونعرضه في الشاشة الرئيسية بجانب الإفطار.
- `Maghrib` هو وقت الإفطار.
- التاريخ الهجري من `data.date.hijri` يفيدنا للعرض فقط. يوم رمضان نحسبه من `RamadanSeasons.StartDate` (المهمة 26).

## 4. الأخطاء

| الحالة | ماذا يحدث | كيف نتعامل معها |
|---|---|---|
| لا يوجد إنترنت | `HttpRequestException` | نقرأ من الـ Cache ونعرض «بدون اتصال» |
| اسم مدينة خاطئ | Status Code `400` و `"code": 400` مع رسالة نصية في `data` | نعرض «فشل جلب المواقيت» ونطلب التأكد من اسم المدينة |
| بطء الخادم | `TaskCanceledException` بعد انتهاء الـ Timeout (15 ثانية) | نفس حالة عدم الاتصال |

## 5. طرق الحساب (method) التي نعرضها للمستخدم

| id | الطريقة |
|---|---|
| 3 | رابطة العالم الإسلامي (Muslim World League) |
| 4 | جامعة أم القرى، مكة المكرمة |
| 5 | الهيئة المصرية العامة للمساحة |
| 1 | جامعة العلوم الإسلامية، كراتشي |
| 2 | الجمعية الإسلامية لأمريكا الشمالية (ISNA) |
| 8 | منطقة الخليج |
| 9 | الكويت |
| 10 | قطر |
| 13 | رئاسة الشؤون الدينية التركية (Diyanet) |
| 16 | دبي |
| 23 | وزارة الأوقاف الأردنية |

## 6. الحقول التي نستعملها في التطبيق

`Imsak`، `Fajr`، `Sunrise`، `Dhuhr`، `Asr`، `Maghrib`، `Isha`، و `date.gregorian.date` و `date.hijri` (اليوم والشهر والسنة).
