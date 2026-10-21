using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using QFramework;
using DG.Tweening;

namespace QFramework.Example
{
	public class UIEventAnimPanelData : UIPanelData
	{
		public MonthSettleReport Report;
		public Action OnFinished; // 全部播完（或中途关闭）后通知发起方做收尾
	}
	public partial class UIEventAnimPanel : UIPanel, IController
	{
		public IArchitecture GetArchitecture() => Global.Interface;

		[SerializeField] private Button skipButton; // 播片时按它跳过剩余，直接去summary(保留计算)

		// 每个Event的结算画面停留时长（秒）
		private const float SecondsPerEvent = 2f;
		private const float FadeDuration = 0.6f;  // 背景淡入/淡出时长
		private const float SlideDuration = 0.5f; // 立绘滑入时长
		private const float NewDateHoldSeconds = 1.5f; // 播完后停留、展示新日期的时长

		private Vector2 _charHomePos; // 立绘在prefab里摆的原位，滑入动画的终点
		private Animation _successFailureAnim; // SuccessFailure上挂的Animation(SuccessAnim)，成功时play一遍

		// 报告里的Event被拍平成一条条待播内容，播到哪条就应用哪条的数值
		private readonly List<EventSettleResult> _playQueue = new List<EventSettleResult>();
		private readonly List<string> _weekLabels = new List<string>(); // 与_playQueue一一对应
		private int _appliedCount;
		private bool _finished;

		// 月结算期间统一换成这首(1 tr1. Check-in)，关面板时再恢复地图BGM
		private const string SettleBgm = "Sound/1 tr1. Check-in (loop) BPM90";

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIEventAnimPanelData ?? new UIEventAnimPanelData();
			_charHomePos = Character.rectTransform.anchoredPosition;
			if (SuccessFailure != null) _successFailureAnim = SuccessFailure.GetComponent<Animation>();

			if (skipButton != null)
			{
				skipButton.onClick.RemoveAllListeners();
				skipButton.onClick.AddListener(Skip);
			}
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			// 没带报告或报告为空时直接关掉（正常流程里Command会在报告为空时不开这个面板）
			if (mData.Report == null || mData.Report.Weeks.Count == 0)
			{
				CloseSelf();
				return;
			}

			// 进结算就淡入切到Check-in，整段播片期间都用它
			BgmPlayer.Play(SettleBgm);

			StartCoroutine(PlayReport(mData.Report));
		}

		// 应用一条Event的结算结果（触发几次付几份cost，成败各付earn/damage）
		private void ApplyResult(EventSettleResult result)
		{
			this.GetSystem<GameEventSystem>()
				.ApplyEventOutcome(result.Config, result.Triggered, result.Succeeded);
			_appliedCount++;
		}

		// 信息栏：第几周、event名、涨(++)/跌(--)的数据、成败。数据涨跌的计算在ScheduleSystem里，UI只负责显示
		private void RenderEventInfo(EventSettleResult result, string weekLabel)
		{
			WeekInfo.text = weekLabel;
			EventDataName.text = result.Config.Name;
			// 成功不少于失败算成功，与上面选立绘的口径一致
			bool succeeded = result.Succeeded >= result.Failed;
			SuccessFailure.text = succeeded ? "Success!!" : "Failure!!";

			// 成功时把SuccessAnim从头播一遍(每条event各播一次)；失败暂时不动
			if (succeeded && _successFailureAnim != null)
			{
				_successFailureAnim.Rewind();
				_successFailureAnim.Play();
			}

			// 本条event本周的净收支(算法在MonthSettleReport，播片和月总结共用)
			var outcomes = MonthSettleReport.ComputeOutcomes(
				result.Config, result.Triggered, result.Succeeded,
				this.GetSystem<SystemDataSystem>(), TableManager.Instance.Tables.TbSystemData);

			var increases = new List<string>();
			var decreases = new List<string>();
			foreach (var outcome in outcomes)
			{
				if (outcome.Amount > 0) increases.Add(outcome.DataField + "++");
				else if (outcome.Amount < 0) decreases.Add(outcome.DataField + "--");
			}

			EventDataIncrease.text = string.Join(", ", increases);
			EventDataDecrease.text = string.Join(", ", decreases);

			// 改完字立刻重建一次布局：绕开TMP当帧preferred尺寸滞后，避免三段文字重叠。
			// EventDataName等三个text同在DataInfo(挂Horizontal Layout Group)下，对它们的父级重建即可
			if (EventDataName != null)
				LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)EventDataName.transform.parent);
		}

		// 跳过剩余播片，但保留计算：把没播的event结算全部补齐再直接收场去summary
		private void Skip()
		{
			if (_finished) return; // 已经播完/正在收尾就不重复

			StopAllCoroutines();  // 停掉播片协程(不再逐条播)
			FinishSettlement();   // 补齐剩余的ApplyResult(计算一条不落) + 通知OnFinished
			CloseSelf();          // 直接关面板去summary(OnClose会再兜底一次，FinishSettlement幂等)
		}

		// 播放中途被关掉时，剩下没播的也要把账结清，否则玩家白干一个月
		private void FinishSettlement()
		{
			if (_finished) return;
			_finished = true;

			for (int i = _appliedCount; i < _playQueue.Count; i++)
			{
				ApplyResult(_playQueue[i]);
			}

			mData.OnFinished?.Invoke();
		}

		private IEnumerator PlayReport(MonthSettleReport report)
		{
			// 先拍平成播放队列：没触发的Event既不显示、也没有任何数值要结算，直接排除
			_playQueue.Clear();
			_weekLabels.Clear();
			foreach (var week in report.Weeks)
			{
				foreach (var result in week.Events)
				{
					//TODO 没有触发的event暂时是不显示的
					if (result.Triggered == 0) continue;

					_playQueue.Add(result);
					_weekLabels.Add($"{Ordinal(week.WeekIndex)} Week"); // WeekInfo只显示第几周
				}
			}

			{
				for (int i = 0; i < _playQueue.Count; i++)
				{
					var result = _playQueue[i];

					// 播到这一条才结算这一条的数值，玩家能看着钱一周周涨上去
					ApplyResult(result);

					// 更新本条event的信息栏：第几周、event名、涨(++)跌(--)的数据、成败
					RenderEventInfo(result, _weekLabels[i]);

					// 成功不少于失败用成功立绘，否则用失败立绘；背景不分成败
					var charPath = result.Succeeded >= result.Failed
						? result.Config.ShowCharSuccess
						: result.Config.ShowCharFailure;
					SetSprite(Character, charPath);
					SetSprite(Background, result.Config.ShowBackground);

					// 背景从全透明淡入
					Background.DOKill();
					var bgColor = Background.color;
					Background.color = new Color(bgColor.r, bgColor.g, bgColor.b, 0f);
					Background.DOFade(1f, FadeDuration).SetEase(Ease.OutSine);

					// 立绘从面板右侧外滑入到原位（上一页把它淡出了，这里要复原）
					Character.DOKill();
					var charColor = Character.color;
					Character.color = new Color(charColor.r, charColor.g, charColor.b, 1f);

					var charRect = Character.rectTransform;
					charRect.DOKill();
					float slideOffset = 50f;//((RectTransform)transform).rect.width;
					charRect.anchoredPosition = _charHomePos + new Vector2(slideOffset, 0f);
					charRect.DOAnchorPos(_charHomePos, SlideDuration).SetEase(Ease.OutCubic);

					// 停留展示
					yield return new WaitForSeconds(SecondsPerEvent);

					// 背景和立绘一起淡出，收尾后再切下一条
					// （只淡背景的话，会出现"背景黑了但人还站着"的穿帮）
					Background.DOKill();
					Character.DOKill();
					Background.DOFade(0f, FadeDuration).SetEase(Ease.InSine);
					Character.DOFade(0f, FadeDuration).SetEase(Ease.InSine);
					yield return new WaitForSeconds(FadeDuration);
				}
			}

			// 所有周播完，通知发起方收尾：日期在这一刻推进到下个月，
			// 面板里的Goals组件订阅了PlayerModel.Today，会立刻刷新成新日期
			FinishSettlement();

			// 停一下让玩家看清新日期，再关面板
			yield return new WaitForSeconds(NewDateHoldSeconds);
			CloseSelf();
		}

		// 图没配或加载不到时隐藏Image，避免显示白块
		private static void SetSprite(Image image, string resourcesPath)
		{
			var sprite = string.IsNullOrEmpty(resourcesPath) ? null : Resources.Load<Sprite>(resourcesPath);
			image.sprite = sprite;
			image.enabled = sprite != null;
		}

		private static string Ordinal(int n)
		{
			switch (n)
			{
				case 1: return "1st";
				case 2: return "2nd";
				case 3: return "3rd";
				default: return n + "th";
			}
		}

		protected override void OnShow()
		{
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
			StopAllCoroutines(); // 万一播放中途被外部关闭，别让协程继续摸已销毁的控件
			Background.DOKill();
			Character.rectTransform.DOKill();

			// 中途被关掉时补齐剩余结算并收尾；正常播完时FinishSettlement已经跑过，这里会直接返回
			FinishSettlement();

			// 注意：这里不切回地图BGM。结算的Check-in要一直放到总结页(UIMonthlySummaryPanel)
			// 点ConfirmThisMonth后才切回，切回逻辑在那个面板里
		}
	}
}
