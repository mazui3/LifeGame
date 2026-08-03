using System;
using System.Collections;
using System.Collections.Generic;
using cfg;
using cfg.Enum;
using QFramework;
using UnityEngine;

// SystemData的访问总台：数值本体住在各领域Model里(MoneyModel/HealthModel/...)，
// 各DataSystem启动时把自己管的枚举注册进来，这里只负责按枚举分发读写，不认识任何具体数值
public class SystemDataSystem : AbstractSystem
{
    protected override void OnInit() { }

    // SystemDataType -> 数值处理器。handler签名(target, delta)：标量数据(Cash/Fatigue等)忽略target；
    // 带主体的数据(Relationship按角色id、Knowledge按学科id)用target区分类内目标。delta正获取负消耗
    private Dictionary<SystemDataType, Action<int, int>> _handlers
        = new Dictionary<SystemDataType, Action<int, int>>();

    public void RegisterSystemDataHandler(SystemDataType type, Action<int, int> handler)
    {
        _handlers[type] = handler;
    }

    // SystemDataType -> 当前值读取器，给UI(UIDataMapPanel等)和胜负判定查数用。标量数据先行；
    // 带主体数据(Relationship/Knowledge)按target读取，等有显示需求时再扩展
    private Dictionary<SystemDataType, Func<int>> _getters
        = new Dictionary<SystemDataType, Func<int>>();

    public void RegisterSystemDataGetter(SystemDataType type, Func<int> getter)
    {
        _getters[type] = getter;
    }

    public int GetSystemDataValue(SystemDataType type)
    {
        if (_getters.TryGetValue(type, out var getter)) return getter();
        Debug.LogError($"没有注册SystemDataType读取器: {type}");
        return 0;
    }

    // 解锁状态占位：NeedUnlock的数据暂时一律视为未解锁
    // TODO 解锁进度以后存进SystemDataModel(和收藏并列)，解锁条件配置见TbSystemData.UnlockCondition
    public bool IsSystemDataUnlocked(SystemDataType type)
    {
        return false;
    }

    // 按配表的DataEffect列表调整各系统数值。context用于报错时定位是哪个Event的哪组配置
    public void ApplySystemData(List<DataEffect> effects, string context)
    {
        if (effects == null) return;

        foreach (var effect in effects)
        {
            if (effect.Type == SystemDataType.None) continue; // None是占位/临时禁用，跳过

            if (!_handlers.TryGetValue(effect.Type, out var handler))
            {
                Debug.LogError($"{context}: 没有注册SystemDataType处理器: {effect.Type}");
                continue;
            }
            handler(effect.Target, effect.Amount);
        }
    }
}
