using System;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

// SystemData的玩家侧状态：收藏(pin)。以后NeedUnlock的解锁进度也放这里
public class SystemDataModel : DataModels
{
    public const int MaxFavouriteCount = 5;
    public const string FavouriteSaveKey = "SystemDataModel_favourites";

    // 存int方便ES3序列化；列表顺序就是收藏顺序，Pin列表按此排列
    private List<int> _favourites = new List<int>();

    // PinData之后会复用到其他Panel，它们订阅这个事件刷新自己
    public event Action OnFavouritesChanged;

    public IReadOnlyList<int> Favourites => _favourites;

    public bool IsFavourite(SystemDataType type) => _favourites.Contains((int)type);

    // 已收藏则取消；未收藏则添加，满员时返回false不做任何改动
    public bool ToggleFavourite(SystemDataType type)
    {
        if (IsFavourite(type))
        {
            _favourites.Remove((int)type);
        }
        else
        {
            if (_favourites.Count >= MaxFavouriteCount) return false;
            _favourites.Add((int)type);
        }

        Save(); // 收藏是轻量的偏好设置，改了就存，不等月结算
        OnFavouritesChanged?.Invoke();
        return true;
    }

    protected override void OnDataModelInit()
    {
        if (ES3.KeyExists(FavouriteSaveKey))
            _favourites = ES3.Load<List<int>>(FavouriteSaveKey);
    }

    public override void Save()
    {
        ES3.Save(FavouriteSaveKey, _favourites);
    }
}
