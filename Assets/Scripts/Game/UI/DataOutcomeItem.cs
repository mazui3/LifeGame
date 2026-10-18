using UnityEngine;
using QFramework;

// 1.请在菜单 编辑器扩展/Namespace Settings 里设置命名空间
// 2.命名空间更改后，生成代码之后，需要把逻辑代码文件（非 Designer）的命名空间手动更改
namespace QFramework.Example
{
	// 月总结里一条收支：Data名(如Cash) + 数量。正数显示+，负数显示-。
	public partial class DataOutcomeItem : ViewController
	{
		public void Bind(string field, int amount)
		{
			if (DataField != null) DataField.text = field;
			// 正数补个+号，负数ToString自带-；0就显示0
			if (DataAmount != null) DataAmount.text = amount > 0 ? $"+{amount}" : amount.ToString();
		}
	}
}
