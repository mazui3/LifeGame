using cfg.Data;
using QFramework;
using UnityEngine;

// Event本体的结算：触发后付cost，按SuccessRate roll成败，成功付earn、失败付damage
// Schedule月结算、将来的地图探索等所有"触发了一个Event"的来源都走这里——
// 谁触发、按什么概率触发是各来源自己的规则，本System只管"触发之后发生什么"
public class GameEventSystem : AbstractSystem
{
    protected override void OnInit() { }

    // 立即结算一个Event：roll成败并马上应用数值。地图探索等"即时反馈"的场景用这个
    // dateKey留空表示"就是今天"
    public bool ResolveEvent(EventConfig eventCfg, int dateKey = 0)
    {
        bool success = RollEventSuccess(eventCfg, dateKey);
        ApplyEventOutcome(eventCfg, triggered: 1, succeeded: success ? 1 : 0);
        return success;
    }

    // 只掷骰子，不改任何数值。月结算先用它把整月结果算出来，
    // 数值留给UIEventAnimPanel边播边应用，玩家才能看到钱一周周涨上去
    // 成功的定义：先通过SuccessCondition（不满足直接失败，不roll），再过SuccessRate的概率roll
    // dateKey = 事件发生在哪一天(yyyyMMdd)，天气这类逐日变化的条件要靠它判定
    public bool RollEventSuccess(EventConfig eventCfg, int dateKey = 0)
    {
        return this.GetSystem<ConditionSystem>()
                   .CheckAll(eventCfg.SuccessCondition, eventCfg.SuccessConditionParam,
                       $"Event {eventCfg.Id}({eventCfg.Name}) success-condition", dateKey)
               && Random.value <= eventCfg.SuccessRate;
    }

    // 按次数应用结算结果：触发几次付几份cost，成功几次付几份earn，其余次数付damage
    public void ApplyEventOutcome(EventConfig eventCfg, int triggered, int succeeded)
    {
        if (triggered <= 0) return;

        var systemData = this.GetSystem<SystemDataSystem>();
        string context = $"Event {eventCfg.Id}({eventCfg.Name})";

        for (int i = 0; i < triggered; i++)
        {
            systemData.ApplySystemData(eventCfg.Cost, $"{context} cost");
        }
        for (int i = 0; i < succeeded; i++)
        {
            systemData.ApplySystemData(eventCfg.Earn, $"{context} earn");
        }
        for (int i = 0; i < triggered - succeeded; i++)
        {
            systemData.ApplySystemData(eventCfg.Damage, $"{context} damage");
        }
    }
}
