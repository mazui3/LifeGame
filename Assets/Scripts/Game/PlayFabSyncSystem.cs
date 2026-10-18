using System;
using System.Collections.Generic;
using PlayFab;
using PlayFab.ClientModels;
using QFramework;
using UnityEngine;

// PlayFab通信网关：登录、下载、上传都走这里，PlayFab的API细节只出现在本文件。
// 各流程（如LoadingSystem的加载状态机）只管调用和处理回调，不直接碰PlayFab SDK
public class PlayFabSyncSystem : AbstractSystem
{
    // 网页按这个key读玩家状态
    public const string PlayerStateKey = "player_state";
    public const string PlayFabIdKey = "PlayFabId";

    [Serializable]
    private class PlayerStatePayload
    {
        public int date;       // 当前游戏日期，yyyyMMdd
        public int major;      // TbMajor的id
        public int[] statuses; // PlayerStatus枚举值，可同时有多个
    }

    protected override void OnInit() { }

    // 是否已登录PlayFab。离线(没登上)时各同步调用直接跳过，避免"Must be logged in"异常——不影响本地游玩。
    // 用SDK自带状态，不自己维护bool，省得会话过期时漂移
    public bool IsLoggedIn => PlayFabClientAPI.IsClientLoggedIn();

    // 用设备id登录，账号不存在时自动注册。平台差异在这里屏蔽掉
    public void Login(Action onSuccess, Action<string> onFailure)
    {
        string deviceId = SystemInfo.deviceUniqueIdentifier;

#if UNITY_ANDROID
        PlayFabClientAPI.LoginWithAndroidDeviceID(
            new LoginWithAndroidDeviceIDRequest { AndroidDeviceId = deviceId, CreateAccount = true },
            result => OnLoginSuccess(result, onSuccess),
            error => OnLoginFailure(error, onFailure));
#elif UNITY_IOS
        PlayFabClientAPI.LoginWithIOSDeviceID(
            new LoginWithIOSDeviceIDRequest { DeviceId = deviceId, CreateAccount = true },
            result => OnLoginSuccess(result, onSuccess),
            error => OnLoginFailure(error, onFailure));
#else
        // 电脑端测试或其他平台，使用 CustomID
        PlayFabClientAPI.LoginWithCustomID(
            new LoginWithCustomIDRequest { CustomId = deviceId, CreateAccount = true },
            result => OnLoginSuccess(result, onSuccess),
            error => OnLoginFailure(error, onFailure));
#endif
    }

    private void OnLoginSuccess(LoginResult result, Action onSuccess)
    {
        // NewlyCreated为true说明是刚刚在后台"偷偷"注册成功的新玩家
        Debug.Log(result.NewlyCreated
            ? $"[PlayFab] 新玩家注册并登录成功！PlayFabId: {result.PlayFabId}"
            : $"[PlayFab] 老玩家回归，登录成功！PlayFabId: {result.PlayFabId}");

        ES3.Save(PlayFabIdKey, result.PlayFabId);
        onSuccess?.Invoke();
    }

    private void OnLoginFailure(PlayFabError error, Action<string> onFailure)
    {
        Debug.LogWarning($"[PlayFab] 登录失败：{error.ErrorMessage}");
        onFailure?.Invoke(error.ErrorMessage);
    }

    // 拉取本玩家的User Data。只负责取回原始键值，怎么解析交给调用方
    public void DownloadUserData(Action<Dictionary<string, UserDataRecord>> onSuccess, Action<string> onFailure)
    {
        if (!IsLoggedIn)
        {
            Debug.LogWarning("[PlayFab] 未登录，跳过下载玩家数据（离线继续用本地数据）");
            onFailure?.Invoke("Not logged in");
            return;
        }

        PlayFabClientAPI.GetUserData(new GetUserDataRequest(),
            result =>
            {
                Debug.Log("[PlayFab] 玩家数据下载成功");
                onSuccess?.Invoke(result.Data);
            },
            error =>
            {
                Debug.LogWarning($"[PlayFab] 玩家数据下载失败：{error.GenerateErrorReport()}");
                onFailure?.Invoke(error.ErrorMessage);
            });
    }

    // 失败不影响游戏（离线也能玩），只打警告
    public void UploadPlayerState()
    {
        if (!IsLoggedIn)
        {
            Debug.LogWarning("[PlayFabSync] 未登录PlayFab，跳过上传玩家状态（离线继续）");
            return;
        }

        var playerModel = this.GetModel<PlayerModel>();
        var payload = new PlayerStatePayload
        {
            date = playerModel.Today.Value,
            major = playerModel.MajorId.Value,
            statuses = new List<int>(playerModel.Statuses).ToArray()
        };

        string json = JsonUtility.ToJson(payload);
        var request = new UpdateUserDataRequest
        {
            Data = new Dictionary<string, string> { { PlayerStateKey, json } },
            // 网页不是以该玩家身份登录时也要能读到，所以设成Public
            Permission = UserDataPermission.Public
        };

        PlayFabClientAPI.UpdateUserData(request,
            _ => Debug.Log($"[PlayFabSync] 玩家状态已上传: {json}"),
            error => Debug.LogWarning($"[PlayFabSync] 上传失败（不影响游戏）: {error.GenerateErrorReport()}"));
    }
}
