using System;
using System.Collections.Generic;
using UnityEngine;
using QFramework;
using TMPro;
using UnityEngine.EventSystems;

// 1.请在菜单 编辑器扩展/Namespace Settings 里设置命名空间
// 2.命名空间更改后，生成代码之后，需要把逻辑代码文件（非 Designer）的命名空间手动更改
namespace QFramework.Example
{
	public partial class CalendarCell : ViewController, IDropHandler

	{
		// 用C#原生event，不用UnityEvent——更轻量，也不用在Inspector里手动连线
		public event Action<int, int, int, int> OnScheduleDropped; // year, month, day, scheduleConfigId
    
		[SerializeField] private TMP_Text dayLabel;
		[SerializeField] private Transform holidayLabel;
		[SerializeField] private CanvasGroup canvasGroup; // 控制padding格的视觉弱化
		// [SerializeField] private GameObject scheduleContentRoot;

		private int _year, _month, _day;
		private bool _isPadding;

		public void Bind(int year, int month, int day, bool isHoliday, List<ScheduleInstance> schedules)
		{
			_year = year; _month = month; _day = day;
			_isPadding = false;

			dayLabel.text = day.ToString();
			holidayLabel.gameObject.SetActive(isHoliday);
			canvasGroup.alpha = 1f;
			canvasGroup.blocksRaycasts = true; // 允许Drop
   
			RefreshVisual(schedules);
		}

		public void BindPadding(int displayDay, bool isNextMonth)
		{
			_isPadding = true;
			dayLabel.text = displayDay.ToString();
			holidayLabel.gameObject.SetActive(false); // padding格不显示节日角标
			canvasGroup.alpha = 0.35f; // 灰掉，视觉上表示不属于本月
			canvasGroup.blocksRaycasts = false; // 禁止拖拽Drop进来，逻辑上锁死
			RefreshVisual(null); // padding格不属于本月，三个时段格全部隐藏
		}

		public void OnDrop(PointerEventData eventData)
		{
			if (_isPadding) return;

			var icon = eventData.pointerDrag?.GetComponent<ScheduleDragIcon>();
			if (icon == null) return;
			
			OnScheduleDropped?.Invoke(_year, _month, _day, icon.ScheduleConfigId);
		}

		// 一天3个时段(早/午/晚)。按当天已安排的Schedule依次占格：TimeCost是几就占几个时段格，
		// 每个被占的格显示该Schedule的icon，剩余时段格隐藏
		private void RefreshVisual(List<ScheduleInstance> schedules)
		{
			var slots = new[] { ScheduleContent1, ScheduleContent2, ScheduleContent3 };
			int slotIndex = 0;

			if (schedules != null)
			{
				foreach (var instance in schedules)
				{
					var cfg = TableManager.Instance.Tables.TbSchedule.Get(instance.ScheduleConfigId);
					if (cfg == null) continue;

					// Icon暂未配置时sprite为null，格子显示为纯色块，至少能看出时段被占用
					var sprite = string.IsNullOrEmpty(cfg.Icon) ? null : Resources.Load<Sprite>(cfg.Icon);

					for (int i = 0; i < cfg.TimeCost && slotIndex < slots.Length; i++)
					{
						slots[slotIndex].gameObject.SetActive(true);
						slots[slotIndex].sprite = sprite;
						slotIndex++;
					}
				}
			}

			for (; slotIndex < slots.Length; slotIndex++)
			{
				slots[slotIndex].gameObject.SetActive(false);
			}
		}
	}
}
