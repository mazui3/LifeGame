using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using UnityEngine;
using QFramework;

public class PlayerModel : AbstractModel
{
    // 当前游戏日期，yyyyMMdd（与Weather表的dateToRead同格式）
    public BindableProperty<int> Today { get; } = new BindableProperty<int>(LoadingSystem.DefaultStartDate);
    public BindableProperty<cfg.Data.WeatherConfig> TodaysWeatherData { get; } = new BindableProperty<cfg.Data.WeatherConfig>();

    // 玩家当前选中的游戏胜利Goal，月结算的胜负判定按它来
    public const string SelectedGoalKey = "PlayerModel_SelectedGoalId";
    public const int DefaultGoalId = 1; // 开局默认Goal：liveTill50
    public BindableProperty<int> SelectedGoalId { get; } = new BindableProperty<int>(DefaultGoalId);

    public void SelectGoal(int goalId)
    {
        // 真正变了才记一笔到结局用的变更日志（重复选同一个不记）
        if (goalId != SelectedGoalId.Value)
        {
            _goalChanges.Add(new GoalChangeRecord { DateKey = Today.Value, GoalId = goalId });
            ES3.Save(GoalChangesKey, _goalChanges);
        }

        SelectedGoalId.Value = goalId;
        ES3.Save(SelectedGoalKey, goalId); // 选择即存档
    }

    // ---- 角色创建信息（UINewCharacterPanel的创角流程写入）----
    public const string NameKey = "Character_Name";
    public const string HairstyleKey = "Character_Hairstyle";
    public const string OutfitKey = "Character_Outfit";
    // Major/LifeGoal存的是TbMajor/TbLifeGoal的id，显示名去表里查
    public const string MajorKey = "Character_MajorId";
    public const string LifeGoalKey = "Character_LifeGoalId";
    // 只有真正走完创角(到Done)才置true；中途退出不算，下次重新创角
    public const string CreatedKey = "Character_Created";

    public BindableProperty<string> CharacterName { get; } = new BindableProperty<string>("");
    public BindableProperty<int> HairstyleId { get; } = new BindableProperty<int>();
    public BindableProperty<int> OutfitId { get; } = new BindableProperty<int>();
    public BindableProperty<int> MajorId { get; } = new BindableProperty<int>();
    public BindableProperty<int> LifeGoalId { get; } = new BindableProperty<int>();

    // 是否已【完整】创建过角色：只认"走完创角流程"这个标记，不看名字——
    // 否则玩家刚填完名字就退出，下次会被当成已创建、带着残缺数据直接进游戏
    private bool _created;
    public bool HasCharacter => _created;

    // 走到Done step时调用：标记创角真正完成并存档
    public void MarkCharacterCreated() { _created = true; ES3.Save(CreatedKey, true); }

    public void SetCharacterName(string value) { CharacterName.Value = value; ES3.Save(NameKey, value); }
    public void SetHairstyle(int id) { HairstyleId.Value = id; ES3.Save(HairstyleKey, id); }
    public void SetOutfit(int id) { OutfitId.Value = id; ES3.Save(OutfitKey, id); }
    public void SetMajor(int id) { MajorId.Value = id; ES3.Save(MajorKey, id); }
    public void SetLifeGoal(int id) { LifeGoalId.Value = id; ES3.Save(LifeGoalKey, id); }

    // ---- 玩家状态（可同时成立多个，如"打工人"+"已婚"）----
    // 每个状态在TbStatus里可以挂预设日程，见ScheduleSystem.EnsureDefaultSchedules
    public const string StatusesKey = "Player_Statuses";

    // 存int而不是枚举，ES3序列化更省事
    private List<int> _statuses = new List<int>();

    // 状态变化时Pin/日历等界面可以订阅刷新
    public event System.Action OnStatusesChanged;

    public IReadOnlyList<int> Statuses => _statuses;

    public bool HasStatus(PlayerStatus status) => _statuses.Contains((int)status);

    public void AddStatus(PlayerStatus status)
    {
        if (HasStatus(status)) return;
        _statuses.Add((int)status);
        SaveStatuses();
    }

    public void RemoveStatus(PlayerStatus status)
    {
        if (!_statuses.Remove((int)status)) return;
        SaveStatuses();
    }

    private void SaveStatuses()
    {
        ES3.Save(StatusesKey, _statuses);
        OnStatusesChanged?.Invoke();
    }

    // ---- 结局Roll用的生平记录（UIEndPanel读它生成credits，见YearlyLifeRecord/GoalChangeRecord）----
    // 1) 当年各summaryCategory累计天数（key=(int)ScheduleSummaryType），每月结算累加、翻年清空
    // 2) 已完成年份的快照列表（每条=某岁 + 当年各类天数），翻年时从累加器定稿而来
    // 3) 要赢的Goal(SelectedGoalId)的变更日志，按发生顺序追加
    public const string CurrentYearSummaryKey = "Player_CurrentYearSummary";
    public const string YearlyRecordsKey = "Player_YearlyRecords";
    public const string GoalChangesKey = "Player_GoalChanges";

    private Dictionary<int, int> _currentYearSummary = new Dictionary<int, int>();
    private List<YearlyLifeRecord> _yearlyRecords = new List<YearlyLifeRecord>();
    private List<GoalChangeRecord> _goalChanges = new List<GoalChangeRecord>();

    public IReadOnlyList<YearlyLifeRecord> YearlyRecords => _yearlyRecords;
    public IReadOnlyList<GoalChangeRecord> GoalChanges => _goalChanges;
    public IReadOnlyDictionary<int, int> CurrentYearSummary => _currentYearSummary;

    // 月结算调用：把本月"各summaryCategory出现的天数"并进当年累加器。
    // 去重(一天多次同类算1天)由调用方在统计时做好，这里只做跨月累加
    public void AddMonthSummary(IReadOnlyDictionary<int, int> monthDaysByCategory)
    {
        if (monthDaysByCategory == null) return;
        foreach (var kv in monthDaysByCategory)
        {
            _currentYearSummary.TryGetValue(kv.Key, out int cur);
            _currentYearSummary[kv.Key] = cur + kv.Value;
        }
        ES3.Save(CurrentYearSummaryKey, _currentYearSummary);
    }

    // 翻年调用：把当年累加器定稿成一条年份记录(age)，然后清空累加器开启下一年
    public void FinalizeYear(int age)
    {
        _yearlyRecords.Add(new YearlyLifeRecord
        {
            Age = age,
            Days = new Dictionary<int, int>(_currentYearSummary)
        });
        _currentYearSummary.Clear();

        ES3.Save(YearlyRecordsKey, _yearlyRecords);
        ES3.Save(CurrentYearSummaryKey, _currentYearSummary);
    }

    protected override void OnInit()
    {
        SelectedGoalId.Value = ES3.Load(SelectedGoalKey, DefaultGoalId);

        // 没有存档时默认是打工人：开局玩家已毕业上班
        _statuses = ES3.KeyExists(StatusesKey)
            ? ES3.Load<List<int>>(StatusesKey)
            : new List<int> { (int)PlayerStatus.Employed };

        // 用命名参数消歧义：T为string时，ES3.Load<T>(key, T defaultValue)会和
        // ES3.Load<T>(key, string filePath)撞重载，不写defaultValue:会被当成文件名
        CharacterName.Value = ES3.Load<string>(NameKey, defaultValue: "");
        HairstyleId.Value = ES3.Load(HairstyleKey, 0);
        OutfitId.Value = ES3.Load(OutfitKey, 0);
        MajorId.Value = ES3.Load(MajorKey, 0);
        LifeGoalId.Value = ES3.Load(LifeGoalKey, 0);
        _created = ES3.Load(CreatedKey, false);

        _currentYearSummary = ES3.Load(CurrentYearSummaryKey, new Dictionary<int, int>());
        _yearlyRecords = ES3.Load(YearlyRecordsKey, new List<YearlyLifeRecord>());
        _goalChanges = ES3.Load(GoalChangesKey, new List<GoalChangeRecord>());
    }
}

// UIEndPanel结局Roll用的记录类型。存进ES3靠公开字段反射序列化，所以标[Serializable]并用public字段。
[System.Serializable]
public class YearlyLifeRecord
{
    public int Age;                                                // 这一年玩家的岁数
    public Dictionary<int, int> Days = new Dictionary<int, int>(); // (int)ScheduleSummaryType -> 当年天数
}

[System.Serializable]
public class GoalChangeRecord
{
    public int DateKey; // 变更发生时的游戏日期yyyyMMdd（age可由此推）
    public int GoalId;  // 变更后的SelectedGoalId
}
