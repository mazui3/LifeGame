using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

// 生活方式：管玩家习得的生活技能/解锁(球类运动，以后做饭等)。
// 解锁来源目前是脚本化对话——ScriptedDialog配了GrantOnComplete的节完成时调用Grant。
//
// 加一个新解锁的三步：
//   1) luban enum 加一个 GameCondition(如 UnlockBallGame)并 regen
//   2) 下面 ManagedFlags 加一行
//   3) 在数据里把某对话的 GrantOnComplete 指向它(或其他来源调用 Grant)
public class LifestyleSystem : DataSystems
{
    // 本System管辖的"解锁型"GameCondition：解锁(Grant)后恒成立，否则为false
    private static readonly GameCondition[] ManagedFlags =
    {
        GameCondition.UnlockBallGame,
    };

    protected override void RegisterConditionCheckers()
    {
        var conditionSystem = this.GetSystem<ConditionSystem>();
        foreach (var flag in ManagedFlags)
        {
            var f = flag; // 闭包捕获用局部变量，避免共享循环变量
            conditionSystem.RegisterChecker(f, _ => this.GetModel<LifestyleModel>().IsUnlocked(f));
        }
    }

    protected override void RegisterSystemDataHandlers()
    {
        var systemDataSystem = this.GetSystem<SystemDataSystem>();
        // 疲劳值：标量数据，忽略target。原在HealthModel/HealthSystem，已搬到这里
        systemDataSystem.RegisterSystemDataHandler(SystemDataType.Fatigue,
            (_, delta) => this.GetModel<LifestyleModel>().Fatigue.Value += delta);
        systemDataSystem.RegisterSystemDataProperty(SystemDataType.Fatigue,
            this.GetModel<LifestyleModel>().Fatigue);
    }

    // 解锁一项能力(对话完成等来源调用)。写进LifestyleModel并存档，之后对应GameCondition成立
    public void Grant(GameCondition c) => this.GetModel<LifestyleModel>().SetUnlocked(c, true);

    // param决定设成的值：空/非法 → 默认true(解锁)，显式"False" → 上锁。
    // 将来若grant语义按condition分化，这里可改成"granter登记表"(和ConditionSystem的checker对称)
    public void Grant(GameCondition c, string param)
    {
        bool value = true;
        if (!string.IsNullOrEmpty(param) && bool.TryParse(param, out var parsed)) value = parsed;
        this.GetModel<LifestyleModel>().SetUnlocked(c, value);
    }

    public bool IsUnlocked(GameCondition c) => this.GetModel<LifestyleModel>().IsUnlocked(c);
}
