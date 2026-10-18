using System;
using QFramework;
using UnityEngine;

// 屏幕过场的统一入口：谁想"黑一下再换画面"都调这里。
// 分工：
//   纯淡入淡出 -> 用QFramework自带的 ActionKit.ScreenTransition（它有自己的Canvas，SortOrder 10000）
//   圆形收放   -> 用我们自己的ScreenTransitionView（需要逐像素判断圆内圆外，只能靠shader）
public class ScreenTransitionSystem : AbstractSystem
{
    // 黑幕prefab的位置（Resources相对路径，不带扩展名）——只给圆形过场用
    private const string TransitionPrefabPath = "Prefabs/TransitionCanvas";

    // 淡入淡出的默认时长。四段过场都用它，改这里就全变
    public const float DefaultFadeDuration = 0.45f;

    private ScreenTransitionView _view;

    protected override void OnInit() { }

    public void RegisterView(ScreenTransitionView view)
    {
        _view = view;
    }

    // 场景里那块开机黑幕，见StartupCurtain
    private GameObject _startupCurtain;

    public void RegisterStartupCurtain(GameObject curtain)
    {
        _startupCurtain = curtain;
    }

    // 只该在全黑状态下调用，否则会直接露出底下的画面
    public void HideStartupCurtain()
    {
        if (_startupCurtain != null) _startupCurtain.SetActive(false);
    }

    #region 纯淡入淡出（QFramework的ActionKit）

    // 开局用：立刻全黑，把还没准备好的画面盖住。
    // 靠"从1淡到1"实现瞬间变黑——ActionKit的Action在OnStart时就会把alpha设成FromAlpha
    public void SetBlackImmediately()
    {
        ActionKit.ScreenTransition.FadeIn()
            .FromAlpha(1f).ToAlpha(1f).Duration(0.01f)
            .StartGlobal();
    }

    public void FadeToBlack(Action onComplete = null, float duration = -1f)
    {
        ActionKit.Sequence()
            .Append(ActionKit.ScreenTransition.FadeIn().Duration(Resolve(duration)))
            .Callback(() => onComplete?.Invoke())
            .StartGlobal();
    }

    public void FadeFromBlack(Action onComplete = null, float duration = -1f)
    {
        ActionKit.Sequence()
            .Append(ActionKit.ScreenTransition.FadeOut().Duration(Resolve(duration)))
            .Callback(() => onComplete?.Invoke())
            .StartGlobal();
    }

    // 全黑状态下多停一会儿再淡出：onBlackout里开面板走的是OpenPanelAsync，
    // 面板要过几帧才真正出现，立刻淡出的话会露出底下还没被盖住的画面
    private const float BlackHoldSeconds = 0.25f;

    // 最常用的一个：淡到纯色 -> 在全遮状态下换内容 -> 稍等 -> 再淡出
    // color留空为黑；传白色就是"闪白"，适合新生/苏醒这类语气
    public void FadeThrough(Action onBlackout, float duration = -1f, Action onComplete = null, Color? color = null)
    {
        float d = Resolve(duration);
        var c = color ?? Color.black;

        ActionKit.Sequence()
            .Append(ActionKit.ScreenTransition.FadeIn().Duration(d).Color(c))
            .Callback(() => onBlackout?.Invoke())
            .Delay(BlackHoldSeconds)
            .Append(ActionKit.ScreenTransition.FadeOut().Duration(d).Color(c))
            .Callback(() => onComplete?.Invoke())
            .StartGlobal();
    }

    private float Resolve(float duration) => duration > 0f ? duration : DefaultFadeDuration;

    #endregion

    // 圆形收放，切地图专用：需要逐像素算"在圆内还是圆外"，QF那套只能整屏均匀变化，做不了
    public void PlayIrisTransition(Func<Vector2> getFocusScreenPos, Action onBlackout)
    {
        var view = EnsureView();
        if (view == null)
        {
            onBlackout?.Invoke();
            return;
        }

        view.PlayIrisTransition(getFocusScreenPos, onBlackout);
    }

    // 第一次要用时生成，之后常驻。
    // 不做成"用完就删"——实例化的卡顿正好落在过场开头，而且协程跑在它自己身上
    private ScreenTransitionView EnsureView()
    {
        if (_view != null) return _view;

        var prefab = Resources.Load<GameObject>(TransitionPrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning($"[ScreenTransition] 找不到黑幕prefab: {TransitionPrefabPath}，圆形过场将被跳过");
            return null;
        }

        // ScreenTransitionView在Awake里会回调RegisterView
        var instance = UnityEngine.Object.Instantiate(prefab);
        UnityEngine.Object.DontDestroyOnLoad(instance);
        return _view;
    }
}
