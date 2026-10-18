using System.Collections.Generic;
using cfg.Data;
using QFramework.Example;
using UnityEngine;
using UnityEngine.EventSystems;

// 不再走拖拽：点击ScheduleItem生成本icon → 跟随鼠标 → 再次点击时，
// 命中CalendarCell就挂上去，否则销毁自己（取消）。整个生命周期由icon自管。
public class ScheduleDragIcon : MonoBehaviour
{
    public int ScheduleConfigId { get; private set; }

    private RectTransform _rect;
    private Canvas _rootCanvas;
    // 生成这次icon的点击本身会有一次“抬起”，要先等鼠标松开、再等下一次全新的按下才算“第二次点击”，
    // 否则会被创建当帧的输入误判成放置/取消
    private bool _armed;

    // 当前是否正拖着一个schedule的icon跟随鼠标。ScheduleItem的hover说明条靠它判断：
    // 拖拽中就不弹note，免得画面太乱。用计数而非bool，防止极端情况下多开/重入算错。
    public static bool Active => _activeCount > 0;
    private static int _activeCount;
    private void OnEnable() { _activeCount++; }
    private void OnDisable() { _activeCount = Mathf.Max(0, _activeCount - 1); }

    // sprite要设到实例上（不是prefab上！改prefab会连资产一起改脏，而且下次拖拽才生效）
    public static ScheduleDragIcon Create(ScheduleDragIcon prefab, Canvas rootCanvas, int scheduleConfigId,
        Vector2 screenPos, Sprite sprite)
    {
        var icon = Instantiate(prefab, rootCanvas.transform);
        icon._rootCanvas = rootCanvas;
        icon._rect = icon.GetComponent<RectTransform>();
        icon.ScheduleConfigId = scheduleConfigId;
        icon._armed = false;
        icon.transform.SetAsLastSibling(); // 保证永远在最上层，不被其他UI遮挡

        var image = icon.GetComponent<UnityEngine.UI.Image>();
        if (image != null && sprite != null) image.sprite = sprite;

        var cg = icon.GetComponent<CanvasGroup>();
        if (cg != null) cg.blocksRaycasts = false; // 关键：icon自己不能挡射线，不然点击探测不到底下的Cell

        icon.SetScreenPosition(screenPos);
        return icon;
    }

    private void Update()
    {
        SetScreenPosition(Input.mousePosition);

        if (!_armed)
        {
            // 等生成这次点击的按键彻底松开，才开始接受“第二次点击”
            if (!Input.GetMouseButton(0)) _armed = true;
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            var cell = RaycastForCell();
            if (cell != null) cell.PlaceSchedule(ScheduleConfigId);
            // 命中格子=放置后销毁；没命中（点到日历以外的任何地方）=取消销毁
            Destroy(gameObject);
        }
    }

    // 手动用EventSystem在鼠标位置做一次射线，找出下面第一个CalendarCell（padding格blocksRaycasts=false，命中不到，天然被当成取消）
    private CalendarCell RaycastForCell()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null) return null;

        var pointerData = new PointerEventData(eventSystem) { position = Input.mousePosition };
        var results = new List<RaycastResult>();
        eventSystem.RaycastAll(pointerData, results);

        foreach (var result in results)
        {
            var cell = result.gameObject.GetComponentInParent<CalendarCell>();
            if (cell != null) return cell;
        }
        return null;
    }

    private void SetScreenPosition(Vector2 screenPos)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _rootCanvas.transform as RectTransform,
            screenPos,
            _rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _rootCanvas.worldCamera,
            out var localPoint);
        _rect.anchoredPosition = localPoint;
    }
}
