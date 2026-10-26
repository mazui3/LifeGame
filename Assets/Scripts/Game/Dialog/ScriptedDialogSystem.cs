using System;
using System.Collections.Generic;
using cfg.Data;
using cfg.Enum;
using QFramework;
using UnityEngine;

// 单条对话线的进度存档。top-level类(非嵌套)：ES3按类型全名反射序列化，
// 嵌套类的 "Outer+Inner" 名在部分ES3版本上解析有坑，照ScheduleInstance的写法摆外面。
[Serializable]
public class DialogTrackProgress
{
    public int CompletedOrder;       // 本线已读到第几节(Order)，0=还没读过
    public int LastAdvancedAbsMonth; // 本线上次往下推进(非重复节)的绝对月(year*12+month)，0=从没推过。同track跨月门禁用
}

// "脚本化对话"的调度 + 进度存档：给一个 speaker(说话者key)，算出这次该说"哪一节"。
// speaker 不限于人——Carol/Bob 是人，"TV""Bath" 是对着它们说话的物件，共用这一套。
//
// 取节规则（每次交互只给一节，点一下说一节）：
//   1) 先找"没读过的新内容"：各 track 内 Order 从1顺序推进，取下一节(Order==CompletedOrder+1)。
//      按 trackId 升序取第一节合格的 → 所以把要先说的放小 trackId。
//      同一条 track 的"下一节"有跨月门禁(本track这个月已经推进过就等下个月)——这是"读过上一段不是同月"。
//      ⇒ 想要"同一次自由活动里点两下说两段不同对话"，把它们放成两条 track(各自独立，不互相卡)。
//      ⇒ 想要"一条剧情线按月一节一节放"，放成同一条 track 的 Order 1/2/3。
//   2) 新内容都读完了，再 fallback 到 repeatable 节：不受跨月门禁、不推进进度，只要 appearCondition 满足
//      就能反复说（同一次自由活动里也能一遍遍说）。repeatable 节应独占一条 track(它不推进Order，会挡住同线更大Order)。
//
// 季节/keyword 等额外前提写在 appearCondition，复用 ConditionSystem。
// 注：luban 表 ScriptedDialog 的说话者列仍叫 npcName(没改列名)，这里当 speakerKey 用。
public class ScriptedDialogSystem : AbstractSystem
{
    public const string SaveKey = "ScriptedDialogProgress";

    // key = $"{speakerKey}#{trackId}"
    private Dictionary<string, DialogTrackProgress> _progress = new Dictionary<string, DialogTrackProgress>();

    protected override void OnInit()
    {
        if (ES3.KeyExists(SaveKey))
            _progress = ES3.Load<Dictionary<string, DialogTrackProgress>>(SaveKey);
    }

    // 玩家跟某 speaker 交互一次时调用：返回这次该播的那一节的 TbDialog id，0=没内容可说。
    // 新内容(非重复)命中会就地提交进度+落盘；repeatable 的 fallback 不改任何状态。
    public int TakeNextDialog(string speakerKey)
    {
        if (string.IsNullOrEmpty(speakerKey)) return 0;

        int curAbs = CurrentAbsMonth();
        var conditionSystem = this.GetSystem<ConditionSystem>();
        var tb = TableManager.Instance.Tables.TbScriptedDialog;

        // 本 speaker 的行按 trackId 分组（SortedDictionary 让遍历按线id升序，先说的放小trackId）
        var tracks = new SortedDictionary<int, List<ScriptedDialog>>();
        foreach (var cfg in tb.DataList)
        {
            if (cfg.NpcName != speakerKey) continue; // 列名仍叫npcName，语义=speakerKey
            if (!tracks.TryGetValue(cfg.TrackId, out var list))
            {
                list = new List<ScriptedDialog>();
                tracks[cfg.TrackId] = list;
            }
            list.Add(cfg);
        }

        // 第一优先：没读过的"新"非重复内容，一次只给一节
        foreach (var kv in tracks)
        {
            var state = GetOrCreate(speakerKey, kv.Key);
            var next = FindNext(kv.Value, state.CompletedOrder);
            if (next == null || next.Repeatable) continue; // 读完/下一节是可重复节 → 留给第二轮

            // 同track跨月门禁：本track这个月已经推进过就不再往下推(首次=0放行)
            if (state.LastAdvancedAbsMonth != 0 && curAbs <= state.LastAdvancedAbsMonth) continue;
            if (!conditionSystem.CheckAll(next.AppearCondition, next.AppearConditionParam,
                    Context(speakerKey, kv.Key, next))) continue;

            state.CompletedOrder = next.Order;
            state.LastAdvancedAbsMonth = curAbs;
            Save();

            // 完成本节 → 若配了GrantOnComplete(非None)就按GrantOnCompleteParam设置对应能力
            // (param: 空/True=解锁, False=上锁)。球类运动/做饭等生活技能走这里。
            // 注意：只有"推进进度"的非重复节才会走到这里，所以要解锁的节必须是 Repeatable=false
            if (next.GrantOnComplete != GameCondition.None)
                this.GetSystem<LifestyleSystem>().Grant(next.GrantOnComplete, next.GrantOnCompleteParam);

            return next.DialogId;
        }

        // 第二优先：没有新内容时，可重复节循环——不受跨月门禁、不推进进度，条件满足就能反复说
        foreach (var kv in tracks)
        {
            var state = GetOrCreate(speakerKey, kv.Key);
            var next = FindNext(kv.Value, state.CompletedOrder);
            if (next == null || !next.Repeatable) continue;
            if (!conditionSystem.CheckAll(next.AppearCondition, next.AppearConditionParam,
                    Context(speakerKey, kv.Key, next))) continue;

            return next.DialogId; // 不改state，下次交互条件还满足就再给同一节
        }

        return 0; // 没内容
    }

    // 线内下一节 = Order 恰为 completedOrder+1（Order 要求从1连续编号）
    private static ScriptedDialog FindNext(List<ScriptedDialog> rows, int completedOrder)
    {
        foreach (var r in rows)
            if (r.Order == completedOrder + 1) return r;
        return null;
    }

    private static string Context(string speakerKey, int trackId, ScriptedDialog cfg)
        => $"ScriptedDialog {cfg.Id}({speakerKey} track{trackId} order{cfg.Order})";

    private DialogTrackProgress GetOrCreate(string speakerKey, int trackId)
    {
        string key = $"{speakerKey}#{trackId}";
        if (!_progress.TryGetValue(key, out var p))
        {
            p = new DialogTrackProgress();
            _progress[key] = p;
        }
        return p;
    }

    private void Save() => ES3.Save(SaveKey, _progress);

    // 当前绝对月 = 年*12+月。权威日期用 ES3 的 PlayerTodayDate(yyyyMMdd)，与
    // GameFlowSystem(AfterCertainMonths/LiveTill)同源，避免和ScheduleModel.CurrentMonth两套各走各的
    private int CurrentAbsMonth()
    {
        int dateKey = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
            ? ES3.Load<int>(LoadingSystem.PlayerTodayDateKey)
            : LoadingSystem.DefaultStartDate;
        return GameDate.YearOf(dateKey) * 12 + GameDate.MonthOf(dateKey);
    }
}
