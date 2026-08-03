using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

public class HealthModel : DataModels
{
    public const string FatigueKey = "HealthModel_Fatigue";
    public const string HealthKey = "HealthModel_Health";
    public const string CalorieKey = "HealthModel_Calorie";

    public BindableProperty<int> Fatigue = new BindableProperty<int>();
    public BindableProperty<int> HealthValue = new BindableProperty<int>();
    public BindableProperty<int> Calorie = new BindableProperty<int>(); //饥饿值

    protected override void OnDataModelInit()
    {
        Fatigue.Value = ES3.Load(FatigueKey, 0);
        HealthValue.Value = ES3.Load(HealthKey, 0);
        Calorie.Value = ES3.Load(CalorieKey, 0);
    }

    public override void Save()
    {
        ES3.Save(FatigueKey, Fatigue.Value);
        ES3.Save(HealthKey, HealthValue.Value);
        ES3.Save(CalorieKey, Calorie.Value);
    }
}
