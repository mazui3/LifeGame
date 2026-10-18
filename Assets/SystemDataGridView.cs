using System;
using System.Collections;
using System.Collections.Generic;
using cfg.Data;
using QFramework.Example;
using UnityEngine;

public class SystemDataGridView : MonoBehaviour
{
    [SerializeField] private SystemDataItem itemPrefab;

    private readonly List<SystemDataItem> _itemPool = new List<SystemDataItem>();

    // 自己不处理点击，转发给面板决定做什么
    public event Action<SystemDataConfig> OnItemClicked;
    public event Action<SystemDataConfig> OnFavouriteClicked;

    public struct Entry
    {
        public SystemDataConfig Config;
        public int Value;
        public bool IsFavourite;
        public Sprite Trend; // 与上月比的涨跌图标
    }

    public void Render(IReadOnlyList<Entry> entries)
    {
        // 池子不够就扩容，够用就复用，多余的隐藏（与ScheduleGridView同套路）
        while (_itemPool.Count < entries.Count)
        {
            var item = Instantiate(itemPrefab, transform);
            item.OnClicked += config => OnItemClicked?.Invoke(config); // 只在创建时订阅一次
            item.OnFavouriteClicked += config => OnFavouriteClicked?.Invoke(config);
            _itemPool.Add(item);
        }

        for (int i = 0; i < _itemPool.Count; i++)
        {
            bool active = i < entries.Count;
            _itemPool[i].gameObject.SetActive(active);
            if (active)
            {
                _itemPool[i].Bind(entries[i].Config, entries[i].Value, entries[i].IsFavourite, entries[i].Trend);
            }
        }
    }
}
