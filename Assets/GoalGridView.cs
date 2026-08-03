using System;
using System.Collections;
using System.Collections.Generic;
using cfg.Data;
using QFramework.Example;
using UnityEngine;

// 挂在GoalForSelect上：把已解锁的Goal列表渲染成GoalItem，点击转发给面板
public class GoalGridView : MonoBehaviour
{
    [SerializeField] private GoalItem itemPrefab;

    private readonly List<GoalItem> _itemPool = new List<GoalItem>();

    public event Action<GoalConfig> OnItemClicked;

    public void Render(IReadOnlyList<GoalConfig> goals)
    {
        while (_itemPool.Count < goals.Count)
        {
            var item = Instantiate(itemPrefab, transform);
            item.OnClicked += config => OnItemClicked?.Invoke(config); // 只在创建时订阅一次
            _itemPool.Add(item);
        }

        for (int i = 0; i < _itemPool.Count; i++)
        {
            bool active = i < goals.Count;
            _itemPool[i].gameObject.SetActive(active);
            if (active)
            {
                _itemPool[i].Bind(goals[i]);
            }
        }
    }
}
