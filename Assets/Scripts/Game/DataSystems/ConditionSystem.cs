using System;
using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

// GameCondition的检查总台：各DataSystem把自己管的条件检查器注册进来，
// Schedule前提、Event出现前提、Event成败判定(DecisionCondition)共用同一套检查器
public class ConditionSystem : AbstractSystem
{
    protected override void OnInit() { }

    private Dictionary<GameCondition, Func<string, bool>> _checkers
        = new Dictionary<GameCondition, Func<string, bool>>();

    public void RegisterChecker(GameCondition condition, Func<string, bool> checker)
    {
        _checkers[condition] = checker;
    }

    // 本次判定针对哪一天(yyyyMMdd)，0表示没指定。
    // 天气、假日这类逐日变化的条件在自己的checker里读它；与日期无关的条件不用管
    public int CurrentDateKey { get; private set; }

    // 逐条检查，全过才算过。None直接放行，AlwaysFalse直接判负；
    // param没填(或数量不够)时以null传给checker，由checker自行处理
    // dateKey由调用方显式给出（月结算传当天、拖拽日程传目标日），漏传则退化为"看今天"
    public bool CheckAll(List<GameCondition> conditions, List<string> conditionParams, string context, int dateKey = 0)
    {
        if (conditions == null) return true;

        int previousDateKey = CurrentDateKey; // 支持嵌套判定，结束后还原
        CurrentDateKey = dateKey;
        try
        {
            for (int i = 0; i < conditions.Count; i++)
            {
                var condition = conditions[i];

                if (condition == GameCondition.None) return true;
                if (condition == GameCondition.AlwaysFalse) return false;

                string param = (conditionParams != null && i < conditionParams.Count) ? conditionParams[i] : null;

                if (!_checkers.TryGetValue(condition, out var checker))
                {
                    Debug.LogError($"{context}: 没有注册GameCondition检查器: {condition}");
                    return false;
                }
                if (!checker(param)) return false;
            }
            return true;
        }
        finally
        {
            CurrentDateKey = previousDateKey;
        }
    }
}
