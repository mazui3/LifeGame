using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

public class Global : Architecture<Global>
{
    public static bool IsAlive;
    
    protected override void Init()
    {
        AudioKit.PlaySoundMode = AudioKit.PlaySoundModes.IgnoreSameSoundInSoundFrames;
        RegisterSystem(new GameFlowSystem());
        RegisterSystem(new LoadingSystem());
        RegisterSystem(new PlayFabSyncSystem());
        RegisterModel(new PlayerModel());
        
        RegisterSystem(new ScheduleSystem());
        RegisterModel(new ScheduleModel());

        RegisterSystem(new SystemDataSystem());
        RegisterSystem(new ConditionSystem());
        RegisterSystem(new SearchStatsSystem());
        RegisterSystem(new ScreenTransitionSystem());
        RegisterSystem(new MapSystem());

        RegisterSystem(new PlotSystem());
        RegisterModel(new PlotModel());

        RegisterSystem(new DialogSystem());
        RegisterSystem(new ScriptedDialogSystem());
        RegisterSystem(new DialogCameraSystem());
        RegisterSystem(new GameEventSystem());
        
        RegisterSystem(new HealthSystem());
        RegisterModel(new HealthModel());
        
        RegisterSystem(new MoneySystem());
        RegisterModel(new MoneyModel());

        RegisterSystem(new LotterySystem());
        RegisterModel(new LotteryModel());

        RegisterSystem(new TravelSystem());
        RegisterModel(new TravelModel());

        RegisterSystem(new LifestyleSystem());
        RegisterModel(new LifestyleModel());

        RegisterSystem(new RelationshipSystem());
        RegisterModel(new RelationshipModel());

        RegisterSystem(new KnowledgeSystem());
        RegisterModel(new KnowledgeModel());

        RegisterSystem(new WorkSystem());
        RegisterModel(new WorkModel());

        RegisterSystem(new SchoolSystem());
        RegisterModel(new SchoolModel());

        RegisterModel(new SystemDataModel());
        // Command
        IsAlive = true;
    }
    
    protected override void OnDeinit()
    {
        IsAlive = false;
    }
    
}

public class RestartGameCommand : AbstractCommand
{
    private readonly int level;
    
    public RestartGameCommand(int targetLevel)
    {
        level = targetLevel;
    }

    protected override void OnExecute()
    {
        // this.GetSystem<GamePlaySystem>().StartLevel(1);
        // this.GetSystem<GamePlaySystem>().ChangeState(GamePlayType.Reset);
    }
}