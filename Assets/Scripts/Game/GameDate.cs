using System;

// 游戏日期的统一换算工具。
// 背景：Luban导表时Excel日期会按导表机器的时区转成时间戳（现在的Weather表是UTC+8的零点，
// 即UTC的前一天16:00），而代码里构造的是UTC零点，直接比对会差几个小时永远对不上。
// 约定：所有"时间戳<->年月日"的转换都走这里，先把时间戳四舍五入到最近的UTC零点(DayKey)再用，
// 任何±12小时内的时区偏移都会被归一掉，不依赖导表机器或玩家设备的时区。
public static class GameDate
{
    private const long SecondsPerDay = 86400;

    // 归一：任意时间戳 -> 最近的UTC零点。UTC+8的零点(前一天16:00)会进位到当天，
    // 西侧时区的零点(当天凌晨几点)会退回当天，所以是四舍五入而不是单纯round up
    public static long ToDayKey(long unixSeconds)
    {
        return (long)Math.Round(unixSeconds / (double)SecondsPerDay) * SecondsPerDay;
    }

    // 时间戳 -> 日期(年月日)。先归一再取，避免"前一天16:00"被读成前一天
    public static DateTime ToDate(long unixSeconds)
    {
        return DateTimeOffset.FromUnixTimeSeconds(ToDayKey(unixSeconds)).UtcDateTime;
    }

    // 年月日 -> 归一后的DayKey(UTC零点)
    public static long ToUnix(int year, int month, int day)
    {
        return new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
    }
}
