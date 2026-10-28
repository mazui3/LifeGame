using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

// 工作模块：记玩家累计工作的月数，并对外给出"涨薪系数"。
// placeholder 阶段只做最基础的"每月结算在职就+1个月，满12个月算一年工龄 + 每年默认涨 0.5%"。
public class WorkSystem : DataSystems
{
    // 一年多少个月。满这个数算工作满一年。
    public const int MonthsPerYear = 12;

    // 默认年涨薪系数：每在职满一年，工资在上一年基础上涨 0.5%。
    // 写死在代码里当默认值。
    // 未来：玩家被 promote、或 position 变了，实际涨薪系数会不同——
    // 那时改成按职级/职位查表或由 WorkModel 存一个动态系数，这里先不写代码。
    public const float DefaultAnnualRaiseRate = 0.005f;

    // 当前生效的年涨薪系数。目前恒等于默认值；
    // 以后 promote/position 变化后在这里返回动态值（见上面注释）。
    public float CurrentAnnualRaiseRate => DefaultAnnualRaiseRate;

    // 累计工作的月数。
    public int WorkedMonths => this.GetModel<WorkModel>().WorkedMonths;

    // 已工作的完整年数(满12个月算一年)，也就是工资涨过几次。
    public int YearsWorked => WorkedMonths / MonthsPerYear;

    // 工资相对基准日薪的累计涨幅倍数：(1 + 系数)^工龄。
    // MoneySystem 算日薪时乘上它。只按完整年数涨，未满一年的零头不涨。
    public float SalaryMultiplier => Mathf.Pow(1f + CurrentAnnualRaiseRate, YearsWorked);

    // 月结算入口：每次 monthly summary 结算时调用一次。
    // 玩家当前还是在职(Employed)状态就把工作月数 +1，满12个月自然进位成多一年工龄。
    public void AccumulateWorkMonth()
    {
        if (!this.GetModel<PlayerModel>().HasStatus(PlayerStatus.Employed)) return;

        var model = this.GetModel<WorkModel>();
        model.WorkedMonths += 1;
        model.Save();
    }
}
