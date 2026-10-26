using System.Collections.Generic;
using cfg.Data;
using cfg.Enum;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	public class UIDataMapPanelData : UIPanelData
	{
	}
	public partial class UIDataMapPanel : UIPanel, IController
	{
		public IArchitecture GetArchitecture() => Global.Interface;

		[SerializeField] private CanvasGroup dataGridGroup;          // 罩住DataList内容的CanvasGroup，整体淡入
		[SerializeField] private CanvasGroup dataInfoTextGroup;
		[SerializeField] private float dataListFadeDuration = 0.3f;
		// DataLists的箱子由legacy clip(auto play, 约0.5s)滑入。移动和淡入同帧会打架，
		// 所以等clip滑完再淡入内容(和UICalendarPanel的gridFadeDelay同套路：先移动、后fade in)。
		[SerializeField] private float dataListFadeDelay = 0.5f;

		// PinData是自给自足的组件：自己读收藏、自己刷新，本面板不用管它
		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIDataMapPanelData ?? new UIDataMapPanelData();

			BackBtn.onClick.RemoveAllListeners();
			BackBtn.onClick.AddListener(() =>
			{
				SfxPlayer.Play("Sound/SFX/closeBook");
				CloseSelf();
			});

			DataGrid.OnItemClicked += config =>
			{
				SfxPlayer.Play("Sound/SFX/click3");
				DataInfoText.text = config.DescInfo;
			};
			DataGrid.OnFavouriteClicked += HandleFavouriteClicked;
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			DataInfoText.text = ""; // 还没点任何条目时不显示说明
			RenderDataList();
		}

		private void HandleFavouriteClicked(SystemDataConfig config)
		{
			SfxPlayer.Play("Sound/SFX/click3");

			var model = this.GetModel<SystemDataModel>();
			if (!model.ToggleFavourite((SystemDataType)config.Id))
			{
				// 满员时添加失败。先只提示，之后想换成Toast/UIMsgPanel再说
				Debug.Log($"最多只能收藏{SystemDataModel.MaxFavouriteCount}项SystemData");
				return;
			}

			// 主列表刷星星颜色；Pin列表由它自己订阅OnFavouritesChanged刷新
			RenderDataList();
		}

		// AlwaysVisible直接显示；NeedUnlock只显示已解锁的；Hidden永不显示
		private void RenderDataList()
		{
			var systemDataSystem = this.GetSystem<SystemDataSystem>();
			var systemDataModel = this.GetModel<SystemDataModel>();

			var entries = new List<SystemDataGridView.Entry>();
			foreach (var config in TableManager.Instance.Tables.TbSystemData.DataList)
			{
				var type = (SystemDataType)config.Id;

				bool visible = config.Visibility == SystemDataVisibility.AlwaysVisible
					|| (config.Visibility == SystemDataVisibility.NeedUnlock
						&& systemDataSystem.IsSystemDataUnlocked(type));
				if (!visible) continue;

				entries.Add(new SystemDataGridView.Entry
				{
					Config = config,
					Value = systemDataSystem.GetSystemDataValue(type),
					IsFavourite = systemDataModel.IsFavourite(type),
					Trend = GetTrendSprite(systemDataSystem.GetTrend(type))
				});
			}

			DataGrid.Render(entries);
		}

		// 三张趋势图只在第一次用到时加载一次
		private Sprite _trendUp, _trendDown, _trendTie;
		private bool _trendSpritesLoaded;

		private Sprite GetTrendSprite(TrendDirection direction)
		{
			if (!_trendSpritesLoaded)
			{
				_trendUp = Resources.Load<Sprite>("Sprites/Info_TrendUp");
				_trendDown = Resources.Load<Sprite>("Sprites/Info_TrendDown");
				_trendTie = Resources.Load<Sprite>("Sprites/Info_TrendTie");
				_trendSpritesLoaded = true;
			}

			switch (direction)
			{
				case TrendDirection.Up: return _trendUp;
				case TrendDirection.Down: return _trendDown;
				default: return _trendTie;
			}
		}

		protected override void OnShow()
		{
			// 放OnShow而不是OnOpen：UIManager先Open()(此时还没SetActive)再Show()里SetActive(true)，
			// 等物体激活、且OnOpen已RenderDataList填好内容后，再淡入才稳。
			dataGridGroup.FadeIn(dataListFadeDuration, dataListFadeDelay);
			dataInfoTextGroup.FadeIn(dataListFadeDuration, dataListFadeDelay);
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
		}
	}
}
