using System.Collections;
using System.Collections.Generic;
using cfg.Data;
using QFramework.Example;
using UnityEngine;

public class ScheduleGridView : MonoBehaviour
{
    [SerializeField] private ScheduleItem itemPrefab;

    private readonly List<ScheduleItem> _itemPool = new List<ScheduleItem>();

    public void Render(IReadOnlyList<ScheduleConfig> configs)
    {
        // 池子不够就扩容，够用就复用，多余的隐藏（不销毁，切Tab来回切换时避免反复实例化）
        EnsurePoolSize(configs.Count);

        for (int i = 0; i < _itemPool.Count; i++)
        {
            bool active = i < configs.Count;
            _itemPool[i].gameObject.SetActive(active);
            if (active)
            {
                _itemPool[i].Bind(configs[i]); // 这里真正触发 Bind
            }
        }
    }

    private void EnsurePoolSize(int needed)
    {
        while (_itemPool.Count < needed)
        {
            var item = Instantiate(itemPrefab, this.transform);
            _itemPool.Add(item);
        }
    }
}