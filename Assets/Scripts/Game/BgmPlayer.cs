using System;
using DG.Tweening;
using QFramework;
using UnityEngine;

// 背景音乐统一入口：按Resources路径加载clip，并做"淡出旧曲→换曲→淡入新曲"的顺序淡变。
// 地图切换(MapSystem)、月结算(UIEventAnimPanel)等处都走这里，保证切歌体验一致。
//
// 为什么自己load clip：项目把AudioKit接到了ResKit(见AudioKitWithResKitInit)，ResKit不认
// Resources路径还会把名字转小写，所以统一用Resources.Load拿到clip再喂给AudioKit.PlayMusic(clip)。
//
// 淡变靠tween AudioKit的VolumeScale(每个player独立的音量乘子)，不动用户的全局音量设置(Settings.MusicVolume)。
// AudioKit音乐是单一音源，做不了真crossfade，所以是先淡出当前再淡入下一首。
public static class BgmPlayer
{
    public const float DefaultFadeOut = 0.6f;
    public const float DefaultFadeIn = 0.8f;

    private static string _currentPath;  // 当前在放的(规整后)路径，同一首不重切
    private static float _scale = 1f;     // 我们自己维护的音量乘子(VolumeScale的真值来源)
    private static Tween _fadeTween;

    // 切到path指定的BGM。path为空(该地图没配BGM)则淡出后停掉音乐。
    public static void Play(string path, float fadeOut = DefaultFadeOut, float fadeIn = DefaultFadeIn)
    {
        path = Normalize(path);
        if (path == _currentPath) return; // 同一首不打断，避免切回同图/反复触发时重头播

        bool hadMusic = !string.IsNullOrEmpty(_currentPath);
        _currentPath = path;

        _fadeTween?.Kill();

        // 开场还没有音乐在放，没必要对着静音空等一段淡出，直接淡入
        if (!hadMusic)
        {
            StartClip(path, fadeIn);
            return;
        }

        // 先把当前音量淡到0，淡完再换曲淡入
        _fadeTween = DOTween.To(GetScale, SetScale, 0f, fadeOut)
            .SetEase(Ease.Linear)
            .SetUpdate(true) // 不受Time.timeScale影响(过场/暂停可能改时间缩放)
            .OnComplete(() => StartClip(path, fadeIn));
    }

    private static void StartClip(string path, float fadeIn)
    {
        if (string.IsNullOrEmpty(path))
        {
            AudioKit.StopMusic();
            _scale = 1f; // 复位，下次有音乐时从满音量基准淡出
            return;
        }

        var clip = Resources.Load<AudioClip>(path);
        if (clip == null)
        {
            Debug.LogError($"[BgmPlayer] 加载不到BGM: {path}（应是Resources相对路径、不带扩展名、大小写与文件一致）");
            AudioKit.StopMusic();
            _scale = 1f;
            return;
        }

        // 从静音开始播(volume=0)，再tween到满，避免换曲瞬间冒出一下
        _scale = 0f;
        AudioKit.PlayMusic(clip, true, null, null, 0f);

        _fadeTween = DOTween.To(GetScale, SetScale, 1f, fadeIn)
            .SetEase(Ease.Linear)
            .SetUpdate(true);
    }

    private static float GetScale() => _scale;

    private static void SetScale(float v)
    {
        _scale = v;
        AudioKit.MusicPlayer.VolumeScale(v);
    }

    // 配表若顺手写了.mp3后缀去掉它；空串统一成null，方便去重/判空
    private static string Normalize(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
            path = path.Substring(0, path.Length - 4);
        return path;
    }
}
