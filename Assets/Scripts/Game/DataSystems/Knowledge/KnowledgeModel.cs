using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

// 各学科的知识量：fieldId -> 数值。"一类N份"的带主体数据，target是学科id
public class KnowledgeModel : DataModels
{
    public const string SaveKey = "KnowledgeModel_data";

    private Dictionary<int, int> _values = new Dictionary<int, int>();

    public int Get(int fieldId) => _values.TryGetValue(fieldId, out var v) ? v : 0;

    public void Add(int fieldId, int delta)
    {
        _values[fieldId] = Get(fieldId) + delta;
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
