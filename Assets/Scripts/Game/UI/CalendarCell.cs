using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using QFramework;
using TMPro;
using UnityEngine.EventSystems;

// 1.请在菜单 编辑器扩展/Namespace Settings 里设置命名空间
// 2.命名空间更改后，生成代码之后，需要把逻辑代码文件（非 Designer）的命名空间手动更改
namespace QFramework.Example
{
	public partial class CalendarCell : ViewController, IPointerClickHandler

	{
		// 用C#原生event，不用UnityEvent——更轻量，也不用在Inspector里手动连线
		public event Action<int, int, int, int> OnScheduleDropped; // year, month, day, scheduleConfigId
		public event Action<int> OnScheduleRemoved;                // 双击某个日程图标要求删除，参数是instanceId

		[SerializeField] private TMP_Text dayLabel;
		[SerializeField] private Transform holidayLabel;
		[SerializeField] private CanvasGroup canvasGroup; // 控制padding格的视觉弱化
		// [SerializeField] private GameObject scheduleContentRoot;

		private const int LockedInstanceId = -1; // 占位：表示这条日程锁定、不可删

		private int _year, _month, _day;
		private bool _isPadding;

		// 当前显示出来的每个格子对应哪条日程，双击时靠它反查要删谁。
		// 配表里IsLocked的日程(如工作日上班)不进这张表，等于不可删
		private readonly Dictionary<GameObject, int> _slotToInstanceId = new Dictionary<GameObject, int>();

		public void Bind(int year, int month, int day, bool isHoliday, List<ScheduleInstance> schedules)
		{
			_year = year; _month = month; _day = day;
			_isPadding = false;

			dayLabel.text = day.ToString();
			holidayLabel.gameObject.SetActive(isHoliday);
			canvasGroup.alpha = 1f;
			canvasGroup.blocksRaycasts = true; // 允许被点击命中（放置日程/双击删除都靠射线打到本格）
   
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

		// 由跟随鼠标的ScheduleDragIcon在“第二次点击”命中本格时调用，把日程挂到这一天。
		// padding格（非本月）直接拒绝，返回值表示是否真的放置成功
		public bool PlaceSchedule(int scheduleConfigId)
		{
			if (_isPadding) return false;

			OnScheduleDropped?.Invoke(_year, _month, _day, scheduleConfigId);
			return true;
		}

		// 双击日程图标 = 删掉这条安排。
		// 点击事件会从被点中的格子冒泡到本Cell，靠pointerCurrentRaycast反查是哪个格子
		public void OnPointerClick(PointerEventData eventData)
		{
			if (_isPadding) return;
			if (eventData.clickCount < 2) return;

			var clicked = eventData.pointerCurrentRaycast.gameObject;
			if (clicked == null) return;

			if (!_slotToInstanceId.TryGetValue(clicked, out int instanceId)) return;

			if (instanceId == LockedInstanceId)
			{
				// TODO Toast做好后在这里提示"这条日程是固定安排，不能取消"
				Debug.Log("[CalendarCell] 这条日程被锁定，不能删除");
				return;
			}

			OnScheduleRemoved?.Invoke(instanceId);
		}

		// 一天3个时段。按当天日程的时长"组合"整块切换布局：
		// 1+1+1 / 2+1 / 1+2 / 3 各有一套预排好的格子，一次只开一套，
		// 一个日程无论占几格都只显示一个icon（不再把同一张图铺满多格）
		private void RefreshVisual(List<ScheduleInstance> schedules)
		{
			Layout111.gameObject.SetActive(false);
			Layout21.gameObject.SetActive(false);
			Layout12.gameObject.SetActive(false);
			Layout3.gameObject.SetActive(false);
			_slotToInstanceId.Clear();

			if (schedules == null || schedules.Count == 0) return;

			// 按当天的安排顺序取出(时长, 图标, 实例id)
			var costs = new List<int>();
			var sprites = new List<Sprite>();
			var instanceIds = new List<int>();
			foreach (var instance in schedules)
			{
				var cfg = TableManager.Instance.Tables.TbSchedule.GetOrDefault(instance.ScheduleConfigId);
				if (cfg == null) continue;

				costs.Add(cfg.TimeCost);
				// Icon没配时sprite为null，格子显示为纯色块，至少能看出时段被占用
				sprites.Add(string.IsNullOrEmpty(cfg.Icon) ? null : Resources.Load<Sprite>(cfg.Icon));
				// 锁定的日程用-1占位：格子照常显示，但双击时查不到实例id，删不掉
				instanceIds.Add(cfg.IsLocked ? LockedInstanceId : instance.InstanceId);
			}
			if (costs.Count == 0) return;

			// 用第一条(必要时第二条)的时长就能确定是哪种组合
			if (costs[0] >= 3)
			{
				Layout3.gameObject.SetActive(true);
				SetSlot(L3Slot1, sprites, instanceIds, 0);
			}
			else if (costs[0] == 2)
			{
				Layout21.gameObject.SetActive(true); // 2+1，只有一条时右边那格空着
				SetSlot(L21Slot1, sprites, instanceIds, 0);
				SetSlot(L21Slot2, sprites, instanceIds, 1);
			}
			else if (costs.Count > 1 && costs[1] == 2)
			{
				Layout12.gameObject.SetActive(true);
				SetSlot(L12Slot1, sprites, instanceIds, 0);
				SetSlot(L12Slot2, sprites, instanceIds, 1);
			}
			else
			{
				Layout111.gameObject.SetActive(true); // 1 / 1+1 / 1+1+1
				SetSlot(L111Slot1, sprites, instanceIds, 0);
				SetSlot(L111Slot2, sprites, instanceIds, 1);
				SetSlot(L111Slot3, sprites, instanceIds, 2);
			}
		}

		// 这一格有对应的日程就显示它的icon并记下是哪条，没有就整格隐藏
		private void SetSlot(Image slot, List<Sprite> sprites, List<int> instanceIds, int index)
		{
			bool used = index < sprites.Count;
			slot.gameObject.SetActive(used);
			if (!used) return;

			slot.sprite = sprites[index];
			// 锁定的日程登记成LockedInstanceId，双击时好识别出来给玩家提示
			_slotToInstanceId[slot.gameObject] = instanceIds[index];
		}
	}
}
