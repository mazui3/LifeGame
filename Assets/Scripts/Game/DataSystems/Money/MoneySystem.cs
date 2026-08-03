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
        systemDataSystem.RegisterSystemDataGetter(SystemDataType.Cash,
            () => this.GetModel<MoneyModel>().CashAmount.Value);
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
