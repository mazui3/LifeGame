using System.Collections;
using System.Collections.Generic;
using System.Linq;
using cfg.Enum;
using PlayFab;
using PlayFab.ClientModels;
using QFramework;
using QFramework.Example;
using UnityEngine;

// 这一轮加载是为了什么。注意：切换地图不走这里——那是MapSystem的职责，
// 它自己加载地图prefab并用圆形遮罩过场，不需要走登录/拉存档这套流程
public enum LoadingType
{
    Init,   // 游戏刚启动
    Date,   // 跨天/跨月，需要重新处理日期
    Default
}
	
public enum LoadingSteps
{
    Idle,
    CallingPlayFab,
    DownloadData,
    ProcessDate,
    LoadAsset,
    End
}

public class LoadingSystem : AbstractSystem, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    public FSM<LoadingSteps> mFSM = new FSM<LoadingSteps>();

    // 本地存档中 keyword / category 统计字典的 ES3 key
    public const string SearchKeywordDictKey = "SearchKeywordDict";
    public const string SearchCategoryDictKey = "SearchCategoryDict";

    // 本地存档中玩家当前游戏日期（yyyyMMdd，与Weather表的dateToRead同格式）的 ES3 key
    // 注：key换过名字，旧存档里"PlayerTodayDate"存的是unix时间戳，格式不同，不再读取
    public const string PlayerTodayDateKey = "PlayerTodayDate_yyyyMMdd";
    // 首次进入游戏、存档中没有日期记录时，默认从 2025-01-01 开始
    public const int DefaultStartDate = 20250101;
    // 玩家出生年：2025年开局时25岁。年龄 = 当前游戏年份 - PlayerBirthYear
    public const int PlayerBirthYear = 2000;

    private LoadingType _loadingType = LoadingType.Default;
    public LoadingType LoadingType => _loadingType;
    
    protected override void OnInit()
    {
        SetUpFsm();
        
        ActionKit.OnUpdate.Register(() => 
        {
            // 只要 System 存在，就每帧驱动一次状态机
            mFSM.Update(); 
        });
    }

    public void ChangeState(LoadingSteps newState)
    {
        mFSM.ChangeState(newState);
    }

    // 与PlayFab同步完（成功或失败）之后该去哪一步：
    // 只有 Init / Date 需要处理日期逻辑，其他情况直接去加载资源
    private void GoToStateAfterSync(FSM<LoadingSteps> fsm)
    {
        fsm.ChangeState(_loadingType == LoadingType.Init || _loadingType == LoadingType.Date
            ? LoadingSteps.ProcessDate
            : LoadingSteps.LoadAsset);
    }
    
    private void SetUpFsm()
    {
        mFSM.AddState(LoadingSteps.Idle, new StateIdle(mFSM, this));
        mFSM.AddState(LoadingSteps.CallingPlayFab, new StateCallingPlayFab(mFSM, this));
        mFSM.AddState(LoadingSteps.DownloadData, new StateDownloadData(mFSM, this));
        mFSM.AddState(LoadingSteps.ProcessDate, new StateProcessDate(mFSM, this));
        mFSM.AddState(LoadingSteps.LoadAsset, new StateLoadAsset(mFSM, this));
        mFSM.AddState(LoadingSteps.End, new StateEnd(mFSM, this));
        mFSM.StartState(LoadingSteps.Idle);
    }
    
    private class StateIdle : AbstractState<LoadingSteps, LoadingSystem>
    {
        public StateIdle(FSM<LoadingSteps> fsm, LoadingSystem target) : base(fsm, target)
        {
        }
        
        protected override void OnEnter()
        {
            base.OnEnter();
            Debug.Log("Idle State");

            // 确保本地存档中存在 keyword / category 字典，
            // 这样即使没有网络、无法读取 PlayFab，也有本地数据可用
            if (!ES3.KeyExists(LoadingSystem.SearchKeywordDictKey))
            {
                ES3.Save(LoadingSystem.SearchKeywordDictKey, new Dictionary<string, int>());
            }

            if (!ES3.KeyExists(LoadingSystem.SearchCategoryDictKey))
            {
                ES3.Save(LoadingSystem.SearchCategoryDictKey, new Dictionary<string, int>());
            }
        }

        protected override void OnExit()
        {
            base.OnExit();
        }
    }
    
    private class StateCallingPlayFab : AbstractState<LoadingSteps, LoadingSystem>
    {
        public StateCallingPlayFab(FSM<LoadingSteps> fsm, LoadingSystem target) : base(fsm, target)
        {
        }

        protected override void OnEnter()
        {
            base.OnEnter();
            Debug.Log("CallingPlayFab State");

            mOwner.GetSystem<PlayFabSyncSystem>().Login(
                onSuccess: () => mFSM.ChangeState(LoadingSteps.DownloadData),
                // 连不上PlayFab就跳过下载，直接用本地 ES3 数据继续加载
                onFailure: _ => mOwner.GoToStateAfterSync(mFSM));
        }
    }
    
    private class StateDownloadData : AbstractState<LoadingSteps, LoadingSystem>
    {
        public StateDownloadData(FSM<LoadingSteps> fsm, LoadingSystem target) : base(fsm, target)
        {
        }

        protected override void OnEnter()
        {
            Debug.Log("DownloadData State");

            var searchStats = mOwner.GetSystem<SearchStatsSystem>();
            mOwner.GetSystem<PlayFabSyncSystem>().DownloadUserData(
                onSuccess: data =>
                {
                    // 解析、覆盖本地ES3、刷新月度快照都收在SearchStatsSystem里
                    searchStats.ApplyDownloadedData(data);
                    GoToNextState();
                },
                // 下载失败就用本地 ES3 数据继续，流程照走；快照也用本地垫一份
                onFailure: _ =>
                {
                    searchStats.RefreshSnapshot();
                    GoToNextState();
                });
        }

        private void GoToNextState() => mOwner.GoToStateAfterSync(mFSM);
    }
    
    // 仅在 LoadingType.Init（游戏刚进入）时会经过此状态，用于处理跨天/日期相关逻辑
    private class StateProcessDate : AbstractState<LoadingSteps, LoadingSystem>
    {
        public StateProcessDate(FSM<LoadingSteps> fsm, LoadingSystem target) : base(fsm, target)
        {
        }

        protected override void OnEnter()
        {
            Debug.Log("ProcessDate State");

            // 从 ES3 中读取玩家当前游戏日期(yyyyMMdd)，没有存档记录则从默认起始日期开始
            int todayDate = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
                ? ES3.Load<int>(LoadingSystem.PlayerTodayDateKey)
                : LoadingSystem.DefaultStartDate;

            if (!ES3.KeyExists(LoadingSystem.PlayerTodayDateKey))
            {
                ES3.Save(LoadingSystem.PlayerTodayDateKey, todayDate);
            }

            // 直接按dateToRead查表，两边都是yyyyMMdd，不需要任何换算
            var todaysWeatherData = TableManager.Instance.Tables.TbWeather.DataList
                .FirstOrDefault(data => data.DateToRead == todayDate);

            if (todaysWeatherData != null)
            {
                var playerModel = mOwner.GetModel<PlayerModel>();
                playerModel.Today.Value = todayDate;
                playerModel.TodaysWeatherData.Value = todaysWeatherData;
            }
            else
            {
                Debug.LogWarning($"[ProcessDate] 未在 Weather 表中找到日期 {todayDate} 对应的数据");
            }

            // 当月的预设日程（工作日上班等）在这里补齐，幂等，重进游戏不会重复填
            mOwner.GetSystem<ScheduleSystem>()
                .EnsureDefaultSchedules(GameDate.YearOf(todayDate), GameDate.MonthOf(todayDate));

            mFSM.ChangeState(LoadingSteps.LoadAsset);
        }
    }

    private class StateLoadAsset : AbstractState<LoadingSteps, LoadingSystem>
    {
        public StateLoadAsset(FSM<LoadingSteps> fsm, LoadingSystem target) : base(fsm, target)
        {
        }

        protected override void OnEnter()
        {
            Debug.Log("LoadAsset State");

            // 目前没有需要在开机流程里预加载的资源，直接过。
            // 预留给以后要提前加载的东西（比如常驻音效、图集）——
            // 地图资源不在此列，那是MapSystem在切图时自己加载的
            mFSM.ChangeState(LoadingSteps.End);
        }
    }
    
    private class StateEnd : AbstractState<LoadingSteps, LoadingSystem>
    {
        public StateEnd(FSM<LoadingSteps> fsm, LoadingSystem target) : base(fsm, target)
        {
        }

        protected override void OnEnter()
        {
            Debug.Log("End State");

            // 不管是哪种 LoadingType，走到 End 都代表这一轮加载结束，把 LoadingPanel 关掉
            UIKit.ClosePanel<UILoadingPanel>();

            // 只有从游戏刚启动（Init）走到这里时才需要打开面板，
            // 换日期等其他 LoadingType 走到 End 不需要重新打开
            if (mOwner.LoadingType == LoadingType.Init)
            {
                var transition = mOwner.GetSystem<ScreenTransitionSystem>();

                // 此刻屏幕上还盖着场景里那块开机黑幕。先用QF的黑幕淡黑（黑盖黑，看不出来），
                // 在全黑时撤掉开机黑幕并打开该显示的界面，最后淡出——中间不会露出天空盒
                transition.FadeThrough(onBlackout: () =>
                {
                    transition.HideStartupCurtain();

                    // 首次进游戏(还没创建过角色)先走创角流程，创角完成后由UINewCharacterPanel自己打开HomePanel
                    if (!mOwner.GetModel<PlayerModel>().HasCharacter)
                    {
                        UIKit.OpenPanelAsync<UINewCharacterPanel>().ToAction().StartCurrentScene();
                    }
                    else
                    {
                        // 老玩家回归：先播BackToGame剧情（"上次我们..."），播完再进主界面。
                        // 剧情结束后的黑屏切换由PlotSystem统一处理
                        mOwner.SendCommand(new PlayPlotCommand(PlotTrigger.BackToGame,
                            onFinished: () => UIKit.OpenPanelAsync<UIHomePanel>().ToAction().StartCurrentScene()));
                    }
                });
            }

            // 加载流程走完，FSM 回到 Idle，恢复到待命状态，等待下一次 LoadFromXxx() 触发
            mFSM.ChangeState(LoadingSteps.Idle);
        }
    }
    
    public void LoadFromInit()
    {
        _loadingType = LoadingType.Init;
        ChangeState(LoadingSteps.CallingPlayFab);
    }
}
