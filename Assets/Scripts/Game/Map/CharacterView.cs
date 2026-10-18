using UnityEngine;

// 角色的"表现层"：只负责怎么演，不参与怎么走。
// 挂在Character根物体上，操作的是Sprite那一层（Billboard层留给朝向相机，两者互不干扰）
//
// 层级约定：
//   Character（移动逻辑、Collider）
//     └ Billboard（永远朝向相机）
//         └ Sprite（本组件操作这一层：翻面、摇摆）
//
// 纸片感由两层叠加而成：
//   1. 整体左右摇摆 —— 纸片一起倾斜，纯transform，在这里做
//   2. 纸面波动     —— 同一张图上边缘摆得多、下边缘不动，是逐像素的差异，
//                      只能靠shader(Sprites/PaperFlutter)，这里只调它的幅度
[RequireComponent(typeof(Character))]
public class CharacterView : MonoBehaviour
{
    [SerializeField] private Transform spriteRoot;   // Billboard下面那层
    [SerializeField] private float flipDuration = 0.18f;

    [Header("纸片摇摆（走路时整体左右倾斜）")]
    [SerializeField] private float swayAngle = 5f;      // 最大倾斜角度
    [SerializeField] private float swayFrequency = 9f;  // 摆动快慢
    [SerializeField] private float swayEase = 8f;       // 起摆/收摆的跟随速度

    [Header("纸面波动（shader）")]
    [SerializeField] private SpriteRenderer paperSprite; // 用了Sprites/PaperFlutter材质的那个
    [SerializeField] private float idleWaveAmplitude = 0.012f;   // 站着时飘得明显些
    [SerializeField] private float movingWaveAmplitude = 0.005f; // 走动时收敛，免得和摇摆打架

    [Header("动画")]
    [SerializeField] private Animator animator;              // Sprite上的Animator：走路时把bool isWalking设为true

    [Header("以后接上，现在留空不影响运行")]
    [SerializeField] private ParticleSystem runDustEffect;   // 跑动扬起的烟尘

    private static readonly int IsWalkingParam = Animator.StringToHash("isWalking");
    private static readonly int WaveAmplitudeId = Shader.PropertyToID("_WaveAmplitude");

    private Character _character;
    private Camera _camera;

    // 面朝右为0度，面朝左为180度。纸片翻身就是在这两个角度之间转，
    // 中间经过90度时正好侧对镜头，看起来像一张纸翻过来
    private float _currentFlipAngle;
    private float _targetFlipAngle;

    private float _swayPhase;
    private float _swayStrength; // 0~1，走停之间平滑过渡，避免停下时硬切回正

    private Material _paperMaterial;
    private float _waveAmplitude;

    private bool _wasMoving;

    private void Awake()
    {
        _character = GetComponent<Character>();
        if (spriteRoot == null)
        {
            Debug.LogError($"[CharacterView] {name} 没有指定Sprite层，翻面动画不会生效");
            enabled = false;
            return;
        }

        // 取.material会自动实例化一份，改属性不会污染共享材质
        if (paperSprite != null) _paperMaterial = paperSprite.material;
        _waveAmplitude = idleWaveAmplitude;
    }

    private void OnEnable()
    {
        _camera = Camera.main;
    }

    private void Update()
    {
        if (_camera == null) _camera = Camera.main; // 切图后相机可能换了
        if (_camera == null) return;

        UpdateFacing();
        UpdateSpriteRotation();
        UpdatePaperWave();
        UpdateMovingState();
    }

    // 按移动方向在屏幕上偏左还是偏右，决定该朝哪边
    private void UpdateFacing()
    {
        if (!_character.IsMoving) return;

        float horizontal = Vector3.Dot(_character.MoveDirection, _camera.transform.right);
        if (Mathf.Abs(horizontal) < 0.01f) return; // 正对镜头前后走，不改朝向

        _targetFlipAngle = horizontal < 0f ? 180f : 0f;
    }

    // 翻面(绕Y) 和 摇摆(绕Z) 合并成一次赋值：两者都写localRotation，分开写会互相覆盖
    private void UpdateSpriteRotation()
    {
        // 翻面用插值而不是Animation clip：转到一半玩家掉头时要能立刻改向，
        // 固定时长的clip做不到这种可打断的过渡
        if (!Mathf.Approximately(_currentFlipAngle, _targetFlipAngle))
        {
            float step = 180f / Mathf.Max(flipDuration, 0.0001f) * Time.deltaTime;
            _currentFlipAngle = Mathf.MoveTowards(_currentFlipAngle, _targetFlipAngle, step);
        }

        // 摇摆幅度平滑地跟随走/停，停下时慢慢回正而不是一下子立定
        float targetStrength = _character.IsMoving ? 1f : 0f;
        _swayStrength = Mathf.MoveTowards(_swayStrength, targetStrength, swayEase * Time.deltaTime);

        _swayPhase += swayFrequency * Time.deltaTime;
        float sway = Mathf.Sin(_swayPhase) * swayAngle * _swayStrength;

        // 只转local：父层Billboard已经把整个人转向相机了，
        // 这里是在"已经面向镜头的平面"上绕自身竖轴翻面、绕自身前后轴摇摆
        spriteRoot.localRotation = Quaternion.Euler(0f, _currentFlipAngle, sway);
    }

    // 走动时把纸面波动收敛一些，免得和摇摆叠在一起显得太乱
    private void UpdatePaperWave()
    {
        if (_paperMaterial == null) return;

        float target = _character.IsMoving ? movingWaveAmplitude : idleWaveAmplitude;
        _waveAmplitude = Mathf.Lerp(_waveAmplitude, target, swayEase * Time.deltaTime);
        _paperMaterial.SetFloat(WaveAmplitudeId, _waveAmplitude);
    }

    // 走/停的状态变化：接Animator参数和烟尘开关。两者都没配也能正常运行
    private void UpdateMovingState()
    {
        bool isMoving = _character.IsMoving;
        if (isMoving == _wasMoving) return;
        _wasMoving = isMoving;

        if (animator != null) animator.SetBool(IsWalkingParam, isMoving);

        if (runDustEffect != null)
        {
            if (isMoving) runDustEffect.Play();
            else runDustEffect.Stop();
        }
    }
}
