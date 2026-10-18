using QFramework;
using QFramework.Example;
using UnityEngine;

// 挂在电视、NPC这类会说话的物件上：玩家走进Trigger范围时，在物体头顶浮现一个"对话"按钮，
// 按下才说话（不自动、也不靠点击直接触发）。屏幕上可同时有多个，点哪个跟哪个说；
// 按钮由UIPromptPanel统一生成/摆放。
// 同物体上的MapInteractable只负责"点击走过去"，不再直接触发对话——走到跟前靠近范围会弹按钮
public class MapDialogTrigger : MonoBehaviour, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    [SerializeField] private int dialogId;
    // 气泡贴在哪儿（"脑门"的位置）。留空则用物体自身位置——
    // 高度差别很大的物件（电视矮、路灯高）建议摆个空物体拖进来，别让代码猜
    [SerializeField] private Transform bubbleAnchor;

    public Transform BubbleAnchor => bubbleAnchor != null ? bubbleAnchor : transform;

    private bool _playerInside; // 玩家还站在范围里时不重复登记

    private void OnTriggerEnter(Collider other)
    {
        if (_playerInside) return;
        if (other.GetComponentInParent<Character>() == null) return;

        _playerInside = true;
        // 不直接对话：登记到提示面板，物体头顶浮现"对话"按钮，玩家按下才Play
        UIPromptPanel.Show(this, BubbleAnchor, PromptKind.Talk, Play);
    }

    // 走出去按钮就撤掉，再进来才会重新出现
    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<Character>() == null) return;
        if (!_playerInside) return;

        _playerInside = false;
        UIPromptPanel.Hide(this);
    }

    // 物体随地图卸载被销毁/禁用时，撤掉按钮，别留个指向已销毁锚点的按钮
    private void OnDisable()
    {
        if (!_playerInside) return;
        _playerInside = false;
        if (Global.IsAlive) UIPromptPanel.Hide(this);
    }

    private void Play()
    {
        // 已经在对话中就不打断
        if (this.GetSystem<DialogSystem>().IsTalking) return;

        this.SendCommand(new PlayDialogCommand(dialogId, BubbleAnchor));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(BubbleAnchor.position, 0.25f);
    }
}
