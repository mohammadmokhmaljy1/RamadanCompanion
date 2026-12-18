USE RamadanCompanionDb;
GO

SET NOCOUNT ON;
GO

/* =========================================================
   1. أنواع التذكيرات (ReminderTypes) - بالعربية فقط
   ========================================================= */
MERGE dbo.ReminderTypes AS target
USING (VALUES
    (CAST(1 AS TINYINT), CAST('SAHUR'      AS VARCHAR(20)), N'السحور',        NULL, CAST(1 AS BIT), CAST(30 AS SMALLINT), NULL,                  CAST(1 AS BIT)),
    (CAST(2 AS TINYINT), CAST('IFTAR'      AS VARCHAR(20)), N'الإفطار',       NULL, CAST(1 AS BIT), CAST(0  AS SMALLINT), NULL,                  CAST(1 AS BIT)),
    (CAST(3 AS TINYINT), CAST('FAJR'       AS VARCHAR(20)), N'صلاة الفجر',    NULL, CAST(1 AS BIT), CAST(0  AS SMALLINT), NULL,                  CAST(1 AS BIT)),
    (CAST(4 AS TINYINT), CAST('DHUHR'      AS VARCHAR(20)), N'صلاة الظهر',    NULL, CAST(1 AS BIT), CAST(0  AS SMALLINT), NULL,                  CAST(1 AS BIT)),
    (CAST(5 AS TINYINT), CAST('ASR'        AS VARCHAR(20)), N'صلاة العصر',    NULL, CAST(1 AS BIT), CAST(0  AS SMALLINT), NULL,                  CAST(1 AS BIT)),
    (CAST(6 AS TINYINT), CAST('MAGHRIB'    AS VARCHAR(20)), N'صلاة المغرب',   NULL, CAST(1 AS BIT), CAST(0  AS SMALLINT), NULL,                  CAST(1 AS BIT)),
    (CAST(7 AS TINYINT), CAST('ISHA'       AS VARCHAR(20)), N'صلاة العشاء',   NULL, CAST(1 AS BIT), CAST(0  AS SMALLINT), NULL,                  CAST(1 AS BIT)),
    (CAST(8 AS TINYINT), CAST('TARAWIH'    AS VARCHAR(20)), N'صلاة التراويح', NULL, CAST(1 AS BIT), NULL,               CAST('21:00:00' AS TIME), CAST(1 AS BIT)),
    (CAST(9 AS TINYINT), CAST('QURAN_WIRD' AS VARCHAR(20)), N'الورد اليومي',  NULL, CAST(1 AS BIT), NULL,               CAST('06:30:00' AS TIME), CAST(1 AS BIT))
) AS source (ReminderTypeId, Code, NameAr, NameEn, DefaultEnabled, DefaultOffsetMinutes, DefaultFixedTime, DefaultPlaySound)
ON target.ReminderTypeId = source.ReminderTypeId
WHEN MATCHED THEN
    UPDATE SET
        target.Code = source.Code,
        target.NameAr = source.NameAr,
        target.NameEn = source.NameEn,
        target.DefaultEnabled = source.DefaultEnabled,
        target.DefaultOffsetMinutes = source.DefaultOffsetMinutes,
        target.DefaultFixedTime = source.DefaultFixedTime,
        target.DefaultPlaySound = source.DefaultPlaySound
WHEN NOT MATCHED BY TARGET THEN
    INSERT (ReminderTypeId, Code, NameAr, NameEn, DefaultEnabled, DefaultOffsetMinutes, DefaultFixedTime, DefaultPlaySound)
    VALUES (source.ReminderTypeId, source.Code, source.NameAr, source.NameEn, source.DefaultEnabled, source.DefaultOffsetMinutes, source.DefaultFixedTime, source.DefaultPlaySound);
GO

/* =========================================================
   2. أسباب عدم الصيام (FastMissReasons) - بالعربية فقط
   ========================================================= */
MERGE dbo.FastMissReasons AS target
USING (VALUES
    (CAST(1 AS TINYINT), N'مرض',       NULL),
    (CAST(2 AS TINYINT), N'سفر',       NULL),
    (CAST(3 AS TINYINT), N'عذر شرعي', NULL),
    (CAST(4 AS TINYINT), N'أخرى',      NULL)
) AS source (FastMissReasonId, NameAr, NameEn)
ON target.FastMissReasonId = source.FastMissReasonId
WHEN MATCHED THEN
    UPDATE SET
        target.NameAr = source.NameAr,
        target.NameEn = source.NameEn
WHEN NOT MATCHED BY TARGET THEN
    INSERT (FastMissReasonId, NameAr, NameEn)
    VALUES (source.FastMissReasonId, source.NameAr, source.NameEn);
GO

/* =========================================================
   3. الموسم الرمضاني (RamadanSeasons) - رمضان 1448 هـ / 2027 م
   ========================================================= */
IF NOT EXISTS (SELECT 1 FROM dbo.RamadanSeasons WHERE HijriYear = 1448)
BEGIN
    INSERT INTO dbo.RamadanSeasons (HijriYear, StartDate, DaysCount)
    VALUES (1448, '2027-02-08', 30);
END
ELSE
BEGIN
    UPDATE dbo.RamadanSeasons
    SET StartDate = '2027-02-08',
        DaysCount = 30
    WHERE HijriYear = 1448;
END
GO

/* =========================================================
   4. أدعية الأيام الرمضانية (DailyDuas) - 30 يوماً بالعربية فقط
   ========================================================= */
DECLARE @SeasonId INT = (SELECT SeasonId FROM dbo.RamadanSeasons WHERE HijriYear = 1448);

;WITH DuasList (RamadanDay, TextAr) AS
(
    SELECT CAST(1  AS TINYINT), N'رَبِّ اغْفِرْ لِي وَلِوَالِدَيَّ وَلِلْمُؤْمِنِينَ يَوْمَ يَقُومُ الْحِسَابُ.'
    UNION ALL SELECT CAST(2  AS TINYINT), N'اللهم ارني عجائب قدرتك فيما احببت.'
    UNION ALL SELECT CAST(3  AS TINYINT), N'رَبِّ اشْرَحْ لِي صَدْرِي وَيَسِّرْ لِي أَمْرِي وَاحْلُلْ عُقْدَةً مِّن لِّسَانِي يَفْقَهُوا قَوْلِي.'
    UNION ALL SELECT CAST(4  AS TINYINT), N'رَبِّ هَبْ لِي حُكْمًا وَأَلْحِقْنِي بِالصَّالِحِينَ وَاجْعَل لِّي لِسَانَ صِدْقٍ فِي الْآخِرِينَ.'
    UNION ALL SELECT CAST(5  AS TINYINT), N'لا تَدْرِي لَعَلَّ اللَّهَ يُحْدِثُ بَعْدَ ذَٰلِكَ أَمْرًا.'
    UNION ALL SELECT CAST(6  AS TINYINT), N'وَلَسَوْفَ يُعْطِيكَ رَبُّكَ فَتَرْضَىٰ.'
    UNION ALL SELECT CAST(7  AS TINYINT), N'عَسَىٰ أَن يَهْدِيَنِ رَبِّي لِأَقْرَبَ مِنْ هَٰذَا رَشَدًا.'
    UNION ALL SELECT CAST(8  AS TINYINT), N'اللهم رحمتك وغفرانك.'
    UNION ALL SELECT CAST(9  AS TINYINT), N'اللهم إني عبدك وابن عبدك وابن أمتك، ناصيتي بيدك، ماضٍ فيّ حكمك، عدلٌ فيّ قضاؤك، أسألك بكل اسم هو لك، سميت به نفسك، أو أنزلته في كتابك، أو علمته أحداً من خلقك، أو استأثرت به في علم الغيب عندك، أن تجعل القرآن ربيع قلبي، ونور صدري، وجلاء حزني، وذهاب همي.'
    UNION ALL SELECT CAST(10 AS TINYINT), N'اللهم ارفع قدره في الدنيا والآخرة واكتب له أجر كل حرف علّمه.'
    UNION ALL SELECT CAST(11 AS TINYINT), N'لئن شكرتم لأزيدنكم.'
    UNION ALL SELECT CAST(12 AS TINYINT), N'لا يكلف الله نفساً إلا وسعها.'
    UNION ALL SELECT CAST(13 AS TINYINT), N'ذهب الظمأ وابتلّت العروق وثبت الأجر إن شاء الله.'
    UNION ALL SELECT CAST(14 AS TINYINT), N'ربنا آتنا في الدنيا حسنة وفي الآخرة حسنة وقنا عذاب النار.'
    UNION ALL SELECT CAST(15 AS TINYINT), N'اللهم ارزقني فيه طاعة الخاشعين، واشرح فيه صدري بإنابة المخبتين، وثبّت قلبي على دينك القويم.'
    UNION ALL SELECT CAST(16 AS TINYINT), N'اللهم وفّقني فيه لموافقة الأبرار، وجنّبني فيه مرافقة الأشرار، واجعل عملي خالصاً لوجهك الكريم.'
    UNION ALL SELECT CAST(17 AS TINYINT), N'اللهم اهدني فيه لصالح الأعمال، واقضِ لي فيه الحوائج والآمال، واجعلني من الذاكرين الشاكرين.'
    UNION ALL SELECT CAST(18 AS TINYINT), N'اللهم نوّر فيه قلبي بضياء أنوارك، وأعنّي فيه على تلاوة كتابك وتدبّره والعمل بما فيه.'
    UNION ALL SELECT CAST(19 AS TINYINT), N'اللهم سهّل سبيلي إلى خيراتك، واستعدّ بي لما هو آتٍ من العشر الأواخر بقلبٍ سليم وهمّةٍ صادقة.'
    UNION ALL SELECT CAST(20 AS TINYINT), N'اللهم بلّغنا العشر الأواخر وأعنّا فيها على الصيام والقيام وتلاوة القرآن، واجعلنا فيها من عتقائك من النار.'
    UNION ALL SELECT CAST(21 AS TINYINT), N'اللهم إنك عفوّ كريم تحب العفو فاعفُ عنّي، وارزقني قيام هذه الليلة الوترية بإيمانٍ واحتساب.'
    UNION ALL SELECT CAST(22 AS TINYINT), N'اللهم اجعل لي في هذه الليلة نصيباً من الرحمة والمغفرة، وأصلح لي شأني كله ولا تكلني إلى نفسي طرفة عين.'
    UNION ALL SELECT CAST(23 AS TINYINT), N'اللهم اجعلنا في هذه الليلة الوترية من المقبولين المرحومين، واغفر لنا ذنوبنا ما تقدّم منها وما تأخّر.'
    UNION ALL SELECT CAST(24 AS TINYINT), N'اللهم اهدنا فيمن هديت، وعافنا فيمن عافيت، وتولّنا فيمن تولّيت، وبارك لنا فيما أعطيت.'
    UNION ALL SELECT CAST(25 AS TINYINT), N'اللهم في هذه الليلة الوترية اجعل ألسنتنا رطبةً بذكرك، وقلوبنا خاشعةً لعظمتك، وجوارحنا مقبلةً على طاعتك.'
    UNION ALL SELECT CAST(26 AS TINYINT), N'اللهم اجعل سعيي فيه مشكوراً، وذنبي فيه مغفوراً، وعملي فيه مقبولاً، وارزقني فيه الإخلاص والقبول.'
    UNION ALL SELECT CAST(27 AS TINYINT), N'اللهم بلّغنا ليلة القدر واجعلنا فيها من أهلها، واكتب لنا فيها الخير كله عاجله وآجله، ما علمنا منه وما لم نعلم.'
    UNION ALL SELECT CAST(28 AS TINYINT), N'اللهم اختم لنا شهر رمضان برضوانك والعتق من نيرانك، وتقبّل منا صيامنا وقيامنا وسائر أعمالنا.'
    UNION ALL SELECT CAST(29 AS TINYINT), N'اللهم إنك عفوّ تحب العفو فاعفُ عنّي، وتقبّل منّا ما مضى من رمضان، وأعده علينا أعواماً عديدة وأزمنة مديدة ونحن في خير وعافية.'
    UNION ALL SELECT CAST(30 AS TINYINT), N'اللهم اجعل صيامي فيه بالشكر والقبول على ما ترضاه ويرضاه الرسول، وتقبّل منّا شهر رمضان واجعله شاهداً لنا لا علينا، واختم لنا بالخير والرضوان.'
)
MERGE dbo.DailyDuas AS target
USING (
    SELECT @SeasonId AS SeasonId, RamadanDay, TextAr
    FROM DuasList
) AS source
ON target.SeasonId = source.SeasonId AND target.RamadanDay = source.RamadanDay
WHEN MATCHED THEN
    UPDATE SET
        target.TextAr = source.TextAr,
        target.TextEn = NULL
WHEN NOT MATCHED BY TARGET THEN
    INSERT (SeasonId, RamadanDay, TextAr, TextEn)
    VALUES (source.SeasonId, source.RamadanDay, source.TextAr, NULL);
GO

/* =========================================================
   5. حساب المشرف (Users - Role = 'Admin')
   ========================================================= */
-- كلمة المرور الافتراضية للمشرف: Admin@12345 (مشفّرة بـ BCrypt). غيّرها بعد أول دخول.
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Role = N'Admin')
BEGIN
    INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, PreferredLanguage, IsActive)
    VALUES (N'مشرف النظام', N'admin@ramadancompanion.local', N'$2a$11$f2GxB90relHdl52pvYfuIuFLeLss.FnXGFmL.EBDuTCY9gl/FLx9q', N'Admin', 'ar', 1);
END
GO

-- تحديث القواعد القديمة التي ما زال فيها الـ Hash المؤقت
UPDATE dbo.Users
SET PasswordHash = N'$2a$11$f2GxB90relHdl52pvYfuIuFLeLss.FnXGFmL.EBDuTCY9gl/FLx9q'
WHERE Role = N'Admin' AND PasswordHash = N'TODO_PLACEHOLDER_HASH';
GO
