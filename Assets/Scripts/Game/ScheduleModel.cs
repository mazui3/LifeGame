using System;
using System.Collections.Generic;
using QFramework;

[Serializable]
public class ScheduleInstance
{
    public int InstanceId;       // 唯一标识，用于同一天可能安排多个同类Schedule的场景
    public int ScheduleConfigId; // 指回 TbSchedule，查名字/图标/消耗等静态数据
    public int Year, Month, Day;
    public ScheduleState State;  // 运行时状态，见下方枚举

    public ScheduleInstance(int instanceId, int scheduleConfigId, int year, int month, int day)
    {
        InstanceId = instanceId;
        ScheduleConfigId = scheduleConfigId;
        Year = year; Month = month; Day = day;
        State = ScheduleState.Planned;
    }
}

public enum ScheduleState
{
    Planned,    // 已安排，还没到判定时机
    Success,    // 判定通过
    Failed,     // 判定不通过（比如条件不满足、精力不够等）
    Skipped     // 玩家中途取消/未执行
}

public interface IScheduleModel : IModel
{
    IReadOnlyList<ScheduleInstance> GetSchedulesOn(int year, int month, int day);
    IReadOnlyDictionary<int, List<ScheduleInstance>> GetMonthlySchedule(int year, int month);
    ScheduleInstance AddSchedule(int year, int month, int day, int scheduleConfigId);
    bool RemoveSchedule(int instanceId);
    void UpdateState(int instanceId, ScheduleState newState);
}

public class ScheduleModel : AbstractModel, IScheduleModel
{
    public const string SaveKey = "ScheduleModel_data";
    public const string DefaultsFilledKey = "ScheduleModel_defaultsFilledMonths";

    public BindableProperty<int> CurrentYear { get; } = new BindableProperty<int>();
    public BindableProperty<int> CurrentMonth { get; } = new BindableProperty<int>();

    // key: "year_month" 字符串, value: 当月按天分组的安排
    // 用string key主要是为了ES3序列化方便，直接存Dictionary<(int,int), ...>在部分版本ES3上会有Tuple序列化坑
    private Dictionary<string, Dictionary<int, List<ScheduleInstance>>> _monthlyData
        = new Dictionary<string, Dictionary<int, List<ScheduleInstance>>>();

    private int _nextInstanceId = 1;

    protected override void OnInit()
    {
        // 存档加载放这里，比如:
        if (ES3.KeyExists(SaveKey))
            _monthlyData = ES3.Load<Dictionary<string, Dictionary<int, List<ScheduleInstance>>>>(SaveKey);

        if (ES3.KeyExists(DefaultsFilledKey))
            _defaultsFilledMonths = ES3.Load<List<string>>(DefaultsFilledKey);
    }

    private string MonthKey(int year, int month) => $"{year}_{month}";

    // 已经填过预设日程的月份，保证EnsureDefaultSchedules幂等（重进游戏、反复打开日历都不会重复填）
    private List<string> _defaultsFilledMonths = new List<string>();

    public bool HasFilledDefaults(int year, int month)
        => _defaultsFilledMonths.Contains(MonthKey(year, month));

    public void MarkDefaultsFilled(int year, int month)
    {
        var key = MonthKey(year, month);
        if (_defaultsFilledMonths.Contains(key)) return;

        _defaultsFilledMonths.Add(key);
        ES3.Save(DefaultsFilledKey, _defaultsFilledMonths);
        ES3.Save(SaveKey, _monthlyData); // 预设日程本身也要落盘
    }

    // 该月是否安排了至少一条Schedule（跳月前的空月二次确认用）
    public bool HasAnySchedule(int year, int month)
    {
        if (!_monthlyData.TryGetValue(MonthKey(year, month), out var dict)) return false;
        foreach (var list in dict.Values)
        {
            if (list.Count > 0) return true;
        }
        return false;
    }

    // 月结算后清空该月的全部安排，并写入存档
    public void ClearMonth(int year, int month)
    {
        _monthlyData.Remove(MonthKey(year, month));
        ES3.Save(SaveKey, _monthlyData);
    }

    public IReadOnlyDictionary<int, List<ScheduleInstance>> GetMonthlySchedule(int year, int month)
    {
        var key = MonthKey(year, month);
        if (!_monthlyData.TryGetValue(key, out var dict))
        {
            dict = new Dictionary<int, List<ScheduleInstance>>();
            _monthlyData[key] = dict;
        }
        return dict;
    }

    public IReadOnlyList<ScheduleInstance> GetSchedulesOn(int year, int month, int day)
    {
        var monthly = GetMonthlySchedule(year, month);
        return monthly.TryGetValue(day, out var list) ? list : Array.Empty<ScheduleInstance>();
    }

    public ScheduleInstance AddSchedule(int year, int month, int day, int scheduleConfigId)
    {
        var key = MonthKey(year, month);
        if (!_monthlyData.TryGetValue(key, out var dict))
        {
            dict = new Dictionary<int, List<ScheduleInstance>>();
            _monthlyData[key] = dict;
        }
        if (!dict.TryGetValue(day, out var list))
        {
            list = new List<ScheduleInstance>();
            dict[day] = list;
        }

        var instance = new ScheduleInstance(_nextInstanceId++, scheduleConfigId, year, month, day);
        list.Add(instance);
        return instance;
    }

    public bool RemoveSchedule(int instanceId)
    {
        foreach (var monthDict in _monthlyData.Values)
        {
            foreach (var dayList in monthDict.Values)
            {
                var target = dayList.Find(s => s.InstanceId == instanceId);
                if (target != null)
                {
                    dayList.Remove(target);
                    ES3.Save(SaveKey, _monthlyData); // 玩家手动删掉的，立刻存档
                    return true;
                }
            }
        }
        return false;
    }

    public void UpdateState(int instanceId, ScheduleState newState)
    {
        foreach (var monthDict in _monthlyData.Values)
        {
            foreach (var dayList in monthDict.Values)
            {
                var target = dayList.Find(s => s.InstanceId == instanceId);
                if (target != null)
                {
                    target.State = newState;
                    return;
                }
            }
        }
    }
}