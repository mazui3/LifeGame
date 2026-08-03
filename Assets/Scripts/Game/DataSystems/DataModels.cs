using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

public abstract class DataModels : AbstractModel
{
    protected override void OnInit()
    {
        OnDataModelInit();
    }

    public abstract void Save();
    
    protected virtual void OnDataModelInit() { }
}
