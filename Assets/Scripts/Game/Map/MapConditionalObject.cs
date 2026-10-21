using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

// 挂在"要满足条件才出现"的物体上(例如开局三个月后才冒出来的 SUPER DATA CORP 广告板)。
// 进图时用 ConditionSystem.CheckAll 判一次,不满足就把物体藏起来。
// 条件写法与事件/日程表里的 TriggerCondition / TriggerParam 完全一致:逐条全过才算显示。
//
// 为什么一次性在 Start 判定就够:广告板随地图 prefab 加载,每次进图都是新建实例,
// 而在同一张图里走动时日期不变(日期靠日程/月结算推进)——所以不需要每帧重判。
// 日期推进后想重判(比如不切图就想让它冒出来),从外部再调一次 Evaluate() 即可。
public class MapConditionalObject : MonoBehaviour, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    [Tooltip("出现需要满足的条件,逐条全部满足才显示;留空=永远显示。\n" +
             "例:开局三个月后出现 => 这里选 AfterCertainMonths,下面 Condition Params 第一项填 \"3\"")]
    [SerializeField] private List<GameCondition> conditions = new List<GameCondition>();

    [Tooltip("与上面 conditions 按顺序一一对应的参数(第N个条件配第N个参数)。\n" +
             "不需要参数的条件(如 GoodWeather)留个空字符串占位即可")]
    [SerializeField] private List<string> conditionParams = new List<string>();

    private void Start() => Evaluate();

    // 判一次条件决定显隐。CheckAll 对 None/空列表放行(=永远显示),AlwaysFalse 直接判负;
    // 日期相关的条件(AfterCertainMonths 等)在各自 checker 里读当前存档日期,这里不用传
    public void Evaluate()
    {
        bool show = this.GetSystem<ConditionSystem>()
            .CheckAll(conditions, conditionParams, $"MapConditionalObject '{name}'");

        gameObject.SetActive(show);
    }
}
