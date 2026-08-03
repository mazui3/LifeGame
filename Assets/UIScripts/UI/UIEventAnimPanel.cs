using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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

		// 每个Event的结算画面停留时长（秒）
		private const float SecondsPerEvent = 2f;
		private const float FadeDuration = 0.6f;  // 背景淡入/淡出时长
		private const float SlideDuration = 0.5f; // 立绘滑入时长

		private Vector2 _charHomePos; // 立绘在prefab里摆的原位，滑入动画的终点

		// 报告里的Event被拍平成一条条待播内容，播到哪条就应用哪条的数值
		private readonly List<EventSettleResult> _playQueue = new List<EventSettleResult>();
		private readonly List<string> _weekLabels = new List<string>(); // 与_playQueue一一对应
		private int _appliedCount;
		private bool _finished;

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIEventAnimPanelData ?? new UIEventAnimPanelData();
			_charHomePos = Character.rectTransform.anchoredPosition;
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			// 没带报告或报告为空时直接关掉（正常流程里Command会在报告为空时不开这个面板）
			if (mData.Report == null || mData.Report.Weeks.Count == 0)
			{
				CloseSelf();
				return;
			}
			StartCoroutine(PlayReport(mData.Report));
		}

		// 应用一条Event的结算结果（触发几次付几份cost，成败各付earn/damage）
		private void ApplyResult(EventSettleResult result)
		{
			this.GetSystem<GameEventSystem>()
				.ApplyEventOutcome(result.Config, result.Triggered, result.Succeeded);
			_appliedCount++;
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
			// "Jan 2025"这样的月份标签，和UIHomePanel的日期显示同风格
			var monthLabel = new DateTime(report.Year, report.Month, 1)
				.ToString("MMM yyyy", CultureInfo.InvariantCulture);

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
					_weekLabels.Add($"{monthLabel} {Ordinal(week.WeekIndex)} Week");
				}
			}

			{
				for (int i = 0; i < _playQueue.Count; i++)
				{
					var result = _playQueue[i];

					// 播到这一条才结算这一条的数值，玩家能看着钱一周周涨上去
					ApplyResult(result);

					TodaysDate.text = _weekLabels[i];
					SumInfo.text = $"{result.Config.Name} trigger{result.Triggered}/{result.Scheduled}(success{result.Succeeded}, fail{result.Failed})";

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

					// 立绘从面板右侧外滑入到原位
					var charRect = Character.rectTransform;
					charRect.DOKill();
					float slideOffset = 50f;//((RectTransform)transform).rect.width;
					charRect.anchoredPosition = _charHomePos + new Vector2(slideOffset, 0f);
					charRect.DOAnchorPos(_charHomePos, SlideDuration).SetEase(Ease.OutCubic);

					// 停留展示
					yield return new WaitForSeconds(SecondsPerEvent);

					// 背景淡出，收尾后再切下一条
					Background.DOKill();
					Background.DOFade(0f, FadeDuration).SetEase(Ease.InSine);
					yield return new WaitForSeconds(FadeDuration);
				}
			}

			FinishSettlement(); // 所有周播完，通知发起方收尾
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
		}
	}
}
