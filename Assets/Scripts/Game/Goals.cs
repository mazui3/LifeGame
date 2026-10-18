using System.Globalization;
using UnityEngine;
using QFramework;

// 1.请在菜单 编辑器扩展/Namespace Settings 里设置命名空间
// 2.命名空间更改后，生成代码之后，需要把逻辑代码文件（非 Designer）的命名空间手动更改
namespace QFramework.Example
{
	// 显示"当前目标 + 今天的日期"的小组件。自给自足：自己读数据、自己订阅刷新，
	// 所以这个prefab丢进任何面板都能用，宿主面板不需要写代码
	public partial class Goals : ViewController, IController
	{
		public IArchitecture GetArchitecture() => Global.Interface;

		private void OnEnable()
		{
			var playerModel = this.GetModel<PlayerModel>();

			Refresh();

			// 月结算推进日期、或玩家在GoalPanel换了目标时，跟着更新
			playerModel.Today.Register(_ => RefreshDate())
				.UnRegisterWhenGameObjectDestroyed(gameObject);
			playerModel.SelectedGoalId.Register(_ => RefreshGoal())
				.UnRegisterWhenGameObjectDestroyed(gameObject);
		}

		public void Refresh()
		{
			RefreshGoal();
			RefreshDate();
		}

		// 玩家当前选中的胜利目标（与UIGoalPanel的TheGoal同一份文案）
		private void RefreshGoal()
		{
			int goalId = this.GetModel<PlayerModel>().SelectedGoalId.Value;
			var goalCfg = TableManager.Instance.Tables.TbGoal.GetOrDefault(goalId);

			if (goalCfg == null)
			{
				GoalDisplay.text = "";
				Debug.LogWarning($"[Goals] 选中的Goal {goalId} 在TbGoal中不存在");
				return;
			}
			GoalDisplay.text = goalCfg.Desc;
		}

		private void RefreshDate()
		{
			var todayDate = GameDate.ToDate(this.GetModel<PlayerModel>().Today.Value);
			TodaysDate.text = todayDate.ToString("MMM", CultureInfo.InvariantCulture);
			TodaysYear.text = todayDate.ToString("yyyy", CultureInfo.InvariantCulture);
		}
	}
}
