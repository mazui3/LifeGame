using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

// 彩票：每月可买一张(20)，买完当月不再出现购买选项；进入下个月后可在grocery对奖。
// 现金收支统一走SystemDataSystem.Apply(和医院看病/还贷同一条路)
public class LotterySystem : DataSystems
{
    public const int TicketPrice = 20;

    protected override void RegisterConditionCheckers()
    {
        var conditionSystem = this.GetSystem<ConditionSystem>();
        conditionSystem.RegisterChecker(GameCondition.UnlockLottery,
            _ => this.GetModel<LotteryModel>().Unlocked);
    }

    // 解锁彩票(解锁入口做好后调用)。之后GameCondition.UnlockLottery成立、grocery出现购买选项
    public void Unlock()
    {
        var model = this.GetModel<LotteryModel>();
        if (model.Unlocked) return;
        model.Unlocked = true;
        model.Save();
    }

    public bool IsUnlocked => this.GetModel<LotteryModel>().Unlocked;

    // 当前游戏月份 yyyyMM（PlayerModel.Today是yyyyMMdd）
    private int CurrentMonthKey => this.GetModel<PlayerModel>().Today.Value / 100;

    // 现在是否能买：已解锁 且 手上没有未处理的彩票(一月一张、买完不再出现购买选项)。
    // 现金够不够留给BuyTicket判，买不起时选项照出、点了再提示(和医院看病一致)
    public bool CanBuy => IsUnlocked && this.GetModel<LotteryModel>().PurchasedMonth == 0;

    // 是否有可对奖的彩票：持有一张、且购买月已过去(进入了更晚的月份)
    public bool CanCheck
    {
        get
        {
            int purchased = this.GetModel<LotteryModel>().PurchasedMonth;
            return purchased != 0 && purchased < CurrentMonthKey;
        }
    }

    // 买一张本月彩票：扣TicketPrice现金并记下购买月份，返回true。
    // 已持票或现金不足则不买、返回false(ink据此提示钱不够)
    public bool BuyTicket()
    {
        var model = this.GetModel<LotteryModel>();
        if (model.PurchasedMonth != 0) return false; // 已有未处理彩票

        if (this.GetModel<MoneyModel>().CashAmount.Value < TicketPrice) return false;

        this.GetSystem<SystemDataSystem>().Apply(SystemDataType.Cash, -TicketPrice);
        model.PurchasedMonth = CurrentMonthKey;
        model.Save();
        return true;
    }

    // 对奖并消耗当前彩票：返回中奖金额(0=未中奖)。现在恒为0(未中奖)。
    // 没有可对的彩票也返回0。中奖金额>0时把奖金Apply给Cash
    public int CheckTicket()
    {
        var model = this.GetModel<LotteryModel>();
        if (model.PurchasedMonth == 0) return 0; // 没有可对的彩票

        int prize = DrawPrize();

        model.PurchasedMonth = 0; // 彩票消耗(之后本月又可买)
        model.Save();

        if (prize > 0) this.GetSystem<SystemDataSystem>().Apply(SystemDataType.Cash, prize);
        return prize;
    }

    // 抽奖结果：当前一律未中奖(0)。TODO 以后在这里接概率/奖级配表(Luban)
    private int DrawPrize() => 0;
}
