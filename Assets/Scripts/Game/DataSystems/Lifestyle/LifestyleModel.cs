using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

// 生活方式：玩家习得的生活技能/解锁，以及生活相关数值。
// 装"解锁型"的GameCondition集合(如球类运动)，以及疲劳值Fatigue(标量，走SystemDataType.Fatigue)。
// 以后学会做饭等技能与数据也放这里。逻辑在LifestyleSystem
public class LifestyleModel : DataModels
{
    public const string UnlockedConditionsKey = "LifestyleModel_UnlockedConditions";
    public const string FatigueKey = "LifestyleModel_Fatigue";

    // 已解锁的能力/标记，存GameCondition的int值。供对应GameCondition判定
    private HashSet<int> _unlocked = new HashSet<int>();

    // 疲劳值。标量数据，走SystemDataType.Fatigue(handler/property在LifestyleSystem注册)
    public BindableProperty<int> Fatigue = new BindableProperty<int>();

    public bool IsUnlocked(GameCondition c) => _unlocked.Contains((int)c);

    // 设置某能力的解锁状态：value=true解锁、false上锁(再锁回去)。有变化才落盘，返回是否变化
    public bool SetUnlocked(GameCondition c, bool value)
    {
        bool changed = value ? _unlocked.Add((int)c) : _unlocked.Remove((int)c);
        if (changed) Save();
        return changed;
    }

    protected override void OnDataModelInit()
    {
        if (ES3.KeyExists(UnlockedConditionsKey))
            _unlocked = new HashSet<int>(ES3.Load<List<int>>(UnlockedConditionsKey));
        Fatigue.Value = ES3.Load(FatigueKey, 0);
    }

    public override void Save()
    {
        // ES3对List<int>直接支持；HashSet转List存
        ES3.Save(UnlockedConditionsKey, new List<int>(_unlocked));
        ES3.Save(FatigueKey, Fatigue.Value);
    }
}
