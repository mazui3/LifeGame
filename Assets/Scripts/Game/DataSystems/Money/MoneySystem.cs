using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using UnityEngine;
using QFramework;

public class MoneySystem : DataSystems
{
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
        // TODO 占位：银行的"开通投资"功能做好后，这里改读真实的开通状态(建议存MoneyModel)
        conditionSystem.RegisterChecker(GameCondition.UnlockInvestment,
            _ => true);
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
            () => GetMajorConfig()?.TuitionDebt ?? 0);
    }

    private int CalculateSalary()
    {
        var major = GetMajorConfig();
        if (major == null) return 0;

        // TODO RaiseRate & RaiseCount
        int RaiseRate = 1, RaiseCount = 1;
        
        var money = this.GetModel<MoneyModel>();
        return Mathf.RoundToInt(major.DailySalary * Mathf.Pow(1 + RaiseRate, RaiseCount));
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
