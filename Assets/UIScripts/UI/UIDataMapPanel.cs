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

		// PinData是自给自足的组件：自己读收藏、自己刷新，本面板不用管它
		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIDataMapPanelData ?? new UIDataMapPanelData();

			BackBtn.onClick.RemoveAllListeners();
			BackBtn.onClick.AddListener(() =>
			{
				CloseSelf();
			});

			DataGrid.OnItemClicked += config => DataInfoText.text = config.DescInfo;
			DataGrid.OnFavouriteClicked += HandleFavouriteClicked;
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			DataInfoText.text = ""; // 还没点任何条目时不显示说明
			RenderDataList();
		}

		private void HandleFavouriteClicked(SystemDataConfig config)
		{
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
					IsFavourite = systemDataModel.IsFavourite(type)
				});
			}

			DataGrid.Render(entries);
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
	}
}
