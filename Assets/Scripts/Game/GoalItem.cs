using System;
using cfg.Data;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

// 1.请在菜单 编辑器扩展/Namespace Settings 里设置命名空间
// 2.命名空间更改后，生成代码之后，需要把逻辑代码文件（非 Designer）的命名空间手动更改
namespace QFramework.Example
{
	public partial class GoalItem : ViewController
	{
		// 点条目：只是想看看这个目标的介绍
		public event Action<GoalConfig> OnClicked;
		// 勾Toggle：把它定为玩家的胜利目标
		public event Action<GoalConfig> OnToggled;

		private GoalConfig _config;
		private bool _isSelected;

		private void Awake()
		{
			// Button和本脚本同挂在prefab根上，直接取
			GetComponent<Button>().onClick.AddListener(() =>
			{
				SfxPlayer.Play("Sound/SFX/click3");
				if (_config != null) OnClicked?.Invoke(_config);
			});

			Toggle.onValueChanged.AddListener(isOn =>
			{
				if (_config == null) return;

				if (isOn)
				{
					SfxPlayer.Play("Sound/SFX/dramaticClick");
					OnToggled?.Invoke(_config);
				}
				else if (_isSelected)
				{
					// 目标必须有且只有一个：不允许把已选中的那个取消掉
					Toggle.SetIsOnWithoutNotify(true);
				}
			});
		}

		// SetIsOnWithoutNotify：刷新勾选状态时不能触发onValueChanged，否则会和选择逻辑打架
		public void Bind(GoalConfig config, bool isSelected)
		{
			_config = config;
			_isSelected = isSelected;
			Text.text = config.Name;
			Toggle.SetIsOnWithoutNotify(isSelected);
		}
	}
}
