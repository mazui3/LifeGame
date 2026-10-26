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
        // Health是标量数据，忽略target。Fatigue已搬到LifestyleModel/LifestyleSystem注册
        systemDataSystem.RegisterSystemDataHandler(SystemDataType.Health,
            (_, delta) => this.GetModel<HealthModel>().HealthValue.Value += delta);

        var healthModel = this.GetModel<HealthModel>();
        systemDataSystem.RegisterSystemDataProperty(SystemDataType.Health, healthModel.HealthValue);
    }

    // 医院看病(hospital_sick路线)：够80现金→扣80、回100 Health、减100 Fatigue，返回true；
    // 不够→医院"特殊帮助"回50 Health、减50 Fatigue、不扣钱，返回false(ink据此提示钱不够配药)
    public bool TreatSickness()
    {
        const int cost = 80;
        var systemData = this.GetSystem<SystemDataSystem>();
        bool canAfford = this.GetModel<MoneyModel>().CashAmount.Value >= cost;

        if (canAfford)
        {
            systemData.Apply(SystemDataType.Cash, -cost);
            systemData.Apply(SystemDataType.Health, 100);
            systemData.Apply(SystemDataType.Fatigue, -100);
        }
        else
        {
            systemData.Apply(SystemDataType.Health, 50);
            systemData.Apply(SystemDataType.Fatigue, -50);
        }
        return canAfford;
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