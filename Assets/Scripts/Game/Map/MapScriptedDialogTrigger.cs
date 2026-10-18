using QFramework;
using QFramework.Example;
using UnityEngine;

// 挂在"会按脚本说话"的物体上：Carol、Bob 这类单人NPC，也包括 TV、Bath 这类可对话的物件。
// 玩家走进Trigger范围→头顶浮现"对话"按钮(UIPromptPanel)，按下→按ScriptedDialogSystem算出
// 这次该说的若干段(多段/带前提/带进度/跨月门禁)，连着播(DialogSystem.PlayDialogs)。
//
// 与MapDialogTrigger(路牌等永远固定单段)并列、刻意分开：那个只播一个固定dialogId；
// 这个按speakerKey查ScriptedDialog表，带 track/Order 顺序推进、季节等前提、读过记录。
// 需要物体上有一个isTrigger碰撞体(TalkZone)才会弹按钮，同MapDialogTrigger。
public class MapScriptedDialogTrigger : MonoBehaviour, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    [Tooltip("说话者key，必须与ScriptedDialog表的npcName列完全一致(如Carol/Bob/TV/Bath)。" +
             "用这个显式字段、不读gameObject.name——实例化后名字会变Carol(Clone)、重命名也会断")]
    [SerializeField] private string speakerKey;

    // 气泡贴哪儿("脑门")。留空用物体自身位置——身高和锚点差得多时建议摆个空物体拖进来
    [SerializeField] private Transform bubbleAnchor;

    [Tooltip("没有新对话可说时(可选)播的TbDialog id，比如TV的日常碎碎念/NPC口癖；填0=没新对话就什么都不说")]
    [SerializeField] private int idleDialogId;

    public Transform BubbleAnchor => bubbleAnchor != null ? bubbleAnchor : transform;

    private bool _playerInside; // 玩家还站在范围里时不重复登记

    private void OnTriggerEnter(Collider other)
    {
        if (_playerInside) return;
        if (other.GetComponentInParent<Character>() == null) return;

        _playerInside = true;
        UIPromptPanel.Show(this, BubbleAnchor, PromptKind.Talk, Talk);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<Character>() == null) return;
        if (!_playerInside) return;

        _playerInside = false;
        UIPromptPanel.Hide(this);
    }

    // 随地图卸载被销毁/禁用时撤掉按钮，别留个指向已销毁锚点的按钮
    private void OnDisable()
    {
        if (!_playerInside) return;
        _playerInside = false;
        if (Global.IsAlive) UIPromptPanel.Hide(this);
    }

    private void Talk()
    {
        var dialogSystem = this.GetSystem<DialogSystem>();
        if (dialogSystem.IsTalking) return; // 已在对话中不打断

        if (string.IsNullOrEmpty(speakerKey))
        {
            Debug.LogError($"[MapScriptedDialogTrigger] {name} 没填speakerKey，无法查ScriptedDialog表");
            return;
        }

        // 本次交互只播一节(点一下说一节)；系统内部对新内容已提交进度、repeatable不改状态
        int dialogId = this.GetSystem<ScriptedDialogSystem>().TakeNextDialog(speakerKey);
        if (dialogId > 0)
            dialogSystem.PlayDialog(dialogId, BubbleAnchor);
        else if (idleDialogId > 0)
            dialogSystem.PlayDialog(idleDialogId, BubbleAnchor);
        // 两者都没有 ⇒ 按了没反应（没新话、没可重复节满足、也没配idle）
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(BubbleAnchor.position, 0.25f);
    }
}
