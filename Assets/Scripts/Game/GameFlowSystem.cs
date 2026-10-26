using System;
using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using Unity.VisualScripting;
using UnityEngine;

public enum GameResult
{
    None,     // 游戏继续
    Victory,
    End
}

public class GameFlowSystem : AbstractSystem, IController
{ 
    public IArchitecture GetArchitecture() => Global.Interface;
    protected override void OnInit()
    {
        // LiveTill：玩家年龄是否达到param指定的岁数，如param="50"即"活到50岁"
        // 年龄 = 当前游戏年份 - 出生年(2000)。游戏进程类的条件归本System认领
        this.GetSystem<ConditionSystem>().RegisterChecker(GameCondition.LiveTill, param =>
        {
            int todayDateKey = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
                ? ES3.Load<int>(LoadingSystem.PlayerTodayDateKey)
                : LoadingSystem.DefaultStartDate;
            int age = GameDate.YearOf(todayDateKey) - LoadingSystem.PlayerBirthYear;
            return age >= int.Parse(param);
        });

        // AfterCertainMonths：距离开局过了param个月没有。如param="3"表示第3个月起满足
        this.GetSystem<ConditionSystem>().RegisterChecker(GameCondition.AfterCertainMonths, param =>
        {
            int todayDateKey = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
                ? ES3.Load<int>(LoadingSystem.PlayerTodayDateKey)
                : LoadingSystem.DefaultStartDate;

            int start = LoadingSystem.DefaultStartDate;
            int monthsPassed = (GameDate.YearOf(todayDateKey) - GameDate.YearOf(start)) * 12
                               + (GameDate.MonthOf(todayDateKey) - GameDate.MonthOf(start));

            return monthsPassed >= int.Parse(param);
        });

        // BackToSchool：玩家当前是否处于全日制学生状态（重返校园）。param无用
        this.GetSystem<ConditionSystem>().RegisterChecker(GameCondition.BackToSchool, _ =>
            this.GetModel<PlayerModel>().HasStatus(PlayerStatus.FullTimeStudent));
    }

    public void Start()
    {
        //游戏Flow开始的地方
        
        //创建角色 -> 初始化学业背景 -> 初始化schedule判定 -> 进入daily gameplay
        
        //每月daily gameplay后结算game result
    }
    
    // 月结算存档后被调用：按玩家当前选中的Goal的winCondition判定是否获胜
    // 失败(Defeat/End)类的结束条件还没设计，暂时只有"赢/继续"两种结果
    public GameResult CheckGameResult()
    {
        int goalId = this.GetModel<PlayerModel>().SelectedGoalId.Value;
        var goalCfg = TableManager.Instance.Tables.TbGoal.GetOrDefault(goalId);
        if (goalCfg == null)
        {
            Debug.LogWarning($"[CheckGameResult] 选中的Goal {goalId} 在TbGoal中不存在，跳过判定");
            return GameResult.None;
        }

        bool win = this.GetSystem<ConditionSystem>()
            .CheckAll(goalCfg.WinCondition, goalCfg.WinConditionParam, $"Goal {goalCfg.Id}({goalCfg.Name}) win");

        return win ? GameResult.Victory : GameResult.None;
    }
    
}
