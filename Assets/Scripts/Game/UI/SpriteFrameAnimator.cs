using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 把一张切好的图集当帧动画循环播。表情icon用它——
// 每个表情只是"一张图集 + 一个帧率"，不值得为此各配一个AnimatorController
[RequireComponent(typeof(Image))]
public class SpriteFrameAnimator : MonoBehaviour
{
    // 表情动画的播放速度。目前所有表情共用，以后真需要区分了再进表
    public const float DefaultFps = 12f;

    [SerializeField] private float fps = DefaultFps;

    private Image _image;
    private Sprite[] _frames;
    private float _timer;
    private int _frameIndex;

    private void Awake()
    {
        _image = GetComponent<Image>();
    }

    // resourcesPath指向Resources下切好的图集。加载不到或路径为空时整个隐藏
    public void Play(string resourcesPath)
    {
        if (string.IsNullOrEmpty(resourcesPath))
        {
            Clear();
            return;
        }

        _frames = LoadFrames(resourcesPath);
        if (_frames == null || _frames.Length == 0)
        {
            Debug.LogWarning($"[SpriteFrameAnimator] 加载不到图集: {resourcesPath}");
            Clear();
            return;
        }

        _frameIndex = 0;
        _timer = 0f;
        _image.sprite = _frames[0];
        _image.enabled = true;
    }

    public void Clear()
    {
        _frames = null;
        _image.enabled = false;
    }

    private void Update()
    {
        if (_frames == null || _frames.Length <= 1 || fps <= 0f) return;

        _timer += Time.deltaTime;
        float frameDuration = 1f / fps;
        if (_timer < frameDuration) return;

        _timer -= frameDuration;
        _frameIndex = (_frameIndex + 1) % _frames.Length;
        _image.sprite = _frames[_frameIndex];
    }

    // Resources.LoadAll拿到的是图集里切出来的全部sprite，但顺序不保证。
    // 名字通常是 xxx_0, xxx_1...，按尾部数字排序才是正确的播放顺序
    // （直接按名字排的话 xxx_10 会排到 xxx_2 前面）
    private static Sprite[] LoadFrames(string resourcesPath)
    {
        var sprites = new List<Sprite>(Resources.LoadAll<Sprite>(resourcesPath));
        sprites.Sort((a, b) => TrailingNumber(a.name).CompareTo(TrailingNumber(b.name)));
        return sprites.ToArray();
    }

    private static int TrailingNumber(string name)
    {
        int end = name.Length;
        int start = end;
        while (start > 0 && char.IsDigit(name[start - 1])) start--;

        return start < end && int.TryParse(name.Substring(start, end - start), out int value)
            ? value
            : 0;
    }
}
