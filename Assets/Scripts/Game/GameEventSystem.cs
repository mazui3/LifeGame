using cfg.Data;
using QFramework;
using UnityEngine;

// Event本体的结算：触发后付cost，按SuccessRate roll成败，成功付earn、失败付damage
// Schedule月结算、将来的地图探索等所有"触发了一个Event"的来源都走这里——
// 谁触发、按什么概率触发是各来源自己的规则，本System只管"触发之后发生什么"
public class GameEventSystem : AbstractSystem
{
    protected override void OnInit() { }

    // 返回该Event是否成功。数值变化通过SystemDataSystem立即生效
    // 成功的定义：先通过SuccessCondition（不满足直接失败，不roll），再过SuccessRate的概率roll
    public bool ResolveEvent(EventConfig eventCfg)
    {
        var systemData = this.GetSystem<SystemDataSystem>();
        string context = $"Event {eventCfg.Id}({eventCfg.Name})";

        systemData.ApplySystemData(eventCfg.Cost, $"{context} cost");

        bool success = this.GetSystem<ConditionSystem>()
                           .CheckAll(eventCfg.SuccessCondition, eventCfg.SuccessConditionParam, $"{context} success-condition")
                       && Random.value <= eventCfg.SuccessRate;

        systemData.ApplySystemData(
            success ? eventCfg.Earn : eventCfg.Damage,
            success ? $"{context} earn" : $"{context} damage");

        return success;
    }
}
