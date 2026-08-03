using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

public class RelationshipSystem : DataSystems
{
    protected override void RegisterSystemDataHandlers()
    {
        var systemDataSystem = this.GetSystem<SystemDataSystem>();
        // Relationship是带主体数据：target为角色id
        systemDataSystem.RegisterSystemDataHandler(SystemDataType.Relationship,
            (target, delta) => this.GetModel<RelationshipModel>().Add(target, delta));
    }
}
