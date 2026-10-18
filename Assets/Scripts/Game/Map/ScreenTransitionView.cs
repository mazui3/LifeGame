using System;
using System.Collections;
using QFramework;
using UnityEngine;
using UnityEngine.UI;

// 圆形收放的过场（切地图专用）：圆内透明、圆外全黑，圆心跟着玩家。
// 这种"同一张图上每个像素各不相同"的效果只能靠shader，QFramework自带的
// ActionKit.ScreenTransition只能做整屏均匀的淡入淡出，所以纯淡入淡出走它、圆形走这里。
// 挂在一个独立的高层级Canvas上（不走UIKit面板栈，因为它要盖在所有UI之上）
[RequireComponent(typeof(RawImage))]
public class ScreenTransitionView : MonoBehaviour, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    [SerializeField] private float closeDuration = 0.45f; // 收拢（离开旧地图）
    [SerializeField] private float openDuration = 0.55f;  // 扩开（进入新地图）
    [SerializeField] private float holdSeconds = 0.1f;    // 全黑停留，给玩家一个"眨眼"的间隔
    [SerializeField] private float edgeSoftness = 0.006f;

    // 全黑时的半径要给个负值：shader里alpha = smoothstep(半径±羽化, dist)，
    // 半径填0的话正中心(dist=0)会落在羽化区间中点、算出alpha=0.5，屏幕正中会有个半透明小亮斑
    private const float FullBlackRadius = -0.05f;

    private static readonly int CenterId = Shader.PropertyToID("_Center");
    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
    private static readonly int AspectId = Shader.PropertyToID("_Aspect");

    private RawImage _image;
    private Material _material;

    private void Awake()
    {
        _image = GetComponent<RawImage>();

        var shader = Shader.Find("UI/IrisMask");
        if (shader == null)
        {
            Debug.LogError("[ScreenTransitionView] 找不到UI/IrisMask shader，圆形过场不会生效");
            enabled = false;
            return;
        }

        // 每个实例一份材质，免得改属性时污染共享材质
        _material = new Material(shader);
        _image.material = _material;
        _material.SetFloat(SoftnessId, edgeSoftness);

        SetClear();
        this.GetSystem<ScreenTransitionSystem>().RegisterView(this);
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
    }

    // getFocusScreenPos在收拢前和扩开前各求一次值：
    // 前者是玩家在旧地图的位置，后者是他在新地图的位置
    public void PlayIrisTransition(Func<Vector2> getFocusScreenPos, Action onBlackout)
    {
        StopAllCoroutines();
        StartCoroutine(IrisRoutine(getFocusScreenPos, onBlackout));
    }

    private IEnumerator IrisRoutine(Func<Vector2> getFocusScreenPos, Action onBlackout)
    {
        _image.enabled = true;
        _image.raycastTarget = true; // 过场期间吃掉点击

        // 1. 从玩家当前位置收拢到全黑
        yield return AnimateRadius(getFocusScreenPos(), fromFull: true, closeDuration);

        // 2. 全黑时换地图：销毁旧图、加载新图、玩家落到新出生点
        onBlackout?.Invoke();

        // 3. 等两帧——Cinemachine要下一帧才会把相机挪到新地图，
        //    不等的话算出来的玩家屏幕坐标还是旧地图的
        yield return null;
        yield return new WaitForEndOfFrame();
        if (holdSeconds > 0f) yield return new WaitForSeconds(holdSeconds);

        // 4. 从玩家在新地图的位置扩开
        yield return AnimateRadius(getFocusScreenPos(), fromFull: false, openDuration);

        SetClear();
    }

    // fromFull=true：满屏 -> 全黑（收拢）；false：全黑 -> 满屏（扩开）
    private IEnumerator AnimateRadius(Vector2 focusScreenPos, bool fromFull, float duration)
    {
        Vector2 centerUv = ToUv(focusScreenPos);
        float aspect = Screen.height == 0 ? 1f : (float)Screen.width / Screen.height;
        float fullRadius = MaxRadiusFrom(centerUv, aspect);

        _material.SetVector(CenterId, centerUv);
        _material.SetFloat(AspectId, aspect);

        // 收到FullBlackRadius而不是0：收拢到底后要停留一会儿，停在0的话正中会有半透明亮斑
        float from = fromFull ? fullRadius : FullBlackRadius;
        float to = fromFull ? FullBlackRadius : fullRadius;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // 收拢用加速、扩开用减速，观感上更利落
            t = fromFull ? t * t : 1f - (1f - t) * (1f - t);

            _material.SetFloat(RadiusId, Mathf.Lerp(from, to, t));
            yield return null;
        }

        _material.SetFloat(RadiusId, to);
    }

    // 完全透明、不挡点击、不渲染
    private void SetClear()
    {
        _material.SetFloat(RadiusId, 999f); // 大到怎么都盖不住，等于全透明
        _image.raycastTarget = false;
        _image.enabled = false;
    }

    private Vector2 ToUv(Vector2 screenPos)
    {
        if (Screen.width == 0 || Screen.height == 0) return new Vector2(0.5f, 0.5f);
        return new Vector2(screenPos.x / Screen.width, screenPos.y / Screen.height);
    }

    // 圆心到四个屏幕角的最远距离：扩到这个半径就一定盖住整屏
    private float MaxRadiusFrom(Vector2 centerUv, float aspect)
    {
        float max = 0f;
        for (int x = 0; x <= 1; x++)
        {
            for (int y = 0; y <= 1; y++)
            {
                var d = new Vector2(x - centerUv.x, y - centerUv.y);
                d.x *= aspect;
                max = Mathf.Max(max, d.magnitude);
            }
        }
        return max;
    }
}
