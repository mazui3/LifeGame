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

		// PinData还没走QF bind，先用SerializeField在Inspector里连（挂在PinData物体上的PinSystemDataGridView）
		[SerializeField] private PinSystemDataGridView pinGrid;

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
			RenderPinList();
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

			// 收藏态变了：主列表刷星星颜色，Pin列表刷条目
			RenderDataList();
			RenderPinList();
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

		// 按收藏顺序渲染Pin小列表；没有收藏时自然渲染为空
		private void RenderPinList()
		{
			var systemDataSystem = this.GetSystem<SystemDataSystem>();
			var tables = TableManager.Instance.Tables;

			var entries = new List<PinSystemDataGridView.Entry>();
			foreach (var typeId in this.GetModel<SystemDataModel>().Favourites)
			{
				var config = tables.TbSystemData.GetOrDefault((SystemDataType)typeId);
				if (config == null) continue;

				entries.Add(new PinSystemDataGridView.Entry
				{
					Config = config,
					Value = systemDataSystem.GetSystemDataValue((SystemDataType)typeId)
				});
			}

			pinGrid.Render(entries);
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
