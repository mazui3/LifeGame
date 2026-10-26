using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

// 出行：目前管"是否可去市中心"。玩家在library问过夜校(library_study)后解锁。
// 未来travel相关Goal的前置判定也归这里
public class TravelSystem : DataSystems
{
    protected override void RegisterConditionCheckers()
    {
        var conditionSystem = this.GetSystem<ConditionSystem>();
        conditionSystem.RegisterChecker(GameCondition.CanVisitDowntown,
            _ => this.GetModel<TravelModel>().CanVisitDowntown);
    }

    // 解锁去市中心：library_study走完后由ink调用，置TravelModel.CanVisitDowntown并存档。
    // 之后GameCondition.CanVisitDowntown恒成立
    public void UnlockDowntown()
    {
        var model = this.GetModel<TravelModel>();
        if (model.CanVisitDowntown) return;
        model.CanVisitDowntown = true;
        model.Save();
    }

    public bool CanVisitDowntown => this.GetModel<TravelModel>().CanVisitDowntown;
}
