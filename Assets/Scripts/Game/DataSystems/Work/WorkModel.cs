using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

// 工作履历相关状态。逻辑(年限累计/涨薪系数)在 WorkSystem。
// 目前是 placeholder：只记玩家累计工作的月数，供 MoneySystem 算工资涨幅用。
// 未来 promote / position 变化、职级、绩效等都挂在这里。
public class WorkModel : DataModels
{
    public const string WorkedMonthsKey = "WorkModel_WorkedMonths";

    // 累计已工作的月数。游戏按月结算，每次月结算在职就 +1。
    // 满12个月算工作满一年，工龄 = WorkedMonths / 12（见 WorkSystem.YearsWorked）。
    // 开局玩家刚毕业上班，按0算。
    public int WorkedMonths;

    protected override void OnDataModelInit()
    {
        WorkedMonths = ES3.Load(WorkedMonthsKey, 0);
    }

    public override void Save()
    {
        ES3.Save(WorkedMonthsKey, WorkedMonths);
    }
}
