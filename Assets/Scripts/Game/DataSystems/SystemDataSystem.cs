using System;
using System.Collections;
using System.Collections.Generic;
using cfg;
using cfg.Enum;
using QFramework;
using UnityEngine;

public enum TrendDirection
{
    Tie,
    Up,
    Down
}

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

    // 数值本身就是BindableProperty的（Cash/Health等标量），注册属性而不是取值函数，
    // UI就能订阅变化实时刷新。算出来的数值(如总资产)注册不了属性，仍用上面的getter
    private Dictionary<SystemDataType, IReadonlyBindableProperty<int>> _properties
        = new Dictionary<SystemDataType, IReadonlyBindableProperty<int>>();

    public void RegisterSystemDataProperty(SystemDataType type, IReadonlyBindableProperty<int> property)
    {
        _properties[type] = property;
    }

    // 没有可订阅属性时返回null，调用方自行降级为"只在打开时取一次值"
    public IReadonlyBindableProperty<int> GetSystemDataProperty(SystemDataType type)
    {
        return _properties.TryGetValue(type, out var property) ? property : null;
    }

    public int GetSystemDataValue(SystemDataType type)
    {
        if (TryGetSystemDataValue(type, out int value)) return value;

        Debug.LogError($"没有注册SystemDataType读取器: {type}");
        return 0;
    }

    // 不报错版：Relationship/Knowledge这类还没有标量读取器的数据会返回false
    public bool TryGetSystemDataValue(SystemDataType type, out int value)
    {
        if (_properties.TryGetValue(type, out var property)) { value = property.Value; return true; }
        if (_getters.TryGetValue(type, out var getter)) { value = getter(); return true; }

        value = 0;
        return false;
    }

    // 月结算前拍一张所有数值的快照，之后UI就能显示"这个月涨了还是跌了"
    public void TakeMonthlySnapshot()
    {
        var snapshot = new Dictionary<int, int>();
        foreach (SystemDataType type in System.Enum.GetValues(typeof(SystemDataType)))
        {
            if (type == SystemDataType.None) continue;
            if (TryGetSystemDataValue(type, out int value)) snapshot[(int)type] = value;
        }
        this.GetModel<SystemDataModel>().SaveSnapshot(snapshot);
    }

    // 与上月快照相比的涨跌。没有快照或读不到当前值时算持平
    public TrendDirection GetTrend(SystemDataType type)
    {
        if (!TryGetSystemDataValue(type, out int current)) return TrendDirection.Tie;
        if (!this.GetModel<SystemDataModel>().TryGetSnapshot(type, out int previous)) return TrendDirection.Tie;

        if (current > previous) return TrendDirection.Up;
        if (current < previous) return TrendDirection.Down;
        return TrendDirection.Tie;
    }

    // 解锁状态占位：NeedUnlock的数据暂时一律视为未解锁
    // TODO 解锁进度以后存进SystemDataModel(和收藏并列)，解锁条件配置见TbSystemData.UnlockCondition
    public bool IsSystemDataUnlocked(SystemDataType type)
    {
        return false;
    }

    // BuiltInVariable -> 取值器。配表里填不死的数值(如随专业变化的日薪)靠它在运行时算出来
    private Dictionary<BuiltInVariable, Func<int>> _variables
        = new Dictionary<BuiltInVariable, Func<int>>();

    public void RegisterVariable(BuiltInVariable variable, Func<int> getter)
    {
        _variables[variable] = getter;
    }

    public int GetVariableValue(BuiltInVariable variable)
    {
        if (variable == BuiltInVariable.None) return 0;
        if (_variables.TryGetValue(variable, out var getter)) return getter();

        Debug.LogError($"没有注册BuiltInVariable取值器: {variable}");
        return 0;
    }

    // 一条DataEffect的最终数值：变量值 + amount
    // amount在有变量时当偏移量用（填0=就用变量本身，填100=变量再加100）
    public int ResolveAmount(DataEffect effect)
    {
        return GetVariableValue(effect.Variable) + effect.Amount;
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
            handler(effect.Target, ResolveAmount(effect));
        }
    }

    // 单条数值调整的便捷入口：非配表来源(建筑交互、ink外部函数等)直接改某项数值时用。
    // delta正为增、负为减；标量数据target传0。和ApplySystemData一样只改内存值，
    // 落盘依赖月结算的统一Save(见ScheduleSystem)
    public void Apply(SystemDataType type, int delta, int target = 0)
    {
        if (type == SystemDataType.None || delta == 0) return;

        if (!_handlers.TryGetValue(type, out var handler))
        {
            Debug.LogError($"Apply: 没有注册SystemDataType处理器: {type}");
            return;
        }
        handler(target, delta);
    }
}
