using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

// 学校模块：玩家学历、重返校园读书时长、以及 school 相关的 GameCondition 判定都归这里。
// placeholder：很多内容(毕业/升学门槛、学历前置事件)还没做，先把状态和判定入口占住。
public class SchoolSystem : DataSystems
{
    protected override void RegisterConditionCheckers()
    {
        var conditionSystem = this.GetSystem<ConditionSystem>();

        // BackToSchool：玩家当前是否处于全日制学生状态(重返校园)。param无用。
        // 原来注册在 GameFlowSystem，这里是 school 模块，把它收拢过来。
        conditionSystem.RegisterChecker(GameCondition.BackToSchool,
            _ => this.GetModel<PlayerModel>().HasStatus(PlayerStatus.FullTimeStudent));

        // UnlockNightSchool：是否已解锁夜校。读 SchoolModel 的标记。
        conditionSystem.RegisterChecker(GameCondition.UnlockNightSchool,
            _ => this.GetModel<SchoolModel>().UnlockNightSchool);

        // AttachinDegree：玩家学历是否达到 param 指定的等级(college/undergraduate/master/phd)。
        conditionSystem.RegisterChecker(GameCondition.AttachinDegree,
            param => HasDegreeAtLeast(param));

        // TODO: DegreeAttain(前置专业需求) 也属于学业范畴，等专业/学历门槛设计好后在这里注册。
    }

    // 当前学历是否 >= param 指定的等级。param 解析失败则判负并告警。
    private bool HasDegreeAtLeast(string param)
    {
        if (!TryParseDegree(param, out var required))
        {
            Debug.LogWarning($"[School] AttachinDegree 的 param 无法识别为学历: \"{param}\"");
            return false;
        }
        return this.GetModel<SchoolModel>().CurrentDegree >= required;
    }

    // 把配表里的字符串(大小写不敏感)转成 DegreeLevel。"undergradate" 这个历史拼写也认。
    private bool TryParseDegree(string param, out DegreeLevel degree)
    {
        degree = DegreeLevel.Undergraduate;
        if (string.IsNullOrEmpty(param)) return false;

        switch (param.Trim().ToLowerInvariant())
        {
            case "college": degree = DegreeLevel.College; return true;
            case "undergraduate":
            case "undergradate": degree = DegreeLevel.Undergraduate; return true;
            case "master": degree = DegreeLevel.Master; return true;
            case "phd": degree = DegreeLevel.Phd; return true;
            default: return false;
        }
    }

    // ---- 对外接口(placeholder) ----

    public DegreeLevel CurrentDegree => this.GetModel<SchoolModel>().CurrentDegree;

    // 解锁夜校：玩家在 library 问过夜校后调用(和 TravelSystem.UnlockDowntown 同一条路)。
    // 置 SchoolModel.UnlockNightSchool 并存档，之后 GameCondition.UnlockNightSchool 恒成立。
    public void UnlockNightSchool()
    {
        var model = this.GetModel<SchoolModel>();
        if (model.UnlockNightSchool) return;
        model.UnlockNightSchool = true;
        model.Save();
    }

    // 读书计时(placeholder)：玩家在全日制学生状态时，月结算每过一个月累加一次。
    // 以后读满多少月 -> 毕业/升学、提升 CurrentDegree，在这里实现。
    public void AccumulateStudyMonth()
    {
        if (!this.GetModel<PlayerModel>().HasStatus(PlayerStatus.FullTimeStudent)) return;

        var model = this.GetModel<SchoolModel>();
        model.StudyMonths += 1;
        model.Save();
    }
}
