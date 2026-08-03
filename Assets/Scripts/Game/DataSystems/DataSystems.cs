using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

public abstract class DataSystems : AbstractSystem
{
    protected override void OnInit()
    {
        RegisterConditionCheckers();
        RegisterSystemDataHandlers();
        OnDataSystemInit();
    }

    // 把本System管辖的GameCondition检查器注册给ConditionSystem
    // (Schedule前提/Event出现前提/Event成败判定共用同一套，注册一次三处生效)
    protected virtual void RegisterConditionCheckers() { }

    // 把本System管辖的SystemDataType数值处理器注册给SystemDataSystem（Event结算的cost/earn/damage走这里）
    protected virtual void RegisterSystemDataHandlers() { }

    protected virtual void OnDataSystemInit() { }
}
