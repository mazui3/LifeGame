using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using UnityEngine;
using QFramework;

public class MoneySystem : DataSystems
{
    // 银行"还贷"是否已解锁：玩家在bank里问过一次loan后隐形解锁(本会话内有效)，
    // 之后再进bank就会多出"Pay the loan"选项。供ink的markLoanUnlocked()/loanUnlocked变量用
    private bool unlockLoan = false;
    public bool IsLoanUnlocked => unlockLoan;
    public void MarkLoanUnlocked() => unlockLoan = true;

    // 当前待还学贷：付清后恒为0，否则取专业config的TuitionDebt
    public int CurrentSchoolDebt =>
        this.GetModel<MoneyModel>().LoanPaid ? 0 : (GetMajorConfig()?.TuitionDebt ?? 0);

    // 开通银行投资账户：玩家在bank走完bank_invest后调用，置MoneyModel.UnlockInvestment并存档。
    // 之后GameCondition.UnlockInvestment恒成立
    public void UnlockInvestmentAccount()
    {
        var model = this.GetModel<MoneyModel>();
        if (model.UnlockInvestment) return;
        model.UnlockInvestment = true;
        model.Save();
    }

    // 一次性付清学贷：从现金里扣掉全额学贷并标记LoanPaid(之后schoolDebt恒为0)。
    // 现金不足或已付清则不动账、返回false，由调用方(ink)提示玩家
    public bool PayOffLoan()
    {
        var model = this.GetModel<MoneyModel>();
        if (model.LoanPaid) return false;

        int debt = GetMajorConfig()?.TuitionDebt ?? 0;
        if (model.CashAmount.Value < debt) return false;

        // 现金走SystemDataSystem统一入口(和医院看病扣钱同一条路)；LoanPaid是MoneyModel私有标记，直接改
        this.GetSystem<SystemDataSystem>().Apply(SystemDataType.Cash, -debt);
        model.LoanPaid = true;
        model.Save();
        return true;
    }

    protected override void RegisterConditionCheckers()
    {
        var conditionSystem = this.GetSystem<ConditionSystem>();
        conditionSystem.RegisterChecker(GameCondition.CashAbove,
            param => CashAbove(param));
        conditionSystem.RegisterChecker(GameCondition.CashBelow,
            param => CashBelow(param));
        conditionSystem.RegisterChecker(GameCondition.WealthAbove,
            param => WealthAbove(param));
        conditionSystem.RegisterChecker(GameCondition.WealthBelow,
            param => WealthBelow(param));
        conditionSystem.RegisterChecker(GameCondition.UnlockInvestment,
            _ => this.GetModel<MoneyModel>().UnlockInvestment);
        // UnlockLottery的checker已移到LotterySystem(彩票的关心事和其状态放一处)
    }

    protected override void RegisterSystemDataHandlers()
    {
        var systemDataSystem = this.GetSystem<SystemDataSystem>();
        // Cash是标量数据，忽略target
        systemDataSystem.RegisterSystemDataHandler(SystemDataType.Cash,
            (_, delta) => this.GetModel<MoneyModel>().CashAmount.Value += delta);
        systemDataSystem.RegisterSystemDataProperty(SystemDataType.Cash,
            this.GetModel<MoneyModel>().CashAmount);

        // 钱相关的内置变量：都取决于玩家创角时选的专业
        systemDataSystem.RegisterVariable(BuiltInVariable.DailySalary,
            () => CalculateSalary());
        systemDataSystem.RegisterVariable(BuiltInVariable.TuitionDebt,
            () => CurrentSchoolDebt);

        // 全职炒股(event16 Investment)的得失：按"当前现金的百分比"算，故做成变量在结算时实时取。
        // 月结算是一笔笔应用的(GameEventSystem.ApplyEventOutcome)，每笔都重读当前现金 => 天然复利。
        // 亏损必须返回负数：ApplySystemData 是"加 delta"，正数会变成加钱。
        systemDataSystem.RegisterVariable(BuiltInVariable.CashWinningPercentage,
            () =>  Mathf.RoundToInt(this.GetModel<MoneyModel>().CashAmount.Value * StockWinPct));
        systemDataSystem.RegisterVariable(BuiltInVariable.CashLosingPercentage,
            () => -Mathf.RoundToInt(this.GetModel<MoneyModel>().CashAmount.Value * StockLosePct));
    }

    // 炒股单笔得失比例(占当前现金)。p=0.75成功 => 期望为正、几何增长也为正，但方差大、大起大落。
    // 想更快达成100M现金目标就调高 StockWinPct；想更稳就缩小两者差距。
    private const float StockWinPct = 0.30f;   // 成功：+30% 当前现金
    private const float StockLosePct = 0.50f;  // 失败：-50% 当前现金

    private int CalculateSalary()
    {
        var major = GetMajorConfig();
        if (major == null) return 0;

        // 基准日薪(专业决定) × 工龄涨薪倍数。涨薪系数/工龄都归 WorkSystem 管：
        // 默认每在职满一年涨0.5%，倍数 = (1+系数)^工龄
        float raiseMultiplier = this.GetSystem<WorkSystem>().SalaryMultiplier;
        return Mathf.RoundToInt(major.DailySalary * raiseMultiplier);
    }

    private cfg.Data.MajorConfig GetMajorConfig()
    {
        int majorId = this.GetModel<PlayerModel>().MajorId.Value;
        var cfg = TableManager.Instance.Tables.TbMajor.GetOrDefault(majorId);
        if (cfg == null) Debug.LogWarning($"[Money] TbMajor里找不到专业 {majorId}，相关变量按0算");
        return cfg;
    }

    protected override void OnDataSystemInit()
    {
        
    }
    
    //Schedule Condition functions
    private bool CashAbove(string param)
    {
        return this.GetModel<MoneyModel>().CashAmount.Value >= int.Parse(param);
    }
    
    private bool CashBelow(string param)
    {
        return this.GetModel<MoneyModel>().CashAmount.Value < int.Parse(param);
    }

    // Wealth = 现金+股票+基金+房产的总资产，见MoneyModel.TotalWealth
    private bool WealthAbove(string param)
    {
        return this.GetModel<MoneyModel>().TotalWealth >= int.Parse(param);
    }

    private bool WealthBelow(string param)
    {
        return this.GetModel<MoneyModel>().TotalWealth < int.Parse(param);
    }
}
