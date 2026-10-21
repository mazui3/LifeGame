using QFramework;
using QFramework.Example;
using UnityEngine;

// 挂在门/传送点上：玩家走进它的Trigger范围时，头顶浮现"出门"按钮，按下才切到目标地图（不自动切）。
// 同物体上的MapInteractable只负责"点击走过去"，不再直接切图——走到跟前靠近范围会弹按钮。
public class MapDoor : MonoBehaviour, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    [SerializeField] private MapId targetMap;
    // 落在目标地图的哪个入口（对应那张图MapRoot里配的入口id）。留空则用目标地图的默认落点
    [SerializeField] private string targetEntryId;
    [Tooltip("出门按钮浮在哪儿，留空用物体自身位置")]
    [SerializeField] private Transform promptAnchor;

    public Transform PromptAnchor => promptAnchor != null ? promptAnchor : transform;

    private bool _playerInside; // 玩家还站在范围里时不重复登记
    private bool _triggered;    // 切图那一帧防止重复触发

    private void OnTriggerEnter(Collider other)
    {
        if (_playerInside) return;
        // 碰撞体可能挂在角色的子物体上，所以往父级找
        if (other.GetComponentInParent<Character>() == null) return;

        _playerInside = true;
        UIPromptPanel.Show(this, PromptAnchor, PromptKind.Exit, Enter);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<Character>() == null) return;
        if (!_playerInside) return;

        _playerInside = false;
        UIPromptPanel.Hide(this);
    }

    private void OnDisable()
    {
        if (!_playerInside) return;
        _playerInside = false;
        if (Global.IsAlive) UIPromptPanel.Hide(this);
    }

    // 按下"出门"按钮才切图
    private void Enter()
    {
        if (_triggered) return;
        _triggered = true;

        SfxPlayer.Play("Sound/SFX/openDoor");

        this.SendCommand(new SwitchMapCommand(targetMap, targetEntryId));
    }
}

public class SwitchMapCommand : AbstractCommand
{
    private readonly MapId _targetMap;
    private readonly string _targetEntryId;

    public SwitchMapCommand(MapId targetMap, string targetEntryId = null)
    {
        _targetMap = targetMap;
        _targetEntryId = targetEntryId;
    }

    protected override void OnExecute()
    {
        this.GetSystem<MapSystem>().SwitchMap(_targetMap, _targetEntryId);
    }
}
