using System.Collections;
using System.Collections.Generic;
using cfg.Data;
using QFramework.Example;
using UnityEngine;

// 收藏(Pin)的SystemData小列表。之后做成prefab复用到其他Panel时，
// 各面板自己从SystemDataModel读收藏、组Entry、调Render即可
public class PinSystemDataGridView : MonoBehaviour
{
    [SerializeField] private PinSystemDataItem itemPrefab;

    private readonly List<PinSystemDataItem> _itemPool = new List<PinSystemDataItem>();

    public struct Entry
    {
        public SystemDataConfig Config;
        public int Value;
    }

    public void Render(IReadOnlyList<Entry> entries)
    {
        while (_itemPool.Count < entries.Count)
        {
            var item = Instantiate(itemPrefab, transform);
            _itemPool.Add(item);
        }

        for (int i = 0; i < _itemPool.Count; i++)
        {
            bool active = i < entries.Count;
            _itemPool[i].gameObject.SetActive(active);
            if (active)
            {
                _itemPool[i].Bind(entries[i].Config, entries[i].Value);
            }
        }
    }
}
