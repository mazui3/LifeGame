using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

// 学历等级。开局玩家本科毕业(Undergraduate)。
// placeholder：目前是纯代码枚举。等真要做学历前置判定(GameCondition.AttachinDegree 的
// param: college/undergraduate/master/phd)时，可能挪成 Luban 枚举表、和配表对齐。
// 顺序即高低，数值越大学历越高，方便做"达到某学历"的比较。
public enum DegreeLevel
{
    College = 0,        // 专科
    Undergraduate = 1,  // 本科（开局默认）
    Master = 2,         // 硕士
    Phd = 3,            // 博士
}

// 学业相关状态。逻辑(学历变更/读书计时/解锁判定)在 SchoolSystem。
// placeholder：记学历、重返校园的读书时长、以及夜校解锁标记。
public class SchoolModel : DataModels
{
    public const string DegreeKey = "SchoolModel_Degree";
    public const string StudyMonthsKey = "SchoolModel_StudyMonths";
    public const string UnlockNightSchoolKey = "SchoolModel_UnlockNightSchool";

    // 玩家当前学历，默认本科。back to school 读完更高学历后由 SchoolSystem 提升。
    public DegreeLevel CurrentDegree = DegreeLevel.Undergraduate;

    // 累计重返校园(全日制学生)读书的月数。placeholder：读满多少月毕业/升学以后再定。
    public int StudyMonths;

    // 是否已解锁夜校(night school)。对应 GameCondition.UnlockNightSchool。
    // 这是记在学校模块下的一个参数(param)。玩家在 library 问过夜校后置 true。
    public bool UnlockNightSchool;

    protected override void OnDataModelInit()
    {
        CurrentDegree = (DegreeLevel)ES3.Load(DegreeKey, (int)DegreeLevel.Undergraduate);
        StudyMonths = ES3.Load(StudyMonthsKey, 0);
        UnlockNightSchool = ES3.Load(UnlockNightSchoolKey, false);
    }

    public override void Save()
    {
        ES3.Save(DegreeKey, (int)CurrentDegree);
        ES3.Save(StudyMonthsKey, StudyMonths);
        ES3.Save(UnlockNightSchoolKey, UnlockNightSchool);
    }
}
