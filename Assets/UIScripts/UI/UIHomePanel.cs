using System;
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

		// 目标和日期的显示交给Goals这个prefab组件自己管，本面板不参与

		// root上的legacy Animation组件(UIHomePanelAnim)。每次玩家重回本面板时从头重播一次
		[SerializeField] private Animation homeAnim;

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIHomePanelData ?? new UIHomePanelData();

			// 一键回家：不指定入口，所以落在家的默认出生点(InitPos)。
			// 切图本身会走圆形收放过场，这里不用管
			GoHome.onClick.RemoveAllListeners();
			GoHome.onClick.AddListener(() =>
			{
				SfxPlayer.Play("Sound/SFX/openDoor");
				this.SendCommand(new SwitchMapCommand(MapId.Home));
			});

			// 换地图时切换这套HUD：家里能用的功能到外面就该收起来
			this.GetSystem<MapSystem>().OnMapChanged += RefreshForMap;

			// 三个按钮都只是在 Home 之上再开一个面板，不会关掉 HomePanel。
			// 用同步开法拿到panel实例，注册OnClosed：subpanel关掉=玩家重回本面板，重播一次intro动画。
			// （async开法返回IEnumerator、拿不到panel实例，所以这里改同步；本地prefab同步加载无妨）
			ViewGoals.onClick.RemoveAllListeners();
			ViewGoals.onClick.AddListener(() =>
			{
				SfxPlayer.Play("Sound/SFX/flipPage");
				UIKit.OpenPanel<UIGoalPanel>().OnClosed(PlayHomeAnim);
			});

			CheckSystemData.onClick.RemoveAllListeners();
			CheckSystemData.onClick.AddListener(() =>
			{
				SfxPlayer.Play("Sound/SFX/flipPage");
				UIKit.OpenPanel<UIDataMapPanel>().OnClosed(PlayHomeAnim);
			});

			DesignNextMonth.onClick.RemoveAllListeners();
			DesignNextMonth.onClick.AddListener(() =>
			{
				SfxPlayer.Play("Sound/SFX/flipPage");
				UIKit.OpenPanel<UICalendarPanel>().OnClosed(PlayHomeAnim);
			});

			GoToNextMonth.onClick.RemoveAllListeners();
			GoToNextMonth.onClick.AddListener(() =>
			{
				SfxPlayer.Play("Sound/SFX/click3");
				int todayDateKey = this.GetModel<PlayerModel>().Today.Value;

				// 空月保护：本月一条Schedule都没安排时先二次确认，确认了才结算跳月
				if (!this.GetModel<ScheduleModel>().HasAnySchedule(
						GameDate.YearOf(todayDateKey), GameDate.MonthOf(todayDateKey)))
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

		}

		protected override void OnOpen(IUIData uiData = null)
		{
			// 主界面 = 真正进入游戏。地图和角色到这一刻才出现，
			// 免得创角/开场剧情期间在背后穿帮（它们本来是场景里第一帧就存在的物体）
			var mapSystem = this.GetSystem<MapSystem>();
			mapSystem.EnsureMapLoaded();

			// 面板可能是在已经加载好地图之后才打开的，所以这里也要同步一次
			RefreshForMap(mapSystem.CurrentMap);

			// 首次进游戏播一次intro（开场剧情panel会挡住一点，已知可接受）
			PlayHomeAnim();
		}

		// 每次玩家重回本面板时从头重播intro动画。调用点：OnOpen(首次进游戏)、各subpanel的OnClosed回调
		private void PlayHomeAnim()
		{
			if (homeAnim == null) return;
			homeAnim.Rewind(); // 拨回第0帧，保证正在播时也能从头重来
			homeAnim.Play();
		}

		// 家里：显示日程/目标等功能按钮；在外面：只留"回家"
		private void RefreshForMap(MapId mapId)
		{
			bool atHome = mapId == MapId.Home;

			Interactive.gameObject.SetActive(atHome);
			GoHome.gameObject.SetActive(!atHome);

			RefreshLocation(mapId);
		}

		// 地点名直接取TbMap里这张图的Name(如City=>"Sandbox City")，
		// 并把名字里的{User}占位符替换成玩家创角时输入的名字(如"{User}'s Home")
		private void RefreshLocation(MapId mapId)
		{
			if (Location == null) return;

			var mapCfg = TableManager.Instance.Tables.TbMap.GetOrDefault((int)mapId);
			if (mapCfg == null)
			{
				Location.text = string.Empty;
				return;
			}

			string userName = this.GetModel<PlayerModel>().CharacterName.Value;
			Location.text = mapCfg.Name.Replace("{User}", userName);
		}

		protected override void OnClose()
		{
			this.GetSystem<MapSystem>().OnMapChanged -= RefreshForMap;
		}

		protected override void OnShow()
		{
		}

		protected override void OnHide()
		{
		}

	}
}
