using System.Collections.Generic;
using cfg.Data;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	public class UIGoalPanelData : UIPanelData
	{
	}
	public partial class UIGoalPanel : UIPanel, IController
	{
		public IArchitecture GetArchitecture() => Global.Interface;

		// 挂在GoalForSelect物体上的GoalGridView，Inspector里连
		[SerializeField] private GoalGridView goalGrid;

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIGoalPanelData ?? new UIGoalPanelData();

			BackBtn.onClick.RemoveAllListeners();
			BackBtn.onClick.AddListener(() =>
			{
				CloseSelf();
			});

			goalGrid.OnItemClicked += HandleGoalClicked;
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			RenderGoalList();
			RefreshSelectedGoal();
		}

		private void HandleGoalClicked(GoalConfig config)
		{
			this.GetModel<PlayerModel>().SelectGoal(config.Id);
			RefreshSelectedGoal();
		}

		// 只显示过了unlockCondition的Goal
		private void RenderGoalList()
		{
			var conditionSystem = this.GetSystem<ConditionSystem>();

			var unlocked = new List<GoalConfig>();
			foreach (var config in TableManager.Instance.Tables.TbGoal.DataList)
			{
				if (conditionSystem.CheckAll(config.UnlockCondition, config.UnlockConditionParam,
						$"Goal {config.Id}({config.Name}) unlock"))
				{
					unlocked.Add(config);
				}
			}

			goalGrid.Render(unlocked);
		}

		// 当前选中的Goal显示在TheGoal和GoalExplanation上
		private void RefreshSelectedGoal()
		{
			var goalId = this.GetModel<PlayerModel>().SelectedGoalId.Value;
			var config = TableManager.Instance.Tables.TbGoal.GetOrDefault(goalId);
			if (config == null)
			{
				TheGoal.text = "";
				GoalExplanation.text = "";
				Debug.LogWarning($"选中的Goal {goalId} 在TbGoal中不存在");
				return;
			}

			TheGoal.text = config.Desc;
			GoalExplanation.text = config.Explanation;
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
