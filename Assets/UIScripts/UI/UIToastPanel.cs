using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// 轻量提示条：弹出一行字，自动淡入→停留→淡出→自关，不挡操作。
	// 没有按钮、不模态，专门用于"这步做不了"的即时反馈（如日程放置失败）。
	public class UIToastPanelData : UIPanelData
	{
		public string Message;
		public float HoldDuration = 1.5f; // 完全显示后停留多久再开始淡出
	}

	public partial class UIToastPanel : UIPanel
	{
		[SerializeField] private float fadeDuration = 0.25f;

		private CanvasGroup _canvasGroup;
		private Sequence _sequence;

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIToastPanelData ?? new UIToastPanelData();

			// CanvasGroup用来整体淡入淡出（prefab上已挂）；
			// 关掉射线拦截，toast只是提示，不该吃掉底下的点击
			_canvasGroup = GetComponent<CanvasGroup>();
			_canvasGroup.interactable = false;
			_canvasGroup.blocksRaycasts = false;
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			if (uiData is UIToastPanelData newData) mData = newData; // 面板被复用时刷新数据
			Message.text = mData.Message;
		}

		// 动画放OnShow：UIManager是先Open()再Show()，Show()里物体才SetActive(true)，
		// 这时跑DOTween才稳。面板若被复用会再次走到这里，先把上一条的tween杀掉重播。
		protected override void OnShow()
		{
			_sequence?.Kill();
			_canvasGroup.alpha = 0f;

			_sequence = DOTween.Sequence().SetLink(gameObject);
			_sequence.Append(_canvasGroup.DOFade(1f, fadeDuration));
			_sequence.AppendInterval(mData.HoldDuration);
			_sequence.Append(_canvasGroup.DOFade(0f, fadeDuration));
			_sequence.OnComplete(CloseSelf); // 淡出完直接关掉自己
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
			_sequence?.Kill();
			_sequence = null;
		}
	}
}
