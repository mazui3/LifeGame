using UnityEngine;

// 3D场景里的2D立绘（人物、特殊建筑等）始终朝向相机，但只绕Y轴转，
// 保持"站着"的姿态不会随相机俯仰而前后倒。挂在SpriteRenderer所在的物体上
[DisallowMultipleComponent]
public class Billboard : MonoBehaviour
{
    public enum BillboardMode
    {
        // 与相机平面平行：所有立绘朝向一致，画面稳定，适合固定视角的3D场景（推荐）
        CameraPlane,
        // 各自看向相机位置：靠近画面边缘的立绘会略微转向相机，透视感更强
        LookAtCamera
    }

    [SerializeField] private BillboardMode mode = BillboardMode.CameraPlane;
    // 留空则用MainCamera；分屏或特殊相机时在Inspector里指定
    [SerializeField] private Camera targetCamera;

    private Transform _cameraTransform;

    private void OnEnable()
    {
        CacheCamera();
    }

    private void CacheCamera()
    {
        var cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null)
        {
            Debug.LogWarning($"[Billboard] {name} 找不到相机（没有指定targetCamera，场景里也没有MainCamera）");
            _cameraTransform = null;
            return;
        }
        _cameraTransform = cam.transform;
    }

    // 放在LateUpdate：确保相机这一帧的移动/旋转都结束后再对齐，避免立绘抖动
    private void LateUpdate()
    {
        if (_cameraTransform == null)
        {
            CacheCamera(); // 相机可能是运行时才生成的（切地图等），补一次
            if (_cameraTransform == null) return;
        }

        Vector3 direction = mode == BillboardMode.CameraPlane
            ? _cameraTransform.forward
            : transform.position - _cameraTransform.position;

        // 抹掉Y分量，只保留水平朝向 —— 这就是"锁X/Z、只转Y"
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return; // 相机正上方俯视时方向退化，保持原样

        transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
    }
}
