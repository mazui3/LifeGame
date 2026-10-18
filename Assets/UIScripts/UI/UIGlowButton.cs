using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 挂在"光球"选项按钮上的纯表现效果：
//   常态偏暗、偏小；hover -> 变亮+微放大。
// 只管视觉，和同物体上Button的onClick(选服装)互不干扰。
//
// 用它时把Button的 Transition 设成 None：否则Button自带的Color Tint会和这里的alpha互相覆盖。
// 光球图的RectTransform建议pivot居中(0.5,0.5)，缩放才是从中心放大。
[DisallowMultipleComponent]
public class UIGlowButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("要做效果的光球图，留空则取本物体上的Graphic/Image")]
    [SerializeField] private Graphic target;

    [Header("常态 / 悬停")]
    [SerializeField, Range(0f, 1f)] private float idleAlpha = 0.6f;
    [SerializeField, Range(0f, 1f)] private float hoverAlpha = 1f;
    [SerializeField] private float hoverScale = 1.15f;
    [SerializeField] private float stateDuration = 0.15f;

    private RectTransform _rt;

    private void Awake() => CacheRefs();

    // 每次被显示(步骤切回来)都复位到常态，避免上次的tween残留把它卡在中间态
    private void OnEnable()
    {
        CacheRefs();
        ApplyImmediate(idleAlpha, 1f);
    }

    private void OnDisable() => KillTweens();

    public void OnPointerEnter(PointerEventData eventData)
    {
        TweenTo(hoverAlpha, hoverScale);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        TweenTo(idleAlpha, 1f);
    }

    private void TweenTo(float alpha, float scale)
    {
        KillTweens();
        _rt.DOScale(scale, stateDuration).SetEase(Ease.OutSine);
        if (target != null) target.DOFade(alpha, stateDuration).SetEase(Ease.OutSine);
    }

    private void ApplyImmediate(float alpha, float scale)
    {
        _rt.localScale = Vector3.one * scale;
        if (target != null)
        {
            var color = target.color;
            color.a = alpha;
            target.color = color;
        }
    }

    private void CacheRefs()
    {
        if (_rt == null) _rt = (RectTransform)transform;
        if (target == null) target = GetComponent<Graphic>();
    }

    private void KillTweens()
    {
        if (_rt != null) _rt.DOKill();
        if (target != null) target.DOKill();
    }
}
