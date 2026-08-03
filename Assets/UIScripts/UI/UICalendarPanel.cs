using System;
using System.Collections.Generic;
using System.Linq;
using cfg.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using QFramework;
using cfg.Enum;

namespace QFramework.Example
{
	public class UICalendarPanelData : UIPanelData
	{
	}
	public partial class UICalendarPanel : UIPanel, IController
	{
		private int _displayYear;
		private int _displayMonth;

		[SerializeField] private CalendarGridView calendarGridView;
		[SerializeField] private ScheduleGridView scheduleGridView;
		
		[SerializeField] private Button tabButtonPrefab; // Tab按钮prefab，按玩家已解锁的Schedule分类动态生成

		public IArchitecture GetArchitecture() => Global.Interface;

		private ScheduleType _currentCategory;

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UICalendarPanelData ?? new UICalendarPanelData();

			BackBtn.onClick.RemoveAllListeners();
			BackBtn.onClick.AddListener(() =>
			{
				CloseSelf();
			});

			calendarGridView.OnScheduleDropped += HandleScheduleDropped;

			// 从存档读玩家当前游戏日期，初始化日历显示的年月（与UIHomePanel.RefreshTodaysDate保持一致）
			var todayUnixSeconds = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
				? ES3.Load<long>(LoadingSystem.PlayerTodayDateKey)
				: LoadingSystem.DefaultStartDate;
			var todayDate = GameDate.ToDate(todayUnixSeconds); // 归一后再取年月，避免月初被读成上个月
			_displayYear = todayDate.Year;
			_displayMonth = todayDate.Month;
			RefreshView();

			BuildTabButtons();
		}

		// 一个分类只要有任意一条Schedule满足PreCondition，就视为该Tab已解锁
		private List<ScheduleType> GetUnlockedCategories()
		{
			var scheduleSystem = this.GetSystem<ScheduleSystem>();
			var allConfigs = TableManager.Instance.Tables.TbSchedule.DataList;

			var unlocked = new List<ScheduleType>();
			foreach (ScheduleType category in Enum.GetValues(typeof(ScheduleType)))
			{
				bool hasUnlockedSchedule = allConfigs.Any(c => c.ScheduleCategory == category && scheduleSystem.CheckAllConditions(c));
				if (hasUnlockedSchedule) unlocked.Add(category);
			}
			return unlocked;
		}

		private void BuildTabButtons()
		{
			foreach (Transform child in ScheduleTabHeader)
			{
				Destroy(child.gameObject);
			}

			var unlockedCategories = GetUnlockedCategories();
			foreach (var category in unlockedCategories)
			{
				var tabButton = Instantiate(tabButtonPrefab, ScheduleTabHeader);
				var label = tabButton.GetComponentInChildren<TMP_Text>();
				if (label != null) label.text = category.ToString();
				tabButton.onClick.AddListener(() => SwitchTab(category));
			}

			if (unlockedCategories.Count > 0)
			{
				SwitchTab(unlockedCategories[0]); // 默认打开第一个已解锁的Tab
			}
		}

		private void SwitchTab(ScheduleType category)
		{
			_currentCategory = category;

			var allConfigs = TableManager.Instance.Tables.TbSchedule.DataList; // 具体API名以你项目Luban配置为准
			var filtered = allConfigs.Where(c => c.ScheduleCategory == category).ToList();

			scheduleGridView.Render(filtered);
		}
		
		// 原来 CalendarPanelController 的内容原样搬过来
		private void HandleScheduleDropped(int year, int month, int day, int scheduleConfigId)
		{
			this.SendCommand(new AddScheduleToCalendarCommand(year, month, day, scheduleConfigId));
			RefreshView(); // 从Model重读本月数据重新Render：添加成功时段格才会亮，被拒绝则维持原样
		}
		
		protected override void OnOpen(IUIData uiData = null)
		{
		}
		
		protected override void OnShow()
		{
		}
		
		protected override void OnHide()
		{
		}
		
		protected override void OnClose()
		{
			calendarGridView.OnScheduleDropped -= HandleScheduleDropped;
		}
		
		private void RefreshView()
		{
			var monthlyData = this.GetModel<ScheduleModel>().GetMonthlySchedule(_displayYear, _displayMonth);
			calendarGridView.Render(_displayYear, _displayMonth, monthlyData);
		}

		public void OnClickNextMonth()
		{
			_displayMonth++;
			if (_displayMonth > 12) { _displayMonth = 1; _displayYear++; }
			RefreshView();
		}
		
	}
}
