using RamadanCompanion.Models;

namespace RamadanCompanion.Services
{
    // العبادات السبع التي نحسب منها «إنجاز اليوم»
    public static class WorshipSummary
    {
        public const int ItemsCount = 7;

        // نعدّ العبادة منجزة إذا سُجّل منها شيء (صلاة جماعة واحدة على الأقل، أو أحد الذِّكرين...)
        public static int DoneCount(DailyWorshipLog? log)
        {
            if (log is null)
            {
                return 0;
            }

            int done = 0;
            if (log.Fasted) done++;
            if (CongregationCount(log) > 0) done++;
            if (log.TarawihRakats > 0) done++;
            if (log.QiyamRakats > 0) done++;
            if (log.NawafilRakats > 0) done++;
            if (log.MorningAdhkar || log.EveningAdhkar) done++;
            if (log.Sadaqah) done++;
            return done;
        }

        public static int CongregationCount(DailyWorshipLog log) =>
            (log.CongFajr ? 1 : 0) + (log.CongDhuhr ? 1 : 0) + (log.CongAsr ? 1 : 0)
            + (log.CongMaghrib ? 1 : 0) + (log.CongIsha ? 1 : 0);
    }
}
