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

    // Register the GameCondition checker managed by this System with the ConditionSystem
    // Also used for schedule prerequisites, event trigger conditions, and event outcome evaluation
    // eg. GameCondition.BackToSchool; GameCondition.CashBelow
    protected virtual void RegisterConditionCheckers() { }

    // Register the SystemDataType value processors managed by this System with SystemDataSystem
    // For costs, earnings, and damage processed during event resolution
    protected virtual void RegisterSystemDataHandlers() { }

    protected virtual void OnDataSystemInit() { }
}
