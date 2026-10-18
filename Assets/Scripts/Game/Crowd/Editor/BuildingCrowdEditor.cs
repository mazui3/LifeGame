#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// BuildingCrowd的自定义Inspector：在crowdIds下面实时显示每个id对应的crowd name，
// 让填表的人一眼看出连对没连对（填id:1 → 下面显示BankExcitingCrowd）。
//
// name只做只读预览，链接仍以id为准：id是Luban主键、稳定；name是可读描述、会变，不拿它当键。
// 表直接从Resources读(编辑器下Resources.Load可用)，不走TableManager——避免在编辑态往场景里塞单例物体。
[CustomEditor(typeof(BuildingCrowd))]
public class BuildingCrowdEditor : Editor
{
    private Dictionary<int, string> _idToName;

    private void OnEnable() => ReloadTable();

    private void ReloadTable()
    {
        _idToName = new Dictionary<int, string>();
        var text = Resources.Load<TextAsset>("Tables/Datapause/table_tbcrowd");
        if (text == null)
        {
            Debug.LogWarning("[BuildingCrowdEditor] 读不到crowd表(Resources/Tables/Datapause/table_tbcrowd)");
            return;
        }

        var tb = new cfg.Table.TbCrowd(SimpleJSON.JSON.Parse(text.text));
        foreach (var c in tb.DataList) _idToName[c.Id] = c.Name;
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var idsProp = serializedObject.FindProperty("crowdIds");
        if (idsProp == null) return;

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("crowd id → name 对照", EditorStyles.boldLabel);
            if (GUILayout.Button("刷新crowd表", GUILayout.Width(90))) ReloadTable();
        }

        if (idsProp.arraySize == 0)
        {
            EditorGUILayout.HelpBox("还没填crowd id", MessageType.Info);
            return;
        }

        for (int i = 0; i < idsProp.arraySize; i++)
        {
            int id = idsProp.GetArrayElementAtIndex(i).intValue;
            if (_idToName != null && _idToName.TryGetValue(id, out var n))
                EditorGUILayout.LabelField($"  id {id}", n);
            else
                EditorGUILayout.LabelField($"  id {id}", "❌ 表里没有这个id");
        }
    }
}
#endif
