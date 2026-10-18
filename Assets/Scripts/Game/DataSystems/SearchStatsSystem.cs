using System.Collections.Generic;
using cfg.Enum;
using PlayFab.ClientModels;
using QFramework;
using UnityEngine;

// 玩家的搜索历史统计（keyword / category 各搜过多少次）的读取口。
// 数据是单向只读：玩家在外部网站搜索 -> 记到PlayFab -> 拉下来覆盖本地ES3字典，游戏内只读不写。
// 本System是搜索数据的owner：负责从PlayFab下载覆盖ES3、维护月度快照、注册GameCondition检查器。
//
// 读的是"月度快照"不是实时值：judgment只看快照，session内不随数据变动而变。刷新时机：
//   1) 登录下载完（LoadingSystem）
//   2) 月结算，且距上次拉取够了PullIntervalMonths个月 —— 会重新从PlayFab下载覆盖ES3再刷
// 这样玩家本月搜的东西要（按间隔）下个月才反映到判定，避免同一个月内crowd等判定反复横跳。
//
// param 约定（见 GameCondition 注释，已扩展支持"或"）：
//   KeywordsCount -> "k1,k2,...;count"，逗号列多个词=任意一个次数>=count即通过(OR)；单词就是 "bank;5"
//   CategoryCount -> 同上，作用于category字典
//   要"都达标"(AND)则在同一crowd行拆成多个条件，靠ConditionSystem.CheckAll全过
public class SearchStatsSystem : AbstractSystem
{
    // 同一session内每隔几个游戏月从PlayFab重新拉一次搜索数据。以后要"三个月拉一次"就改这个常数
    public const int PullIntervalMonths = 1;

    // PlayFab User Data里存搜索统计的key（网页端写入的键名），值格式 "key:count|key:count|..."
    public const string PlayFabKeywordKey = "search_stats";
    public const string PlayFabCategoryKey = "search_cate";

    private Dictionary<string, int> _keywordSnapshot = new Dictionary<string, int>();
    private Dictionary<string, int> _categorySnapshot = new Dictionary<string, int>();

    // 距上次从PlayFab拉取过了几个月，攒够PullIntervalMonths就再拉。session内计数即可
    private int _monthsSinceLastPull;

    protected override void OnInit()
    {
        RefreshSnapshot(); // 先用当前本地ES3垫一份；登录下载完/月度拉取会再刷

        var conditionSystem = this.GetSystem<ConditionSystem>();
        conditionSystem.RegisterChecker(GameCondition.KeywordsCount,
            param => CheckThreshold(_keywordSnapshot, param, "KeywordsCount"));
        conditionSystem.RegisterChecker(GameCondition.CategoryCount,
            param => CheckThreshold(_categorySnapshot, param, "CategoryCount"));
    }

    // 月结算时调用：够了间隔就从PlayFab重新拉搜索数据(覆盖ES3+刷快照)，不够的月份不动
    public void OnMonthSettled()
    {
        _monthsSinceLastPull++;
        if (_monthsSinceLastPull < PullIntervalMonths) return;

        _monthsSinceLastPull = 0;
        PullFromPlayFab();
    }

    // 从PlayFab下载搜索数据覆盖ES3并刷新快照。异步完成，crowd下次进图读到新值。
    // 失败沿用旧快照（离线也能玩，与项目其余PlayFab调用一致只打警告）
    public void PullFromPlayFab()
    {
        this.GetSystem<PlayFabSyncSystem>().DownloadUserData(
            onSuccess: ApplyDownloadedData,
            onFailure: _ => Debug.LogWarning("[SearchStatsSystem] 月度拉取搜索数据失败，沿用上次快照"));
    }

    // 把PlayFab下载回来的数据解析、覆盖ES3、刷新快照。登录下载和月度拉取共用这一条
    public void ApplyDownloadedData(Dictionary<string, UserDataRecord> data)
    {
        var keywords = data != null && data.ContainsKey(PlayFabKeywordKey)
            ? ParseCountDictionary(data[PlayFabKeywordKey].Value)
            : new Dictionary<string, int>();
        ES3.Save(LoadingSystem.SearchKeywordDictKey, keywords);

        var categories = data != null && data.ContainsKey(PlayFabCategoryKey)
            ? ParseCountDictionary(data[PlayFabCategoryKey].Value)
            : new Dictionary<string, int>();
        ES3.Save(LoadingSystem.SearchCategoryDictKey, categories);

        Debug.Log($"[SearchStatsSystem] PlayFab搜索数据已覆盖本地：keyword {keywords.Count} 项，category {categories.Count} 项");
        RefreshSnapshot();
    }

    // 把ES3里两份搜索统计读进快照。下载覆盖ES3之后、或下载失败沿用本地时调用
    public void RefreshSnapshot()
    {
        _keywordSnapshot = LoadDict(LoadingSystem.SearchKeywordDictKey);
        _categorySnapshot = LoadDict(LoadingSystem.SearchCategoryDictKey);
        Debug.Log($"[SearchStatsSystem] 搜索统计快照已刷新：keyword {_keywordSnapshot.Count} 项，category {_categorySnapshot.Count} 项");
    }

    // 某关键词/类别本快照里累计搜索次数；没有记录按0算
    public int GetKeywordCount(string keyword) => GetCount(_keywordSnapshot, keyword);
    public int GetCategoryCount(string category) => GetCount(_categorySnapshot, category);

    // param = "k1,k2,...;count"：列出的词里任意一个次数 >= 阈值即通过（OR）
    private bool CheckThreshold(Dictionary<string, int> snapshot, string param, string label)
    {
        if (string.IsNullOrEmpty(param))
        {
            Debug.LogError($"[SearchStatsSystem] {label} 的param为空，应为\"k1,k2,...;count\"");
            return false;
        }

        // 用LastIndexOf(';')兜住key里万一带分隔符的情况
        int sep = param.LastIndexOf(';');
        if (sep < 0)
        {
            Debug.LogError($"[SearchStatsSystem] {label} 的param格式应为\"k1,k2,...;count\"，实际: \"{param}\"");
            return false;
        }

        if (!int.TryParse(param.Substring(sep + 1), out int threshold))
        {
            Debug.LogError($"[SearchStatsSystem] {label} 的param里count不是整数: \"{param}\"");
            return false;
        }

        foreach (var raw in param.Substring(0, sep).Split(','))
        {
            var key = raw.Trim();
            if (key.Length == 0) continue;
            if (GetCount(snapshot, key) >= threshold) return true; // 任意一个达标 -> OR成立
        }
        return false;
    }

    private int GetCount(Dictionary<string, int> snapshot, string key)
        => !string.IsNullOrEmpty(key) && snapshot.TryGetValue(key, out int count) ? count : 0;

    private Dictionary<string, int> LoadDict(string es3Key)
    {
        if (!ES3.KeyExists(es3Key)) return new Dictionary<string, int>();
        return ES3.Load<Dictionary<string, int>>(es3Key) ?? new Dictionary<string, int>();
    }

    // 把 "key:count|key:count|..." 格式的字符串解析为 Dictionary<string, int>
    private static Dictionary<string, int> ParseCountDictionary(string raw)
    {
        var dict = new Dictionary<string, int>();
        if (string.IsNullOrEmpty(raw)) return dict;

        foreach (string pair in raw.Split('|'))
        {
            if (string.IsNullOrEmpty(pair)) continue;

            int separatorIndex = pair.LastIndexOf(':');
            if (separatorIndex < 0) continue;

            string key = pair.Substring(0, separatorIndex);
            if (int.TryParse(pair.Substring(separatorIndex + 1), out int value))
            {
                dict[key] = value;
            }
        }
        return dict;
    }
}
