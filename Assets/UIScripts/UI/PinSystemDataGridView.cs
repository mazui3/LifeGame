using System.Collections;
using System.Collections.Generic;
using cfg.Data;
using cfg.Enum;
using QFramework;
using QFramework.Example;
using UnityEngine;

// 收藏(Pin)的SystemData小列表。自给自足：自己从Model读收藏、自己查数值、自己刷新，
// 所以直接把这个prefab丢进任何面板就能用，宿主面板不需要写任何代码
public class PinSystemDataGridView : MonoBehaviour, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    [SerializeField] private PinSystemDataItem itemPrefab;

    private readonly List<PinSystemDataItem> _itemPool = new List<PinSystemDataItem>();

    // 对当前显示的各项数值的订阅，每次Refresh重建
    private readonly List<IUnRegister> _valueSubscriptions = new List<IUnRegister>();

    private void OnEnable()
    {
        Refresh();
        // 别处（如UIDataMapPanel）改了收藏，这里跟着更新
        this.GetModel<SystemDataModel>().OnFavouritesChanged += Refresh;
    }

    private void OnDisable()
    {
        this.GetModel<SystemDataModel>().OnFavouritesChanged -= Refresh;
        ClearValueSubscriptions();
    }

    private void ClearValueSubscriptions()
    {
        foreach (var subscription in _valueSubscriptions) subscription.UnRegister();
        _valueSubscriptions.Clear();
    }

    // 按收藏顺序渲染；没有收藏时渲染为空
    public void Refresh()
    {
        ClearValueSubscriptions(); // 收藏变了，旧订阅作废

        var systemDataSystem = this.GetSystem<SystemDataSystem>();
        var tables = TableManager.Instance.Tables;

        var types = new List<SystemDataType>();
        var configs = new List<SystemDataConfig>();
        foreach (var typeId in this.GetModel<SystemDataModel>().Favourites)
        {
            var config = tables.TbSystemData.GetOrDefault((SystemDataType)typeId);
            if (config == null) continue;

            types.Add((SystemDataType)typeId);
            configs.Add(config);
        }

        while (_itemPool.Count < configs.Count)
        {
            _itemPool.Add(Instantiate(itemPrefab, transform));
        }

        for (int i = 0; i < _itemPool.Count; i++)
        {
            bool active = i < configs.Count;
            _itemPool[i].gameObject.SetActive(active);
            if (!active) continue;

            var item = _itemPool[i];
            var type = types[i];
            item.Bind(configs[i], systemDataSystem.GetSystemDataValue(type));

            // 数值是BindableProperty的，订阅它，结算等改动会实时反映到界面上；
            // 算出来的数值(没有属性可订阅)只能保持打开时的快照
            var property = systemDataSystem.GetSystemDataProperty(type);
            if (property != null)
            {
                _valueSubscriptions.Add(property.Register(value => item.SetValue(value)));
            }
        }
    }
}
