using QFramework;
using UnityEngine;
using UnityEngine.EventSystems;

// 3D地图上的角色移动：方向键/WASD/手柄摇杆，沿XZ平面走
// 输入方向以相机为基准——按"上"就是朝画面里走，而不是朝世界坐标的+Z
[DisallowMultipleComponent]
public class Character : MonoBehaviour, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    [SerializeField] private float moveSpeed = 4f;
    [SerializeField] private Camera targetCamera;           // 留空则用MainCamera

    [Header("点击移动")]
    [SerializeField] private LayerMask groundMask = ~0;      // 只有这些层的Collider会被当作可行走地面
    [SerializeField] private LayerMask interactableMask;     // 可交互物所在的层（门/NPC/建筑）
    [SerializeField] private float arriveThreshold = 0.1f;   // 离目标多近算走到了

    // 给动画/状态判断用
    public bool IsMoving { get; private set; }
    public Vector3 MoveDirection { get; private set; }

    private Transform _cameraTransform;
    private Vector3? _clickTarget;                 // 点击指定的目的地，null表示没有
    private float _stopDistance;                   // 离目的地多远就停（交互物用它自己的范围）
    private MapInteractable _pendingInteractable;  // 走到后要交互的对象

    private void OnEnable()
    {
        CacheCamera();
    }

    private void Start()
    {
        // 向MapSystem登记自己：玩家是常驻物体，切图时由它负责挪位置
        this.GetSystem<MapSystem>().RegisterPlayer(this);
    }

    // 切图时直接落到新位置，同时清掉上一张图残留的点击目标
    public void TeleportTo(Vector3 position)
    {
        transform.position = position;
        CancelClickTarget();
        IsMoving = false;
        MoveDirection = Vector3.zero;

        CacheCamera(); // 新图带来了新的vcam，Camera.main底下的Brain还是同一个，这里顺手刷新引用
    }

    public void SetMoveSpeed(float speed)
    {
        moveSpeed = speed;
    }

    private void CacheCamera()
    {
        var cam = targetCamera != null ? targetCamera : Camera.main;
        _cameraTransform = cam != null ? cam.transform : null;
        if (_cameraTransform == null)
        {
            Debug.LogWarning($"[Character] {name} 找不到相机，移动方向暂时按世界坐标轴算");
        }
    }

    private void Update()
    {
        // 过场（黑屏收拢那段）和对话期间不响应任何操作
        if (this.GetSystem<MapSystem>().IsSwitching || this.GetSystem<DialogSystem>().IsTalking)
        {
            IsMoving = false;
            MoveDirection = Vector3.zero;
            return;
        }

        HandleClickInput();

        // 旧版Input Manager的通用轴：方向键/WASD/手柄摇杆都映射到这两个轴上
        var input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (input.sqrMagnitude > 1f) input.Normalize(); // 斜着走不会比直走快

        if (input.sqrMagnitude > 0.0001f)
        {
            CancelClickTarget(); // 键盘一动就接管，放弃之前点的目的地和待交互对象
            Move(ToWorldDirection(input), moveSpeed * Time.deltaTime);
            return;
        }

        if (_clickTarget.HasValue)
        {
            MoveTowardsClickTarget();
            return;
        }

        IsMoving = false;
        MoveDirection = Vector3.zero;
    }

    // 鼠标左键：点交互物就走过去交互，点地面就走过去。点在UI上时不响应，否则会穿过HUD误触发
    private void HandleClickInput()
    {
        if (!Input.GetMouseButtonDown(0)) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        var cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null) return;

        var ray = cam.ScreenPointToRay(Input.mousePosition);

        // 地面和交互物一起打，让最近的命中者获胜：这样建筑挡住的地面点不到，
        // 不会出现"穿过墙走到墙后面"
        if (Physics.Raycast(ray, out var hit, 1000f, groundMask | interactableMask))
        {
            var interactable = hit.collider.GetComponentInParent<MapInteractable>();
            if (interactable != null)
            {
                _clickTarget = interactable.StandPosition;
                _stopDistance = Mathf.Max(interactable.InteractRange, arriveThreshold);
                _pendingInteractable = interactable;
            }
            else
            {
                _clickTarget = hit.point;
                _stopDistance = arriveThreshold;
                _pendingInteractable = null;
            }
            return;
        }

        // 地面还没配Collider时的兜底：与角色同高的水平面
        var groundPlane = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
        if (groundPlane.Raycast(ray, out float distance))
        {
            _clickTarget = ray.GetPoint(distance);
            _stopDistance = arriveThreshold;
            _pendingInteractable = null;
        }
    }

    private void CancelClickTarget()
    {
        _clickTarget = null;
        _pendingInteractable = null;
    }

    private void MoveTowardsClickTarget()
    {
        Vector3 toTarget = _clickTarget.Value - transform.position;
        toTarget.y = 0f; // 只在水平面上走，高度交给地面/以后的重力处理

        float distance = toTarget.magnitude;
        if (distance <= _stopDistance)
        {
            _clickTarget = null;
            IsMoving = false;
            MoveDirection = Vector3.zero;

            // 走到了才交互；先清引用再调用，避免交互里又设置新目标时被覆盖
            var interactable = _pendingInteractable;
            _pendingInteractable = null;
            interactable?.Interact();
            return;
        }

        // 最后一步不要迈过头，否则会在目标点附近来回抖
        float step = Mathf.Min(moveSpeed * Time.deltaTime, distance);
        Move(toTarget / distance, step);
    }

    private void Move(Vector3 direction, float step)
    {
        MoveDirection = direction;
        IsMoving = true;
        // TODO 碰撞与边界：之后换成CharacterController.Move或Rigidbody，现在先直接位移
        transform.position += direction * step;
    }

    // 屏幕方向 -> 世界方向：取相机的水平前方和右方做基准
    private Vector3 ToWorldDirection(Vector2 input)
    {
        if (_cameraTransform == null) return new Vector3(input.x, 0f, input.y);

        Vector3 forward = _cameraTransform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            // 相机垂直俯视时forward退化，用它的up在水平面上的投影当"画面里的方向"
            forward = _cameraTransform.up;
            forward.y = 0f;
        }
        forward.Normalize();

        Vector3 right = _cameraTransform.right;
        right.y = 0f;
        right.Normalize();

        return (right * input.x + forward * input.y).normalized;
    }

    // 朝向、动画、特效等表现都归CharacterView管，本组件只负责"怎么走"
}
