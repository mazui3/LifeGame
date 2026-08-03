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

    // 逐条检查，全过才算过。None直接放行，AlwaysFalse直接判负；
    // param没填(或数量不够)时以null传给checker，由checker自行处理
    public bool CheckAll(List<GameCondition> conditions, List<string> conditionParams, string context)
    {
        if (conditions == null) return true;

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
}
