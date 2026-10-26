using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

// 出行相关状态。逻辑(解锁/判定)在TravelSystem。
// 未来解锁travel相关Goal、城区/地点开放都挂在这里
public class TravelModel : DataModels
{
    public const string CanVisitDowntownKey = "TravelModel_CanVisitDowntown";

    // 是否可以去市中心(downtown)。玩家在library问过夜校后置true，供GameCondition.CanVisitDowntown判定
    public bool CanVisitDowntown;

    protected override void OnDataModelInit()
    {
        CanVisitDowntown = ES3.Load(CanVisitDowntownKey, false);
    }

    public override void Save()
    {
        ES3.Save(CanVisitDowntownKey, CanVisitDowntown);
    }
}
