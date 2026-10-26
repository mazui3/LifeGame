using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

public class RelationshipSystem : DataSystems
{
    protected override void RegisterConditionCheckers()
    {
        var conditionSystem = this.GetSystem<ConditionSystem>();
        // HasRelationship：与任意角色的好感度>0即成立(param无用)。
        // 典型用途：只要玩家跟任何人建立过关系就解锁某剧情/日程
        conditionSystem.RegisterChecker(GameCondition.HasRelationship,
            _ => AnyRelationshipAbove(0));
    }

    protected override void RegisterSystemDataHandlers()
    {
        var systemDataSystem = this.GetSystem<SystemDataSystem>();
        // Relationship是带主体数据：target为角色id
        systemDataSystem.RegisterSystemDataHandler(SystemDataType.Relationship,
            (target, delta) => this.GetModel<RelationshipModel>().Add(target, delta));
    }

    // 是否存在"好感度 > threshold"的角色
    private bool AnyRelationshipAbove(int threshold)
    {
        foreach (var kv in this.GetModel<RelationshipModel>().All)
            if (kv.Value > threshold) return true;
        return false;
    }

    // ---- 好感度读写框架 ----
    // 注："好感度增加"的实际触发来源(事件选项/约会日程/对话effect等)暂不做，先放读写入口。

    // 增减某角色好感度。统一走 SystemDataSystem(和事件 DataEffect 同一条路)，落盘在月结算。
    // 将来事件配 DataEffect{Type=Relationship, Target=(int)CharacterId, Amount=±N} 也会命中同一个handler
    public void AddRelationship(CharacterId character, int delta)
    {
        if (character == CharacterId.None) return;
        this.GetSystem<SystemDataSystem>().Apply(SystemDataType.Relationship, delta, (int)character);
    }

    public int GetRelationship(CharacterId character)
        => this.GetModel<RelationshipModel>().Get((int)character);

    // speakerKey(ScriptedDialog 的 npcName)→CharacterId；枚举名与之一致，解析不出返回 None
    public static CharacterId ResolveCharacter(string speakerKey)
        => System.Enum.TryParse<CharacterId>(speakerKey, out var id) ? id : CharacterId.None;
}
