using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

// 音效(SFX)统一入口。和BgmPlayer同理：项目把AudioKit接到了ResKit(见AudioKitWithResKitInit)，
// ResKit不认Resources路径、还会把名字转小写，所以自己Resources.Load出clip再喂给AudioKit.PlaySound(clip)。
//
// path是Resources相对路径、用正斜杠、不带扩展名、大小写与文件一致，例如 "Sound/SFX/flipPage"。
public static class SfxPlayer
{
    // 同一个音效复用已加载的clip，省去每次点击都查一遍Resources
    private static readonly Dictionary<string, AudioClip> _cache = new Dictionary<string, AudioClip>();

    public static void Play(string path, float volume = 1f)
    {
        var clip = Load(path);
        if (clip != null) AudioKit.PlaySound(clip, false, null, volume);
    }

    private static AudioClip Load(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;

        // 顺手写了.mp3后缀就去掉(Resources.Load要的是不带扩展名的相对路径)
        if (path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
            path = path.Substring(0, path.Length - 4);

        if (_cache.TryGetValue(path, out var cached) && cached != null) return cached;

        var clip = Resources.Load<AudioClip>(path);
        if (clip == null)
        {
            Debug.LogError($"[SfxPlayer] 加载不到音效: {path}（应是Resources相对路径、用正斜杠、不带扩展名、大小写与文件一致）");
            return null;
        }

        _cache[path] = clip;
        return clip;
    }
}
