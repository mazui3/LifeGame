using System.Collections;
using TMPro;
using UnityEngine;

// 文字逐字显现 + 点击跳过。剧情和对话共用一份，改手感只改这里。
// 挂在TMP_Text所在的物体上（或把目标文本拖进来）
[RequireComponent(typeof(TMP_Text))]
public class TypewriterText : MonoBehaviour
{
    [SerializeField] private float charInterval = 0.04f; // 每个字之间的间隔

    private TMP_Text _text;
    private Coroutine _routine;
    private bool _skipRequested;

    // 这一句是不是已经完整显示出来了。调用方靠它区分"点击=跳过"还是"点击=下一句"
    public bool IsComplete { get; private set; } = true;

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
    }

    // 开始逐字显示。instant=true时直接显示完整（比如玩家关了打字机效果）
    public void Play(string content, bool instant = false)
    {
        Stop();

        _text.text = content;
        _text.alpha = 1f;
        _skipRequested = false;

        if (instant || charInterval <= 0f)
        {
            ShowAll();
            return;
        }

        IsComplete = false;
        _routine = StartCoroutine(TypeRoutine());
    }

    // 跳过动画，立刻显示全部。已经显示完了就什么也不做
    public void Skip()
    {
        if (IsComplete) return;
        _skipRequested = true;
    }

    public void Stop()
    {
        if (_routine == null) return;

        StopCoroutine(_routine);
        _routine = null;
    }

    private IEnumerator TypeRoutine()
    {
        // maxVisibleCharacters是TMP原生能力：网格一次生成好，只控制显示到第几个字，
        // 比每帧重新赋值text高效得多，也不会因为换行重排而抖动
        _text.ForceMeshUpdate();
        int total = _text.textInfo.characterCount;
        _text.maxVisibleCharacters = 0;

        for (int i = 0; i <= total; i++)
        {
            if (_skipRequested) break;

            _text.maxVisibleCharacters = i;
            yield return new WaitForSeconds(charInterval);
        }

        ShowAll();
    }

    private void ShowAll()
    {
        _text.maxVisibleCharacters = int.MaxValue;
        IsComplete = true;
        _routine = null;
    }
}
