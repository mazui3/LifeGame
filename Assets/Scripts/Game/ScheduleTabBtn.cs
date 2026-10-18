using System;
using cfg.Enum;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

// 1.请在菜单 编辑器扩展/Namespace Settings 里设置命名空间
// 2.命名空间更改后，生成代码之后，需要把逻辑代码文件（非 Designer）的命名空间手动更改
namespace QFramework.Example
{
	public partial class ScheduleTabBtn : ViewController
	{
		public event Action<ScheduleType> OnClicked;

		private ScheduleType _category;

		private void Awake()
		{
			// Button和本脚本同挂在prefab根上，直接取
			GetComponent<Button>().onClick.AddListener(() => OnClicked?.Invoke(_category));
		}

		// background为null时保持prefab里的原图
		public void Bind(ScheduleType category, Sprite background)
		{
			_category = category;
			Name.text = category.ToString();

			if (background != null) GetComponent<Image>().sprite = background;
		}
	}
}
