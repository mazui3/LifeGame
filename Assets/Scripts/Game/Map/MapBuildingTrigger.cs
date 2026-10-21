using QFramework;
using QFramework.Example;
using UnityEngine;

// 挂在银行、医院这类可进入的建筑上：玩家走进Trigger范围时头顶浮现"进入"按钮，
// 按下才打开UIBuildingPanel（短信式对话面板），显示buildingId对应建筑的问候和可选项。
// 同物体上的MapInteractable只负责"点击走过去"，不直接开面板——走到跟前靠近范围会弹按钮。
// 结构与MapDoor/MapDialogTrigger一致：靠近登记提示按钮，按下触发，离开/卸载撤按钮。
public class MapBuildingTrigger : MonoBehaviour, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    [SerializeField] private int buildingId; // 对应TbBuildingInteraction主键
    [Tooltip("进入按钮浮在哪儿，留空用物体自身位置")]
    [SerializeField] private Transform promptAnchor;

    public Transform PromptAnchor => promptAnchor != null ? promptAnchor : transform;

    private bool _playerInside; // 玩家还站在范围里时不重复登记

    private void OnTriggerEnter(Collider other)
    {
        if (_playerInside) return;
        // 碰撞体可能挂在角色的子物体上，所以往父级找
        if (other.GetComponentInParent<Character>() == null) return;

        _playerInside = true;
        UIPromptPanel.Show(this, PromptAnchor, PromptKind.Enter, Open);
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

    // 按下"进入"按钮：走和切地图一样的圆形收放过场——从建筑位置收拢到全黑，
    // 全黑时打开UIBuildingPanel，再从建筑位置扩开露出面板。
    // 面板用StartCurrentScene驱动异步打开（本组件可能随地图卸载，协程别挂自己身上）；
    // 打开耗时靠过场自带的全黑停留(BlackHold)兜住，扩开时面板已就位
    private void Open()
    {
        SfxPlayer.Play("Sound/SFX/openDoor");
        this.GetSystem<ScreenTransitionSystem>().PlayIrisTransition(
            getFocusScreenPos: GetAnchorScreenPos,
            onBlackout: () =>
            {
                UIKit.OpenPanelAsync<UIBuildingPanel>(uiData: new UIBuildingPanelData { BuildingId = buildingId })
                    .ToAction().StartCurrentScene();
            });
    }

    // 圆心：建筑锚点在屏幕上的位置。相机没了就退化到屏幕中心
    private Vector2 GetAnchorScreenPos()
    {
        var cam = Camera.main;
        if (cam == null) return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Vector3 sp = cam.WorldToScreenPoint(PromptAnchor.position);
        return new Vector2(sp.x, sp.y);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(PromptAnchor.position, 0.25f);
    }
}
