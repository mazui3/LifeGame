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
    // 恶劣天气：这些之外都算好天气
    private static readonly HashSet<WeatherCondition> BadWeathers = new HashSet<WeatherCondition>
    {
        WeatherCondition.blizzard, WeatherCondition.stormy,
        WeatherCondition.heatwave, WeatherCondition.typhoon
    };

    protected override void OnInit()
    {
        // 天气数据由本System管（GetDayInfo），所以天气相关的条件也在这里认领。
        // 判定哪一天从ConditionSystem.CurrentDateKey取——月结算时是事件发生的那天
        var conditionSystem = this.GetSystem<ConditionSystem>();
        conditionSystem.RegisterChecker(GameCondition.GoodWeather,
            _ => IsGoodWeather(conditionSystem.CurrentDateKey));
    }

    // dateKey为0表示没指定具体日期，退化成看玩家当前日期
    public bool IsGoodWeather(int dateKey)
    {
        if (dateKey <= 0) dateKey = this.GetModel<PlayerModel>().Today.Value;

        var info = GetDayInfo(dateKey);
        if (info == null)
        {
            Debug.LogWarning($"[天气] Weather表里没有 {dateKey} 的数据，按好天气处理");
            return true;
        }
        return !BadWeathers.Contains(info.WeatherCondition);
    }

    // 条件检查统一走ConditionSystem，这里只是Schedule口径的薄包装
    // dateKey = 打算安排在哪一天，不传则按玩家当前日期判
    public bool CheckAllConditions(ScheduleConfig cfg, int dateKey = 0)
    {
        return this.GetSystem<ConditionSystem>()
            .CheckAll(cfg.PreCondition, cfg.PreConditionParam, $"Schedule {cfg.Id}({cfg.Name})", dateKey);
    }

    // hover说明条用：把这条Schedule关联的Event的Cost/Earn按SystemDataType汇总成净增减，
    // 返回(显示名, 净值)列表（净值正=增、负=减；跳过None和净值为0的，保留首次出现顺序）。
    // 绕路点：得失数值配在Event上而非Schedule，这里顺着Schedule.EventId查TbEvent再读其effect。
    // 纯预览、只读不改任何数值；Variable型用ResolveAmount按当前状态折算。
    public List<(string Name, int Amount)> GetEffectPreview(ScheduleConfig scheduleCfg)
    {
        var tables = TableManager.Instance.Tables;
        var systemData = this.GetSystem<SystemDataSystem>();

        var totals = new Dictionary<SystemDataType, int>();
        var order = new List<SystemDataType>();

        void Accumulate(List<DataEffect> effects)
        {
            if (effects == null) return;
            foreach (var e in effects)
            {
                if (e.Type == SystemDataType.None) continue;
                if (!totals.ContainsKey(e.Type)) { totals[e.Type] = 0; order.Add(e.Type); }
                totals[e.Type] += systemData.ResolveAmount(e);
            }
        }

        foreach (var eventId in scheduleCfg.EventId)
        {
            var ev = tables.TbEvent.GetOrDefault(eventId);
            if (ev == null) continue;
            Accumulate(ev.Cost);
            Accumulate(ev.Earn);
        }

        var result = new List<(string, int)>();
        foreach (var type in order)
        {
            int amount = totals[type];
            if (amount == 0) continue; // 净变化为0的不显示
            var cfg = tables.TbSystemData.GetOrDefault(type);
            result.Add((cfg != null ? cfg.Name : type.ToString(), amount));
        }
        return result;
    }

    // 日期(yyyyMMdd) -> Weather表行。TbWeather主键是id不是日期，建个索引避免每次线性扫DataList
    private Dictionary<int, WeatherConfig> _weatherByDate;

    // 查某天的Weather表行，表里没配这天时返回null
    public WeatherConfig GetDayInfo(int year, int month, int day)
    {
        if (_weatherByDate == null)
        {
            _weatherByDate = new Dictionary<int, WeatherConfig>();
            foreach (var row in TableManager.Instance.Tables.TbWeather.DataList)
            {
                _weatherByDate[row.DateToRead] = row;
            }
        }
        return _weatherByDate.TryGetValue(GameDate.ToDateKey(year, month, day), out var info) ? info : null;
    }

    public WeatherConfig GetDayInfo(int dateKey)
        => GetDayInfo(GameDate.YearOf(dateKey), GameDate.MonthOf(dateKey), GameDate.DayOf(dateKey));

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

    // 统计某月每个summaryCategory出现过的"天数"：同一天出现多次同类只算1天(按天去重，
    // 如一天cooking 3次仍是Housework 1天)。结局Roll"这一年做了啥"靠它逐月累加(PlayerModel.AddMonthSummary)。
    // 返回 key=(int)ScheduleSummaryType -> 天数；只读，不改任何数据
    public Dictionary<int, int> CountMonthSummaryDays(int year, int month)
    {
        var scheduleModel = this.GetModel<ScheduleModel>();
        var tables = TableManager.Instance.Tables;
        int daysInMonth = DateTime.DaysInMonth(year, month);

        var result = new Dictionary<int, int>();
        for (int day = 1; day <= daysInMonth; day++)
        {
            var schedules = scheduleModel.GetSchedulesOn(year, month, day);
            if (schedules.Count == 0) continue;

            // 当天出现过的summaryCategory集合，HashSet天然去重
            var categoriesToday = new HashSet<int>();
            foreach (var instance in schedules)
            {
                var cfg = tables.TbSchedule.GetOrDefault(instance.ScheduleConfigId);
                if (cfg == null) continue;

                int cat = (int)cfg.SummaryCategory;
                if (cat == 0) continue; // 枚举无0值：0=表里没配，跳过不污染统计
                categoriesToday.Add(cat);
            }

            foreach (var cat in categoriesToday)
            {
                result.TryGetValue(cat, out int cur);
                result[cat] = cur + 1;
            }
        }
        return result;
    }

    // 时间条件和时段容量都通过才真正写入。玩家拖拽和预设日程填充共用这一套规则
    // context只用于日志，便于区分是谁在放
    // failureReason：失败时填一条面向玩家的提示文案（成功为null），供UI弹Toast用；
    // 预设日程填充不关心它、传out _即可
    public bool TryPlaceSchedule(ScheduleConfig cfg, int year, int month, int day, string context, out string failureReason)
    {
        if (!MatchesTimeCondition(cfg, year, month, day))
        {
            Debug.Log($"{context}: {cfg.Name} 的时间条件({string.Join("/", cfg.TimeCondition)})与 {year}-{month}-{day} 不匹配");
            failureReason = $"{cfg.Name} can't be scheduled on this day";
            return false;
        }

        int used = GetUsedTime(year, month, day);
        if (used + cfg.TimeCost > MaxTimePerDay)
        {
            Debug.Log($"{context}: {year}-{month}-{day} 时段不足，已占用{used}，{cfg.Name}需要{cfg.TimeCost}");
            failureReason = "No time slots left on this day";
            return false;
        }

        this.GetModel<ScheduleModel>().AddSchedule(year, month, day, cfg.Id);
        failureReason = null;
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
                    TryPlaceSchedule(scheduleCfg, year, month, day, $"预设日程({statusCfg.Id})", out _);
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
                    // 把"这件事发生在哪一天"传下去：天气/假日这类逐日变化的条件按当天判定
                    if (gameEventSystem.RollEventSuccess(eventCfg, GameDate.ToDateKey(year, month, day)))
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

    // 把整月按【同种event】归类(跨周合并)，算出每个event本月带来的各项数值净收支，
    // 生成给SummaryDataGridView用的结构(SummaryEventEntry列表)。
    // 金额要靠SystemDataSystem.ResolveAmount解析(可能含随专业变化的变量)、名字查TbSystemData，故传进来。
    public List<SummaryEventEntry> ToSummaryEntries(SystemDataSystem systemData, cfg.Table.TbSystemData tbSystemData)
    {
        // event id -> 月度聚合；另用list保住首次出现顺序，显示不乱跳
        var aggById = new Dictionary<int, EventAgg>();
        var eventOrder = new List<int>();

        foreach (var week in Weeks)
        {
            foreach (var result in week.Events)
            {
                if (result.Config == null) continue;

                int id = result.Config.Id;
                if (!aggById.TryGetValue(id, out var agg))
                {
                    agg = new EventAgg { Config = result.Config };
                    aggById[id] = agg;
                    eventOrder.Add(id);
                }
                agg.Triggered += result.Triggered;
                agg.Succeeded += result.Succeeded;
            }
        }

        var entries = new List<SummaryEventEntry>();
        foreach (var id in eventOrder)
        {
            var agg = aggById[id];
            entries.Add(new SummaryEventEntry
            {
                EventName = agg.Config.Name,
                SuccessCount = agg.Succeeded, // 成功数
                TotalCount = agg.Triggered,   // 总数=本月实际发生(触发)次数
                Outcomes = ComputeOutcomes(agg.Config, agg.Triggered, agg.Succeeded, systemData, tbSystemData),
            });
        }
        return entries;
    }

    // 给定一个event本次的触发/成功次数，算出按SystemDataType合并的净收支
    // (cost每次触发付、earn每次成功付、damage每次失败付)。月总结(整月聚合)和逐event播片(单条)都用它
    public static List<OutcomeEntry> ComputeOutcomes(EventConfig config, int triggered, int succeeded,
        SystemDataSystem systemData, cfg.Table.TbSystemData tbSystemData)
    {
        int failed = triggered - succeeded;

        var totals = new Dictionary<SystemDataType, int>();
        var order = new List<SystemDataType>();
        AccumulateEffects(config.Cost, triggered, systemData, totals, order);
        AccumulateEffects(config.Earn, succeeded, systemData, totals, order);
        AccumulateEffects(config.Damage, failed, systemData, totals, order);

        var outcomes = new List<OutcomeEntry>();
        foreach (var type in order)
        {
            int amount = totals[type];
            if (amount == 0) continue; // 净变化为0的不列
            outcomes.Add(new OutcomeEntry(DataFieldName(type, tbSystemData), amount));
        }
        return outcomes;
    }

    // 把一组DataEffect按次数累加进totals(按SystemDataType合并)。amount本身带正负(负=消耗)
    private static void AccumulateEffects(List<DataEffect> effects, int times, SystemDataSystem systemData,
        Dictionary<SystemDataType, int> totals, List<SystemDataType> order)
    {
        if (times <= 0 || effects == null) return;

        foreach (var effect in effects)
        {
            if (effect.Type == SystemDataType.None) continue;

            int amount = systemData.ResolveAmount(effect) * times;
            if (!totals.ContainsKey(effect.Type))
            {
                totals[effect.Type] = 0;
                order.Add(effect.Type);
            }
            totals[effect.Type] += amount;
        }
    }

    private static string DataFieldName(SystemDataType type, cfg.Table.TbSystemData tbSystemData)
    {
        var config = tbSystemData?.GetOrDefault(type);
        return config != null ? config.Name : type.ToString();
    }

    private class EventAgg
    {
        public EventConfig Config;
        public int Triggered;
        public int Succeeded;
    }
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
        int todayDateKey = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
            ? ES3.Load<int>(LoadingSystem.PlayerTodayDateKey)
            : LoadingSystem.DefaultStartDate;
        var today = GameDate.ToDate(todayDateKey);

        // 先给当前数值拍张快照，本月的cost/earn/damage要等播片时才应用，
        // 之后 当前值-快照 就是这个月的涨跌，UIDataMapPanel靠它显示趋势箭头
        this.GetSystem<SystemDataSystem>().TakeMonthlySnapshot();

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
                        OnFinished = () => FinishAndShowSummary(today.Year, today.Month, report)
                    })
                .ToAction().StartCurrentScene();
        }
        else
        {
            FinishAndShowSummary(today.Year, today.Month, report);
        }
    }

    // 结算动画播完 -> 黑幕遮一下 -> 收尾（推进日期、存档）+ 弹月总结 -> 黑幕淡出。
    // 注意黑幕Canvas盖在所有UI之上，所以不能让它"保持不散"——那样月总结会被它挡住。
    // 总结页需要的黑底由面板自己的背景提供
    private static void FinishAndShowSummary(int settledYear, int settledMonth, MonthSettleReport report)
    {
        Global.Interface.GetSystem<ScreenTransitionSystem>().FadeThrough(onBlackout: () =>
        {
            Global.Interface.SendCommand(new FinishMonthSettlementCommand(settledYear, settledMonth));

            UIKit.OpenPanelAsync<QFramework.Example.UIMonthlySummaryPanel>(
                    uiData: new QFramework.Example.UIMonthlySummaryPanelData { Report = report })
                .ToAction().StartCurrentScene();
        });
    }
}

// 玩家从日历上撤掉一条已安排的日程
public class RemoveScheduleCommand : AbstractCommand
{
    private readonly int _instanceId;

    public RemoveScheduleCommand(int instanceId)
    {
        _instanceId = instanceId;
    }

    protected override void OnExecute()
    {
        if (!this.GetModel<ScheduleModel>().RemoveSchedule(_instanceId))
        {
            Debug.LogWarning($"要删除的Schedule实例不存在: {_instanceId}");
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

        // 日期推进到下个月1号并存档
        var nextMonth = new DateTime(_settledYear, _settledMonth, 1).AddMonths(1);
        int nextMonthDateKey = GameDate.ToDateKey(nextMonth.Year, nextMonth.Month, 1);
        ES3.Save(LoadingSystem.PlayerTodayDateKey, nextMonthDateKey);

        var playerModel = this.GetModel<PlayerModel>();
        playerModel.Today.Value = nextMonthDateKey;
        var weather = scheduleSystem.GetDayInfo(nextMonth.Year, nextMonth.Month, 1);
        if (weather != null) playerModel.TodaysWeatherData.Value = weather;
        else Debug.LogWarning($"[SettleMonth] Weather表中没有 {nextMonth.Year}-{nextMonth.Month}-1 的数据");

        // 结局Roll用：清月之前把本月各summaryCategory的天数累加进"当年"记录；
        // 刚结算完的是12月则把这一年定稿成一条年份记录(age=结算年-出生年)并清空累加器
        playerModel.AddMonthSummary(scheduleSystem.CountMonthSummaryDays(_settledYear, _settledMonth));
        if (_settledMonth == 12)
        {
            playerModel.FinalizeYear(_settledYear - LoadingSystem.PlayerBirthYear);
        }

        // 清掉已结算月份的所有Schedule并存档
        this.GetModel<ScheduleModel>().ClearMonth(_settledYear, _settledMonth);

        // 新的一个月：把当前状态的预设日程(如工作日上班)先填上
        scheduleSystem.EnsureDefaultSchedules(nextMonth.Year, nextMonth.Month);

        // 学业/工作年限按月推进(placeholder)：每次月结算，
        // 在职就累加一个工作月(满12个月=一年工龄，影响涨薪)，全日制学生就累加一个读书月
        this.GetSystem<WorkSystem>().AccumulateWorkMonth();
        this.GetSystem<SchoolSystem>().AccumulateStudyMonth();

        // 把各系统数值落盘（日期与日历数据在上面已各自存过）
        this.GetModel<MoneyModel>().Save();
        this.GetModel<HealthModel>().Save();
        this.GetModel<RelationshipModel>().Save();
        this.GetModel<KnowledgeModel>().Save();
        this.GetModel<LotteryModel>().Save();
        this.GetModel<TravelModel>().Save();
        this.GetModel<LifestyleModel>().Save();
        this.GetModel<WorkModel>().Save();
        this.GetModel<SchoolModel>().Save();

        // 新的日期/状态同步给网页端
        this.GetSystem<PlayFabSyncSystem>().UploadPlayerState();

        // 搜索统计按月更新：够了间隔(SearchStatsSystem.PullIntervalMonths，默认每月)就从PlayFab
        // 重新拉搜索数据、覆盖ES3、刷新月度快照；不够的月份不动。异步完成，crowd下次进图读到新值。
        // 这样玩家本月在网页搜的内容(按间隔)下月才反映到判定，同一个月内判定稳定不横跳
        this.GetSystem<SearchStatsSystem>().OnMonthSettled();

        // 先存储再判定：判定只读不改数据，放在存档后能保证"判定看到的"与"存档里的"完全一致
        var gameResult = this.GetSystem<GameFlowSystem>().CheckGameResult();
        if (gameResult == GameResult.Victory)
        {
            // 胜利的结局Roll不在这里开：要等玩家看完本月总结、点确认之后再播，
            // 真正触发点在 UIMonthlySummaryPanel.FinishAndLeave（那里会再CheckGameResult一次）
            Debug.Log("[SettleMonth] 已达成胜利Goal，将在本月总结确认后播结局");
        }

        // 剧情不在这里播：顺序是 结算动画 -> 月总结 -> 玩家点确认 -> 播剧情，
        // 所以由UIMonthlySummaryPanel的确认按钮触发
    }
}

// 玩家把日程拖到日历但被拒时发出：UI层(UICalendarPanel)订阅它弹Toast提示原因
public class ScheduleAddFailedEvent
{
    public readonly ScheduleConfig Config;
    public readonly string Reason; // 面向玩家的提示文案

    public ScheduleAddFailedEvent(ScheduleConfig config, string reason)
    {
        Config = config;
        Reason = reason;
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
        if (!scheduleSystem.CheckAllConditions(cfg, GameDate.ToDateKey(_year, _month, _day)))
        {
            // precondition没满足（正常情况下已被列表过滤掉，这里兜底）：UI订阅本event弹Toast
            this.SendEvent(new ScheduleAddFailedEvent(cfg, $"{cfg.Name} isn't available yet"));
            return;
        }

        // 时间条件 + 时段容量的校验和写入都在TryPlaceSchedule里，与预设日程填充共用。
        // 失败时把原因透出来发event，UI弹Toast
        if (!scheduleSystem.TryPlaceSchedule(cfg, _year, _month, _day, "玩家安排", out var failureReason))
        {
            this.SendEvent(new ScheduleAddFailedEvent(cfg, failureReason));
        }
    }
}
