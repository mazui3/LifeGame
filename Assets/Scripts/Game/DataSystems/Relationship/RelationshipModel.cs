using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

// 与各角色的好感度：characterId -> 数值。"一类N份"的带主体数据，target是角色id
public class RelationshipModel : DataModels
{
    public const string SaveKey = "RelationshipModel_data";

    private Dictionary<int, int> _values = new Dictionary<int, int>();

    public int Get(int characterId) => _values.TryGetValue(characterId, out var v) ? v : 0;

    public void Add(int characterId, int delta)
    {
        _values[characterId] = Get(characterId) + delta;
    }

    public IReadOnlyDictionary<int, int> All => _values;

    protected override void OnDataModelInit()
    {
        if (ES3.KeyExists(SaveKey))
            _values = ES3.Load<Dictionary<int, int>>(SaveKey);
    }

    public override void Save()
    {
        ES3.Save(SaveKey, _values);
    }
}
