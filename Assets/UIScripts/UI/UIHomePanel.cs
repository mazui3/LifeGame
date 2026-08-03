using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	public class UIHomePanelData : UIPanelData
	{
	}
	public partial class UIHomePanel : UIPanel, IController
	{
		public IArchitecture GetArchitecture() => Global.Interface;


		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIHomePanelData ?? new UIHomePanelData();

			// 三个按钮都只是在 Home 之上再开一个面板，不会关掉 HomePanel
			ViewMissions.onClick.RemoveAllListeners();
			ViewMissions.onClick.AddListener(() =>
			{
				UIKit.OpenPanelAsync<UIGoalPanel>().ToAction().Start(this);
			});

			CheckSystemData.onClick.RemoveAllListeners();
			CheckSystemData.onClick.AddListener(() =>
			{
				UIKit.OpenPanelAsync<UIDataMapPanel>().ToAction().Start(this);
			});

			DesignNextMonth.onClick.RemoveAllListeners();
			DesignNextMonth.onClick.AddListener(() =>
			{
				UIKit.OpenPanelAsync<UICalendarPanel>().ToAction().Start(this);
			});

			GoToNextMonth.onClick.RemoveAllListeners();
			GoToNextMonth.onClick.AddListener(() =>
			{
				var todayUnixSeconds = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
					? ES3.Load<long>(LoadingSystem.PlayerTodayDateKey)
					: LoadingSystem.DefaultStartDate;
				var today = GameDate.ToDate(todayUnixSeconds); // 归一后再取年月

				// 空月保护：本月一条Schedule都没安排时先二次确认，确认了才结算跳月
				if (!this.GetModel<ScheduleModel>().HasAnySchedule(today.Year, today.Month))
				{
					UIKit.OpenPanelAsync<UIMsgPanel>(UILevel.PopUI, new UIMsgPanelData
					{
						Message = "No schedule planned this month, are you sure to continue?",
						Button1Text = "No",
						Button2Text = "Yes", // 不填回调：点No只关弹窗，什么都不发生
						OnButton2 = () => this.SendCommand(new SettleMonthCommand())
					}).ToAction().Start(this);
					return;
				}

				this.SendCommand(new SettleMonthCommand());
			});

			// 日期被推进（月结算）时自动刷新日期显示，HomePanel结算时还开着，不能只靠OnOpen
			this.GetModel<PlayerModel>().Today.Register(_ => RefreshTodaysDate())
				.UnRegisterWhenGameObjectDestroyed(gameObject);
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			RefreshTodaysDate();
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

		private void RefreshTodaysDate()
		{
			var todayUnixSeconds = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
				? ES3.Load<long>(LoadingSystem.PlayerTodayDateKey)
				: LoadingSystem.DefaultStartDate;

			var todayDate = GameDate.ToDate(todayUnixSeconds); // 归一后再取日期，避免显示成前一天
			TodaysDate.text = todayDate.ToString("MMM yyyy", CultureInfo.InvariantCulture);
		}
	}
}
