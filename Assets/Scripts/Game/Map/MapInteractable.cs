using System;
using UnityEngine;

// 地图上可点击交互的物体：门、NPC、建筑、物品都挂这个。
// 它只描述"我是谁、玩家要站到哪儿、多近算够得着"，
// 具体互动内容（开地图/触发Event/开对话）之后由交互表 + MapSystem决定，本组件不关心
[DisallowMultipleComponent]
public class MapInteractable : MonoBehaviour
{
    [SerializeField] private int interactionId;    // 对应之后的TbMapInteraction配置
    // [SerializeField] private Transform standPoint; // 玩家该站的位置，留空则用本物体位置
    [SerializeField] private float interactRange = 1.5f;

    public int InteractionId => interactionId;
    public float InteractRange => interactRange;

    // 门口、柜台前这类位置往往不是物体中心，所以单独给一个站位点
    // public Vector3 StandPosition => standPoint != null ? standPoint.position : transform.position;
    public Vector3 StandPosition => transform.position;
    
    // 玩家走到跟前后触发。先只广播事件，等交互表接上再决定做什么
    public event Action<MapInteractable> OnInteracted;

    public void Interact()
    {
        // TODO 接入TbMapInteraction：按interactionId查配置，分发到开地图/触发Event/开对话
        Debug.Log($"[MapInteractable] 触发交互：{name}（interactionId={interactionId}）");
        OnInteracted?.Invoke(this);
    }

    // 在Scene视图里选中时画出站位点和交互范围，方便摆位置
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, interactRange);
    }
}
