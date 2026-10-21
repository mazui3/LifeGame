using System.Collections.Generic;
using QFramework.Example;
using UnityEngine;

// 月总结用的嵌套网格：每个event一行(SummaryDataItem)，行内再列出该event的收支明细(DataOutcomeItem)。
// 用法与SystemDataGridView一致：面板把数据整理成List<SummaryEventEntry>，调Render即可。
public class SummaryDataGridView : MonoBehaviour
{
    [SerializeField] private SummaryDataItem itemPrefab;

    private readonly List<SummaryDataItem> _itemPool = new List<SummaryDataItem>();

    public void Render(IReadOnlyList<SummaryEventEntry> entries)
    {
        int count = entries != null ? entries.Count : 0;

        // 池子不够就扩容，够用就复用，多余的隐藏（与SystemDataGridView同套路）
        while (_itemPool.Count < count)
        {
            _itemPool.Add(Instantiate(itemPrefab, transform));
        }

        for (int i = 0; i < _itemPool.Count; i++)
        {
            bool active = i < count;
            _itemPool[i].gameObject.SetActive(active);
            if (active) _itemPool[i].Bind(entries[i]);
        }
    }
}

// 一行event的数据：事件名 + 成功/总次数 + 该event带来的若干收支
public class SummaryEventEntry
{
    public string EventName;
    public int SuccessCount;
    public int TotalCount;
    public IReadOnlyList<OutcomeEntry> Outcomes;
}

// 一条收支：Data名 + 数量(正=收益，负=亏损)
public struct OutcomeEntry
{
    public string DataField;
    public int Amount;

    public OutcomeEntry(string dataField, int amount)
    {
        DataField = dataField;
        Amount = amount;
    }
}
