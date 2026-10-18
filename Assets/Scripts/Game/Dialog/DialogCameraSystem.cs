using Cinemachine;
using QFramework;
using UnityEngine;

// 对话时的镜头：启用地图prefab里那台"对话专用vcam"，结束时关掉。
//
// 过渡完全交给Cinemachine——它有混合曲线、优先级栈，比手写补间专业。
// 我们只做两件事：把跟随目标设成"玩家+说话者"的TargetGroup、开关这台相机。
//
// 注意Brain的Default Blend是Cut（切地图不飞镜头需要它），所以要在
// Custom Blends资产里单独给对话相机配一条平滑规则，见类末尾的说明
public class DialogCameraSystem : AbstractSystem
{
    private CinemachineTargetGroup _group;
    private CinemachineVirtualCamera _activeCamera;

    protected override void OnInit() { }

    // 当前对话相机的transform：气泡用它的最终朝向一次性判定尾巴左右。
    // 主相机在blend期间屏幕左右会翻转，但这台vcam的朝向开局就是最终值，稳定
    public Transform ActiveCameraTransform => _activeCamera != null ? _activeCamera.transform : null;

    public void FocusOn(Transform speaker)
    {
        var player = this.GetSystem<MapSystem>().Player;
        var mapRoot = this.GetSystem<MapSystem>().CurrentMapRoot;
        var dialogCamera = mapRoot != null ? mapRoot.DialogCamera : null;

        if (player == null || speaker == null || dialogCamera == null)
        {
            if (dialogCamera == null) Debug.LogWarning("[DialogCamera] 当前地图的MapRoot没有配对话镜头，对话时镜头不会变");
            return;
        }

        EnsureGroup();
        SetGroupMembers(player.transform, speaker);

        // Follow指向group：如果这台vcam用的是Framing Transposer，
        // 它的群组取景会自动收紧到刚好装下两人
        dialogCamera.Follow = _group.transform;

        dialogCamera.gameObject.SetActive(true);
        _activeCamera = dialogCamera;
    }

    public void Release()
    {
        if (_activeCamera == null) return;

        // 关掉即可：禁用的vcam退出候选栈，Brain会自动混合回地图那台
        _activeCamera.gameObject.SetActive(false);
        _activeCamera = null;
    }

    // TargetGroup常驻，避免每次对话都新建销毁
    private void EnsureGroup()
    {
        if (_group != null) return;

        var go = new GameObject("DialogTargetGroup");
        Object.DontDestroyOnLoad(go);
        _group = go.AddComponent<CinemachineTargetGroup>();
    }

    private void SetGroupMembers(Transform player, Transform speaker)
    {
        _group.m_Targets = new[]
        {
            // Radius给一点余量，让人物边缘不会正好贴着画面边
            new CinemachineTargetGroup.Target { target = player, weight = 1f, radius = 1f },
            new CinemachineTargetGroup.Target { target = speaker, weight = 1f, radius = 1f }
        };
    }
}
