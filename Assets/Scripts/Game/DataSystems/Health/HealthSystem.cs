using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

public class HealthSystem : DataSystems
{
    protected override void RegisterConditionCheckers()
    {
        var conditionSystem = this.GetSystem<ConditionSystem>();
        conditionSystem.RegisterChecker(GameCondition.HealthAbove,
            param => HealthAbove(param));
        conditionSystem.RegisterChecker(GameCondition.HealthBelow,
            param => HealthBelow(param));
    }

    protected override void RegisterSystemDataHandlers()
    {
        var systemDataSystem = this.GetSystem<SystemDataSystem>();
        // 三项都是标量数据，忽略target
        systemDataSystem.RegisterSystemDataHandler(SystemDataType.Health,
            (_, delta) => this.GetModel<HealthModel>().HealthValue.Value += delta);
        systemDataSystem.RegisterSystemDataHandler(SystemDataType.Fatigue,
            (_, delta) => this.GetModel<HealthModel>().Fatigue.Value += delta);
        systemDataSystem.RegisterSystemDataHandler(SystemDataType.Calorie,
            (_, delta) => this.GetModel<HealthModel>().Calorie.Value += delta);

        var healthModel = this.GetModel<HealthModel>();
        systemDataSystem.RegisterSystemDataProperty(SystemDataType.Health, healthModel.HealthValue);
        systemDataSystem.RegisterSystemDataProperty(SystemDataType.Fatigue, healthModel.Fatigue);
        systemDataSystem.RegisterSystemDataProperty(SystemDataType.Calorie, healthModel.Calorie);
    }

    //Schedule Condition functions
    private bool HealthAbove(string param)
    {
        return this.GetModel<HealthModel>().HealthValue.Value >= int.Parse(param);
    }
    
    private bool HealthBelow(string param)
    {
        return this.GetModel<HealthModel>().HealthValue.Value < int.Parse(param);
    }
}