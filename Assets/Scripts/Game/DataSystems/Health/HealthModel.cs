using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

public class HealthModel : DataModels
{
    public const string HealthKey = "HealthModel_Health";

    // Fatigue(疲劳值)已搬到LifestyleModel
    public BindableProperty<int> HealthValue = new BindableProperty<int>();

    protected override void OnDataModelInit()
    {
        HealthValue.Value = ES3.Load(HealthKey, 0);
    }

    public override void Save()
    {
        ES3.Save(HealthKey, HealthValue.Value);
    }
}
