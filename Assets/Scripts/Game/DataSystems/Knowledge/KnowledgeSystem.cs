using System.Collections;
using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;

public class KnowledgeSystem : DataSystems
{
    protected override void RegisterSystemDataHandlers()
    {
        var systemDataSystem = this.GetSystem<SystemDataSystem>();
        // Knowledge是带主体数据：target为学科id
        systemDataSystem.RegisterSystemDataHandler(SystemDataType.Knowledge,
            (target, delta) => this.GetModel<KnowledgeModel>().Add(target, delta));
    }
}
