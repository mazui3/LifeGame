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

    // 本月结算：按周统计Calendar上安排的Schedule。一条Schedule可关联多个Event(EventId与TriggerRate按下标对应)，
    // 每个Event先按TriggerRate roll是否触发，触发后再按Event自身的SuccessRate roll成功/失败
    // 统计结果整理成MonthSettleReport返回（同时在Console打印），由调用方决定怎么展示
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

                    // 触发后的结算(cost/成败roll/earn/damage)统一走GameEventSystem，与其他Event来源共用
                    if (gameEventSystem.ResolveEvent(eventCfg))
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
        var report = scheduleSystem.SettleMonth(today.Year, today.Month);

        // 结算完把日期推进到下个月1号并存档（存的是归一后的DayKey）
        var nextMonth = new DateTime(today.Year, today.Month, 1).AddMonths(1);
        long nextMonthUnix = GameDate.ToUnix(nextMonth.Year, nextMonth.Month, 1);
        ES3.Save(LoadingSystem.PlayerTodayDateKey, nextMonthUnix);

        var playerModel = this.GetModel<PlayerModel>();
        playerModel.Today.Value = nextMonthUnix;
        var weather = scheduleSystem.GetDayInfo(nextMonth.Year, nextMonth.Month, 1);
        if (weather != null) playerModel.TodaysWeatherData.Value = weather;
        else Debug.LogWarning($"[SettleMonth] Weather表中没有 {nextMonth.Year}-{nextMonth.Month}-1 的数据");

        // 清掉已结算月份的所有Schedule并存档（过场面板播放用的是report快照，不受影响）
        this.GetModel<ScheduleModel>().ClearMonth(today.Year, today.Month);

        // 把各系统数值落盘（日期与日历数据在上面已各自存过）
        this.GetModel<MoneyModel>().Save();
        this.GetModel<HealthModel>().Save();
        this.GetModel<RelationshipModel>().Save();
        this.GetModel<KnowledgeModel>().Save();

        // 先存储再判定：判定只读不改数据，放在存档后能保证"判定看到的"与"存档里的"完全一致
        // 胜负条件还没定，CheckGameResult目前恒返回None，占位而已
        var gameResult = this.GetSystem<GameFlowSystem>().CheckGameResult();
        if (gameResult != GameResult.None)
        {
            Debug.Log($"[SettleMonth] 达成游戏结束条件: {gameResult}。TODO: 走ending流程（打开UIEndPanel、锁操作等），当前先照常继续");
            // return; // ending流程做好后，在这里决定是否中断后续的过场播放
        }

        // 有结算内容才播过场动画；面板播完所有周会自己关闭
        if (report.Weeks.Count > 0)
        {
            UIKit.OpenPanelAsync<QFramework.Example.UIEventAnimPanel>(
                    uiData: new QFramework.Example.UIEventAnimPanelData { Report = report })
                .ToAction().StartCurrentScene();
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

        // 时间条件不匹配（比如只能Weekdays的Schedule拖到了周末/假日）直接拒绝
        if (!scheduleSystem.MatchesTimeCondition(cfg, _year, _month, _day))
        {
            Debug.Log($"{cfg.Name} 的时间条件({string.Join("/", cfg.TimeCondition)})与 {_year}-{_month}-{_day} 不匹配");
            return;
        }

        var scheduleModel = this.GetModel<ScheduleModel>();

        // 一天最多3个time(早/午/晚)：当天已占用的TimeCost加上本次的超过上限就拒绝
        const int maxTimePerDay = 3;
        int usedTime = 0;
        foreach (var instance in scheduleModel.GetSchedulesOn(_year, _month, _day))
        {
            var existingCfg = TableManager.Instance.Tables.TbSchedule.Get(instance.ScheduleConfigId);
            if (existingCfg != null) usedTime += existingCfg.TimeCost;
        }
        if (usedTime + cfg.TimeCost > maxTimePerDay)
        {
            Debug.Log($"{_year}-{_month}-{_day} 时段不足: 已占用{usedTime}, {cfg.Name}需要{cfg.TimeCost}");
            // this.SendEvent(new ScheduleAddFailedEvent(_scheduleConfigId)); // UI层订阅这个event弹Toast
            return;
        }

        scheduleModel.AddSchedule(_year, _month, _day, _scheduleConfigId);
    }
}
