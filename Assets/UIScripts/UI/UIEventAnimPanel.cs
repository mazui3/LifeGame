using System;
using System.Collections;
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
	}
	public partial class UIEventAnimPanel : UIPanel
	{
		// 每个Event的结算画面停留时长（秒）
		private const float SecondsPerEvent = 2f;
		private const float FadeDuration = 0.6f;  // 背景淡入/淡出时长
		private const float SlideDuration = 0.5f; // 立绘滑入时长

		private Vector2 _charHomePos; // 立绘在prefab里摆的原位，滑入动画的终点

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

		private IEnumerator PlayReport(MonthSettleReport report)
		{
			// "Jan 2025"这样的月份标签，和UIHomePanel的日期显示同风格
			var monthLabel = new DateTime(report.Year, report.Month, 1)
				.ToString("MMM yyyy", CultureInfo.InvariantCulture);

			foreach (var week in report.Weeks)
			{
				foreach (var result in week.Events)
				{
					//TODO 没有触发的event暂时是不显示的
					if (result.Triggered == 0) continue;
					
					TodaysDate.text = $"{monthLabel} {Ordinal(week.WeekIndex)} Week";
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

			CloseSelf(); // 所有周播完，关闭面板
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
		}
	}
}
