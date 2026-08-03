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
        RegisterModel(new PlayerModel());
        
        RegisterSystem(new ScheduleSystem());
        RegisterModel(new ScheduleModel());

        RegisterSystem(new SystemDataSystem());
        RegisterSystem(new ConditionSystem());
        RegisterSystem(new GameEventSystem());
        
        RegisterSystem(new HealthSystem());
        RegisterModel(new HealthModel());
        
        RegisterSystem(new MoneySystem());
        RegisterModel(new MoneyModel());

        RegisterSystem(new RelationshipSystem());
        RegisterModel(new RelationshipModel());

        RegisterSystem(new KnowledgeSystem());
        RegisterModel(new KnowledgeModel());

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