using System;
using Cinemachine;
using UnityEngine;

// 挂在每张地图prefab的根物体上，作为这张图对外的唯一接口。
// MapSystem只跟它打交道，不用靠物体名去Find，两张图的内部结构可以完全不同
[DisallowMultipleComponent]
public class MapRoot : MonoBehaviour
{
    // 一个命名的入口点：玩家从不同地方进这张图，会落在不同的位置
    [Serializable]
    public class EntryPoint
    {
        public string id;      // 门那边填的targetEntryId，如 "FrontDoor"
        public Transform point;
    }

    [SerializeField] private CinemachineVirtualCamera virtualCamera; // 这张图平时用的镜头
    [Tooltip("对话时切过去的镜头：在编辑器里直接摆好角度和距离。Priority要比上面那台高，" +
             "并且在prefab里保持禁用——禁用的vcam不在Cinemachine的候选栈里，不会被误选")]
    [SerializeField] private CinemachineVirtualCamera dialogCamera;
    [SerializeField] private Transform initPos;                      // 默认落点（开局、或没指定入口时）
    [SerializeField] private EntryPoint[] entryPoints;               // 各个门对应的落点
    [SerializeField] private float moveSpeed = 4f;                   // 这张图里的移动速度

    public float MoveSpeed => moveSpeed;
    public CinemachineVirtualCamera DialogCamera => dialogCamera;

    // 进图时确保对话镜头是关的，免得prefab里忘了禁用
    public void ResetDialogCamera()
    {
        if (dialogCamera != null) dialogCamera.gameObject.SetActive(false);
    }

    // entryId为空表示"没指定"，用默认落点。指定了但找不到时也退回默认，并给出警告
    public Vector3 GetSpawnPosition(string entryId)
    {
        if (!string.IsNullOrEmpty(entryId) && entryPoints != null)
        {
            foreach (var entry in entryPoints)
            {
                if (entry != null && entry.point != null && entry.id == entryId)
                {
                    return entry.point.position;
                }
            }
            Debug.LogWarning($"[MapRoot] {name} 上找不到入口点 \"{entryId}\"，改用默认落点");
        }

        // 没配initPos时退化到地图原点，至少不会把玩家丢到上一张图的坐标上
        return initPos != null ? initPos.position : transform.position;
    }

    // 相机要跟着玩家，而玩家不属于地图prefab，所以Follow只能在加载时赋值
    public void BindCameraTo(Transform player)
    {
        if (virtualCamera == null)
        {
            Debug.LogWarning($"[MapRoot] {name} 没有配VirtualCamera，相机不会跟随玩家");
            return;
        }
        virtualCamera.Follow = player;
    }

    private void OnDrawGizmosSelected()
    {
        if (initPos != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(initPos.position, 0.5f);
        }

        if (entryPoints == null) return;

        Gizmos.color = Color.yellow;
        foreach (var entry in entryPoints)
        {
            if (entry?.point != null) Gizmos.DrawWireSphere(entry.point.position, 0.5f);
        }
    }
}
