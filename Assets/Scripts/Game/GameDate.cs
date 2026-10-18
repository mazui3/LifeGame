using System;

// 游戏日期统一用 yyyyMMdd 的int表示（如20250101），与Weather表的dateToRead完全一致。
// 好处：配表、存档、代码三边是同一个数字，不存在任何时区换算
// （之前用unix时间戳时，Excel导出的时间戳带导表机器的时区偏移，和代码构造的UTC零点对不上）
public static class GameDate
{
    public static int ToDateKey(int year, int month, int day) => year * 10000 + month * 100 + day;

    public static int ToDateKey(DateTime date) => ToDateKey(date.Year, date.Month, date.Day);

    public static DateTime ToDate(int dateKey)
        => new DateTime(YearOf(dateKey), MonthOf(dateKey), DayOf(dateKey));

    public static int YearOf(int dateKey) => dateKey / 10000;
    public static int MonthOf(int dateKey) => dateKey / 100 % 100;
    public static int DayOf(int dateKey) => dateKey % 100;
}
