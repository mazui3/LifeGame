using System.Collections.Generic;
using UnityEngine;
using QFramework;

// 1.请在菜单 编辑器扩展/Namespace Settings 里设置命名空间
// 2.命名空间更改后，生成代码之后，需要把逻辑代码文件（非 Designer）的命名空间手动更改
namespace QFramework.Example
{
	// 月总结里的一行：一个event的名字、成功/总次数，以及它带来的收支明细(内嵌一列DataOutcomeItem)。
	// 明细数量不定，这里自己维护一个小对象池，挂在EventOutcome容器下。
	public partial class SummaryDataItem : ViewController
	{
		[Tooltip("一条收支的预制体(DataOutcomeItem)")]
		[SerializeField] private DataOutcomeItem outcomePrefab;

		private readonly List<DataOutcomeItem> _outcomePool = new List<DataOutcomeItem>();

		public void Bind(SummaryEventEntry entry)
		{
			if (EventItemName != null) EventItemName.text = entry.EventName;
			if (EventItemCount != null) EventItemCount.text = $"{entry.SuccessCount}/{entry.TotalCount}";

			RenderOutcomes(entry.Outcomes);
		}

		// 收支明细：不够扩容、复用、多余隐藏
		private void RenderOutcomes(IReadOnlyList<OutcomeEntry> outcomes)
		{
			int count = outcomes != null ? outcomes.Count : 0;

			while (_outcomePool.Count < count)
			{
				_outcomePool.Add(Instantiate(outcomePrefab, EventOutcome));
			}

			for (int i = 0; i < _outcomePool.Count; i++)
			{
				bool active = i < count;
				_outcomePool[i].gameObject.SetActive(active);
				if (active) _outcomePool[i].Bind(outcomes[i].DataField, outcomes[i].Amount);
			}
		}
	}
}
