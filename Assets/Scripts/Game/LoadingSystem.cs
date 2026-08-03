using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PlayFab;
using PlayFab.ClientModels;
using QFramework;
using QFramework.Example;
using UnityEngine;

public enum LoadingType
{
    Init,
    Map,
    Date,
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

    // 本地存档中玩家当前游戏日期（unix 时间戳，秒）的 ES3 key
    public const string PlayerTodayDateKey = "PlayerTodayDate";
    // 首次进入游戏、存档中没有日期记录时，默认从 2025-01-01 开始
    public const long DefaultStartDate = 1735660800;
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
        string _playFabEmail;
        public StateCallingPlayFab(FSM<LoadingSteps> fsm, LoadingSystem target) : base(fsm, target)
        {
        }
        
        protected override void OnEnter()
        {
            base.OnEnter();
            Debug.Log("CallingPlayFab State");

            string deviceId = SystemInfo.deviceUniqueIdentifier;
            
#if UNITY_ANDROID
        var request = new LoginWithAndroidDeviceIDRequest
        {
            AndroidDeviceId = deviceId,
            CreateAccount = true // 关键：如果不存在，则自动注册
        };
        PlayFabClientAPI.LoginWithAndroidDeviceID(request, OnLoginSuccess, OnLoginFailure);

#elif UNITY_IOS
        var request = new LoginWithIOSDeviceIDRequest
        {
            DeviceId = deviceId,
            CreateAccount = true // 关键：如果不存在，则自动注册
        };
        PlayFabClientAPI.LoginWithIOSDeviceID(request, OnLoginSuccess, OnLoginFailure);

#else
            // 电脑端测试或其他平台，使用 CustomID
            var request = new LoginWithCustomIDRequest
            {
                CustomId = deviceId,
                CreateAccount = true
            };
            PlayFabClientAPI.LoginWithCustomID(request, OnLoginSuccess, OnLoginFailure);
#endif
        }
        
        private void OnLoginSuccess(LoginResult result)
        {
            // 如果 NewlyCreated 为 true，说明是刚刚在后台“偷偷”注册成功
            if (result.NewlyCreated)
            {
                Debug.Log($"[PlayFab] 新玩家注册并登录成功！PlayFabId: {result.PlayFabId}");
                ES3.Save("PlayFabId", result.PlayFabId);
            }
            else
            {
                Debug.Log($"[PlayFab] 老玩家回归，登录成功！PlayFabId: {result.PlayFabId}");
                ES3.Save("PlayFabId", result.PlayFabId);
            }
            
            mFSM.ChangeState(LoadingSteps.DownloadData);
        }

        private void OnLoginFailure(PlayFabError error)
        {
            Debug.LogWarning("Something went wrong with your first API call.  :(");
            Debug.LogWarning("Here's some debug information:"+ error.ErrorMessage);

            // 没有连接上 PlayFab，跳过下载/同步，直接用本地 ES3 数据继续加载
            if (mOwner.LoadingType == LoadingType.Init || mOwner.LoadingType == LoadingType.Date)
            {
                mFSM.ChangeState(LoadingSteps.ProcessDate);
            }
            else
            {
                mFSM.ChangeState(LoadingSteps.LoadAsset);
            }
        }
        
        protected override void OnExit()
        {
            base.OnExit();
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
            
            GetUserDataRequest request = new GetUserDataRequest();
            
            // Execute the Client API call
            PlayFabClientAPI.GetUserData(request, OnDataReceived, OnDataError);
        }
        
        // Success Callback
        private void OnDataReceived(GetUserDataResult result)
        {
            Debug.Log("Successfully retrieved player data!");

            // 用 PlayFab 上的最新数据清洗、覆盖本地 ES3 字典，保持两边同步
            Dictionary<string, int> searchStats = result.Data != null && result.Data.ContainsKey("search_stats")
                ? ParseCountDictionary(result.Data["search_stats"].Value)
                : new Dictionary<string, int>();
            ES3.Save(LoadingSystem.SearchKeywordDictKey, searchStats);
            Debug.Log($"[PlayFab] search_stats 已同步到本地，共 {searchStats.Count} 项");

            Dictionary<string, int> searchCate = result.Data != null && result.Data.ContainsKey("search_cate")
                ? ParseCountDictionary(result.Data["search_cate"].Value)
                : new Dictionary<string, int>();
            ES3.Save(LoadingSystem.SearchCategoryDictKey, searchCate);
            Debug.Log($"[PlayFab] search_cate 已同步到本地，共 {searchCate.Count} 项");

            GoToNextState();
        }

                
        // Failure Callback
        private void OnDataError(PlayFabError error)
        {
            Debug.LogWarning("Error retrieving player data: " + error.GenerateErrorReport());

            // 下载失败，跳过同步，直接用本地 ES3 数据继续加载，但日期处理逻辑仍需按 LoadingType 判断
            GoToNextState();
        }
        
        // 将 "key:count|key:count|..." 格式的字符串解析为 Dictionary<string, int>
        private Dictionary<string, int> ParseCountDictionary(string raw)
        {
            var dict = new Dictionary<string, int>();
            if (string.IsNullOrEmpty(raw)) return dict;

            string[] pairs = raw.Split('|');
            foreach (string pair in pairs)
            {
                if (string.IsNullOrEmpty(pair)) continue;

                int separatorIndex = pair.LastIndexOf(':');
                if (separatorIndex < 0) continue;

                string key = pair.Substring(0, separatorIndex);
                string valueStr = pair.Substring(separatorIndex + 1);

                if (int.TryParse(valueStr, out int value))
                {
                    dict[key] = value;
                }
            }

            return dict;
        }
        
        // 下载成功/失败都要走到这里决定下一步：
        // 只有 Init（游戏刚进入）才需要处理日期相关逻辑，其他 LoadingType（如切换地图）直接跳过
        private void GoToNextState()
        {
            if (mOwner.LoadingType == LoadingType.Init || mOwner.LoadingType == LoadingType.Date)
            {
                mFSM.ChangeState(LoadingSteps.ProcessDate);
            }
            else
            {
                mFSM.ChangeState(LoadingSteps.LoadAsset);
            }
        }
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

            // 从 ES3 中读取玩家当前游戏日期，没有存档记录则从默认起始日期开始
            long todayDate = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
                ? ES3.Load<long>(LoadingSystem.PlayerTodayDateKey)
                : LoadingSystem.DefaultStartDate;

            if (!ES3.KeyExists(LoadingSystem.PlayerTodayDateKey))
            {
                ES3.Save(LoadingSystem.PlayerTodayDateKey, todayDate);
            }

            // 通过 TableManager 从 Weather 表中找到当天对应的数据
            // 两边都归一成DayKey再比：表里的时间戳带导表时区偏移，存档里可能有UTC零点的旧值
            var todaysWeatherData = TableManager.Instance.Tables.TbWeather.DataList
                .FirstOrDefault(data => GameDate.ToDayKey(data.Date) == GameDate.ToDayKey(todayDate));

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
            var today = GameDate.ToDate(todayDate);
            mOwner.GetSystem<ScheduleSystem>().EnsureDefaultSchedules(today.Year, today.Month);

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
            // 切地图 / 换日期等其他 LoadingType 走到 End 不需要重新打开
            if (mOwner.LoadingType == LoadingType.Init)
            {
                // 首次进游戏(还没创建过角色)先走创角流程，创角完成后由UINewCharacterPanel自己打开HomePanel
                if (!mOwner.GetModel<PlayerModel>().HasCharacter)
                {
                    UIKit.OpenPanelAsync<UINewCharacterPanel>().ToAction().StartCurrentScene();
                }
                else
                {
                    UIKit.OpenPanelAsync<UIHomePanel>().ToAction().StartCurrentScene();
                }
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
