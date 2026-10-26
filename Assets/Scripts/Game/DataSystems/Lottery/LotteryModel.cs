using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

// 彩票状态：是否解锁 + 当前持有彩票的购买月份。逻辑(买/对奖/月度资格)在LotterySystem
public class LotteryModel : DataModels
{
    public const string UnlockedKey = "LotteryModel_Unlocked";
    public const string PurchasedMonthKey = "LotteryModel_PurchasedMonth";

    // 彩票功能是否已解锁，供GameCondition.UnlockLottery判定(解锁入口做好后置true，见LotterySystem.Unlock)
    public bool Unlocked;

    // 当前持有彩票的购买月份(yyyyMM)，0=手上没有未处理的彩票。
    // 买在哪个月就记哪个月，进入更晚的月份即可在grocery对奖
    public int PurchasedMonth;

    protected override void OnDataModelInit()
    {
        Unlocked = ES3.Load(UnlockedKey, false);
        PurchasedMonth = ES3.Load(PurchasedMonthKey, 0);
    }

    public override void Save()
    {
        ES3.Save(UnlockedKey, Unlocked);
        ES3.Save(PurchasedMonthKey, PurchasedMonth);
    }
}
