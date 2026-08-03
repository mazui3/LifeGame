using System.Collections;
using System.Collections.Generic;
using cfg.Data;
using UnityEngine;
using UnityEngine.EventSystems;

public class ScheduleDragIcon : MonoBehaviour, IDragHandler, IEndDragHandler
{
    public int ScheduleConfigId { get; private set; }

    private RectTransform _rect;
    private Canvas _rootCanvas;

    public static ScheduleDragIcon Create(ScheduleDragIcon prefab, Canvas rootCanvas, int scheduleConfigId, Vector2 screenPos)
    {
        var icon = Instantiate(prefab, rootCanvas.transform);
        icon._rootCanvas = rootCanvas;
        icon._rect = icon.GetComponent<RectTransform>();
        icon.ScheduleConfigId = scheduleConfigId;
        icon.transform.SetAsLastSibling(); // 保证永远在最上层，不被其他UI遮挡

        var cg = icon.GetComponent<CanvasGroup>();
        if (cg != null) cg.blocksRaycasts = false; // 关键：icon自己不能挡射线，不然Drop探测不到底下的Cell

        icon.SetScreenPosition(screenPos);
        return icon;
    }

    public void OnDrag(PointerEventData eventData)
    {
        SetScreenPosition(eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        // 不管有没有成功Drop，临时icon统一在这里消失
        // OnDrop（如果发生）在事件时序上一定先于OnEndDrag，所以数据早就发出去了，这里放心销毁
        Destroy(gameObject);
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
