using cfg.Enum;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	public class UIMonthlySummaryPanelData : UIPanelData
	{
		public MonthSettleReport Report;
	}

	// 月结算动画播完后的总结页：玩家确认后才播剧情、回到地图
	public partial class UIMonthlySummaryPanel : UIPanel, IController
	{
		public IArchitecture GetArchitecture() => Global.Interface;

		[Header("入场动画")]
		[SerializeField] private RectTransform slideRoot;      // 要滑动的那块卡片，留空则用整个面板
		[SerializeField] private float slideDuration = 0.5f;

		[Header("内容")]
		[SerializeField] private SummaryDataGridView summaryGrid; // event归类+收支明细网格

		private bool _confirmed; // 防止动画期间连点

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIMonthlySummaryPanelData ?? new UIMonthlySummaryPanelData();

			ConfirmThisMonth.onClick.RemoveAllListeners();
			ConfirmThisMonth.onClick.AddListener(OnConfirmClicked);
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			if (uiData is UIMonthlySummaryPanelData newData) mData = newData;

			_confirmed = false;
			RenderSummary(mData.Report);
			SlideIn();
		}

		// 从屏幕上方滑下来。OutBack有个轻微的回弹，卡片入场很合适
		private void SlideIn()
		{
			var rect = slideRoot != null ? slideRoot : transform as RectTransform;
			if (rect == null) return;

			float travel = Screen.height;
			Vector2 home = rect.anchoredPosition;

			rect.DOKill();
			rect.anchoredPosition = home + new Vector2(0f, travel);
			rect.DOAnchorPos(home, slideDuration).SetEase(Ease.OutBack);
		}

		// 确认本月 -> 卡片滑走 -> 黑幕淡出的同时关面板 -> 判定是否有剧情 -> 回到地图
		private void OnConfirmClicked()
		{
			SfxPlayer.Play("Sound/SFX/click3");
			
			if (_confirmed) return;
			_confirmed = true;

			var rect = slideRoot != null ? slideRoot : transform as RectTransform;
			if (rect != null)
			{
				rect.DOKill();
				rect.DOAnchorPos(rect.anchoredPosition + new Vector2(0f, Screen.height),
					slideDuration * 0.7f).SetEase(Ease.InBack).OnComplete(FinishAndLeave);
			}
			else
			{
				FinishAndLeave();
			}
		}

		// 卡片滑走后：黑幕遮一下，关掉自己并判定剧情，再淡出回到地图
		private void FinishAndLeave()
		{
			this.GetSystem<ScreenTransitionSystem>().FadeThrough(onBlackout: () =>
			{
				CloseSelf();

				// 月末剧情放完(没有剧情则立即回调)再淡回当前地图的BGM：
				// 结算的Check-in、剧情的Pocket Breeze都在这一刻收束回地图音乐。
				// 不能放在剧情之前，否则会被剧情BGM立刻顶掉
				this.SendCommand(new PlayPlotCommand(PlotTrigger.FinishMonthSettlement,
					onFinished: () => this.GetSystem<MapSystem>().PlayCurrentMapBgm()));
			});
		}

		// 把report转成"同种event归类 + 各项收支"的结构，喂给网格
		private void RenderSummary(MonthSettleReport report)
		{
			if (summaryGrid == null) return;

			var entries = report != null
				? report.ToSummaryEntries(this.GetSystem<SystemDataSystem>(), TableManager.Instance.Tables.TbSystemData)
				: new System.Collections.Generic.List<SummaryEventEntry>();
			summaryGrid.Render(entries);
		}

		protected override void OnShow()
		{
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
		}
	}
}
