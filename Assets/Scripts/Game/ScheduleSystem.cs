using System;
using System.Collections;
using System.Collections.Generic;
using cfg;
using cfg.Data;
using cfg.Enum;
using UnityEngine;
using QFramework;

public class ScheduleSystem : AbstractSystem
{
    protected override void OnInit() { }

    // 条件检查统一走ConditionSystem，这里只是Schedule口径的薄包装
    public bool CheckAllConditions(ScheduleConfig cfg)
    {
        return this.GetSystem<ConditionSystem>()
            .CheckAll(cfg.PreCondition, cfg.PreConditionParam, $"Schedule {cfg.Id}({cfg.Name})");
    }

    // 日期(UTC零点unix秒) -> Weather表行。TbWeather主键是id不是日期，建个索引避免每次线性扫DataList
    private Dictionary<long, WeatherConfig> _weatherByDate;

    // 查某天的Weather表行，表里没配这天时返回null
    public WeatherConfig GetDayInfo(int year, int month, int day)
    {
        if (_weatherByDate == null)
        {
            _weatherByDate = new Dictionary<long, WeatherConfig>();
            foreach (var row in TableManager.Instance.Tables.TbWeather.DataList)
            {
                // 表里的时间戳带着导表时区偏移(如UTC+8的零点)，统一归一成DayKey再当索引
                _weatherByDate[GameDate.ToDayKey(row.Date)] = row;
            }
        }
        return _weatherByDate.TryGetValue(GameDate.ToUnix(year, month, day), out var info) ? info : null;
    }

    public bool IsHoliday(int year, int month, int day)
    {
        var info = GetDayInfo(year, month, day);
        return info != null && !string.IsNullOrEmpty(info.IfIsHoliday);
    }

    // Schedule的TimeCondition是否允许放在这一天。多个条件是"或"：任一满足即可；没配视为不限制
    public bool MatchesTimeCondition(ScheduleConfig cfg, int year, int month, int day)
    {
        if (cfg.TimeCondition == null || cfg.TimeCondition.Count == 0) return true;

        var info = GetDayInfo(year, month, day);
        bool isHoliday = info != null && !string.IsNullOrEmpty(info.IfIsHoliday);
        var dow = new DateTime(year, month, day).DayOfWeek;
        bool isWeekend = dow == DayOfWeek.Saturday || dow == DayOfWeek.Sunday;
        // 工作日优先用表里的IsDayOff（= 周末或假日，还能表达调休）；表里没这天时退化为按星期算
        bool isWorkday = info != null ? !info.IsDayOff : !isWeekend;

        foreach (var condition in cfg.TimeCondition)
        {
            switch (condition)
            {
                case TypeofTime.Everyday: return true;
                case TypeofTime.Weekend: if (isWeekend) return true; break;
                case TypeofTime.Weekdays: if (isWorkday) return true; break;
                case TypeofTime.Holidays: if (isHoliday) return true; break;
            }
        }
        return false;
    }

    // 一天3个时段(早/午/晚)
    public const int MaxTimePerDay = 3;

    public int GetUsedTime(int year, int month, int day)
    {
        int used = 0;
        foreach (var instance in this.GetModel<ScheduleModel>().GetSchedulesOn(year, month, day))
        {
            var cfg = TableManager.Instance.Tables.TbSchedule.GetOrDefault(instance.ScheduleConfigId);
            if (cfg != null) used += cfg.TimeCost;
        }
        return used;
    }

    // 时间条件和时段容量都通过才真正写入。玩家拖拽和预设日程填充共用这一套规则
    // context只用于日志，便于区分是谁在放
    public bool TryPlaceSchedule(ScheduleConfig cfg, int year, int month, int day, string context)
    {
        if (!MatchesTimeCondition(cfg, year, month, day))
        {
            Debug.Log($"{context}: {cfg.Name} 的时间条件({string.Join("/", cfg.TimeCondition)})与 {year}-{month}-{day} 不匹配");
            return false;
        }

        int used = GetUsedTime(year, month, day);
        if (used + cfg.TimeCost > MaxTimePerDay)
        {
            Debug.Log($"{context}: {year}-{month}-{day} 时段不足，已占用{used}，{cfg.Name}需要{cfg.TimeCost}");
            return false;
        }

        this.GetModel<ScheduleModel>().AddSchedule(year, month, day, cfg.Id);
        return true;
    }

    // 按玩家当前状态(可同时有多个)把TbStatus里配的预设日程填进指定月份
    // 幂等：靠ScheduleModel记录已填月份，重进游戏/反复调用都不会重复填
    public void EnsureDefaultSchedules(int year, int month)
    {
        var scheduleModel = this.GetModel<ScheduleModel>();
        if (scheduleModel.HasFilledDefaults(year, month)) return;

        var tables = TableManager.Instance.Tables;
        foreach (var statusId in this.GetModel<PlayerModel>().Statuses)
        {
            var statusCfg = tables.TbStatus.GetOrDefault((PlayerStatus)statusId);
            if (statusCfg == null)
            {
                Debug.LogWarning($"[预设日程] TbStatus里找不到状态 {statusId}");
                continue;
            }

            foreach (var pre in statusCfg.DefaultSchedules)
            {
                var scheduleCfg = tables.TbSchedule.GetOrDefault(pre.ScheduleId);
                if (scheduleCfg == null)
                {
                    Debug.LogError($"[预设日程] 状态{statusCfg.Id}引用了不存在的Schedule: {pre.ScheduleId}");
                    continue;
                }

                foreach (int day in ResolveTargetDays(pre, year, month, statusCfg.Id))
                {
                    TryPlaceSchedule(scheduleCfg, year, month, day, $"预设日程({statusCfg.Id})");
                }
            }
        }

        scheduleModel.MarkDefaultsFilled(year, month);
    }

    // 解析一条预设日程在该月落在哪几天。weekly/monthly/yearly三选一（空列表或全哨兵=没填）
    // daily(早中晚)描述的是"一天中的哪一格"，和这三者是正交维度，目前不参与选日子
    private List<int> ResolveTargetDays(PrePlannedSchedule pre, int year, int month, PlayerStatus status)
    {
        var days = new List<int>();
        int daysInMonth = DateTime.DaysInMonth(year, month);

        bool hasWeekly = pre.Weekly != null && pre.Weekly.Count > 0;
        bool hasMonthly = pre.Monthly != null && pre.Monthly.Count > 0;
        bool hasYearly = pre.Yearly != null && pre.Yearly.Count > 0;

        int ruleCount = (hasWeekly ? 1 : 0) + (hasMonthly ? 1 : 0) + (hasYearly ? 1 : 0);
        if (ruleCount == 0)
        {
            Debug.LogError($"[预设日程] 状态{status}的Schedule {pre.ScheduleId} 没填任何重复规则(weekly/monthly/yearly)，已跳过");
            return days;
        }
        if (ruleCount > 1)
        {
            Debug.LogError($"[预设日程] 状态{status}的Schedule {pre.ScheduleId} 同时填了多个重复规则，三者只能填一个，已跳过");
            return days;
        }

        if (hasWeekly)
        {
            for (int day = 1; day <= daysInMonth; day++)
            {
                // cfg.Enum.DayofWeek与System.DayOfWeek的取值一致(周日=0)
                var dayOfWeek = (DayofWeek)(int)new DateTime(year, month, day).DayOfWeek;
                if (pre.Weekly.Contains(dayOfWeek)) days.Add(day);
            }
        }
        else if (hasMonthly)
        {
            foreach (int day in pre.Monthly)
            {
                if (day < 1 || day > daysInMonth)
                {
                    Debug.LogWarning($"[预设日程] {year}-{month}没有{day}号，Schedule {pre.ScheduleId} 本月跳过");
                    continue;
                }
                days.Add(day);
            }
        }
        else // yearly: MMDD，如315=3月15日
        {
            foreach (int mmdd in pre.Yearly)
            {
                if (mmdd / 100 != month) continue; // 不是本月的忽略

                int day = mmdd % 100;
                if (day < 1 || day > daysInMonth)
                {
                    Debug.LogWarning($"[预设日程] yearly配置{mmdd}在{year}-{month}不是有效日期，已跳过");
                    continue;
                }
                days.Add(day);
            }
        }

        return days;
    }

    // 本月结算：按周统计Calendar上安排的Schedule。一条Schedule可关联多个Event(EventId与TriggerRate按下标对应)，
    // 每个Event先按TriggerRate roll是否触发，触发后再按Event自身的SuccessRate roll成功/失败
    // 注意：这里只产出结果报告，不改任何数值——数值由播放报告的一方逐条应用
    public MonthSettleReport SettleMonth(int year, int month)
    {
        var scheduleModel = this.GetModel<ScheduleModel>();
        var gameEventSystem = this.GetSystem<GameEventSystem>();
        var tables = TableManager.Instance.Tables;

        int daysInMonth = DateTime.DaysInMonth(year, month);
        int firstWeekdayOffset = (int)new DateTime(year, month, 1).DayOfWeek; // 与日历渲染同口径：周日为一周开头

        // week -> (eventId -> 该Event本周的统计)
        var weeklyStats = new SortedDictionary<int, Dictionary<int, EventSettleResult>>();

        for (int day = 1; day <= daysInMonth; day++)
        {
            var schedules = scheduleModel.GetSchedulesOn(year, month, day);
            if (schedules.Count == 0) continue;

            int week = (firstWeekdayOffset + day - 1) / 7 + 1; // 1号所在周记为第1周

            foreach (var instance in schedules)
            {
                var scheduleCfg = tables.TbSchedule.GetOrDefault(instance.ScheduleConfigId);
                if (scheduleCfg == null) continue;

                for (int j = 0; j < scheduleCfg.EventId.Count; j++)
                {
                    if (j >= scheduleCfg.TriggerRate.Count)
                    {
                        Debug.LogError($"ScheduleConfig {scheduleCfg.Id} 配表错误: EventId数量({scheduleCfg.EventId.Count})多于TriggerRate数量({scheduleCfg.TriggerRate.Count})");
                        break;
                    }

                    var eventCfg = tables.TbEvent.GetOrDefault(scheduleCfg.EventId[j]);
                    if (eventCfg == null) continue;

                    if (!weeklyStats.TryGetValue(week, out var stats))
                    {
                        stats = new Dictionary<int, EventSettleResult>();
                        weeklyStats[week] = stats;
                    }
                    if (!stats.TryGetValue(eventCfg.Id, out var result))
                    {
                        result = new EventSettleResult { Config = eventCfg };
                        stats[eventCfg.Id] = result;
                    }

                    result.Scheduled++;
                    if (UnityEngine.Random.value > scheduleCfg.TriggerRate[j]) continue; // 未触发
                    result.Triggered++;

                    // 这里只掷骰子，数值不动。cost/earn/damage由UIEventAnimPanel播到哪一条就应用哪一条
                    // （见GameEventSystem.ApplyEventOutcome），这样玩家能看着数字一周周变化
                    if (gameEventSystem.RollEventSuccess(eventCfg))
                    {
                        result.Succeeded++;
                    }
                }
            }
        }

        var report = new MonthSettleReport { Year = year, Month = month };

        Debug.Log($"===== {year}-{month} 月结算 =====");
        if (weeklyStats.Count == 0)
        {
            Debug.Log("本月没有安排任何Schedule");
            return report;
        }
        foreach (var week in weeklyStats)
        {
            var weekReport = new WeekSettleReport { WeekIndex = week.Key };
            weekReport.Events.AddRange(week.Value.Values);
            report.Weeks.Add(weekReport);

            var parts = new List<string>();
            foreach (var result in weekReport.Events)
            {
                parts.Add($"{result.Config.Name} 触发{result.Triggered}/{result.Scheduled}次(成功{result.Succeeded}, 失败{result.Failed})");
            }
            Debug.Log($"第{week.Key}周: {string.Join(", ", parts)}");
        }
        return report;
    }
}

// 一次月结算的完整结果：按周分组，每周内按Event聚合，交给UIEventAnimPanel逐条播放
public class MonthSettleReport
{
    public int Year, Month;
    public List<WeekSettleReport> Weeks = new List<WeekSettleReport>();
}

public class WeekSettleReport
{
    public int WeekIndex; // 1号所在周为第1周
    public List<EventSettleResult> Events = new List<EventSettleResult>();
}

public class EventSettleResult
{
    public EventConfig Config;
    public int Scheduled;  // 安排(参与roll)次数
    public int Triggered;  // TriggerRate roll中的次数
    public int Succeeded;  // 触发后SuccessRate roll中的次数
    public int Failed => Triggered - Succeeded;
}

public class SettleMonthCommand : AbstractCommand
{
    protected override void OnExecute()
    {
        // 结算玩家当前所在的游戏月份，日期来源与UIHomePanel.RefreshTodaysDate一致
        long todayUnixSeconds = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
            ? ES3.Load<long>(LoadingSystem.PlayerTodayDateKey)
            : LoadingSystem.DefaultStartDate;
        var today = GameDate.ToDate(todayUnixSeconds); // 归一后取年月，容忍存档里带时区偏移的旧值

        var scheduleSystem = this.GetSystem<ScheduleSystem>();
        // 只掷骰子出结果，数值一分不动
        var report = scheduleSystem.SettleMonth(today.Year, today.Month);

        // 有结算内容就交给过场面板：它每播一条就应用那一条的数值，播完回调收尾
        // 没有内容则直接收尾
        if (report.Weeks.Count > 0)
        {
            UIKit.OpenPanelAsync<QFramework.Example.UIEventAnimPanel>(
                    uiData: new QFramework.Example.UIEventAnimPanelData
                    {
                        Report = report,
                        // 不捕获Command自己，避免它被回收后回调仍持有引用
                        OnFinished = () => Global.Interface.SendCommand(
                            new FinishMonthSettlementCommand(today.Year, today.Month))
                    })
                .ToAction().StartCurrentScene();
        }
        else
        {
            this.SendCommand(new FinishMonthSettlementCommand(today.Year, today.Month));
        }
    }
}

// 月结算的收尾：等过场播完、数值都应用完了才做——推进日期、清日历、落盘、判胜负
public class FinishMonthSettlementCommand : AbstractCommand
{
    private readonly int _settledYear, _settledMonth;

    public FinishMonthSettlementCommand(int settledYear, int settledMonth)
    {
        _settledYear = settledYear; _settledMonth = settledMonth;
    }

    protected override void OnExecute()
    {
        var scheduleSystem = this.GetSystem<ScheduleSystem>();

        // 日期推进到下个月1号并存档（存的是归一后的DayKey）
        var nextMonth = new DateTime(_settledYear, _settledMonth, 1).AddMonths(1);
        long nextMonthUnix = GameDate.ToUnix(nextMonth.Year, nextMonth.Month, 1);
        ES3.Save(LoadingSystem.PlayerTodayDateKey, nextMonthUnix);

        var playerModel = this.GetModel<PlayerModel>();
        playerModel.Today.Value = nextMonthUnix;
        var weather = scheduleSystem.GetDayInfo(nextMonth.Year, nextMonth.Month, 1);
        if (weather != null) playerModel.TodaysWeatherData.Value = weather;
        else Debug.LogWarning($"[SettleMonth] Weather表中没有 {nextMonth.Year}-{nextMonth.Month}-1 的数据");

        // 清掉已结算月份的所有Schedule并存档
        this.GetModel<ScheduleModel>().ClearMonth(_settledYear, _settledMonth);

        // 新的一个月：把当前状态的预设日程(如工作日上班)先填上
        scheduleSystem.EnsureDefaultSchedules(nextMonth.Year, nextMonth.Month);

        // 把各系统数值落盘（日期与日历数据在上面已各自存过）
        this.GetModel<MoneyModel>().Save();
        this.GetModel<HealthModel>().Save();
        this.GetModel<RelationshipModel>().Save();
        this.GetModel<KnowledgeModel>().Save();

        // 先存储再判定：判定只读不改数据，放在存档后能保证"判定看到的"与"存档里的"完全一致
        var gameResult = this.GetSystem<GameFlowSystem>().CheckGameResult();
        if (gameResult != GameResult.None)
        {
            Debug.Log($"[SettleMonth] 达成游戏结束条件: {gameResult}。TODO: 走ending流程（打开UIEndPanel、锁操作等），当前先照常继续");
        }
    }
}

public class AddScheduleToCalendarCommand : AbstractCommand
{
    private readonly int _year, _month, _day, _scheduleConfigId;

    public AddScheduleToCalendarCommand(int year, int month, int day, int scheduleConfigId)
    {
        _year = year; _month = month; _day = day; _scheduleConfigId = scheduleConfigId;
    }

    protected override void OnExecute()
    {
        var cfg = TableManager.Instance.Tables.TbSchedule.Get(_scheduleConfigId); // Luban表查询，具体API名以你项目为准
        if (cfg == null)
        {
            Debug.LogError($"找不到ScheduleConfig: {_scheduleConfigId}");
            return;
        }

        var scheduleSystem = this.GetSystem<ScheduleSystem>();
        if (!scheduleSystem.CheckAllConditions(cfg))
        {
            // this.SendEvent(new ScheduleAddFailedEvent(_scheduleConfigId)); // UI层订阅这个event弹Toast
            return;
        }

        // 时间条件 + 时段容量的校验和写入都在TryPlaceSchedule里，与预设日程填充共用
        // this.SendEvent(new ScheduleAddFailedEvent(_scheduleConfigId)); // 失败时UI层想弹Toast可在这里发事件
        scheduleSystem.TryPlaceSchedule(cfg, _year, _month, _day, "玩家安排");
    }
}
