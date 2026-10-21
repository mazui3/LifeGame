using System;
using QFramework;
using UnityEngine;

// 地图id，取值必须和TbMap表的id对应
public enum MapId
{
    Home = 1,
    City = 2,
    Downtown = 3
}

// 地图切换：加载/卸载地图prefab，把玩家安置到新图的落点，并让新图的相机跟上。
// 玩家角色是常驻物体，不属于任何地图prefab，切图时只是被挪位置
public class MapSystem : AbstractSystem
{
    public event Action<MapId> OnMapChanged;

    public MapId CurrentMap { get; private set; }
    public bool HasMapLoaded { get; private set; }

    // 过场播放期间为true：角色此时不该响应输入，门也不该被重复触发
    public bool IsSwitching { get; private set; }

    // 对话镜头等地方需要拿到玩家
    public Character Player => _player;

    // 当前地图的对外接口（相机、出生点、移动速度、对话镜头角度都在它身上）
    public MapRoot CurrentMapRoot { get; private set; }

    private GameObject _currentMapInstance;
    private Character _player;

    protected override void OnInit() { }

    // 角色启动时自己登记进来，和项目里checker/handler的注册模式一致。
    // 注意这里不加载地图：创角、开场剧情期间玩家还不该看到地图，
    // 所以先把角色藏起来，等真正进入游戏界面时(UIHomePanel)再调EnsureMapLoaded
    public void RegisterPlayer(Character player)
    {
        _player = player;
        if (!HasMapLoaded) player.gameObject.SetActive(false);
    }

    // 进入游戏界面时调用：还没加载过地图就加载默认那张
    public void EnsureMapLoaded()
    {
        // TODO 初始地图以后应该由存档决定，现在固定从家里开始
        if (!HasMapLoaded) SwitchMap(MapId.Home);
    }

    // entryId指定落在目标地图的哪个入口（门那边配），留空则用地图的默认落点
    public void SwitchMap(MapId mapId, string entryId = null)
    {
        // 首次加载直接切，没有"从旧地图收拢"这一说
        if (!HasMapLoaded)
        {
            LoadMap(mapId, entryId);
            return;
        }

        IsSwitching = true;
        this.GetSystem<ScreenTransitionSystem>().PlayIrisTransition(
            getFocusScreenPos: GetPlayerScreenPosition,
            onBlackout: () =>
            {
                LoadMap(mapId, entryId);
                IsSwitching = false; // 全黑时地图已就位，扩开阶段可以正常操作了
            });
    }

    // 圆形遮罩的圆心：玩家在屏幕上的位置
    private Vector2 GetPlayerScreenPosition()
    {
        var cam = Camera.main;
        if (_player == null || cam == null) return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        return cam.WorldToScreenPoint(_player.transform.position);
    }

    private void LoadMap(MapId mapId, string entryId = null)
    {
        var mapCfg = TableManager.Instance.Tables.TbMap.GetOrDefault((int)mapId);
        if (mapCfg == null)
        {
            Debug.LogError($"[MapSystem] TbMap里找不到地图: {mapId}(id={(int)mapId})");
            return;
        }

        var prefab = Resources.Load<GameObject>(mapCfg.Prefab);
        if (prefab == null)
        {
            Debug.LogError($"[MapSystem] 加载不到地图prefab: {mapCfg.Prefab}（TbMap id={mapCfg.Id}）");
            return;
        }

        // 先卸旧图：它身上的vcam也会一起销毁，所以CinemachineBrain的Default Blend
        // 建议设成Cut，否则镜头会从旧图位置"飞"到新图
        if (_currentMapInstance != null) UnityEngine.Object.Destroy(_currentMapInstance);

        _currentMapInstance = UnityEngine.Object.Instantiate(prefab);
        CurrentMap = mapId;
        HasMapLoaded = true;

        ApplyMapSettings(_currentMapInstance, entryId);

        PlayCurrentMapBgm();

        OnMapChanged?.Invoke(mapId);
    }

    // 按当前地图的配置播放背景音乐(带淡入淡出)。切图时自动调用；结算面板收尾时也用它恢复地图音乐
    public void PlayCurrentMapBgm()
    {
        var mapCfg = TableManager.Instance.Tables.TbMap.GetOrDefault((int)CurrentMap);
        BgmPlayer.Play(mapCfg?.BGM);
    }

    // 把玩家挪到落点、换上这张图的移动速度、让镜头跟上
    private void ApplyMapSettings(GameObject mapInstance, string entryId)
    {
        var mapRoot = mapInstance.GetComponent<MapRoot>();
        CurrentMapRoot = mapRoot;
        if (mapRoot == null)
        {
            Debug.LogError($"[MapSystem] {mapInstance.name} 根物体上没有MapRoot组件，无法安置玩家和相机");
            return;
        }

        if (_player == null)
        {
            Debug.LogWarning("[MapSystem] 还没有玩家角色登记，地图已加载但没人可安置");
            return;
        }

        _player.TeleportTo(mapRoot.GetSpawnPosition(entryId));
        _player.SetMoveSpeed(mapRoot.MoveSpeed);
        _player.gameObject.SetActive(true); // 首次加载地图前角色是藏着的
        mapRoot.BindCameraTo(_player.transform);
        mapRoot.ResetDialogCamera(); // 对话镜头默认关着，等真开对话时才启用
    }

}
