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

		// 三块区域各自整体淡入。本Panel有legacy clip(auto play, 约0.42s)把Notebook/TheGoal/GoalExplanation
		// 移动+旋转入场，移动和淡入同帧会打架，所以等clip结束后再淡入
		// (和UICalendarPanel/UIDataMapPanel同套路：先动画、后fade in)。
		[SerializeField] private CanvasGroup notebookGroup;
		[SerializeField] private CanvasGroup goalExplanationGroup;
		[SerializeField] private CanvasGroup theGoalGroup;
		[SerializeField] private float regionFadeDuration = 0.3f;
		[SerializeField] private float regionFadeDelay = 0.42f;    // 约等于legacy clip长度(0.4166s)，clip动完紧接着淡入

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIGoalPanelData ?? new UIGoalPanelData();

			BackBtn.onClick.RemoveAllListeners();
			BackBtn.onClick.AddListener(() =>
			{
				SfxPlayer.Play("Sound/SFX/closeBook");
				CloseSelf();
			});

			goalGrid.OnItemClicked += ShowGoalInfo;   // 点条目：只看介绍，不改选择
			goalGrid.OnItemToggled += HandleGoalToggled; // 勾Toggle：才真的定为胜利目标
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			RenderGoalList();

			// 打开时先展示当前选中的目标
			var selected = TableManager.Instance.Tables.TbGoal
				.GetOrDefault(this.GetModel<PlayerModel>().SelectedGoalId.Value);
			ShowGoalInfo(selected);
		}

		private void HandleGoalToggled(GoalConfig config)
		{
			this.GetModel<PlayerModel>().SelectGoal(config.Id);

			RenderGoalList();     // 重刷各条的勾选状态，其余的自动取消
			ShowGoalInfo(config); // 顺便把介绍切到刚选中的这个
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

			goalGrid.Render(unlocked, this.GetModel<PlayerModel>().SelectedGoalId.Value);
		}

		// 把某个Goal的名字和介绍显示到TheGoal / GoalExplanation上（纯展示，不改选择）
		private void ShowGoalInfo(GoalConfig config)
		{
			if (config == null)
			{
				TheGoalText.text = "";
				GoalExplanationText.text = "";
				return;
			}

			TheGoalText.text = config.Desc;
			GoalExplanationText.text = config.Explanation;
		}

		protected override void OnShow()
		{
			// 放OnShow而不是OnOpen：UIManager先Open()(还没SetActive)再Show()里SetActive(true)。
			// 此时物体已激活、OnOpen也把内容填好了。delay等legacy clip动完再淡入。
			notebookGroup.FadeIn(regionFadeDuration, regionFadeDelay);
			goalExplanationGroup.FadeIn(regionFadeDuration, regionFadeDelay);
			theGoalGroup.FadeIn(regionFadeDuration, regionFadeDelay);
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
		}
	}
}
