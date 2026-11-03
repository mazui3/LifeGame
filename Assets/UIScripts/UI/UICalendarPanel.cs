using System;
using System.Collections.Generic;
using System.Linq;
using cfg.Data;
using DG.Tweening;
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
		
		[SerializeField] private ScheduleTabBtn tabButtonPrefab; // Tab按钮prefab，按玩家已解锁的Schedule分类动态生成

		[SerializeField] private ScheduleNote scheduleNote; // hover ScheduleItem时弹出的说明条，面板里留的这一个

		// 入场动画：Calendar旋转/scheduleBook锚点这类固定层级录在legacy clip里(auto play)；
		// 下面这些是动态生成的内容(tab是Instantiate的、Grid格子是Render出来的)，clip绑不上路径，改用代码+DOTween。
		[SerializeField] private CanvasGroup scheduleGridGroup; // ScheduleGrid内容根上的CanvasGroup，整体淡入
		[SerializeField] private CanvasGroup calendarGridGroup; // CalendarGrid内容根上的CanvasGroup，整体淡入
		[SerializeField] private float gridFadeDuration = 0.3f;
		// 两个Grid是Calendar(旋转)/ScheduleBook(飞入)的子物体。legacy clip同帧开始那段位移很抢眼，
		// 0.5s的alpha淡入埋在位移底下根本看不出来(看着像"直接出现")。等book落位(约0.41s)后再淡，才看得见。
		// 想回到"和book同时淡入"把这个值设0即可。
		[SerializeField] private float gridFadeDelay = 0.4f;
		[SerializeField] private float tabStagger = 0.06f;      // 相邻tab出现的间隔
		[SerializeField] private float tabPopDuration = 0.25f;

		public IArchitecture GetArchitecture() => Global.Interface;

		private ScheduleType _currentCategory;

#if UNITY_EDITOR
		// ---- 作弊(仅编辑器)：面板打开时连敲 C C C，把当前显示月份所有空闲时段塞满 CityWalk ----
		// KeyCode.C 判的是物理按键，大小写/Shift/CapsLock 都不影响，CCC 或 ccc 都认。
		private const int CityWalkScheduleId = 8;        // TbSchedule 里 CityWalk 的主键
		private const KeyCode CheatKey = KeyCode.C;
		private const int CheatKeyRepeat = 3;            // 连敲几次触发
		private const float CheatKeyResetSeconds = 1f;   // 相邻两次间隔超过这个秒数就重新计数
		private int _cheatKeyCount;
		private float _lastCheatKeyTime;
#endif

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UICalendarPanelData ?? new UICalendarPanelData();

			BackBtn.onClick.RemoveAllListeners();
			BackBtn.onClick.AddListener(() =>
			{
				SfxPlayer.Play("Sound/SFX/closeBook");
				CloseSelf();
			});

			calendarGridView.OnScheduleDropped += HandleScheduleDropped;
			calendarGridView.OnScheduleRemoved += HandleScheduleRemoved;

			// 从存档读玩家当前游戏日期，初始化日历显示的年月（与UIHomePanel.RefreshTodaysDate保持一致）
			var todayDateKey = ES3.KeyExists(LoadingSystem.PlayerTodayDateKey)
				? ES3.Load<int>(LoadingSystem.PlayerTodayDateKey)
				: LoadingSystem.DefaultStartDate;
			var todayDate = GameDate.ToDate(todayDateKey);
			_displayYear = todayDate.Year;
			_displayMonth = todayDate.Month;
			RefreshView();

			BuildTabButtons();

			// hover说明条：登记成全局唯一实例，默认收起。放这里而不是ScheduleNote.Awake里，
			// 是因为这物体默认可能是隐藏的，隐藏GameObject的Awake不会跑。
			ScheduleNote.Instance = scheduleNote;
			if (scheduleNote != null) scheduleNote.Hide();

			// 日程放置被拒（时段满/时间条件不符/未解锁）时弹Toast提示原因。
			// 事件由AddScheduleToCalendarCommand发出；随面板销毁自动反注册
			this.RegisterEvent<ScheduleAddFailedEvent>(OnScheduleAddFailed)
				.UnRegisterWhenGameObjectDestroyed(gameObject);
		}

		private void OnScheduleAddFailed(ScheduleAddFailedEvent e)
		{
			UIKit.OpenPanelAsync<UIToastPanel>(UILevel.PopUI, new UIToastPanelData { Message = e.Reason })
				.ToAction().Start(this);
		}

		// 一个分类只要有任意一条Schedule满足PreCondition，就视为该Tab已解锁
		private List<ScheduleType> GetUnlockedCategories()
		{
			var scheduleSystem = this.GetSystem<ScheduleSystem>();
			var allConfigs = TableManager.Instance.Tables.TbSchedule.DataList;

			// 只统计玩家可选的日程：某个分类下如果只有IsLocked的日程，
			// 这个Tab点开会是空的，不该显示出来
			var unlocked = new List<ScheduleType>();
			foreach (ScheduleType category in Enum.GetValues(typeof(ScheduleType)))
			{
				bool hasUnlockedSchedule = allConfigs.Any(c =>
					c.ScheduleCategory == category && !c.IsLocked && scheduleSystem.CheckAllConditions(c));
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

			var tabSprites = LoadTabSprites();
			var unlockedCategories = GetUnlockedCategories();
			for (int i = 0; i < unlockedCategories.Count; i++)
			{
				// 按生成顺序换背景色，图不够用时统一回落到第一张
				Sprite background = null;
				if (tabSprites.Count > 0) background = i < tabSprites.Count ? tabSprites[i] : tabSprites[0];

				var tabButton = Instantiate(tabButtonPrefab, ScheduleTabHeader);
				tabButton.Bind(unlockedCategories[i], background);
				tabButton.OnClicked += SwitchTab;
			}

			if (unlockedCategories.Count > 0)
			{
				SwitchTab(unlockedCategories[0]); // 默认打开第一个已解锁的Tab
			}
		}

		// Tab背景图：Sprites/ScheduleTabs/Tab1、Tab2……按编号顺序找，
		// 断号即停，所以以后往那个文件夹里加Tab6会被自动用上，代码不用改
		private List<Sprite> LoadTabSprites()
		{
			var sprites = new List<Sprite>();
			for (int i = 1; ; i++)
			{
				var sprite = Resources.Load<Sprite>($"Sprites/ScheduleTabs/Tab{i}");
				if (sprite == null) break;
				sprites.Add(sprite);
			}

			if (sprites.Count == 0)
			{
				Debug.LogWarning("[UICalendarPanel] Resources/Sprites/ScheduleTabs 下没找到Tab1开头的图，Tab背景保持prefab原样");
			}
			return sprites;
		}

		private void SwitchTab(ScheduleType category)
		{
			_currentCategory = category;

			// IsLocked的是系统按玩家状态自动安排的（如工作日上班），
			// 玩家既不能拖也不能删，所以不出现在可选列表里。
			// 还要过CheckAllConditions：precondition没满足的（如Cooking需要Lifestyle搜索≥10）
			// 拖上去也会被AddScheduleToCalendarCommand拒，所以干脆不列出来，口径与drop一致。
			var scheduleSystem = this.GetSystem<ScheduleSystem>();
			var allConfigs = TableManager.Instance.Tables.TbSchedule.DataList;
			var filtered = allConfigs
				.Where(c => c.ScheduleCategory == category && !c.IsLocked && scheduleSystem.CheckAllConditions(c))
				.ToList();
			SfxPlayer.Play("Sound/SFX/click3");
			scheduleGridView.Render(filtered);
		}
		
		// 原来 CalendarPanelController 的内容原样搬过来
		private void HandleScheduleDropped(int year, int month, int day, int scheduleConfigId)
		{
			SfxPlayer.Play("Sound/SFX/click3");
			this.SendCommand(new AddScheduleToCalendarCommand(year, month, day, scheduleConfigId));
			RefreshView(); // 从Model重读本月数据重新Render：添加成功时段格才会亮，被拒绝则维持原样
		}

		// 双击删除：删完重新Render，剩下的日程会自动排成新的组合布局
		private void HandleScheduleRemoved(int instanceId)
		{
			this.SendCommand(new RemoveScheduleCommand(instanceId));
			RefreshView();
		}
		
		protected override void OnOpen(IUIData uiData = null)
		{
		}

		// 动态内容的入场：两个Grid整体淡入(等book落位后，见gridFadeDelay) + TabHeader逐个从下往上冒出来。
		private void PlayEntrance()
		{
			FadeIn(scheduleGridGroup);
			FadeIn(calendarGridGroup);
			StaggerTabs();
		}

		// 淡入用CanvasGroup.alpha：一个CanvasGroup罩住底下所有动态格子，一次全淡，不用逐个Image/Text处理。
		// 实际淡入逻辑走通用的 CanvasGroupFadeExtensions.FadeIn（见UIDataMapPanel等也在用）。
		private void FadeIn(CanvasGroup group)
		{
			group.FadeIn(gridFadeDuration, gridFadeDelay);
		}

		// Tab是运行时Instantiate的，录不进clip；这里遍历已生成的tab，按序错开delay做"一个一个"从下往上冒出来。
		// ScheduleTabHeader挂了HorizontalLayoutGroup，会每次重建都把子物体的anchoredPosition改回去，
		// 所以位移动画要：先让layout算出最终位置→禁用layout(不再被拉回)→把tab压到下方→DOTween移回原位。
		private void StaggerTabs()
		{
			var layout = ScheduleTabHeader.GetComponent<UnityEngine.UI.LayoutGroup>();

			// 先用layout把每个tab摆到最终位置，记下来作为移动终点
			if (layout != null) layout.enabled = true;
			LayoutRebuilder.ForceRebuildLayoutImmediate(ScheduleTabHeader);

			int count = ScheduleTabHeader.childCount;
			var targetPositions = new Vector2[count];
			for (int i = 0; i < count; i++)
			{
				targetPositions[i] = ((RectTransform)ScheduleTabHeader.GetChild(i)).anchoredPosition;
			}

			if (layout != null) layout.enabled = false; // 冻结，之后的位移才不会被layout覆盖

			for (int i = 0; i < count; i++)
			{
				var tab = (RectTransform)ScheduleTabHeader.GetChild(i);
				tab.DOKill();

				Vector2 target = targetPositions[i];
				float height = tab.rect.height;                              // 它们高度多少，y就往下减多少
				tab.anchoredPosition = new Vector2(target.x, target.y - height);

				// 从下到上：底部先播。若发现排反了(布局把index0放底部)，把下面改成 i * tabStagger
				float delay = i * tabStagger; //(count - 1 - i) * tabStagger;
				tab.DOAnchorPosY(target.y, tabPopDuration).SetDelay(delay).SetEase(Ease.Linear).SetLink(gameObject);
			}
		}

		protected override void OnShow()
		{
			// 放在OnShow而不是OnOpen：UIManager是先Open()再Show()，Show()里才SetActive(true)。
			// 入场动画(尤其tab位置、LayoutGroup重建)要在物体已激活后做才稳。
			PlayEntrance();
		}
		
		protected override void OnHide()
		{
		}
		
		protected override void OnClose()
		{
			calendarGridView.OnScheduleDropped -= HandleScheduleDropped;

			// 面板销毁，别让静态Instance指向已销毁对象（否则下次?.判空也判不出来，Unity的"假null")
			if (ScheduleNote.Instance == scheduleNote) ScheduleNote.Instance = null;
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

#if UNITY_EDITOR
		// 作弊快捷键：面板打开(Update只在物体激活时跑)时连敲 CheatKeyRepeat 次 C
		// (相邻间隔不超过 CheatKeyResetSeconds)即触发——把当前月空闲时段塞满 CityWalk。
		private void Update()
		{
			if (!Input.GetKeyDown(CheatKey)) return;

			if (Time.unscaledTime - _lastCheatKeyTime > CheatKeyResetSeconds) _cheatKeyCount = 0;
			_lastCheatKeyTime = Time.unscaledTime;
			_cheatKeyCount++;

			if (_cheatKeyCount >= CheatKeyRepeat)
			{
				_cheatKeyCount = 0;
				CheatFillFreeSlotsWithCityWalk();
			}
		}

		// 把当前显示月份每一天的空闲时段全部塞满 CityWalk，再刷新日历视觉。
		// 复用 TryPlaceSchedule(内部查时段容量 MaxTimePerDay 和时间条件)：每天循环放到放不下为止。
		// CityWalk 的 timeCondition 是 Everyday，所以只会被"当天时段已满"挡住，正好填满空闲格。
		private void CheatFillFreeSlotsWithCityWalk()
		{
			var cfg = TableManager.Instance.Tables.TbSchedule.GetOrDefault(CityWalkScheduleId);
			if (cfg == null)
			{
				Debug.LogError($"[作弊] TbSchedule 里找不到 CityWalk(id={CityWalkScheduleId})");
				return;
			}

			var scheduleSystem = this.GetSystem<ScheduleSystem>();
			int daysInMonth = DateTime.DaysInMonth(_displayYear, _displayMonth);
			int placed = 0;
			for (int day = 1; day <= daysInMonth; day++)
			{
				// 每天最多放 MaxTimePerDay 个(CityWalk timeCost=1)，放到 TryPlaceSchedule 因容量不足返回 false 为止；
				// 用 MaxTimePerDay 当硬上限兜底，杜绝任何意外的死循环
				for (int guard = 0; guard < ScheduleSystem.MaxTimePerDay; guard++)
				{
					if (!scheduleSystem.TryPlaceSchedule(cfg, _displayYear, _displayMonth, day, "作弊:CityWalk填满", out _))
						break;
					placed++;
				}
			}

			Debug.Log($"[作弊] {_displayYear}-{_displayMonth} 塞入 {placed} 个 CityWalk，已填满所有空闲时段");
			SfxPlayer.Play("Sound/SFX/click3");
			RefreshView(); // 从Model重读本月数据重新Render，格子立刻亮起来
		}
#endif

	}
}
