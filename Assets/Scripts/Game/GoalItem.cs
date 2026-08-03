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
		public event Action<GoalConfig> OnClicked;

		private GoalConfig _config;

		private void Awake()
		{
			// Button和本脚本同挂在prefab根上，直接取
			GetComponent<Button>().onClick.AddListener(() =>
			{
				if (_config != null) OnClicked?.Invoke(_config);
			});
		}

		public void Bind(GoalConfig config)
		{
			_config = config;
			Text.text = config.Name;
		}
	}
}
